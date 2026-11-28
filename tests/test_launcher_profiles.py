import json
import ipaddress
from pathlib import Path
from tempfile import TemporaryDirectory
from threading import Event, Thread
import unittest
from unittest.mock import Mock, patch

from tools.launcher_config import LauncherConfig, classicuo_password, file_lock, reveal_classicuo_password
from tools.local_launcher import LocalGame, public_host_endpoint


class LauncherProfileTests(unittest.TestCase):
    def setUp(self):
        self.folder = TemporaryDirectory()
        self.addCleanup(self.folder.cleanup)
        root = Path(self.folder.name)
        self.local = root / "install"
        self.private = root / "private"
        self.legacy = self.local / "client" / "settings.json"
        self.legacy.parent.mkdir(parents=True)
        self.legacy.write_text(json.dumps({
            "ip": "127.0.0.1", "port": 2593, "lang": "DEU", "username": "local-player",
            "password": "1-0102", "saveaccount": True, "autologin": True, "sanctuary_speech_volume": 42,
        }))
        self.config = LauncherConfig(self.local, self.private)

    def test_migrates_saved_login_to_private_launcher_config(self):
        config = self.config.read()
        self.assertEqual(config["game"]["language"], "DEU")
        profile = config["game"]["local"]
        self.assertEqual((profile["username"], profile["password"]), ("local-player", "1-0102"))
        self.assertEqual(config["game"]["remote"]["password"], "")
        self.assertEqual(self.config.path.stat().st_mode & 0o777, 0o600)
        legacy = json.loads(self.legacy.read_text())
        self.assertEqual(legacy["password"], "")
        self.assertEqual(legacy["sanctuary_speech_volume"], 42)

    def test_remote_argv_only_has_a_private_settings_path(self):
        with patch("tools.launcher_config.socket.gethostname", return_value="host"):
            self.config.save_connection("remote", "shard.example", "2594", "remote-player",
                                        "sample-secret", True, True)
        args = self.config.client_command(["dotnet", "cuo.dll", "-settings", str(self.legacy)], "remote")
        self.assertEqual(args, ["dotnet", "cuo.dll", "-settings", str(self.config.client_settings("remote")),
                                "-launcherlogin"])
        settings_file = Path(args[3])
        client = json.loads(settings_file.read_text())
        self.assertEqual((client["username"], client["ip"], client["port"]), ("remote-player", "shard.example", 2594))
        self.assertEqual(client["password"], "1-1B0E1E04040A5E070D0C01111C")
        self.assertFalse(client["autologin"])
        self.assertEqual(settings_file.stat().st_mode & 0o777, 0o600)
        self.assertEqual(self.config.read()["game"]["local"]["username"], "local-player")
        self.config.collect_client("remote")
        self.assertTrue(self.config.read()["game"]["remote"]["autologin"])

    def test_local_saved_login_selects_only_the_local_server(self):
        self.config.save_connection("local", "127.0.0.1", 2593, "local-player", "", False, True)
        args = self.config.client_command(["dotnet", "cuo.dll"], "local")
        self.assertEqual(args[-1], "-launcherlogin")
        runtime = json.loads(self.config.client_settings("local").read_text())
        self.assertFalse(runtime["autologin"])
        self.assertEqual(runtime["password"], "1-0102")

    def test_saved_remote_login_does_not_require_a_separate_opt_in(self):
        self.config.save_connection("local", "127.0.0.1", 2593, "", "", False, False)
        self.config.save_connection("remote", "shard.example", 2593, "remote-player", "test-password", False, True)
        self.assertNotIn("-launcherlogin", self.config.client_command(["dotnet", "cuo.dll"], "local"))
        self.assertIn("-launcherlogin", self.config.client_command(["dotnet", "cuo.dll"], "remote"))
        self.assertEqual(self.config.read()["game"]["remote"]["ip"], "shard.example")

    def test_changing_server_does_not_reuse_the_old_login(self):
        self.config.save_connection("remote", "first.example", 2593, "same-account", "first-password", True, True)
        with self.assertRaises(ValueError):
            self.config.save_connection("remote", "second.example", 2593, "same-account", "", True, True)
        self.config.save_connection("remote", "second.example", 2593, "same-account", "", False, True)
        self.assertEqual(self.config.read()["game"]["remote"]["password"], "")

    def test_recovers_login_changes_and_native_options(self):
        path, _ = self.config.prepare_client("local")
        client = json.loads(path.read_text())
        client.update(username="new-player", password="1-0203", sanctuary_speech_volume=80)
        path.write_text(json.dumps(client))
        self.config.save_ai("author/model", "/private/.env")
        self.config.collect_client("local")
        self.assertEqual(self.config.read()["game"]["local"]["username"], "new-player")
        self.assertEqual(self.config.read()["ai"], {"model": "author/model", "openrouter_key_file": "/private/.env"})
        self.assertEqual(json.loads(self.legacy.read_text())["sanctuary_speech_volume"], 80)
        self.assertFalse(path.exists())

    def test_ai_save_reports_contention_without_waiting_for_profile_writer(self):
        acquired = Event()
        released = Event()

        def hold_profile():
            with self.config._lock:
                acquired.set()
                released.wait(2)

        writer = Thread(target=hold_profile)
        writer.start()
        try:
            self.assertTrue(acquired.wait(2))
            with self.assertRaises(BlockingIOError):
                self.config.save_ai("author/model")
        finally:
            released.set()
            writer.join()
        self.assertEqual(self.config.read()["ai"]["model"], "")
        self.config.save_ai("author/model")
        self.assertEqual(self.config.read()["ai"]["model"], "author/model")

    def test_launcher_instance_lock_allows_play_and_ai_to_save_preferences(self):
        with file_lock(self.private / "launcher.lock", nonblocking=True):
            self.config.save_ai("author/model")
            self.config.select_game("local", "ENU", False)
        config = self.config.read()
        self.assertEqual(config["ai"]["model"], "author/model")
        self.assertEqual(config["game"]["language"], "ENU")

    def test_remote_launch_starts_only_classicuo(self):
        self.config.save_connection("remote", "shard.example", 2595, "friend", "test-password", False, True)
        prepare = Mock(return_value=(["dotnet", "cuo.dll"], self.legacy.parent, {}))
        game = LocalGame(self.local, prepare, Mock(), self.config)
        game.spawn = Mock()
        game.join(Mock(), Mock(is_set=lambda: False))
        prepare.assert_called_once_with("client")
        self.assertEqual(game.client_destination, "remote")
        self.assertEqual(game.spawn.call_args.args[1], "client")
        self.assertIsNone(game.server)

    def test_launch_preserves_connection_failure_for_launcher(self):
        game = LocalGame(self.local, Mock(), Mock(), self.config)
        game.logs.mkdir()
        game.log_path("client").write_text(
            "Some client startup output\n"
            "12:00:00 | Warning | Sanctuary connection failed: The password was rejected.\n"
            "12:00:00 | Trace | Exiting game.\n"
        )
        self.assertEqual(game.client_login_error(), "The password was rejected.")

    def test_mismatched_local_port_is_detected_before_starting_either_process(self):
        server = self.local / "server" / "Configuration"
        server.mkdir(parents=True)
        (server / "modernuo.json").write_text('{"listeners":["127.0.0.1:2594"]}')
        prepare = Mock()
        game = LocalGame(self.local, prepare, Mock(), self.config)
        with self.assertRaisesRegex(ValueError, "does not match"):
            game.play(Mock(), Mock())
        prepare.assert_not_called()

    def test_play_and_host_configurations_switch_listeners_and_preserve_host_overrides(self):
        server = self.local / "server"
        directory = server / "Configuration"
        directory.mkdir(parents=True)
        path = directory / "modernuo.json"
        path.write_text(json.dumps({
            "listeners": ["127.0.0.1:2593"],
            "settings": {"serverListing.address": "127.0.0.1", "serverListing.autoDetect": "False"},
        }))
        game = LocalGame(self.local, Mock(), Mock(), self.config)
        _, _, current, hosting = game.network_configuration(True)
        self.assertEqual(current["listeners"], ["127.0.0.1:2593"])
        self.assertEqual(hosting["listeners"], ["0.0.0.0:2593"])
        self.assertIsNone(hosting["serverListing.address"])
        self.assertEqual(hosting["serverListing.autoDetect"], "True")

        path.write_text(json.dumps({"listeners": ["192.168.1.10:2593", "127.0.0.1:2593"],
                                    "settings": {"serverListing.address": "shard.example", "serverListing.autoDetect": "False"}}))
        _, settings, current, solo = game.network_configuration(False)
        self.assertEqual(solo["listeners"], ["127.0.0.1:2593"])
        self.assertIsNone(solo["serverListing.address"])
        self.config.remember_host_network(current)
        settings["listeners"] = solo.pop("listeners")
        settings["settings"].update(solo)
        path.write_text(json.dumps(settings))
        self.assertEqual(game.network_configuration(True)[3], current)

    def test_public_address_uses_external_ip_for_a_wildcard_listener(self):
        server = self.local / "server"
        directory = server / "Configuration"
        directory.mkdir(parents=True)
        (directory / "modernuo.json").write_text('{"listeners":["0.0.0.0:2593"],"settings":{}}')
        with patch("tools.local_launcher.public_ipv4", return_value=ipaddress.ip_address("8.8.4.4")):
            self.assertEqual(public_host_endpoint(server, 2593), "8.8.4.4:2593")

    def test_start_hosting_writes_the_network_settings_before_starting_server(self):
        server = self.local / "server"
        directory = server / "Configuration"
        directory.mkdir(parents=True)
        settings = directory / "modernuo.json"
        settings.write_text('{"listeners":["127.0.0.1:2593"],"settings":{}}')
        spec = Mock(side_effect=[(["ModernUO"], server, {}), (["cuo"], self.legacy.parent, {})])
        game = LocalGame(self.local, spec, Mock(), self.config)
        game.logs.mkdir()
        game.log_path("server").touch()
        game.wait_for = Mock(return_value=None)
        game.sync_console = Mock()
        game.start_client = Mock()

        def spawn(configured, name, stdin):
            self.assertEqual(name, "server")
            self.assertEqual(json.loads(settings.read_text())["listeners"], ["0.0.0.0:2593"])
            self.assertEqual(configured[2]["SANCTUARY_LAUNCHER_MANAGED"], "1")
            return Mock()

        game.spawn = Mock(side_effect=spawn)
        try:
            with patch("tools.local_launcher.socket_open", side_effect=[False, True]):
                game.play(Mock(), Event(), hosting=True)
            game.start_client.assert_called_once()
        finally:
            game.release_server()

    def test_reveals_current_and_legacy_classicuo_passwords(self):
        with patch("tools.launcher_config.socket.gethostname", return_value="host"):
            saved = classicuo_password("sample-secret")
            self.assertEqual(reveal_classicuo_password(saved), "sample-secret")
            self.assertEqual(reveal_classicuo_password("1+" + saved[2:]), "sample-secret")
        self.assertEqual(reveal_classicuo_password("776161"), "ted")
        with self.assertRaisesRegex(ValueError, "could not be read"):
            reveal_classicuo_password("1-bad")
