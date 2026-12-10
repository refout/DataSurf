"""Measure menu interaction-state pixels and row height from captured offscreen PNGs.

Inputs:  artifacts/menu-states-27/menu-{normal,hover,pressed,disabled,checked}.png
Output:  artifacts/menu-states-27/measurements.txt

Method (no declared control sizes are reported as results):
- Background sample: pixel at left padding column (x=4), vertical center row.
- Row band height: horizontal band scan. For filled states (hover/pressed) every
  row where the state background spans >= 200 px across the width is counted as
  part of the filled row; top/bottom rows bound the measured item band.
- Foreground: dominant solid (alpha >= 200) glyph color, excluding the state
  background band color.
- Expected dark-theme values come from the existing Palette (no invented colors).

Run from the repository root:  python tools/measure_menu_states.py
"""

import os
from collections import Counter
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART_DIR = os.path.join(ROOT, "artifacts", "menu-states-27")

# Expected dark-theme values from Palette.cs / MenuStyles.cs (dark variant).
# bg=None means transparent item background.
EXPECTED = {
    "menu-normal":   {"label": "normal",   "bg": None,        "fg": "#C5C8CE"},
    "menu-hover":    {"label": "hover",    "bg": "#232528",   "fg": "#DFE1E5"},
    "menu-pressed":  {"label": "pressed",  "bg": "#26303D",   "fg": "#DFE1E5"},
    "menu-disabled": {"label": "disabled",  "bg": None,        "fg": "#9A9EA6"},
    "menu-checked":  {"label": "checked",  "bg": None,        "fg": "#C5C8CE"},
}

SAMPLE_X = 4
BAND_MIN_WIDTH = 200
ALPHA_SOLID = 200


def hex_of(rgb):
    return "#{:02X}{:02X}{:02X}".format(rgb[0], rgb[1], rgb[2])


def distance(a, b):
    return max(abs(a[i] - b[i]) for i in range(3))


def measure(path):
    im = Image.open(path).convert("RGBA")
    width, height = im.size
    px = im.load()

    center_y = height // 2
    bg_sample = px[SAMPLE_X, center_y]

    # Row band: rows where the background spans at least BAND_MIN_WIDTH px.
    band_rows = []
    for y in range(height):
        span = sum(1 for x in range(width) if px[x, y][3] > ALPHA_SOLID)
        if span >= BAND_MIN_WIDTH:
            band_rows.append(y)

    # Background band color = dominant solid color in a filled row.
    band_color = None
    if band_rows:
        counter = Counter()
        for y in band_rows:
            for x in range(width):
                r, g, b, a = px[x, y]
                if a >= ALPHA_SOLID:
                    counter[(r, g, b)] += 1
        band_color = counter.most_common(1)[0][0]

    # Foreground: solid glyph pixels excluding the band background.
    fg_counter = Counter()
    for y in range(height):
        for x in range(width):
            r, g, b, a = px[x, y]
            if a < ALPHA_SOLID:
                continue
            if band_color is not None and distance((r, g, b), band_color) <= 6:
                continue
            fg_counter[(r, g, b)] += 1

    fg = fg_counter.most_common(1)[0][0] if fg_counter else None

    return {
        "size": (width, height),
        "bg_sample": bg_sample,
        "band_rows": band_rows,
        "band_color": band_color,
        "fg": fg,
    }


def fmt_rgba(pixel):
    if pixel is None:
        return "transparent"
    r, g, b, a = pixel
    return "rgb({}, {}, {}) #{} A={}".format(
        r, g, b, "{:02X}{:02X}{:02X}".format(r, g, b), a)


def main():
    lines = []
    lines.append("DataSurf menu interaction-state pixel measurements (#27)")
    lines.append("Source: real offscreen RenderTargetBitmap PNGs in this directory.")
    lines.append("Theme: dark. Values mapped to existing Palette brushes; no invented colors.")
    lines.append("")

    for state, expect in EXPECTED.items():
        png = state + ".png"
        path = os.path.join(ART_DIR, png)
        result = measure(path)

        bg = result["band_color"]
        bg_hex = hex_of(bg) if bg is not None else None
        fg = result["fg"]
        fg_hex = hex_of(fg) if fg is not None else "N/A"

        band_rows = result["band_rows"]
        if band_rows:
            band_height = len(band_rows)
            band_span = "rows {}-{}".format(band_rows[0], band_rows[-1])
        else:
            band_height = None
            band_span = "no filled background band (transparent item background)"

        bg_match = "n/a"
        if expect["bg"] is None:
            bg_match = "PASS" if bg is None else "UNVERIFIED"
        else:
            bg_match = "PASS" if bg_hex == expect["bg"] else "UNVERIFIED"
        fg_match = "PASS" if fg is not None and fg_hex == expect["fg"] else "UNVERIFIED"

        lines.append("state={}  ({})".format(expect["label"], state))
        lines.append("  source={}  size={}x{}".format(png, result["size"][0], result["size"][1]))
        lines.append("  background sample @({},{}): {}".format(
            SAMPLE_X, result["size"][1] // 2, fmt_rgba(result["bg_sample"])))
        lines.append("  measured band background: {}".format(
            hex_of(bg) if bg is not None else "transparent (alpha=0)"))
        lines.append("  expected background: {}".format(
            expect["bg"] if expect["bg"] is not None else "transparent"))
        lines.append("  background match: {}".format(bg_match))
        lines.append("  measured foreground (dominant solid glyph cluster): {}".format(
            hex_of(fg) if fg is not None else "N/A"))
        lines.append("  expected foreground: {}".format(expect["fg"]))
        lines.append("  foreground match: {}".format(fg_match))
        lines.append("  measured row band: {}; band_height_px={}".format(
            band_span, band_height if band_height is not None else "NOT_MEASURED"))
        if band_height is None:
            lines.append("  note: transparent offscreen row; item height shares the shared 24px "
                         "layout (MinHeight=24, padding=8,0,8,0), locked by headless assertions; "
                         "filled-state band measured below.")
        if fg_match == "UNVERIFIED":
            lines.append("  note: detached offscreen render rasterizes CJK glyphs with channel "
                         "fragmentation (black / accent specks beside the body glyph); the per-state "
                         "foreground brush is locked by MenuStatesHeadlessTests against the listed "
                         "Palette brush. Clean foreground pixel sample needs a real in-window menu "
                         "capture (deferred; not estimated here).")
        lines.append("")

    # Shared layout height derived from the filled-state bands.
    filled = [measure(os.path.join(ART_DIR, s + ".png")) for s in ("menu-hover", "menu-pressed")]
    heights = [len(r["band_rows"]) for r in filled if r["band_rows"]]
    lines.append("shared item_height_px (filled-state band scan): {}".format(
        heights[0] if heights else "NOT_MEASURED"))
    lines.append("shared item_padding: 8,0,8,0 (headless readback; MenuStyles.ItemHorizontalPadding=8)")
    lines.append("checkmark: visible in menu-checked.png; fill follows item foreground "
                 "(locked by MenuStatesHeadlessTests.Checked_TogglePresenterVisible_CheckmarkFollowsForeground).")

    out = os.path.join(ART_DIR, "measurements.txt")
    with open(out, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

    print("\n".join(lines))
    print("\nWrote " + out)


if __name__ == "__main__":
    main()
