"""Exercise the movable Points-available progression notice in a real client.

The notice is a movable Sanctuary-UI frame ("character-frame" backdrop plus
Stats/Talents sheet buttons).  It must appear while class points are unspent,
open the character sheet or the talent screen without dismissing itself, drag
by its frame, close on right-click, and close by itself once stat and talent
points both reach zero.  Because it now captures the mouse across its whole
frame, this also checks that a backpack drag over its rectangle recovers once
the notice is gone, i.e. the interception is purely positional.

The backpack fixture is clicked at a fixed offset from the container gump, so
check_creation_ui.py forces container_scale=100 for this check (as it does for
the other fixed-position backpack checks); at the client default of 2.0 the
dagger is drawn twice as far from the gump origin and the click would miss.
"""
import os
from pathlib import Path
import subprocess
import time
import xml.etree.ElementTree as ET
from PIL import ImageChops, ImageGrab

from check_stats_ui import talent_frame

ROOT = Path(__file__).resolve().parents[1]

# The notice's declared window rectangle, in client pixels.
NOTICE = (8, 70, 252, 100)


def exercise(window, click, capture):
    log = Path(os.environ.get("SANCTUARY_TEST_LOG", ROOT / ".local/logs/britain-baseline-check.log"))
    console = int(os.environ["SANCTUARY_TEST_CONSOLE_FD"])
    profile = Path(os.environ["SANCTUARY_TEST_PROFILE"])
    geometry = subprocess.check_output(["xdotool", "getwindowgeometry", "--shell", window], text=True)
    bounds = dict(line.split("=", 1) for line in geometry.splitlines() if "=" in line)
    window_x, window_y, window_width, window_height = (int(bounds[key]) for key in ("X", "Y", "WIDTH", "HEIGHT"))

    def command(name):
        offset = log.stat().st_size
        os.write(console, ("stat-ui-" + name + "\n").encode())
        deadline = time.monotonic() + 5
        while time.monotonic() < deadline:
            output = log.read_text(errors="replace")[offset:]
            if f"stat-ui-{name}: failed" in output:
                raise AssertionError(output[-2500:])
            if f"stat-ui-{name}: passed" in output:
                return
            time.sleep(0.05)
        raise AssertionError(f"Missing stat-ui-{name}")

    def capture_client(name):
        area = (window_x, window_y, window_x + window_width, window_y + window_height)
        image = ImageGrab.grab(bbox=area, xdisplay=os.environ["DISPLAY"])
        image.save(log.parent / name)
        return image

    def saved_gumps():
        subprocess.run(["xdotool", "key", "--window", window, "ctrl+alt+shift+s"], check=True)
        time.sleep(0.5)
        return [g for file in profile.rglob("gumps.xml") for g in ET.parse(file).findall("gump")]

    def right_click(x, y):
        subprocess.run(["xdotool", "mousemove", "--window", window, str(x), str(y), "click", "3"], check=True)
        time.sleep(0.35)

    def drag(start, end):
        def move(x, y):
            subprocess.run(["xdotool", "mousemove", "--window", window, str(x), str(y)], check=True)

        move(*start)
        time.sleep(0.2)
        subprocess.run(["xdotool", "mousedown", "1"], check=True)
        time.sleep(0.2)
        for step in range(1, 9):
            move(*(int(a + (b - a) * step / 8) for a, b in zip(start, end)))
            time.sleep(0.08)
        time.sleep(0.15)
        subprocess.run(["xdotool", "mouseup", "1"], check=True)
        time.sleep(0.4)

    def notice(origin_x=NOTICE[0], origin_y=NOTICE[1], width=NOTICE[2], height=NOTICE[3]):
        return ImageGrab.grab(bbox=(window_x + origin_x, window_y + origin_y,
                                    window_x + origin_x + width, window_y + origin_y + height),
                              xdisplay=os.environ["DISPLAY"]).convert("RGB")

    def differences(before, after):
        return sum(1 for value in ImageChops.difference(before, after).convert("L").getdata() if value > 16)

    def frame(image, width=NOTICE[2]):
        # A slice of the notice's own frame, clear of the heading and the buttons.
        return image.crop((0, 34, width, 56))

    world = notice()
    command("setup")  # Level 2: five stat points and one talent point.
    time.sleep(1)
    capture("progression-notice.png")
    shown = notice()
    assert differences(frame(world), frame(shown)) > 200, "The points notice did not appear"

    # The Talents button opens the talent screen without dismissing the notice.
    click(NOTICE[0] + 180, NOTICE[1] + 70)
    command("talents")
    capture("progression-talents.png")
    right_click(500, 200)  # Close the talent screen again.
    time.sleep(0.4)
    assert differences(frame(shown), frame(notice())) < 100, "Clicking Talents dismissed the notice"

    # The frame drags to a new place and back; only its own rectangle responds.
    drag((NOTICE[0] + 200, NOTICE[1] + 20), (NOTICE[0] + 280, NOTICE[1] + 80))
    time.sleep(0.3)
    assert differences(frame(shown), frame(notice())) > 200, "Dragging the frame did not move the notice"
    assert differences(frame(shown), frame(notice(NOTICE[0] + 80, NOTICE[1] + 60))) < 100, \
        "The dragged notice did not reappear at the drag target"
    drag((NOTICE[0] + 280, NOTICE[1] + 80), (NOTICE[0] + 200, NOTICE[1] + 20))
    time.sleep(0.3)
    assert differences(frame(shown), frame(notice())) < 100, "The notice did not return to its origin"
    capture("progression-moved.png")

    # The Stats button opens the character sheet without dismissing the notice.
    click(NOTICE[0] + 71, NOTICE[1] + 70)
    time.sleep(0.6)
    capture("progression-stats.png")
    gumps = saved_gumps()
    sheet = next((g for g in gumps if g.attrib.get("type") == "9"), None)
    assert sheet is not None, f"No character sheet in saved desktop: {[g.attrib for g in gumps]}"
    x, y = int(sheet.attrib["x"]), int(sheet.attrib["y"])
    strip_width = max(12, min(x, 260) - NOTICE[0])

    def band(image):
        # The notice strip left of the character sheet, so the sheet cannot mask it.
        return image.crop((0, 34, strip_width, 56))

    shown_band = band(notice())
    assert differences(band(shown), shown_band) < 100, "Clicking Stats dismissed the notice"

    def spend_stats():
        for row in range(4):
            click(x + 392, y + 103 + 19 * row)
        click(x + 392, y + 160)

    if os.environ.get("SANCTUARY_TEST_PROGRESSION_DISMISS_UI") == "1":
        # A right-click closes the notice and it stays closed while points remain.
        right_click(NOTICE[0] + strip_width // 2, NOTICE[1] + 20)
        time.sleep(0.4)
        assert differences(shown_band, band(notice())) > 200, "Right-click did not close the notice"
        time.sleep(1.2)
        assert differences(shown_band, band(notice())) > 200, "The notice returned while points remained"
        print("Actual client: right-click closed the points notice and it stayed closed.", flush=True)
        spend_stats()
        command("final")
        print("Actual client: verified the movable points notice and its right-click dismissal.", flush=True)
        return

    # Spending every point closes the notice by itself and it does not come back.
    spend_stats()
    click(x + 122, y + 381)  # Class from the character sheet opens the talent screen.
    command("talents")
    menu_x, menu_y, menu_width, menu_height = talent_frame(window_width, window_height)
    click(menu_x + 67, menu_y + 125)  # Draft Raise Skeleton.
    click(menu_x + menu_width - 69, menu_y + menu_height - 24)  # Apply it.
    time.sleep(0.8)
    click(menu_x + menu_width - 55, menu_y + 34)  # Close the talent screen so the notice area shows.
    time.sleep(0.6)
    capture("progression-closed.png")
    assert differences(shown_band, band(notice())) > 200, "The notice outlived its last unspent point"
    time.sleep(1.0)
    assert differences(shown_band, band(notice())) > 200, "The notice returned after every point was spent"
    print("Actual client: the points notice closed by itself once every point was spent.", flush=True)
    command("final")

    # With the notice gone the backpack drag succeeds again: the earlier
    # interception was purely positional, not a backpack defect.
    drag((x + 31, y + 242), (x + 56, y + 381))
    command("stowed")
    click(x + 56, y + 381)
    pack = next(g for g in saved_gumps() if g.attrib.get("type") == "2")
    pack_x, pack_y = int(pack.attrib["x"]), int(pack.attrib["y"])
    drag((pack_x + 68, pack_y + 69), (x + 568, y + 346))
    command("equipped")
    print("Actual client: verified the movable points notice, its self-close at zero points, "
          "and the restored backpack drag.", flush=True)
