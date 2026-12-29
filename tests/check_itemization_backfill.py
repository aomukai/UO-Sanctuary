#!/usr/bin/env python3
"""Prove a pre-itemization class item's skills are backfilled on world reload.

Boots a disposable server, seeds a class item with NO class-skill grant via
`itemization-backfill-check`, saves, shuts down; reboots the same world and runs
`itemization-backfill-reload-check`, which looks the item up with World.FindItem and
asserts GearProfiles.PostDeserialize granted a valid class-skill roll within the
rarity cap. This exercises the one branch the itemization build couldn't unit-test.
"""
import json
import shutil
import socket
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from check_britain import ROOT, SERVER, CONTENT, INTEGRATION, Session


def _freeport(tcp=True):
    with socket.socket(type=socket.SOCK_STREAM if tcp else socket.SOCK_DGRAM) as s:
        s.bind(("127.0.0.1", 0))
        return s.getsockname()[1]


def _stage(folder):
    for entry in SERVER.iterdir():
        if entry.is_file() and entry.suffix in (".dll", ".json", ".config"):
            shutil.copy2(entry, folder / entry.name)
    (folder / "runtimes").symlink_to(SERVER / "runtimes", target_is_directory=True)
    shutil.copytree(ROOT / ".local/server/Configuration", folder / "Configuration")
    for name in ("Assemblies", "Data"):
        dest = folder / name
        dest.mkdir()
        for entry in (SERVER / name).iterdir():
            if entry.name not in ("Sanctuary.Content.dll", "Sanctuary.Integration.dll", "Sanctuary", "assemblies.json"):
                (dest / entry.name).symlink_to(entry, target_is_directory=entry.is_dir())
    (folder / "Assemblies/Sanctuary.Content.dll").symlink_to(CONTENT)
    (folder / "Assemblies/Sanctuary.Integration.dll").symlink_to(INTEGRATION)
    shutil.copytree(ROOT / "data/Sanctuary", folder / "Data/Sanctuary")
    assemblies = json.loads((SERVER / "Data/assemblies.json").read_text())
    for name in ("Sanctuary.Content.dll", "Sanctuary.Integration.dll"):
        if name not in assemblies:
            assemblies.append(name)
    (folder / "Data/assemblies.json").write_text(json.dumps(assemblies))
    port, ping = _freeport(), _freeport(False)
    cfgp = folder / "Configuration/modernuo.json"
    cfg = json.loads(cfgp.read_text())
    cfg["listeners"] = [f"127.0.0.1:{port}"]
    cfg["settings"].update({
        "autosave.enabled": "False", "pingServer.enabled": "True", "pingServer.port": str(ping),
        "sanctuary.graveyard.enabled": "False", "world.savePath": "Saves",
        "crashGuard.restartServer": "False", "sanctuary.professions.enabled": "True",
    })
    cfgp.write_text(json.dumps(cfg))
    return port


def _ready(session, port):
    m = session.expect(r"create the owner account now\? \(y/n\):|Listening: 127\.0\.0\.1:" + str(port), timeout=150)
    if m.group(0).startswith("create"):
        session.send("n")
        session.expect("Listening: 127.0.0.1:" + str(port), timeout=60)


def main():
    folder = Path("/dev/shm/sanctuary-itemization-backfill")
    if folder.exists():
        shutil.rmtree(folder)
    folder.mkdir(parents=True)
    log = (folder / "run.log").open("w")
    try:
        _run(folder, log)
    except Exception:
        log.flush()
        print("---- server log tail ----")
        print((folder / "run.log").read_text()[-6000:])
        raise
    finally:
        log.close()


def _run(folder, log):
    port = _stage(folder)
    if True:
        # Boot 0: seed a class item with no grant and save.
        s = Session(folder, log)
        try:
            _ready(s, port)
            s.send("itemization-backfill-check")
            assert s.expect("itemization-backfill-check: (passed|failed)", timeout=120).group(1) == "passed"
            s.send("save")
            s.expect("Writing world save snapshot done", timeout=150)
            s.send("shutdown")
            assert s.process.wait(timeout=30) == 0
        finally:
            s.close()
        # Reload, save the migrated rolls, then verify they survive another restart.
        for generation in range(2):
            s = Session(folder, log)
            try:
                _ready(s, port)
                s.send("itemization-backfill-reload-check")
                assert s.expect("itemization-backfill-reload-check: (passed|failed)", timeout=120).group(1) == "passed"
                if generation == 0:
                    s.send("save")
                    s.expect("Writing world save snapshot done", timeout=150)
                s.send("shutdown")
                assert s.process.wait(timeout=30) == 0
            finally:
                s.close()
        text = (folder / "run.log").read_text()
        assert ": failed" not in text and " ERR]" not in text, "failures found in server log"
        for line in text.splitlines():
            if "Itemization backfill" in line:
                print(line)
    print("itemization-backfill: PASS")


if __name__ == "__main__":
    main()
