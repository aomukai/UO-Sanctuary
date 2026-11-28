"""Actual workshop recipes, material selection, crafting and equipping."""
import json
import os
from pathlib import Path
import subprocess
import time

ROOT = Path(__file__).resolve().parents[1]


def command(name):
    log = Path(os.environ.get('SANCTUARY_TEST_LOG', ROOT / '.local/logs/britain-baseline-check.log'))
    offset = log.stat().st_size
    os.write(int(os.environ['SANCTUARY_TEST_CONSOLE_FD']), ('equipment-crafting-ui-' + name + '\n').encode())
    deadline = time.monotonic() + 10
    while time.monotonic() < deadline:
        output = log.read_text(errors='replace')[offset:]
        if f'equipment-crafting-ui-{name}: failed' in output:
            raise AssertionError(output[-3000:])
        if f'equipment-crafting-ui-{name}: passed' in output:
            return json.loads(Path(os.environ['SANCTUARY_TEST_UI_STATE']).read_text())
        time.sleep(.05)
    raise AssertionError(f'Missing equipment-crafting-ui-{name}')


def exercise(window, click, capture):
    click(538, 101)
    command('setup')
    command('filter-setup')
    time.sleep(.4)
    click(130, 182)
    time.sleep(.4)
    click(323, 409)
    click(323, 429)
    command('filter-active')
    capture('equipment-recipes-filtered.png')
    click(269, 108)
    time.sleep(4)
    capture('equipment-filters-no-matches.png')
    command('filter-crafted')
    click(323, 429)
    click(323, 409)
    command('filter-cleared')
    capture('equipment-recipes-normal.png')

    click(65, 168)
    capture('equipment-recipes-elite.png')
    click(529, 128)
    capture('equipment-recipe-details.png')
    click(319, 435)
    time.sleep(4)
    command('crafted')
    capture('equipment-crafted.png')
    command('full')
    click(269, 128)
    time.sleep(4)
    command('rejected')
    capture('equipment-full-pack.png')
    command('equip')
    time.sleep(.6)
    click(150, 14)
    time.sleep(.6)
    capture('equipment-equipped.png')
    subprocess.run(['xdotool', 'mousemove', '--window', window, '113', '181'], check=True)
    time.sleep(1.2)
    capture('equipment-tooltip.png')
    command('pagination')
    time.sleep(.4)
    click(65, 128)
    click(421, 308)
    capture('equipment-recipes-page2.png')
    click(268, 308)
    capture('equipment-recipes-page1.png')
    click(421, 308)
    click(269, 108)
    time.sleep(4)
    capture('equipment-page-crafted.png')
    command('page-crafted')
    command('coloured-setup')
    for row in range(1, 4):
        click(65, 410)
        click(269, 108 + row * 20)
        click(269, 128)
        time.sleep(4)
    command('coloured-crafted')
    subprocess.run(['xdotool', 'windowclose', window], check=True)
    time.sleep(2)
    state = command('disconnected')
    print('Actual client: combined recipe filters, inventory refresh, tier categories, quick crafting and details, four leather types, pagination and disconnect passed.', state, flush=True)
