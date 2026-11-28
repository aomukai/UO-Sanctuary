"""Personal Sanctuary settings and the ClassicUO settings-file handoff."""

from contextlib import contextmanager
import hashlib
import ipaddress
import json
import os
from pathlib import Path
import re
import socket
from tempfile import NamedTemporaryFile
from threading import RLock

if os.name == "nt":
    import msvcrt
else:
    import fcntl


LOGIN_FIELDS = ("username", "password", "saveaccount", "lastservernum", "last_server_name")
CLIENT_FIELDS = (*LOGIN_FIELDS, "autologin", "ip", "port", "lang", "ignore_relay_ip")
LANGUAGE_CODES = ("ENU", "DEU", "JPN")


def read_json(path):
    value = json.loads(path.read_text(encoding="utf-8"))
    if not isinstance(value, dict):
        raise ValueError(f"{path.name} must contain a JSON object.")
    return value


def write_private_json(path, value, *, private=True):
    path.parent.mkdir(parents=True, exist_ok=True, mode=0o700)
    pending = None
    try:
        with NamedTemporaryFile("w", dir=path.parent, encoding="utf-8", delete=False) as output:
            pending = Path(output.name)
            if private and os.name != "nt":
                os.fchmod(output.fileno(), 0o600)
                if os.fstat(output.fileno()).st_mode & 0o077:
                    raise ValueError("The launcher config directory cannot protect saved credentials.")
            json.dump(value, output, ensure_ascii=False, indent=2)
            output.write("\n")
        os.replace(pending, path)
    finally:
        if pending is not None:
            pending.unlink(missing_ok=True)


@contextmanager
def file_lock(path, *, nonblocking=False):
    with path.open("a+b") as lock:
        if os.name == "nt":
            if lock.tell() == 0:
                lock.write(b"\0")
                lock.flush()
            lock.seek(0)
            try:
                msvcrt.locking(lock.fileno(), msvcrt.LK_NBLCK if nonblocking else msvcrt.LK_LOCK, 1)
            except OSError as error:
                if nonblocking:
                    raise BlockingIOError from error
                raise
        else:
            fcntl.flock(lock.fileno(), fcntl.LOCK_EX | (fcntl.LOCK_NB if nonblocking else 0))
        yield


def is_loopback(address):
    if address.lower() == "localhost":
        return True
    try:
        return ipaddress.ip_address(address).is_loopback
    except ValueError:
        return False


def hostname(value):
    value = value.strip()
    if value.startswith("[") and value.endswith("]"):
        value = value[1:-1]
    try:
        return str(ipaddress.ip_address(value))
    except ValueError:
        pass
    if not re.fullmatch(r"[A-Za-z0-9](?:[A-Za-z0-9.-]{0,251}[A-Za-z0-9])?\.?", value):
        raise ValueError("Enter a server address without a scheme or port.")
    return value


def port_number(value):
    if type(value) not in (str, int) or not str(value).isdigit() or not 1 <= int(value) <= 65535:
        raise ValueError("Enter a server port between 1 and 65535.")
    return int(value)


def _classicuo_machine_xor(raw):
    if os.name == "nt":
        import ctypes
        from ctypes import wintypes

        name = ctypes.create_unicode_buffer(256)
        size = wintypes.DWORD(len(name))
        key = name.value if ctypes.windll.kernel32.GetComputerNameW(name, ctypes.byref(size)) else ""
    else:
        key = socket.gethostname()
    if not key:
        raise ValueError("The computer's name is needed to read or write ClassicUO passwords.")
    return bytes(value ^ (ord(key[index % len(key)]) & 255) for index, value in enumerate(raw))


def classicuo_password(password):
    """Produce the machine-specific format already accepted by ClassicUO."""
    try:
        raw = password.encode("ascii")
    except UnicodeEncodeError as error:
        raise ValueError("ClassicUO account passwords use ASCII characters.") from error
    return "1-" + _classicuo_machine_xor(raw).hex().upper()


def reveal_classicuo_password(saved):
    if not saved:
        return ""
    current = saved.startswith(("1-", "1+"))
    hex_bytes = saved[2:] if current else saved
    if not re.fullmatch(r"(?:[0-9a-fA-F]{2})+", hex_bytes):
        raise ValueError("The saved ClassicUO password could not be read.")
    raw = bytes.fromhex(hex_bytes)
    if current:
        raw = _classicuo_machine_xor(raw)
    else:
        raw = bytes(value ^ ((len(raw) + index) & 255) for index, value in enumerate(raw))
    return raw.decode("ascii", errors="replace").replace("\ufffd", "?")


def blank_profile(address, port=2593):
    return {"ip": address, "port": port, "username": "", "password": "", "saveaccount": False,
            "autologin": False, "lastservernum": 1, "last_server_name": "", "ignore_relay_ip": False}


def has_saved_login(profile):
    return bool(profile["saveaccount"] and profile["username"] and profile["password"])


