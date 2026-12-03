"""Exercise actual first-choice and practice gump responses in a disposable world."""
import json
import os
from pathlib import Path
import subprocess
import time

ROOT = Path(__file__).resolve().parents[1]


def command(name):
    log = Path(os.environ.get('SANCTUARY_TEST_LOG', ROOT / '.local/logs/britain-baseline-check.log'))
    offset = log.stat().st_size
    os.write(int(os.environ['SANCTUARY_TEST_CONSOLE_FD']), ('profession-ui-' + name + '\n').encode())
    deadline = time.monotonic() + 8
    while time.monotonic() < deadline:
        output = log.read_text(errors='replace')[offset:]
        if f'profession-ui-{name}: failed' in output:
            raise AssertionError(output[-2500:])
        if f'profession-ui-{name}: passed' in output:
            return json.loads(Path(os.environ['SANCTUARY_TEST_UI_STATE']).read_text())
        time.sleep(.05)
    raise AssertionError(f'Missing profession-ui-{name}')


def exercise(window, click, capture):
    click(538, 101)
    command('setup')
    time.sleep(.3)
    capture('profession-default.png')
    click(552, 105)  # Close status before opening the tool.
    command('tool')
    time.sleep(.3)
    click(223, 108)  # Next page of sewing categories.
    command('second-page')
    click(195, 108)  # Return to the first page.
    command('first-page')
    click(65, 288)  # Practice category.
    capture('profession-first-choice.png')
    click(400, 322)
    command('cancelled')
    command('trainer')
    time.sleep(.3)
    capture('profession-trainer-choice.png')
    click(130, 322)
    command('confirmed')
    command('pay')  # Native gold hand-in; first-choice confirmation above used the client.
    command('station')
    time.sleep(.3)
    click(65, 288)
    capture('profession-practice.png')
    click(130, 232)
    command('single')

    def practise(count):
        click(230, 196)
        subprocess.run(['xdotool', 'key', '--window', window, 'ctrl+a'], check=True)
        subprocess.run(['xdotool', 'type', '--window', window, str(count)], check=True)
        click(130, 232)

    practise(3)
    time.sleep(3.3)
    command('batch')
    capture('profession-practice-batch.png')
    practise(20)
    click(130, 232)
    command('stopped')
    time.sleep(1.4)
    command('short-on-cloth')
    practise(4)
    time.sleep(2.4)
    state = command('final')
    capture('profession-practice-out-of-cloth.png')
    command('status')
    time.sleep(.3)
    capture('profession-trained.png')
    print('Actual client: profession selection, single practice, batch, stop, and cloth exhaustion passed.', state, flush=True)
