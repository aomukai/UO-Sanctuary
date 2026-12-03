"""Launch the installed local game and supervise its save and shutdown."""

from contextlib import ExitStack
import ipaddress
import json
import os
from pathlib import Path
from queue import Empty, SimpleQueue
import re
import secrets
import select
import socket
import subprocess
from tempfile import NamedTemporaryFile
from threading import Event, Thread
import time
from urllib.request import urlopen
from uuid import uuid4

from .launcher_config import LauncherConfig, file_lock, has_saved_login, read_json, reveal_classicuo_password, write_private_json
from .companion_live import launch_environment

if os.name == "nt":
    from . import windows_runtime
else:
    import pty
    import termios


STATUS_COMMAND = "sanctuary-status"
STATUS_REPLY = "Britain baseline status:"
SAVE_DONE = "Writing world save snapshot done"
SAVE_FAILURES = ("Preparing to save world failed", "Saving world failed", "Writing world save snapshot failed")
SERVER_RESTART_EXIT_CODE = 75
CLIENT_QUIT_EXIT_CODE = 76  # Character gump's Quit to desktop in ClassicUO.
ANSI = re.compile(r"\x1b\[[0-?]*[ -/]*[@-~]")


LANGUAGES = {"English": "ENU", "Deutsch": "DEU", "日本語": "JPN"}
LISTING_ADDRESS = "serverListing.address"
LISTING_AUTO_DETECT = "serverListing.autoDetect"
CLIENT_LOGIN_FAILURE = "Sanctuary connection failed: "


class LauncherLoginRequired(RuntimeError):
    pass


def selected_language(settings_path):
    try:
        value = json.loads(settings_path.read_text()).get("lang", "")
    except (FileNotFoundError, ValueError, AttributeError):
        return "English"
    return next((label for label, code in LANGUAGES.items() if code == str(value).upper()), "English")


def save_language(settings_path, label):
    code = LANGUAGES.get(label)
    if code is None:
        raise ValueError("Choose English, Deutsch, or 日本語.")
    settings = json.loads(settings_path.read_text())
    if not isinstance(settings, dict):
        raise ValueError("ClassicUO settings must be a JSON object.")
    if settings.get("lang") == code:
        return
    settings["lang"] = code
    with NamedTemporaryFile("w", dir=settings_path.parent, encoding="utf-8", delete=False) as output:
        pending = output.name
        try:
            json.dump(settings, output, indent=2, ensure_ascii=False)
            output.write("\n")
            output.flush()
            os.replace(pending, settings_path)
        finally:
            if os.path.exists(pending):
                os.unlink(pending)


def local_addresses(settings_path):
    return loopback_addresses(read_json(settings_path))


def loopback_addresses(settings):
    try:
        port = int(settings["port"])
        host = settings["ip"]
        addresses = ["127.0.0.1", "::1"] if host.lower() == "localhost" else [str(ipaddress.ip_address(host))]
        if not 1 <= port <= 65535 or any(not ipaddress.ip_address(address).is_loopback for address in addresses):
            raise ValueError
    except (AttributeError, KeyError, TypeError, ValueError) as error:
        raise ValueError("Set the ClassicUO profile to a local address and port before playing.") from error
    return [(address, port) for address in addresses]


def socket_open(address):
    try:
        with socket.create_connection(address, timeout=0.2):
            return True
    except OSError:
        return False


def configured_listeners(server_folder):
    try:
        rows = read_json(server_folder / "Configuration" / "modernuo.json").get("listeners", [])
    except (OSError, ValueError):
        return []
    return parse_listeners(rows)


def parse_listeners(rows):
    if not isinstance(rows, list):
        return []
    listeners = []
    for row in rows:
        if not isinstance(row, str):
            continue
        host, _, port = row.rpartition(":")
        try:
            address = ipaddress.ip_address(host.strip("[]"))
            port = int(port)
        except ValueError:
            continue
        if 1 <= port <= 65535:
            listeners.append((address, port))
    return listeners


def endpoint(address, port):
    return f"[{address}]:{port}" if ":" in str(address) else f"{address}:{port}"


def server_network(settings):
    return {"listeners": settings.get("listeners", []),
            LISTING_ADDRESS: settings["settings"].get(LISTING_ADDRESS),
            LISTING_AUTO_DETECT: settings["settings"].get(LISTING_AUTO_DETECT)}


def public_ip(value):
    try:
        address = ipaddress.ip_address(value)
    except ValueError:
        return None
    return address if address.is_global and not address.is_multicast else None


def public_ipv4():
    try:
        # ModernUO uses the same service for its public server listing.
        with urlopen("https://api.ipify.org", timeout=4) as response:
            return public_ip(ipaddress.IPv4Address(response.read(64).decode("ascii").strip()))
    except (OSError, ValueError):
        return None


def public_host_endpoint(server_folder, port):
    settings = read_json(server_folder / "Configuration" / "modernuo.json")
    advertised = public_ip(settings["settings"].get(LISTING_ADDRESS))
    if advertised is None:
        advertised = next((address for address, listener_port in parse_listeners(settings.get("listeners"))
                           if listener_port == port and public_ip(address)), None)
    if advertised is None:
        advertised = public_ipv4()
    return endpoint(advertised, port) if advertised else ""


