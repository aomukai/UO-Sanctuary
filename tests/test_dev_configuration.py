import argparse
import importlib.machinery
import importlib.util
import json
import struct
import subprocess
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch


ROOT = Path(__file__).resolve().parents[1]
LOADER = importlib.machinery.SourceFileLoader("sanctuary_dev", str(ROOT / "dev"))
SPEC = importlib.util.spec_from_loader(LOADER.name, LOADER)
dev = importlib.util.module_from_spec(SPEC)
LOADER.exec_module(dev)


class LocalConfigurationTests(unittest.TestCase):
    def setUp(self):
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        self.root = Path(self.directory.name)
        self.server = self.root / "server"
        self.client = self.root / "client"
        self.data = self.root / "UO data with spaces"
        self.data.mkdir()
        # Presence fixtures exercise setup validation, not a working UO installation.
        for name in ("tiledata.mul", "map0LegacyMUL.uop", "artLegacyMUL.uop"):
            (self.data / name).touch()
        self.args = argparse.Namespace(data=str(self.data), client_version="7.0.0.0", expansion="SA")
        self.server_patch = patch.object(dev, "SERVER", self.server)
        self.client_patch = patch.object(dev, "CLIENT", self.client)
        self.server_patch.start()
        self.client_patch.start()
        self.addCleanup(self.server_patch.stop)
        self.addCleanup(self.client_patch.stop)

    def test_configuration_is_local_and_existing_files_survive_retry(self):
        dev.configure(self.args)
        server_file = self.server / "Configuration/modernuo.json"
        settings = json.loads(server_file.read_text())
        self.assertEqual(settings["listeners"], ["127.0.0.1:2593"])
        self.assertEqual(settings["dataDirectories"], [str(self.data)])
        self.assertEqual(settings["settings"]["serverListing.autoDetect"], "False")
        self.assertEqual(settings["settings"]["sanctuary.professions.enabled"], "True")
        client = json.loads((self.client / "settings.json").read_text())
        self.assertEqual(client["plugins"], [])
        self.assertFalse(client["saveaccount"])
        self.assertNotIn("password", client)
        expansion = json.loads((self.server / "Configuration/expansion.json").read_text())
        self.assertEqual(expansion["Id"], 8)
        self.assertEqual({name for name, enabled in expansion["MapSelectionFlags"].items() if enabled},
                         {"Felucca", "Trammel", "Ilshenar", "Malas", "Tokuno", "TerMur"})
        files = [server_file, self.server / "Configuration/expansion.json", self.client / "settings.json"]
        before = [path.read_bytes() for path in files]
        with self.assertRaisesRegex(ValueError, "already exists"):
            dev.configure(self.args)
        self.assertEqual(before, [path.read_bytes() for path in files])

    def test_missing_assets_create_no_configuration(self):
        (self.data / "tiledata.mul").unlink()
        with self.assertRaisesRegex(ValueError, "Missing Classic Client data"):
            dev.configure(self.args)
        self.assertFalse(self.server.exists())
        self.assertFalse(self.client.exists())

    def test_partial_existing_configuration_is_preserved(self):
        existing = self.client / "settings.json"
        existing.parent.mkdir()
        existing.write_text('{"custom": true}')
        with self.assertRaisesRegex(ValueError, "already exists"):
            dev.configure(self.args)
        self.assertEqual(existing.read_text(), '{"custom": true}')
        self.assertFalse(self.server.exists())

    def test_launcher_install_resumes_and_configures_the_downloaded_client_version(self):
        data = self.root / "uo-data"
        data.mkdir()
        for name in ("tiledata.mul", "map0LegacyMUL.uop", "artLegacyMUL.uop"):
            (data / name).touch()
        (data / "client.exe").write_bytes(b"MZ" + struct.pack("<4I", 0xFEEF04BD, 0x10000, 0x70000, 0x750001))
        stages = []

        def build(_):
            (self.server / "Assemblies").mkdir(parents=True)
            (self.server / "Assemblies/Sanctuary.Content.dll").touch()
            (self.server / "Data/Sanctuary").mkdir(parents=True)
            (self.server / "Data/assemblies.json").write_text('["Sanctuary.Content.dll"]')
            (self.server / "Data/Sanctuary/talents.json").write_text("[]")
            (self.server / "ModernUO.dll").touch()
            self.client.mkdir()
            (self.client / "cuo.dll").touch()

        sdk = self.root / "dotnet"
        sdk.touch()
        with patch.multiple(dev, LOCAL=self.root, DOTNET=sdk), patch.object(dev, "setup"), \
                patch.object(dev, "build", side_effect=build), patch.object(
                    dev, "run", side_effect=[subprocess.CalledProcessError(1, "download"), None]) as download:
            with self.assertRaisesRegex(ValueError, "Try again to resume"):
                dev.install_for_launcher(self.root, stages.append)
            self.assertTrue((data / "client.exe").is_file())
            dev.install_for_launcher(self.root, stages.append)
            self.assertEqual(download.call_count, 2)
            self.assertTrue(dev.installation_ready())
            with patch.object(dev, "require_sdk"), patch.object(dev, "require_stopped"):
                _, folder, _ = dev.prepare_launcher_launch("server")
                self.assertEqual(folder, self.server)
        self.assertEqual(json.loads((self.client / "settings.json").read_text())["clientversion"], "7.0.117.1")
        self.assertEqual(stages[-2:], ["Installing Sanctuary…", "Checking everything is ready…"])

    def test_staging_retires_owned_files_and_preserves_local_additions(self):
        source = self.root / "data/Sanctuary"
        installed = self.server / "Data/Sanctuary"
        for directory in (source, installed, self.server / "Assemblies", self.root / "content"):
            directory.mkdir(parents=True)
        (self.root / "content/Sanctuary.Content.dll").write_bytes(b"fixture")
        (self.server / "Data/assemblies.json").write_text('["UOContent.dll"]')
        (installed / "local.cfg").touch()
        (source / "first.cfg").write_text("one")
        with patch.multiple(dev, LOCAL=self.root, ROOT=self.root), patch.object(dev, "require_stopped"):
            dev.stage_content()
            (source / "first.cfg").rename(source / "second.cfg")
            (source / "temporary.cfg").touch()
            # Interrupt after data was copied, then change the source before the retry.
            with patch.object(dev.shutil, "copy2", side_effect=OSError("interrupted")):
                with self.assertRaisesRegex(OSError, "interrupted"):
                    dev.stage_content()
            self.assertTrue((installed / "temporary.cfg").is_file())
            (source / "temporary.cfg").unlink()
            dev.stage_content()
            dev.stage_content()
        self.assertEqual({p.name for p in installed.iterdir()}, {"local.cfg", "second.cfg"})
        self.assertEqual((installed / "second.cfg").read_text(), "one")
        self.assertEqual(json.loads((self.server / "Data/assemblies.json").read_text()),
                         ["UOContent.dll", "Sanctuary.Content.dll"])


if __name__ == "__main__":
    unittest.main()
