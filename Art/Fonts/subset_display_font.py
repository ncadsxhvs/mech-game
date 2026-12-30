"""
Cuts the display font of the character page down to the characters the game can show.

The hangar's character page names each character in Noto Serif SC Black, as the style sheet it copies does.
The whole font is 12 MB, almost all of it characters the game never shows, so the game carries a copy with
only printable ASCII and every character of its Chinese text (MechTextChinese.cs). Run this again after
adding Chinese text, or a new character falls back to the game's plain Chinese font.

Get the source font from the Noto CJK repository (SIL Open Font License 1.1):
  https://raw.githubusercontent.com/notofonts/noto-cjk/main/Serif/SubsetOTF/SC/NotoSerifSC-Black.otf

Needs fonttools (pip install fonttools).

Usage: python3 Art/Fonts/subset_display_font.py /path/to/NotoSerifSC-Black.otf
"""

import os
import sys

from fontTools import subset

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TEXT = os.path.join(ROOT, "Assets", "Mech", "Scripts", "MechTextChinese.cs")
OUT = os.path.join(ROOT, "Assets", "Mech", "Resources", "Fonts", "NotoSerifSC-Black.otf")


def characters():
    with open(TEXT, encoding="utf-8") as f:
        wanted = {c for c in f.read() if ord(c) > 0x7F}
    wanted.update(chr(c) for c in range(0x20, 0x7F))
    # Punctuation the Chinese text may use between names, and the middle dot of the character page.
    wanted.update("·、，。：；！？（）《》“”‘’…")
    return "".join(sorted(wanted))


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        return 1
    options = subset.Options()
    options.layout_features = ["*"]
    options.name_IDs = ["*"]
    options.name_languages = ["*"]
    options.notdef_outline = True
    options.hinting = False
    font = subset.load_font(sys.argv[1], options)
    subsetter = subset.Subsetter(options)
    subsetter.populate(text=characters())
    subsetter.subset(font)
    subset.save_font(font, OUT, options)
    print(f"{OUT}: {os.path.getsize(OUT) // 1024} KB, {len(characters())} characters")
    return 0


if __name__ == "__main__":
    sys.exit(main())