def request_client_quit(pid):
    if os.name == "nt":
        return windows_runtime.close_game_window(pid)
    from Xlib import X, Xatom, display, error, protocol

    try:
        connection = display.Display()
    except error.DisplayError as failure:
        raise RuntimeError("Close ClassicUO, then try Save & Shut Down again.") from failure
    try:
        pid_atom = connection.intern_atom("_NET_WM_PID")
        protocols = connection.intern_atom("WM_PROTOCOLS")
        delete = connection.intern_atom("WM_DELETE_WINDOW")
        windows = connection.screen().root.query_tree().children
        while windows:
            window = windows.pop()
            try:
                owner = window.get_full_property(pid_atom, Xatom.CARDINAL)
                if owner is not None and list(owner.value) == [pid] and delete in window.get_wm_protocols():
                    event = protocol.event.ClientMessage(window=window, client_type=protocols,
                                                         data=(32, [delete, X.CurrentTime, 0, 0, 0]))
                    window.send_event(event)
                    connection.sync()
                    return True
                windows.extend(window.query_tree().children)
            except error.BadWindow:
                continue
        return False
    finally:
        connection.close()


class LocalGame:
    def __init__(self, local, prepare_launch, command_environment, config=None):
        self.logs = local / "logs"
        self.server_folder = (local / "server").resolve()
        self.control = self.server_folder / ".launcher-control"
        self.client_process = config.session_dir / "process.json" if config is not None else None
        self.prepare_launch = prepare_launch
        self.command_environment = command_environment
        self.config = config
        self.server = None
        self.client = None
        self.client_destination = None
        self.client_hosting = False
        self.attached_instance = None
        self.console = None
        self.output = None
        self.snapshot_in_progress = False
        self.shutdown_requested = False

    def spawn(self, spec, name, stdin):
        argv, folder, environment = spec
        self.logs.mkdir(parents=True, exist_ok=True)
        log = self.log_path(name)
        if log.is_file():
            log.replace(log.with_suffix(".previous.log"))
        process_env = self.command_environment(environment)
        process_env.pop("OPENROUTER_API_KEY", None)
        options = ({"creationflags": subprocess.CREATE_NO_WINDOW} if os.name == "nt" else {"start_new_session": True})
        with log.open("wb") as output:
            return subprocess.Popen(argv, cwd=folder, env=process_env,
                                    stdin=stdin, stdout=output, stderr=subprocess.STDOUT, **options)

    def log_path(self, name):
        return self.logs / f"launcher-{name}.log"

    def control_status(self):
        try:
            status = json.loads((self.control / "status.json").read_text())
            if isinstance(status, dict) and type(status.get("pid")) is int and status["pid"] > 0 \
                    and isinstance(status.get("instance"), str) and re.fullmatch("[0-9a-f]{32}", status["instance"]):
                return status
        except (OSError, ValueError):
            pass
        return None

    def running_server(self):
        status = self.control_status()
        if status is not None:
            if os.name == "nt":
                running = windows_runtime.process_from_file(self.control / "status.json")
                return status if running and running.get("instance") == status["instance"] else None
            process = Path("/proc") / str(status["pid"])
            try:
                arguments = (process / "cmdline").read_bytes().split(b"\0")
                if (process / "cwd").resolve(strict=True) == self.server_folder and any(
                    os.path.basename(arg) in (b"ModernUO", b"ModernUO.dll") for arg in arguments[:3]
                ):
                    return status
            except OSError:
                pass
        return None

    def server_running(self):
        return (self.server is not None and self.server.poll() is None) or self.running_server() is not None

    def owns_server(self):
        return self.server is not None and self.server.poll() is None

    def session_server_running(self):
        if self.owns_server():
            return True
        return self.attached_instance is not None and (self.running_server() or {}).get("instance") == self.attached_instance

    def connection_count(self):
        status = self.control_status()
        pid = self.server.pid if self.owns_server() else (self.running_server() or {}).get("pid")
        if status is not None and status["pid"] == pid and type(status.get("clients")) is int:
            return status["clients"]
        return None

    def client_running(self):
        if self.client is not None and self.client.poll() is None:
            return True
        if os.name == "nt":
            return self.client_process is not None and windows_runtime.process_from_file(self.client_process) is not None
        folder = (self.logs.parent / "client").resolve()
        for process in Path("/proc").iterdir():
            if not process.name.isdigit():
                continue
            try:
                args = (process / "cmdline").read_bytes().split(b"\0")[:3]
                if any(os.path.basename(arg) in (b"cuo", b"cuo.dll") for arg in args) and (process / "cwd").resolve() == folder:
                    return True
            except (OSError, RuntimeError):
                continue
        return False

    def recover_client_settings(self):
        if self.config is not None and not self.client_running():
            for mode in ("local", "remote"):
                self.config.collect_client(mode)

    def prepare_client(self, mode):
        argv, folder, environment = self.prepare_launch("client")
        if self.config is not None:
            self.recover_client_settings()
            argv = self.config.client_command(argv, mode)
            environment = {**environment, **launch_environment(self.config)}
        if os.name != "nt":
            environment = {**environment, "SDL_VIDEODRIVER": "x11"}
        return argv, folder, environment

    def start_client(self, spec, mode, progress, *, hosting=False):
        if self.config is not None and "-launcherlogin" not in spec[0]:
            raise LauncherLoginRequired("Enter the game login in Sanctuary's connection settings.")
        progress("Opening ClassicUO…")
        self.client = self.spawn(spec, "client", subprocess.DEVNULL)
        self.client_destination = mode
        self.client_hosting = bool(hosting)
        if os.name == "nt" and self.client_process is not None:
            write_private_json(self.client_process, {"pid": self.client.pid})

    def should_stop_on_client_exit(self, save_on_close):
        if self.client_destination != "local":
            return False
        if self.client.returncode == CLIENT_QUIT_EXIT_CODE:
            return not self.client_hosting
        return save_on_close

    def client_login_error(self):
        try:
            with self.log_path("client").open("rb") as log:
                log.seek(max(0, log.seek(0, os.SEEK_END) - 65_536))
                lines = log.read().decode("utf-8", errors="replace").splitlines()
        except OSError:
            return ""
        for line in reversed(lines):
            _, marker, detail = line.partition(CLIENT_LOGIN_FAILURE)
            if marker:
                return detail.strip()
        return ""

    def collect_client_exit(self):
        mode = self.client_destination
        self.client = None
        self.client_destination = None
        self.client_hosting = False
        try:
            if self.config is not None:
                self.config.collect_client(mode)
        finally:
            if os.name == "nt" and self.client_process is not None:
                self.client_process.unlink(missing_ok=True)
        return mode

    def join(self, progress, closing):
        self.attached_instance = None
        client = self.prepare_client("remote")
        if not closing.is_set():
            self.start_client(client, "remote", progress)

    def network_configuration(self, hosting):
        game = self.config.read()["game"]
        targets = loopback_addresses(game["local"])
        path = self.server_folder / "Configuration" / "modernuo.json"
        settings = read_json(path)
        if not isinstance(settings.get("settings"), dict):
            raise ValueError("ModernUO's configuration does not contain its server settings.")
        current = server_network(settings)
        listeners = parse_listeners(current["listeners"])
        network_enabled = any(not address.is_loopback for address, _ in listeners)
        port = targets[0][1]
        if hosting:
            source = game.get("host_network", current) if not network_enabled else current
            listeners = parse_listeners(source["listeners"])
            if not any(address.version == 4 and not address.is_loopback and bound == port
                       for address, bound in listeners):
                listeners = [(address, bound) for address, bound in listeners if address.version != 4 or bound != port]
                listeners.append((ipaddress.IPv4Address("0.0.0.0"), port))
            listing = source[LISTING_ADDRESS]
            if isinstance(listing, str) and listing:
                try:
                    listing_ip = ipaddress.ip_address(listing)
                except ValueError:
                    listing_ip = None
                if listing.casefold().rstrip(".") == "localhost" or (
                    listing_ip is not None and public_ip(listing_ip) is None
                ):
                    listing = None
            else:
                listing = None
            auto_detect = source[LISTING_AUTO_DETECT] if listing else "True"
        else:
            listeners = [(address, bound) for address, bound in listeners if address.is_loopback]
            listing = current[LISTING_ADDRESS]
            local_ips = {address for address, _ in targets}
            if listing not in local_ips:
                listing = None
            auto_detect = "False"

        for host, target_port in targets:
            target = ipaddress.ip_address(host)
            if not any(bound == target_port and address.version == target.version
                       and (address.is_unspecified or address == target) for address, bound in listeners):
                listeners.append((target, target_port))
        desired = {"listeners": list(dict.fromkeys(endpoint(address, bound) for address, bound in listeners)),
                   LISTING_ADDRESS: listing, LISTING_AUTO_DETECT: auto_detect}
        return path, settings, current, desired

    def play(self, progress, closing, *, hosting=None, allow_disconnect=False, create_login=None):
        self.attached_instance = None
        change = self.network_configuration(hosting) if hosting is not None and self.config is not None else None
        if change is not None and change[2] != change[3] and self.server_running():
            if not allow_disconnect and self.connection_count() != 0:
                raise RuntimeError("Players may still be connected. Try switching modes again to confirm the restart.")
            self.stop(progress)
            change = self.network_configuration(hosting)
        if change is not None and closing.is_set():
            return

        configured = configured_listeners(self.server_folder)
        if change is not None:
            path, settings, current, desired = change
            configured = parse_listeners(desired["listeners"])
        addresses = None
        if self.config is not None:
            addresses = loopback_addresses(self.config.read()["game"]["local"])
            targets = [(ipaddress.ip_address(host), port) for host, port in addresses]
            if configured and not any(
                port == listener_port and listener.version == target.version
                and (listener.is_unspecified or listener == target)
                for target, port in targets
                for listener, listener_port in configured
            ):
                raise ValueError("The local connection does not match a configured ModernUO listener.")
        owned = self.owns_server()
        attached = None if owned else self.running_server()
        server_spec = None if owned or attached else self.prepare_launch("server")
        client = self.prepare_client("local")
        addresses = addresses or local_addresses(client[1] / "settings.json")
        if server_spec is None:
            if not any(map(socket_open, addresses)):
                raise RuntimeError("The local server is still starting or shutting down.")
            if not closing.is_set():
                self.attached_instance = attached.get("instance") if attached else None
                self.start_client(client, "local", progress, hosting=hosting)
            return
        if any(map(socket_open, addresses)):
            raise ValueError("The local game port is already in use. Close the other server and try again.")

        server_argv, server_folder, server_env = server_spec
        if change is not None and current != desired:
            if not hosting and any(not address.is_loopback for address, _ in parse_listeners(current["listeners"])):
                self.config.remember_host_network(current)
            settings["listeners"] = desired["listeners"]
            settings["settings"].update({key: desired[key] for key in (LISTING_ADDRESS, LISTING_AUTO_DETECT)})
            write_private_json(path, settings, private=False)
        if os.name == "nt":
            reader, self.console = os.pipe()
            terminal = os.fdopen(reader, "rb")
        else:
            self.console, terminal = pty.openpty()
        try:
            if os.name != "nt":
                flags = termios.tcgetattr(terminal)
                flags[3] &= ~(termios.ECHO | termios.ECHONL)
                termios.tcsetattr(terminal, termios.TCSANOW, flags)
            server = server_argv, server_folder, {**server_env, "MODERNUO_RESTART_EXIT_CODE": str(SERVER_RESTART_EXIT_CODE)}
            if hosting or os.name == "nt":
                server[2]["SANCTUARY_LAUNCHER_MANAGED"] = "1"
            self.server = self.spawn(server, "server", terminal)
        except Exception:
            self.release_server()
            raise
        finally:
            if os.name == "nt":
                terminal.close()
            else:
                os.close(terminal)

        try:
            self.output = self.log_path("server").open("r", encoding="utf-8", errors="replace")
            listeners = {f"Listening: [{host}]:{port}" if ":" in host else f"Listening: {host}:{port}"
                         for host, port in addresses}
            ports = {port for _, port in addresses}
            for address, port in configured:
                if port in ports and address.is_unspecified:
                    listeners.add(f"Listening: [{address}]:{port}" if address.version == 6 else f"Listening: {address}:{port}")
            owner = self.wait_for(listeners.__contains__, "the local server to listen", timeout=120,
                                  starting=True, create_login=create_login)
            self.sync_console()
            if not any(map(socket_open, addresses)):
                raise RuntimeError("ModernUO reported ready, but its local port is unavailable.")
            if create_login is not None and owner is not None:
                progress("Preparing your world…")
                self.send("save")
                self.wait_for(lambda message: message == "Saving world", "your game login to save", saving=True)
                self.wait_for_save()
                self.config.collect_client("local")
                profile = self.config.read()["game"]["local"]
                self.config.save_connection("local", profile["ip"], profile["port"], *owner, True, True)
                client = self.prepare_client("local")
        except (OSError, RuntimeError):
            self.stop_startup()
            raise

        if not closing.is_set():
            # Tk and the client use the same X11 display, including on XWayland.
            self.start_client(client, "local", progress, hosting=hosting)

    def stop_startup(self):
        # A startup failure can leave the server blocked on an interactive setup prompt.
        if self.server.poll() is None:
            self.server.terminate()
            try:
                self.server.wait(timeout=10)
            except subprocess.TimeoutExpired as error:
                raise RuntimeError("ModernUO is still starting. Try Save & Shut Down again.") from error
        self.release_server()

    def stop(self, progress, *, session_only=False):
        if self.shutdown_requested:
            return self.finish_shutdown(progress)

        client_note = ""
        if self.client is not None and self.client_destination != "remote":
            if self.client.poll() is None:
                progress("Closing ClassicUO…")
                deadline = time.monotonic() + 20
                while self.client.poll() is None and not request_client_quit(self.client.pid):
                    if time.monotonic() >= deadline:
                        raise RuntimeError("Close ClassicUO, then try Save & Shut Down again.")
                    time.sleep(0.15)
                try:
                    self.client.wait(timeout=20)
                except subprocess.TimeoutExpired as error:
                    raise RuntimeError("Close ClassicUO, then try Save & Shut Down again.") from error
            if self.client.returncode not in (0, CLIENT_QUIT_EXIT_CODE):
                client_note = f" ClassicUO exited with code {self.client.returncode}."
            try:
                self.collect_client_exit()
            except (OSError, ValueError) as error:
                client_note += f" Could not import ClassicUO preferences. {error}"

        server_status = self.server.poll() if self.server is not None else None
        if server_status is not None:
            self.release_server()
        if self.server is None:
            running = self.running_server()
            if session_only and (running is None or running["instance"] != self.attached_instance):
                return "The server for this game session has already stopped."
            if running is not None:
                return self.stop_running_server(progress, running) + client_note
            if server_status == SERVER_RESTART_EXIT_CODE:
                return "ModernUO stopped. Select Play to load the last completed world save."
            raise RuntimeError("There is no running local server to shut down.")

        progress("Saving the world…")
        self.sync_console()
        if self.snapshot_in_progress:
            self.wait_for_save()
            self.sync_console()
        self.send("save")
        self.wait_for(lambda message: message == "Saving world", "the final save to start", saving=True)
        self.wait_for_save()

        self.send("shutdown")
        self.shutdown_requested = True
        return self.finish_shutdown(progress) + client_note

    def stop_running_server(self, progress, server):
        if os.name == "nt":
            with windows_runtime.open_process(server["pid"]) as process:
                if process is None:
                    raise RuntimeError("ModernUO has already stopped.")
                return self.request_server_shutdown(progress, server, lambda ms: windows_runtime.wait_for_exit(process, ms))
        pid = os.pidfd_open(server["pid"])
        try:
            exit_poll = select.poll()
            exit_poll.register(pid, select.POLLIN)
            return self.request_server_shutdown(progress, server, exit_poll.poll)
        finally:
            os.close(pid)

    def request_server_shutdown(self, progress, server, wait_for_exit):
        if wait_for_exit(0):
            raise RuntimeError("ModernUO has already stopped.")
        request = uuid4().hex
        progress("Saving the world…")
        with NamedTemporaryFile("w", dir=self.control, encoding="utf-8", delete=False) as output:
            pending = Path(output.name)
            output.write(f"{server['instance']}\n{request}\n")
        try:
            pending.replace(self.control / "shutdown.request")
        finally:
            pending.unlink(missing_ok=True)

        saved = False
        deadline = time.monotonic() + 120
        while time.monotonic() < deadline:
            stopped = bool(wait_for_exit(100))
            status = self.control_status()
            if status is not None and status["instance"] == server["instance"] and status.get("request") == request:
                if status.get("state") == "failed":
                    raise RuntimeError("The world save failed. ModernUO is still running.")
                if status.get("state") == "saved" and not saved:
                    saved = True
                    progress("Shutting down ModernUO…")
            if stopped:
                if saved:
                    return "World saved."
                raise RuntimeError("ModernUO exited before acknowledging the save.")
        raise RuntimeError("The world was saved. ModernUO is still shutting down." if saved
                           else "Timed out waiting for the local server to save the world.")

    def finish_shutdown(self, progress):
        progress("Shutting down ModernUO…")
        try:
            status = self.server.wait(timeout=30)
        except subprocess.TimeoutExpired as error:
            raise RuntimeError("The world was saved. ModernUO is still shutting down.") from error
        self.release_server()
        if status:
            raise RuntimeError(f"The world was saved. ModernUO then exited with code {status}.")
        return "World saved."

    def release_server(self):
        if self.console is not None:
            os.close(self.console)
        if self.output is not None:
            self.output.close()
        self.console = self.output = self.server = None
        self.snapshot_in_progress = False
        self.shutdown_requested = False

    def send(self, command):
        os.write(self.console, f"{command}\n".encode())

    def sync_console(self):
        self.send(STATUS_COMMAND)
        self.wait_for(lambda message: message.startswith(STATUS_REPLY), "ModernUO’s console")

    def wait_for_save(self):
        self.wait_for(lambda message: message.startswith(SAVE_DONE), "the save to reach disk", timeout=120, saving=True)

    def wait_for(self, matches, description, timeout=30, starting=False, saving=False, create_login=None):
        deadline = time.monotonic() + timeout
        owner = None
        owner_created = False
        while time.monotonic() < deadline:
            position = self.output.tell()
            line = self.output.readline()
            if not line.endswith("\n"):
                self.output.seek(position)
                if self.server.poll() is not None:
                    raise RuntimeError(f"ModernUO exited while waiting for {description}.")
                time.sleep(0.08)
                continue

            message = ANSI.sub("", line).split(" <s:", 1)[0].split("] ", 1)[-1].strip()
            if starting and "create the owner account now?" in message:
                if create_login is None:
                    raise RuntimeError("Create a game login in the launcher before playing.")
                owner = create_login()
                deadline = time.monotonic() + timeout
                self.send("y")
            if starting and owner is not None:
                if message == "Input Username:":
                    self.send(owner[0])
                elif message == "Input Password:":
                    self.send(owner[1])
                elif message.startswith("Owner account created:"):
                    owner_created = True
            if starting and "Pre-bake the pathfinding cache" in message:
                self.send("n")
            if starting and message == "No world save data found.":
                raise RuntimeError("Your world save is missing. Restore a backup before starting Sanctuary.")
            if starting and message.startswith("Failed to create listener"):
                raise RuntimeError(message)
            if message == "Saving world":
                self.snapshot_in_progress = True
            elif message.startswith((SAVE_DONE, *SAVE_FAILURES)):
                self.snapshot_in_progress = False
                if saving and message.startswith(SAVE_FAILURES):
                    raise RuntimeError("The world save failed. ModernUO is still running.")
            if matches(message):
                return owner if owner_created else None
        raise RuntimeError(f"Timed out waiting for {description}.")


