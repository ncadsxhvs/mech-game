"""
Paints the backdrops of the hangar's character page, one per character, with headless Chrome.

The painting is in backdrops.html: the page draws the backdrop named after its # on a canvas the size of the
window. Each is saved at 1920 x 1080 to Assets/Mech/Textures/Showcase/Backdrop_<name>.png, where the scene
builder picks it up.

Usage: python3 Art/Showcase/build_backdrops.py [name ...]
"""

import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
OUT = os.path.join(ROOT, "Assets", "Mech", "Textures", "Showcase")
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
NAMES = ["vanguard", "nocturne", "seraph", "reaper", "ironclad", "magus", "warlock", "oracle", "dirge"]


def main():
    names = sys.argv[1:] or NAMES
    os.makedirs(OUT, exist_ok=True)
    page = "file://" + os.path.join(HERE, "backdrops.html")
    for name in names:
        png = os.path.join(OUT, f"Backdrop_{name}.png")
        subprocess.run([CHROME, "--headless", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
                        "--window-size=1920,1080", f"--screenshot={png}", f"{page}#{name}"],
                       check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        print(png)
    return 0


if __name__ == "__main__":
    sys.exit(main())