class LauncherConfig:
    @staticmethod
    def directory(local):
        if os.name == "nt":
            root = Path(os.environ.get("LOCALAPPDATA") or Path.home() / "AppData/Local")
        else:
            root = Path(os.environ.get("XDG_CONFIG_HOME") or Path.home() / ".config")
        workspace = hashlib.sha256(os.fsencode(local.resolve())).hexdigest()[:16]
        return root / "sanctuary" / workspace

    def __init__(self, local, config_dir=None):
        config_dir = config_dir if config_dir is not None else self.directory(local)
        self.path = config_dir / "launcher.json"
        self.settings_lock = config_dir / "launcher.json.lock"
        self.legacy = local / "client" / "settings.json"
        self.session_dir = config_dir / "client"
        self._lock = RLock()
        if not self.path.exists():
            self._migrate()

    def _migrate(self):
        try:
            previous = read_json(self.legacy)
        except FileNotFoundError:
            previous = {}
        host = previous.get("ip") or "127.0.0.1"
        port = port_number(previous.get("port") or 2593)
        mode = "local" if is_loopback(host) else "remote"
        language = str(previous.get("lang") or "").upper()
        settings = {
            "version": 1,
            "game": {"destination": mode, "language": language if language in LANGUAGE_CODES else "ENU",
                     "save_on_close": False, "local": blank_profile("127.0.0.1", port if mode == "local" else 2593),
                     "remote": blank_profile("")},
            "ai": {"openrouter_key_file": "", "model": ""},
        }
        profile = settings["game"][mode]
        profile.update({key: previous[key] for key in profile.keys() & previous.keys()})
        profile["port"] = port
        if not profile["saveaccount"]:
            profile["username"] = profile["password"] = ""
            profile["autologin"] = False
        write_private_json(self.path, settings)
        if "password" in previous or "username" in previous:
            previous.update(username="", password="", saveaccount=False, autologin=False)
            write_private_json(self.legacy, previous, private=False)

    def read(self):
        with self._lock:
            value = read_json(self.path)
            if value.get("version") != 1:
                raise ValueError("This launcher config version is unsupported.")
            return value

    def _edit(self, apply, *, nonblocking=False):
        if not self._lock.acquire(blocking=not nonblocking):
            raise BlockingIOError("The launcher settings are busy.")
        try:
            with file_lock(self.settings_lock, nonblocking=nonblocking):
                value = self.read()
                apply(value)
                write_private_json(self.path, value)
        finally:
            self._lock.release()

    def select_game(self, mode, language, save_on_close):
        if mode not in ("local", "host", "remote") or language not in LANGUAGE_CODES:
            raise ValueError("Choose a game destination and language.")
        self._edit(lambda value: value["game"].update(
            destination=mode, language=language, save_on_close=bool(save_on_close)))

    def remember_host_network(self, network):
        self._edit(lambda value: value["game"].update(host_network=network))

    def save_connection(self, mode, address, port, username, password, auto_login, remember):
        target = hostname(address)
        port = port_number(port)
        if mode not in ("local", "remote") or mode == "local" and not is_loopback(target):
            raise ValueError("Local play connects to a loopback address.")
        if any(ord(character) < 32 for character in username):
            raise ValueError("Enter a valid account name.")
        username = username.strip()

        def save(value):
            profile = value["game"][mode]
            same_server = profile["ip"].casefold() == target.casefold() and profile["port"] == port
            same_account = same_server and profile["username"] == username
            saved_password = classicuo_password(password) if password and remember else profile["password"] if same_account and remember else ""
            if auto_login and not (remember and username and saved_password):
                raise ValueError("Enter an account name and password to connect.")
            if not same_server:
                profile.update(blank_profile(target, port))
            profile.update(ip=target, port=port, username=username if remember else "", password=saved_password,
                           saveaccount=bool(remember), autologin=bool(auto_login))

        self._edit(save)

    def save_ai(self, model, key_file=None, *, scene=None, extra_room=None, provider=None, key=None, local_model=None,
                live_enabled=None, live_test=None):
        def save(value):
            ai = value["ai"]
            ai["model"] = model
            if key_file is not None:
                ai["openrouter_key_file"] = str(key_file)
            if scene is not None:
                ai["scene"] = scene
            if extra_room is not None:
                ai["extra_room"] = extra_room
            if provider is not None:
                ai["provider"] = provider
            if key is not None:
                ai["openrouter_key"] = key
            if local_model is not None:
                ai["local_model"] = local_model
            if live_enabled is not None:
                ai["live_enabled"] = live_enabled
            if live_test is not None:
                ai["live_test"] = live_test
        self._edit(save, nonblocking=True)

    def client_settings(self, mode):
        return self.session_dir / f"{mode}.json"

    def prepare_client(self, mode):
        with self._lock:
            game = self.read()["game"]
            profile = game[mode]
            if not profile["ip"]:
                raise ValueError("Set the server address before joining.")
            # The installed client reads its normal format and can save game options there.
            settings = read_json(self.legacy)
            # The launcher handles the server login and leaves the character choice to the player.
            settings.update(profile, lang=game["language"], autologin=False)
            if mode == "local":
                settings["ignore_relay_ip"] = True
            path = self.client_settings(mode)
            write_private_json(path, settings)
            return path, has_saved_login(profile)

    def client_command(self, argv, mode):
        path, skip_login_screen = self.prepare_client(mode)
        argv = list(argv)
        if "-settings" in argv:
            argv[argv.index("-settings") + 1] = str(path)
        else:
            argv.extend(("-settings", str(path)))
        if skip_login_screen:
            argv.append("-launcherlogin")
        return argv

    def collect_client(self, mode):
        if mode not in ("local", "remote"):
            return
        with self._lock:
            path = self.client_settings(mode)
            if not path.is_file():
                return
            runtime = read_json(path)
            existing = read_json(self.legacy)
            existing.update({key: value for key, value in runtime.items() if key not in CLIENT_FIELDS})

            def save(value):
                profile = value["game"][mode]
                if (profile["ip"], profile["port"]) != (runtime.get("ip"), runtime.get("port")):
                    return
                profile.update({key: runtime[key] for key in LOGIN_FIELDS if key in runtime})
                if not profile["saveaccount"]:
                    profile.update(username="", password="", autologin=False)

            self._edit(save)
            write_private_json(self.legacy, existing, private=False)
            path.unlink()