def run_launcher(local, prepare_launch, command_environment, *, install_game=None, game_installed=True, launcher_lock=None):
    try:
        import tkinter as tk
        from tkinter import filedialog, messagebox, ttk
        from .companion_practice_window import PracticeWindow
    except ImportError as error:
        raise ValueError("Install your Linux distribution’s Tkinter package (python3-tk on Ubuntu).") from error
    if os.name != "nt":
        try:
            from Xlib import display as _display
        except ImportError as error:
            raise ValueError("Install Python Xlib for clean client shutdown (python3-xlib on Ubuntu).") from error

    launcher_lock = launcher_lock or local / "launcher.lock"
    launcher_lock.parent.mkdir(parents=True, exist_ok=True)
    with ExitStack() as launch:
        try:
            launch.enter_context(file_lock(launcher_lock, nonblocking=True))
        except BlockingIOError as error:
            raise ValueError("The Sanctuary launcher is already open.") from error

        try:
            window = tk.Tk()
        except tk.TclError as error:
            raise ValueError(f"Could not open the launcher window: {error}") from error
        config = LauncherConfig(local)
        game = LocalGame(local, prepare_launch, command_environment, config=config)
        game.recover_client_settings()
        current = config.read()["game"]
        window.title("Sanctuary Launcher")
        window.resizable(False, False)
        panel = ttk.Frame(window, padding=22)
        panel.grid(sticky="nsew")
        panel.columnconfigure(0, weight=1)
        ttk.Label(panel, text="Sanctuary", font=("TkDefaultFont", 18, "bold")).grid(sticky="w", pady=(0, 12))
        status = tk.StringVar()
        messages = SimpleQueue()
        busy = False
        starting_local = False
        exit_observed_at = None
        setup_required = not game_installed
        closing = Event()
        hidden_for_game = False
        practice = None
        host_address = None
        address_lookup = None

        mode = tk.StringVar(value=current["destination"])
        language = tk.StringVar(value=next((label for label, code in LANGUAGES.items()
                                           if code == current["language"]), "English"))
        auto_stop = tk.BooleanVar(value=current["save_on_close"])
        summary = tk.StringVar()

        settings_panel = ttk.Frame(panel)
        settings_panel.grid(row=1, column=0, sticky="ew")
        settings_panel.grid_remove()
        destination = ttk.LabelFrame(settings_panel, text="How to play", padding=12)
        destination.grid(sticky="ew")
        destinations = [
            ttk.Radiobutton(destination, text="Play locally", variable=mode, value="local"),
            ttk.Radiobutton(destination, text="Join friends", variable=mode, value="remote"),
            ttk.Radiobutton(destination, text="Host for friends", variable=mode, value="host"),
        ]
        for column, button in enumerate(destinations):
            button.grid(row=0, column=column, sticky="w", padx=(0, 9))
        ttk.Label(destination, textvariable=summary, width=54, wraplength=390).grid(
            row=1, columnspan=3, sticky="w", pady=(8, 7))

        def copy_host_address():
            if host_address and host_address[1]:
                window.clipboard_clear()
                window.clipboard_append(host_address[1])

        copy_address = ttk.Button(destination, text="Copy public address", command=copy_host_address)
        copy_address.grid(row=2, column=2, sticky="e")
        copy_address.grid_remove()

        def refresh_summary():
            nonlocal address_lookup, host_address
            selected = mode.get()
            profile = config.read()["game"]["remote" if selected == "remote" else "local"]
            copy_address.grid_remove()
            if selected == "local":
                summary.set("Play on this computer.")
                return
            connection.grid()
            if selected == "remote":
                line = endpoint(profile["ip"], profile["port"]) if profile["ip"] else "Set a server address to join."
                if profile["username"]:
                    line += f" · {profile['username']}"
                summary.set(line)
                return

            port = profile["port"]
            if not game.server_running() or not any(
                not address.is_loopback and bound == port for address, bound in configured_listeners(game.server_folder)
            ):
                host_address = None
                summary.set("Start hosting to enable guest connections.")
            elif host_address and host_address[0] == port:
                address = host_address[1]
                if address:
                    summary.set(f"Public address · {address}\nGuest access may require router port forwarding and a firewall rule.")
                    copy_address.grid()
                else:
                    summary.set("Hosting is active. The public address could not be detected.")
            else:
                summary.set("Hosting is active. Looking up your public address…")
                if address_lookup == port:
                    return
                address_lookup = port

                def lookup():
                    try:
                        address = public_host_endpoint(game.server_folder, port)
                    except (OSError, ValueError, KeyError, TypeError):
                        address = ""
                    messages.put(("host-address", (port, address)))

                Thread(target=lookup, daemon=True).start()

        def save_preferences():
            config.select_game(mode.get(), LANGUAGES[language.get()], auto_stop.get())
            refresh_summary()

        def change_preferences():
            try:
                save_preferences()
            except (OSError, ValueError) as error:
                status.set(str(error))

        for button in destinations:
            button.configure(command=change_preferences)

        def edit_connection(after_save=None):
            selected = "remote" if mode.get() == "remote" else "local"
            game.recover_client_settings()
            profile = config.read()["game"][selected]
            dialog = tk.Toplevel(window)
            dialog.title("Local connection" if selected == "local" else "Join a server")
            dialog.transient(window)
            dialog.grab_set()
            fields = ttk.Frame(dialog, padding=16)
            fields.grid()
            address = tk.StringVar(dialog, profile["ip"])
            port = tk.StringVar(dialog, str(profile["port"]))
            username = tk.StringVar(dialog, profile["username"])
            password = tk.StringVar(dialog)
            revealed = tk.StringVar(dialog)
            feedback = tk.StringVar(dialog)
            inputs = [("Port" if selected == "remote" else "Local server port", port), ("Account name", username)]
            if selected == "remote":
                inputs.insert(0, ("Server address", address))
            for row, (label, variable) in enumerate(inputs):
                ttk.Label(fields, text=label).grid(row=row, column=0, sticky="w", pady=3)
                ttk.Entry(fields, textvariable=variable, width=32).grid(row=row, column=1, sticky="ew", padx=(12, 0))
            ttk.Label(fields, text="Password").grid(row=3, column=0, sticky="w", pady=3)
            password_field = ttk.Entry(fields, textvariable=password, width=32, show="•")
            password_field.grid(row=3, column=1, sticky="ew", padx=(12, 0))

            def toggle_password():
                if not password_field.cget("show"):
                    password_field.configure(textvariable=password, state="normal", show="•")
                    revealed.set("")
                    reveal_button.configure(text="Show password")
                    feedback.set("")
                    return
                if not password.get() and profile["password"]:
                    try:
                        revealed.set(reveal_classicuo_password(profile["password"]))
                    except ValueError as error:
                        feedback.set(str(error))
                        return
                    password_field.configure(textvariable=revealed, state="readonly")
                    feedback.set(f"Saved password for {profile['username']}. Hide it to enter a replacement.")
                password_field.configure(show="")
                reveal_button.configure(text="Hide password")

            reveal_button = ttk.Button(fields, text="Show password", command=toggle_password)
            reveal_button.grid(row=3, column=2, sticky="w", padx=(8, 0))
            if profile["password"]:
                ttk.Label(fields, text="Leave the password blank to keep the saved password for this account.").grid(
                    row=4, columnspan=2, sticky="w", pady=5)
            ttk.Label(fields, textvariable=feedback, wraplength=425).grid(row=7, columnspan=3, sticky="w")

            def save():
                try:
                    config.save_connection(selected, address.get(), port.get(), username.get(),
                                           password.get(), after_save is not None, True)
                except (OSError, ValueError) as error:
                    feedback.set(str(error))
                    return
                dialog.destroy()
                refresh_summary()
                if after_save is not None:
                    after_save()

            ttk.Button(fields, text="Save and connect" if after_save else "Save connection",
                       command=save).grid(row=8, column=1, sticky="e", pady=(8, 0))

        connection = ttk.Button(destination, text="Connection and login…", command=edit_connection)
        connection.grid(row=2, columnspan=2, sticky="w")
        preferences = ttk.Frame(settings_panel)
        preferences.grid(sticky="ew", pady=(12, 0))
        ttk.Label(preferences, text="Game language").grid(row=0, column=0, sticky="w")
        language_choice = ttk.Combobox(preferences, textvariable=language, values=list(LANGUAGES), state="readonly", width=15)
        language_choice.grid(row=0, column=1, sticky="w", padx=(10, 0))
        language_choice.bind("<<ComboboxSelected>>", lambda _: change_preferences())
        auto_checkbox = ttk.Checkbutton(preferences, text="Save and shut down my server when I close the game",
                                        variable=auto_stop, command=change_preferences)
        auto_checkbox.grid(row=1, columnspan=2, sticky="w", pady=(8, 0))

        def run_task(action, text, *, success_kind="done"):
            nonlocal busy
            busy = True
            update_buttons()
            status.set(text)

            def worker():
                try:
                    result = action(lambda message: messages.put(("progress", message)))
                except LauncherLoginRequired:
                    messages.put(("login-required", ""))
                except (OSError, RuntimeError, ValueError, KeyError, subprocess.SubprocessError) as error:
                    if success_kind == "installed":
                        message = str(error) if isinstance(error, ValueError) else "Installation interrupted. Choose Try again to continue."
                    else:
                        message = str(error)
                    messages.put(("error", message))
                else:
                    messages.put((success_kind, result or "Playing locally."))

            Thread(target=worker, daemon=True).start()

        def play():
            nonlocal starting_local
            chosen_mode = mode.get()
            allow_disconnect = False
            try:
                save_preferences()
                profile = config.read()["game"]["remote" if chosen_mode == "remote" else "local"]
                if not profile["ip"] or (chosen_mode == "remote" and not has_saved_login(profile)):
                    edit_connection(after_save=play)
                    return
                if chosen_mode != "remote" and game.server_running():
                    _, _, current_network, desired_network = game.network_configuration(chosen_mode == "host")
                    if current_network != desired_network and game.connection_count() != 0:
                        allow_disconnect = messagebox.askyesno(
                            "Switch how you play?",
                            "The server needs to save and restart for this mode. Any connected players will be disconnected.",
                            parent=window)
                        if not allow_disconnect:
                            return
            except (OSError, ValueError) as error:
                status.set(str(error))
                return

            def start(progress):
                if chosen_mode == "remote":
                    game.join(progress, closing)
                    return "ClassicUO opened for the selected server."
                game.play(progress, closing, hosting=chosen_mode == "host", allow_disconnect=allow_disconnect,
                          create_login=lambda: ("Avatar-" + secrets.token_hex(4), secrets.token_urlsafe(20)))
                return "Hosting is active." if chosen_mode == "host" else "Playing locally."

            starting_local = chosen_mode != "remote"
            run_task(start, {"remote": "Joining the selected server…", "host": "Starting your hosted game…",
                             "local": "Opening the local game…"}[chosen_mode])

        def stop(*, automatic=False, login_error=""):
            count = game.connection_count()
            if count != 0:
                warning = ("Players are connected to your server. Saving and shutting down will disconnect them."
                           if count is not None else "Connected players could not be counted. Shutting down will disconnect any guests.")
                if not messagebox.askyesno("Shut down local server?", warning, parent=window):
                    return False
            def shutdown(progress):
                result = game.stop(progress, session_only=automatic)
                return f"{login_error} {result}" if login_error else result

            run_task(shutdown, "Saving and shutting down…")
            return True

        def open_practice(guided=False):
            nonlocal practice
            if practice is None or not practice.winfo_exists():
                practice = PracticeWindow(window, config, LANGUAGES[language.get()], guided=guided)
            else:
                practice.lift()

        def finish_window():
            if practice is not None and practice.winfo_exists() and not practice.close():
                return False
            closing.set()
            game.release_server()
            window.destroy()
            return True

        def close_window():
            nonlocal hidden_for_game
            # Keep supervising even if the client exited just before the next poll.
            if (not busy and game.client_destination == "local" and (auto_stop.get() or not game.client_hosting)
                    and game.session_server_running()):
                hidden_for_game = True
                window.iconify()
                return
            if not busy:
                finish_window()
            else:
                closing.set()

        def update_buttons():
            playing = game.client_running() if not busy else True
            play_button.state(["disabled" if playing else "!disabled"])
            stop_button.state(["!disabled" if not busy and game.server_running() else "disabled"])
            enabled = ["disabled" if playing else "!disabled"]
            for widget in [*destinations, connection, language_choice]:
                widget.state(enabled)
            auto_checkbox.state(["disabled" if busy else "!disabled"])

        def poll():
            nonlocal busy, hidden_for_game, host_address, address_lookup, game, config, setup_required, starting_local, exit_observed_at
            while True:
                try:
                    kind, text = messages.get_nowait()
                except Empty:
                    break
                if kind == "installed":
                    config = LauncherConfig(text)
                    game = LocalGame(text, prepare_launch, command_environment, config=config)
                    mode.set("local")
                    setup_required = busy = False
                    install_progress.stop()
                    install_panel.grid_remove()
                    panel.grid()
                    status.set("")
                    refresh_summary()
                    if not closing.is_set():
                        play_button.focus_set()
                    continue
                if kind == "host-address":
                    if address_lookup == text[0]:
                        address_lookup = None
                        host_address = text
                        refresh_summary()
                    continue
                if kind == "login-required":
                    busy = False
                    status.set("")
                    if not closing.is_set():
                        starting_local = False
                        edit_connection(after_save=play)
                    continue
                status.set(text)
                if kind == "progress":
                    continue
                busy = False
                if kind == "error" and not starting_local:
                    # Keep a failed save or shutdown visible, even if Close was pressed while waiting.
                    closing.clear()
                    window.deiconify()
                if setup_required:
                    install_progress.stop()
                    install_button.configure(text="Try again", state="normal")
                    browse_install.configure(state="normal")
                    continue
                refresh_summary()
                if kind == "done" and mode.get() == "host" and game.server_running():
                    show_settings(True)

            if not busy:
                if closing.is_set():
                    if (starting_local and (auto_stop.get() or game.client_destination == "local" and not game.client_hosting)
                            and game.session_server_running()):
                        starting_local = False
                        if game.client_destination == "local":
                            closing.clear()
                            close_window()
                        elif stop(automatic=True):
                            window.after(400, poll)
                            return
                        else:
                            closing.clear()
                    elif finish_window():
                        return
                    else:
                        closing.clear()
                starting_local = False
                server_exited = game.server.poll() if game.server is not None else None
                if server_exited is not None:
                    game.release_server()
                    refresh_summary()
                    status.set("ModernUO stopped. Select Play to load the last completed world save.")
                if game.client is not None and game.client.poll() is not None:
                    closed_mode = game.client_destination
                    automatic = game.should_stop_on_client_exit(auto_stop.get()) and game.session_server_running()
                    # Server connection counts refresh asynchronously after ClassicUO disconnects.
                    if automatic and game.connection_count() != 0:
                        if exit_observed_at is None:
                            exit_observed_at = time.monotonic()
                        if time.monotonic() - exit_observed_at < 2:
                            window.after(250, poll)
                            return
                    exit_observed_at = None
                    login_error = "" if game.client.returncode == CLIENT_QUIT_EXIT_CODE else game.client_login_error()
                    try:
                        game.collect_client_exit()
                        refresh_summary()
                    except (OSError, ValueError) as error:
                        status.set(f"Could not import ClassicUO preferences. {error}")
                    else:
                        if login_error:
                            status.set(login_error)
                            window.deiconify()
                            show_settings(True)
                            connection.focus_set()
                        elif closed_mode == "local" and game.server_running():
                            status.set("ClassicUO closed. The local server is still running.")
                        elif closed_mode == "remote":
                            status.set("ClassicUO closed.")
                    if hidden_for_game:
                        window.deiconify()
                    if automatic:
                        stop(automatic=True, login_error=login_error)
                    hidden_for_game = False
                if not setup_required:
                    update_buttons()
            window.after(400, poll)

        actions = ttk.Frame(panel)
        actions.grid(row=2, column=0, sticky="ew", pady=(16, 0))
        play_button = ttk.Button(actions, text="Play", command=play, width=13)
        play_button.pack(side="left")
        settings_button = ttk.Button(actions, text="Settings", command=lambda: show_settings(not settings_panel.winfo_manager()))
        settings_button.pack(side="left", padx=8)

        def show_settings(show):
            if show:
                settings_panel.grid()
            else:
                settings_panel.grid_remove()
            settings_button.configure(text="Done" if show else "Settings")

        advanced = ttk.Frame(settings_panel)
        advanced.grid(sticky="ew", pady=(12, 0))
        ttk.Button(advanced, text="AI settings…", command=open_practice).pack(side="left")
        stop_button = ttk.Button(advanced, text="Save & Shut Down", command=stop)
        stop_button.pack(side="right")
        ttk.Label(panel, textvariable=status, width=53, wraplength=390).grid(row=3, column=0, sticky="w", pady=(10, 0))

        if setup_required:
            panel.grid_remove()
            install_panel = ttk.Frame(window, padding=24)
            install_panel.grid(sticky="nsew")
            ttk.Label(install_panel, text="Install Sanctuary", font=("TkDefaultFont", 18, "bold")).grid(
                row=0, columnspan=2, sticky="w", pady=(0, 10))
            ttk.Label(install_panel, text="Choose where to keep the game and your saved world.").grid(
                row=1, columnspan=2, sticky="w")
            install_path = tk.StringVar(value=str(local))
            ttk.Entry(install_panel, textvariable=install_path, state="readonly", width=46).grid(
                row=2, column=0, sticky="ew", pady=10)

            def choose_install():
                initial = Path(install_path.get())
                if path := filedialog.askdirectory(parent=window, title="Choose a folder for Sanctuary",
                                                    initialdir=initial if initial.is_dir() else initial.parent):
                    chosen = Path(path)
                    if chosen.name.casefold() != "sanctuary" and chosen != initial and any(chosen.iterdir()):
                        chosen /= "Sanctuary"
                    install_path.set(str(chosen))

            browse_install = ttk.Button(install_panel, text="Choose folder…", command=choose_install)
            browse_install.grid(row=2, column=1, padx=(7, 0), pady=10)
            install_progress = ttk.Progressbar(install_panel, mode="indeterminate")
            install_progress.grid(row=3, columnspan=2, sticky="ew", pady=(4, 8))
            ttk.Label(install_panel, textvariable=status, wraplength=410).grid(row=4, columnspan=2, sticky="w")
            status.set("")

            def install():
                folder = Path(install_path.get()).expanduser().resolve()
                install_button.configure(state="disabled")
                browse_install.configure(state="disabled")
                install_progress.start()

                def install_at(progress):
                    install_game(folder, progress)
                    return folder

                run_task(install_at, "Preparing your installation…", success_kind="installed")

            install_button = ttk.Button(install_panel, text="Download and install", command=install)
            install_button.grid(row=5, column=0, sticky="w", pady=(10, 0))
            install_button.focus_set()
        else:
            refresh_summary()
            update_buttons()
            if game.server_running():
                status.set("Local server is running.")
            play_button.focus_set()
        window.protocol("WM_DELETE_WINDOW", close_window)
        window.after(100, poll)
        window.mainloop()
