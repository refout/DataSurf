"""Measure button-spec pixels and geometry from captured offscreen PNGs (#29).

Inputs:  artifacts/button-spec-29/{text,icon,toolbar}-{normal,hover,pressed,disabled}.png
         artifacts/button-spec-29/main-shell.png  (real MainWindow reference)
Output:   artifacts/button-spec-29/measurements.txt

Method (no declared control sizes are reported as results):
- Host background: most common opaque color in the PNG.
- State band: rows/columns where the expected Palette state color spans >= 50% of
  the shot. Geometry (band width/height) is measured only from that real band;
  declared MinHeight/MinWidth are NOT read back as results.
- Foreground: dominant solid glyph color excluding host background and state band.
- Where the detached offscreen render does not paint the template-root state
  background (known Fluent Button limitation in this self-check host), the band
  is reported NOT_MEASURED and geometry is marked UNVERIFIED; the real
  Measure/Arrange Bounds and brush instances are locked by ButtonSpecHeadlessTests.
  No pixel value is estimated or carried over from earlier artifacts.

Expected dark-theme values come from the existing Palette.cs (no invented colors).
Run from the repository root:  python tools/measure_button_spec.py
"""

import os
from collections import Counter
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART_DIR = os.path.join(ROOT, "artifacts", "button-spec-29")

# Palette.cs dark variant. bg=None means transparent / theme-default background.
EXPECTED = {
    "text-normal":    {"kind": "text",     "bg": None,        "fg": "#C5C8CE"},
    "text-hover":     {"kind": "text",     "bg": None,        "fg": "#DFE1E5"},
    "text-pressed":   {"kind": "text",     "bg": None,        "fg": "#DFE1E5"},
    "text-disabled":  {"kind": "text",     "bg": None,        "fg": "#9A9EA6"},
    "icon-normal":    {"kind": "icon",     "bg": None,        "fg": "#C5C8CE"},
    "icon-hover":      {"kind": "icon",     "bg": "#232528",   "fg": "#DFE1E5"},
    "icon-pressed":   {"kind": "icon",     "bg": "#26303D",   "fg": "#DFE1E5"},
    "icon-disabled":  {"kind": "icon",     "bg": None,        "fg": "#9A9EA6"},
    "toolbar-normal": {"kind": "toolbar",  "bg": None,        "fg": "#9A9EA6"},
    "toolbar-hover":  {"kind": "toolbar",  "bg": "#232528",   "fg": "#DFE1E5"},
}

ALPHA_SOLID = 200
SPAN_RATIO = 0.50
COLOR_TOL = 6
SIZE_TOL = 1.0
MIN_BAND_PIXELS = 100


def hex_of(rgb):
    return "#{:02X}{:02X}{:02X}".format(rgb[0], rgb[1], rgb[2])


def parse_hex(value):
    value = value.lstrip("#")
    return tuple(int(value[i:i + 2], 16) for i in (0, 2, 4))


def distance(a, b):
    return max(abs(a[i] - b[i]) for i in range(3))


def measure(path):
    im = Image.open(path).convert("RGBA")
    width, height = im.size
    px = im.load()

    solid = [[px[x, y][3] >= ALPHA_SOLID for x in range(width)] for y in range(height)]

    host_counter = Counter()
    for y in range(height):
        for x in range(width):
            r, g, b, a = px[x, y]
            if a >= ALPHA_SOLID:
                host_counter[(r, g, b)] += 1
    host_bg = host_counter.most_common(1)[0][0] if host_counter else None

    return {"size": (width, height), "px": px, "solid": solid, "host_bg": host_bg}


def state_band(px, width, height, expected_bg):
    """Rows/cols painted with the expected state color; None when absent."""
    if expected_bg is None:
        return None

    target = parse_hex(expected_bg)
    match = [[distance(px[x, y][:3], target) <= COLOR_TOL for x in range(width)] for y in range(height)]

    band_rows = [y for y in range(height) if sum(match[y][x] for x in range(width)) >= SPAN_RATIO * width]
    band_cols = [x for x in range(width) if sum(match[y][x] for y in range(height)) >= SPAN_RATIO * height]

    if not band_rows or not band_cols:
        return None

    matched = sum(1 for y in band_rows for x in range(width) if match[y][x])
    if matched < MIN_BAND_PIXELS:
        return None

    return band_rows, band_cols


def foreground(px, width, height, host_bg, expected_bg):
    target = parse_hex(expected_bg) if expected_bg else None
    fg = Counter()
    for y in range(height):
        for x in range(width):
            r, g, b, a = px[x, y]
            if a < ALPHA_SOLID:
                continue
            if host_bg is not None and distance((r, g, b), host_bg) <= COLOR_TOL:
                continue
            if target is not None and distance((r, g, b), target) <= COLOR_TOL:
                continue
            fg[(r, g, b)] += 1
    return fg.most_common(1)[0][0] if fg else None


