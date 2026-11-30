#!/usr/bin/env python3
"""Exercise authored NPC loadouts and transient effect cleanup on a disposable world."""
import argparse
import json
import os
from pathlib import Path
import shutil
import socket
import tempfile

from check_britain import ROOT, SERVER, Session


def check(stage: Path):
    stage = stage.resolve(strict=True)
    native = Path(os.environ.get("SANCTUARY_NATIVE_ROOT", ROOT)) / "upstream/ModernUO/Distribution"
    with tempfile.TemporaryDirectory(prefix="sanctuary-npc-uo-", dir="/dev/shm") as temporary:
        folder = Path(temporary)
        for entry in SERVER.iterdir():
            if entry.is_file() and entry.suffix in {".dll", ".json", ".config"}:
                shutil.copy2(entry, folder / entry.name)
        (folder / "runtimes").symlink_to(SERVER / "runtimes", target_is_directory=True)
        shutil.copytree(SERVER / "Configuration", folder / "Configuration")
        for name in ("Assemblies", "Data"):
            (folder / name).mkdir()
            for entry in (SERVER / name).iterdir():
                if entry.name not in {"Sanctuary.Content.dll", "Sanctuary.Integration.dll", "UOContent.dll",
                                      "Sanctuary", "assemblies.json"}:
                    (folder / name / entry.name).symlink_to(entry, target_is_directory=entry.is_dir())
        for name in ("ModernUO.dll", "Server.dll", "Assemblies/UOContent.dll"):
            shutil.copy2(native / name, folder / name)
        assemblies = json.loads((SERVER / "Data/assemblies.json").read_text())
        for name, directory in (("Sanctuary.Content.dll", "content"), ("Sanctuary.Integration.dll", "integration")):
            (folder / "Assemblies" / name).symlink_to((stage / directory / name).resolve(strict=True))
            if name not in assemblies:
                assemblies.append(name)
        (folder / "Data/assemblies.json").write_text(json.dumps(assemblies))
        shutil.copytree(ROOT / "data/Sanctuary", folder / "Data/Sanctuary")
        profiles = folder / "Data/Sanctuary/Balance/uo-creatures.json"
        rows = json.loads(profiles.read_text())
        loadouts = {
            "Server.Mobiles.Zombie": [
                {"ability": "Bless"}, {"ability": "Mass Curse"}, {"ability": "Bleed Attack", "chance": 100}],
            "Server.Mobiles.Ninja": [{"ability": "Backstab"}, {"ability": "Mirror Image"}],
        }
        for row in rows:
            if row["type"] in loadouts:
                row["uoAbilities"] = loadouts[row["type"]]
        profiles.write_text(json.dumps(rows))

        config_path = folder / "Configuration/modernuo.json"
        config = json.loads(config_path.read_text())
        with socket.socket() as reservation:
            reservation.bind(("127.0.0.1", 0))
            port = reservation.getsockname()[1]
        with socket.socket(type=socket.SOCK_DGRAM) as reservation:
            reservation.bind(("127.0.0.1", 0))
            ping_port = reservation.getsockname()[1]
        config["listeners"] = [f"127.0.0.1:{port}"]
        config["settings"].update({
            "autosave.enabled": "False", "pingServer.enabled": "True", "pingServer.port": str(ping_port),
            "sanctuary.graveyard.enabled": "False", "world.savePath": "Saves", "crashGuard.restartServer": "False",
        })
        config_path.write_text(json.dumps(config))
        log_path = stage / "npc-uo-native-checks.log"
        with log_path.open("w") as log:
            for command in ("npc-uo-bank-check", "npc-uo-bank-reload-check"):
                session = Session(folder, log)
                try:
                    listener = f"Listening: 127.0.0.1:{port}"
                    ready = session.expect(r"create the owner account now\? \(y/n\):|" + listener)
                    if ready.group(0).startswith("create"):
                        session.send("n")
                        session.expect(listener)
                    session.send(command)
                    assert session.expect(command + r": (passed|failed)", timeout=120).group(1) == "passed"
                    session.send("save")
                    session.expect("Writing world save snapshot done")
                    session.send("shutdown")
                    assert session.process.wait(timeout=20) == 0
                finally:
                    session.close()
        assert " ERR]" not in log_path.read_text()
    print("NPC ability bank passed its combat and save/reload checks in a disposable world.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--stage", required=True, type=Path)
    check(parser.parse_args().stage)
