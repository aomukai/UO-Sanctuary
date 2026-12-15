#!/usr/bin/env python3
"""Prove Grind pairs hybrid two-handed swords with one-handed damage in both hands.

Boots a disposable server, recruits Grind through `grind-swords-check`, exercises both
equip orders, one/two-handed damage endpoints and refusals, saves, then reboots the same
world and rechecks the pair with `grind-swords-reload-check`.
"""
import json
import shutil
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from check_britain import ROOT, Session
from check_itemization_backfill import _stage, _ready

CHECK = "grind-swords-check"
RELOAD = "grind-swords-reload-check"


def _patch_data_dirs(folder):
    # The installed config points at the host's absolute UO data path, which is not visible inside
    # this sandbox; rewrite it to the checkout path so the disposable server can load its game data.
    config_path = folder / "Configuration/modernuo.json"
    config = json.loads(config_path.read_text())
    config["dataDirectories"] = [str(ROOT / ".local/uo-data")]
    config_path.write_text(json.dumps(config))


def main():
    folder = Path("/dev/shm/sanctuary-grind-swords")
    if folder.exists():
        shutil.rmtree(folder)
    folder.mkdir(parents=True)
    log = (folder / "run.log").open("w")
    try:
        port = _stage(folder)
        _patch_data_dirs(folder)
        for command in (CHECK, RELOAD):
            session = Session(folder, log)
            try:
                _ready(session, port)
                session.send(command)
                assert session.expect(command + ": (passed|failed)", timeout=180).group(1) == "passed"
                if command == CHECK:
                    session.send("save")
                    session.expect("Writing world save snapshot done", timeout=180)
                session.send("shutdown")
                assert session.process.wait(timeout=30) == 0
            finally:
                session.close()
        text = (folder / "run.log").read_text()
        assert ": failed" not in text and " ERR]" not in text, "failures found in server log"
        assert text.count(": passed") == 2, "both sword checks did not pass"
        print("grind-swords: PASS (two boots, one reload)")
    except Exception:
        log.flush()
        print("---- server log tail ----")
        print((folder / "run.log").read_text()[-8000:])
        raise
    finally:
        log.close()


if __name__ == "__main__":
    main()