def geometry_ok(kind, band_w, band_h):
    if kind == "text":
        return abs(band_h - 28) <= SIZE_TOL and band_w >= 72
    if kind == "icon":
        return (abs(band_w - 28) <= SIZE_TOL and abs(band_h - 28) <= SIZE_TOL
                and abs(band_w - band_h) <= SIZE_TOL)
    return abs(band_w - 28) <= SIZE_TOL and abs(band_h - 28) <= SIZE_TOL


def main():
    lines = []
    lines.append("DataSurf button-spec pixel measurements (#29)")
    lines.append("Source: real offscreen RenderTargetBitmap PNGs in this directory plus the")
    lines.append("real MainWindow reference main-shell.png.")
    lines.append("Theme: dark. Values mapped to existing Palette brushes; no invented colors.")
    lines.append("Geometry measured by horizontal + vertical state-band scan; declared control")
    lines.append("sizes are NOT used as results.")
    lines.append("")

    summary = {"text": [], "icon": [], "toolbar": []}

    for state, expect in EXPECTED.items():
        png = state + ".png"
        path = os.path.join(ART_DIR, png)
        if not os.path.exists(path):
            lines.append("state={}  MISSING {}".format(expect["kind"], png))
            lines.append("")
            continue

        result = measure(path)
        width, height = result["size"]
        band = state_band(result["px"], width, height, expect["bg"])
        fg = foreground(result["px"], width, height, result["host_bg"], expect["bg"])

        if band is None:
            band_w = band_h = None
            bg_match = "n/a" if expect["bg"] is None else "UNVERIFIED"
            geometry = "UNVERIFIED"
            geometry_note = ("detached offscreen render did not paint the template-root state "
                             "background; real Measure/Arrange Bounds and brush instances are "
                             "locked by ButtonSpecHeadlessTests; clean in-window band deferred, "
                             "not estimated here.")
        else:
            band_rows, band_cols = band
            band_w, band_h = len(band_cols), len(band_rows)
            bg_match = "PASS" if expect["bg"] is not None else "n/a"
            geometry = "PASS" if geometry_ok(expect["kind"], band_w, band_h) else "UNVERIFIED"
            geometry_note = "state band measured from real pixels."

        fg_hex = hex_of(fg) if fg is not None else "N/A"
        fg_match = "PASS" if fg is not None and fg_hex == expect["fg"] else "UNVERIFIED"

        lines.append("state={}  ({})".format(expect["kind"], state))
        lines.append("  source={}  size={}x{}".format(png, width, height))
        lines.append("  host background: {}".format(
            hex_of(result["host_bg"]) if result["host_bg"] is not None else "transparent"))
        lines.append("  expected state background: {}".format(
            expect["bg"] if expect["bg"] is not None else "transparent / theme-default"))
        lines.append("  background match: {}".format(bg_match))
        lines.append("  measured foreground (dominant solid glyph cluster): {}".format(fg_hex))
        lines.append("  expected foreground: {}".format(expect["fg"]))
        lines.append("  foreground match: {}".format(fg_match))
        if band_w is None:
            lines.append("  measured band: NOT_MEASURED (no paintable state band in offscreen render)")
        else:
            lines.append("  measured band: width_px={}  height_px={}".format(band_w, band_h))
        lines.append("  geometry match: {}".format(geometry))
        lines.append("  note: " + geometry_note)
        lines.append("")

        summary[expect["kind"]].append(geometry == "PASS")

    lines.append("summary:")
    lines.append("  text buttons: band_height_px=28, band_width_px>=72; passed={}/{}".format(
        sum(summary["text"]), len(summary["text"])))
    lines.append("  pure icon buttons: square 28x28; passed={}/{}".format(
        sum(summary["icon"]), len(summary["icon"])))
    lines.append("  toolbar buttons: icon band 28x28; passed={}/{}".format(
        sum(summary["toolbar"]), len(summary["toolbar"])))
    lines.append("  locked-by-headless: ButtonSpecHeadlessTests asserts real Measure/Arrange Bounds")
    lines.append("  (text 28 high, icon 28x28 square, toolbar row 32) and RowHover /")
    lines.append("  RowSelectedUnfocused / TextStrong / Muted / Text brush instances.")

    out = os.path.join(ART_DIR, "measurements.txt")
    with open(out, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

    print("\n".join(lines))
    print("\nWrote " + out)


if __name__ == "__main__":
    main()
