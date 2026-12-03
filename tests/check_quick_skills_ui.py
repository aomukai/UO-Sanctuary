"""Drive S, hover F1/F2/F12, mouse bindings and cursor quick casts in the real client."""
import json
import os
from pathlib import Path
import subprocess
import time


def exercise(window, click, capture):
    def command(suffix):
        name = 'quick-skill-ui-' + suffix
        log = Path(os.environ['SANCTUARY_TEST_LOG']); offset = log.stat().st_size
        os.write(int(os.environ['SANCTUARY_TEST_CONSOLE_FD']), (name + '\n').encode())
        deadline = time.monotonic() + 12
        while time.monotonic() < deadline:
            text = log.read_text(errors='replace')[offset:]
            if name + ': failed' in text:
                capture('t39-quick-skills-failure.png'); raise AssertionError(text[-3000:])
            if name + ': passed' in text:
                return json.loads(Path(os.environ['SANCTUARY_TEST_UI_STATE']).read_text())
            time.sleep(.05)
        raise AssertionError('Missing ' + name)
    def mouse(x, y, button=None):
        subprocess.run(['xdotool', 'mousemove', '--window', window, str(x), str(y)], check=True); time.sleep(.2)
        if button:
            subprocess.run(['xdotool', 'click', str(button)], check=True); time.sleep(.35)
    def key(value):
        subprocess.run(['xdotool', 'key', '--window', window, value], check=True); time.sleep(.3)
    click(538, 101); state = command('setup'); time.sleep(.8)
    key('s'); time.sleep(.3); capture('t39-available-skills.png')
    mouse(180, 309); key('F1'); key('F12'); mouse(180, 347); key('F2')
    mouse(180, 309, 1); mouse(180, 347, 3); state = command('assigned')
    capture('t39-assigned-quick-bar.png'); key('s'); mouse(450, 230); key('Return')
    subprocess.run(['xdotool', 'type', '--window', window, '--delay', '100', 'hello'], check=True); time.sleep(.2)
    key('F1'); command('chat'); key('ctrl+a'); key('BackSpace'); key('Return'); key('F1'); time.sleep(.8); state = command('teeth')
    mouse(451, 417); key('F2')  # Hover the quick bar.
    time.sleep(.3); command('invalid')
    mouse(450, 230)
    subprocess.run(['xdotool', 'key', '--window', window, '--repeat', '2', '--delay', '70', 'F2'], check=True)
    time.sleep(1); command('raised'); capture('t39-quick-summon.png')
    mouse(450, 230); key('F1'); command('unavailable'); key('s'); time.sleep(.4)
    # Skinning, basic attack and Clear remain after respec.
    mouse(180, 307); key('F12'); command('cleared'); key('s'); command('final')
    capture('t39-quick-skills-final.png')
    key('s'); mouse(180, 230); key('F6'); command('skinning-bound')
    key('s'); key('F6'); state = command('skinning-corpse'); key('Escape')
    time.sleep(state['itemDelayMs'] / 1000)
    key('F6'); command('skinning-equipped'); key('Escape')
    command('taming-unlock')
    key('s'); mouse(180, 230); key('F5'); command('taming-bound')
    key('s'); mouse(430, 240); key('F5'); command('taming-target'); key('Escape')
    print('Actual S panel, hover F1/F2/F12, both mouse bindings, cursor Teeth, ground-aim summon, unavailable skills and clearing passed.', flush=True)
