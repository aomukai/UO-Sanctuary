#!/usr/bin/env python3
"""Prove class-tome repair, shield stats/block, Warlock pairing, and class-wand affixes.

Boots a disposable server and runs `class-gear-content-check`, which loads a pre-fix
decorative-art class tome back through Item.Serialize/Deserialize, checks the tomes' shield
base stats and live block chance with their class skill grant intact, pairs a Warlock
two-hander with the InfernalLedger and refuses other wearers/shields, and rolls the class
wands' affixes across many seeds. Greps the server log for pass/fail.
"""
import json
import shutil
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from check_britain import ROOT, Session
from check_itemization_backfill import _stage, _ready

COMMAND = "class-gear-content-check"


def _patch_data_dirs(folder):
    # The installed config points at the host's absolute UO data path, which is not visible inside
    # this sandbox; rewrite it to the checkout path so the disposable server can load its game data.
    config_path = folder / "Configuration/modernuo.json"
    config = json.loads(config_path.read_text())
    config["dataDirectories"] = [str(ROOT / ".local/uo-data")]
    config_path.write_text(json.dumps(config))


def main():
    folder = Path("/dev/shm/sanctuary-class-gear-content")
    if folder.exists():
        shutil.rmtree(folder)
    folder.mkdir(parents=True)
    log = (folder / "run.log").open("w")
    try:
        port = _stage(folder)
        _patch_data_dirs(folder)
        session = Session(folder, log)
        try:
            _ready(session, port)
            session.send(COMMAND)
            assert session.expect(COMMAND + ": (passed|failed)", timeout=180).group(1) == "passed"
            session.send("shutdown")
            assert session.process.wait(timeout=30) == 0
        finally:
            session.close()
        text = (folder / "run.log").read_text()
        assert ": failed" not in text and " ERR]" not in text, "failures found in server log"
        print("class-gear-content: PASS")
    except Exception:
        log.flush()
        print("---- server log tail ----")
        print((folder / "run.log").read_text()[-6000:])
        raise
    finally:
        log.close()


if __name__ == "__main__":
    main()
