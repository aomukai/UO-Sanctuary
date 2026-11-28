"""Actual native craft timer, recipe pages, cancellation and keg transfers."""
import json
import os
from pathlib import Path
import subprocess
import time


def exercise(window, click, capture):
    log = Path(os.environ['SANCTUARY_TEST_LOG'])
    console = int(os.environ['SANCTUARY_TEST_CONSOLE_FD'])

    def command(suffix):
        name = 'carpentry-ui-' + suffix
        offset = log.stat().st_size
        os.write(console, (name + '\n').encode())
        deadline = time.monotonic() + 12
        while time.monotonic() < deadline:
            text = log.read_text(errors='replace')[offset:]
            if name + ': failed' in text:
                raise AssertionError(text[-3500:])
            if name + ': passed' in text:
                return json.loads(Path(os.environ['SANCTUARY_TEST_UI_STATE']).read_text())
            time.sleep(.05)
        raise AssertionError('No response for ' + name)

    click(538, 101)
    command('setup')
    click(130, 182)
    capture('t31-carpentry-parts.png')
    click(65, 228)  # Stations.
    capture('t31-carpentry-stations.png')
    click(421, 308)
    capture('t31-carpentry-stations-page2.png')
    click(65, 148)  # Seating.
    click(529, 168)  # Wooden chair.
    command('quoted')
    capture('t31-carpentry-confirm.png')
    click(65, 435)
    command('cancelled')
    click(130, 182)
    click(269, 168)
    time.sleep(4)
    click(65, 448)
    command('crafted')
    capture('t31-keg-menu.png')
    click(115, 205)  # Pour target.
    click(122, 132)  # Potion in the backpack.
    command('poured')
    capture('t31-keg-filled.png')
    click(115, 245)  # Fill one empty bottle.
    command('withdrawn')
    capture('t31-keg-withdrawn.png')
    command('final')
    print('Actual 66-recipe book, station pages, cancel, native timed chair crafting and exact custom keg transfer passed.', flush=True)
