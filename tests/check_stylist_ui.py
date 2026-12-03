#!/usr/bin/env python3
"""Drive the stylist on an isolated creation-test server. Arguments: port human|elf|brown."""
import os
import sys
import time
from pathlib import Path
from check_creation_ui import check


def command(stage):
    name = "stylist-" + stage
    log = Path(os.environ["SANCTUARY_TEST_LOG"])
    start = log.stat().st_size
    os.write(int(os.environ["SANCTUARY_TEST_CONSOLE_FD"]), (name + "\n").encode())
    for _ in range(120):
        with log.open("rb") as stream:
            stream.seek(start)
            text = stream.read().decode(errors="replace")
        if name + ": failed" in text:
            raise AssertionError(text[-2500:])
        if name + ": passed" in text:
            return
        time.sleep(.1)
    raise AssertionError(f"Missing fixture response for {name}")


def exercise(click, capture):
    click(538, 101)
    command("setup")
    time.sleep(.5)
    capture("artist-dialogue.png")
    click(390, 418)  # Look in the mirror.
    time.sleep(.5)
    capture("mirror-original.png")
    click(405, 157)  # Next cut.
    click(405, 247)  # Next dye.
    capture("mirror-preview.png")
    command("preview")
    click(320, 301)  # Apply the 20,000 gold quote.
    command("bought")
    time.sleep(.5)
    capture("mirror-purchased.png")
    command("horn-preview")
    time.sleep(.65)
    click(405, 157)
    capture("mirror-horns.png")
    click(320, 301)
    command("companions")
    command("separate-prices")


if __name__ == "__main__":
    port, race = sys.argv[1:]
    if race not in ("human", "elf", "brown"):
        raise ValueError("Choose human, elf, or brown")

    def choose(click):
        if race == "elf":
            click(265, 107)
        click(331, 147)  # Female.
        if race == "brown":
            click(146, 199)  # Second painting on the first page.
            return
        click(335, 378)
        click(335, 378)
        click(342 if race == "elf" else 80, 327)

    check(port, choose_look=choose, in_world=exercise)
