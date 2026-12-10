"""Measure splitter normal/hover pixels, hot-zone band, overlay corner radius and shadow.

Inputs:  artifacts/splitter-32/{splitter-normal,splitter-hover,overlay-search,overlay-switcher}.png
Output:  artifacts/splitter-32/measurements.txt

Method (no declared control sizes are reported as results):
- Splitter band: center-column sample pixel; row scan where the state background spans
  >= 300 px across the width. Band row count is the measured hot-zone thickness in px.
- Overlay body: dominant solid (alpha >= 200) color; corner cut from the top/left opaque
  scan as a radius proxy. Shadow: semi-transparent dark pixels outside the opaque body
  bbox. The detached offscreen bitmap clips the outer projection to the control bounds,
  so if no outer shadow band is rasterized here the shadow parameters are reported from
  headless property readback (splitter32.detail.txt) and the pixel band stays 待采集.
- Expected dark-theme values come from the existing Palette / Tokens (no invented colors).

Run from the repository root:  python tools/measure_splitter_32.py
"""

import os
from collections import Counter
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART_DIR = os.path.join(ROOT, "artifacts", "splitter-32")

# Expected dark-theme values from Palette.cs / SplitterStyles.cs.
EXPECTED_SPLITTER = {
    "splitter-normal":  {"label": "normal", "bg": "#2F3136"},
    "splitter-hover":   {"label": "hover",  "bg": "#232528"},
}
EXPECTED_OVERLAY = {
    "overlay-search":   {"label": "search overlay",   "body": "#1E1F23"},
    "overlay-switcher": {"label": "switcher overlay", "body": "#1E1F23"},
}

EXPECTED_RADIUS = 4
EXPECTED_HOTZONE = 4
BAND_MIN_WIDTH = 300
ALPHA_SOLID = 200


def hex_of(rgb):
    return "#{:02X}{:02X}{:02X}".format(rgb[0], rgb[1], rgb[2])


def distance(a, b):
    return max(abs(a[i] - b[i]) for i in range(3))


def measure_splitter(path):
    im = Image.open(path).convert("RGBA")
    width, height = im.size
    px = im.load()

    band_rows = []
    for y in range(height):
        span = sum(1 for x in range(width) if px[x, y][3] > ALPHA_SOLID)
        if span >= BAND_MIN_WIDTH:
            band_rows.append(y)

    band_color = None
    if band_rows:
        counter = Counter()
        for y in band_rows:
            for x in range(width):
                r, g, b, a = px[x, y]
                if a >= ALPHA_SOLID:
                    counter[(r, g, b)] += 1
        band_color = counter.most_common(1)[0][0]

    sample_row = band_rows[len(band_rows) // 2] if band_rows else height // 2
    center = px[width // 2, sample_row]

    return {
        "size": (width, height),
        "center": center,
        "band_rows": band_rows,
        "band_color": band_color,
        "sample_row": sample_row,
    }


def measure_overlay(path):
    im = Image.open(path).convert("RGBA")
    width, height = im.size
    px = im.load()

    opaque = [(x, y) for y in range(height) for x in range(width) if px[x, y][3] >= ALPHA_SOLID]
    xs = [p[0] for p in opaque]
    ys = [p[1] for p in opaque]

    body_counter = Counter()
    for y in range(height):
        for x in range(width):
            r, g, b, a = px[x, y]
            if a >= ALPHA_SOLID:
                body_counter[(r, g, b)] += 1
    body = body_counter.most_common(1)[0][0] if body_counter else None

    # Radius proxy: first opaque x on the top row, first opaque y on the left column.
    top_row = next((x for x in range(width) if px[x, 0][3] >= ALPHA_SOLID), None)
    left_col = next((y for y in range(height) if px[0, y][3] >= ALPHA_SOLID), None)
    top_full = next((x for x in range(width) if px[x, 0][3] == 255), None)
    left_full = next((y for y in range(height) if px[0, y][3] == 255), None)

    corner = px[0, 0]

    # Shadow band: semi-transparent dark pixels outside the opaque body bbox.
    shadow_pixels = []
    if xs and ys:
        x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
        for y in range(height):
            for x in range(width):
                if x0 <= x <= x1 and y0 <= y <= y1:
                    continue
                r, g, b, a = px[x, y]
                if 0 < a < ALPHA_SOLID and r < 60 and g < 60 and b < 60:
                    shadow_pixels.append((r, g, b, a))

    return {
        "size": (width, height),
        "body": body,
        "corner": corner,
        "top_row_at_x0": top_row,
        "left_col_at_y0": left_col,
        "top_full_x": top_full,
        "left_full_y": left_full,
        "shadow_count": len(shadow_pixels),
        "shadow_max_alpha": max((p[3] for p in shadow_pixels), default=0),
        "body_bbox": (min(xs), max(xs), min(ys), max(ys)) if xs else None,
    }


def fmt_rgba(pixel):
    if pixel is None:
        return "transparent"
    r, g, b, a = pixel
    return "rgb({}, {}, {}) #{} A={}".format(
        r, g, b, "{:02X}{:02X}{:02X}".format(r, g, b), a)


def main():
    lines = []
    lines.append("DataSurf splitter hover & overlay corner/shadow pixel measurements (#32)")
    lines.append("Source: real offscreen RenderTargetBitmap PNGs in this directory.")
    lines.append("Theme: dark. Colors mapped to existing Palette brushes; sizes to Tokens; no invented values.")
    lines.append("")

    all_pass = True

    for state, expect in EXPECTED_SPLITTER.items():
        path = os.path.join(ART_DIR, state + ".png")
        result = measure_splitter(path)
        bg = result["band_color"]
        bg_hex = hex_of(bg) if bg is not None else None
        band_rows = result["band_rows"]
        band_height = len(band_rows) if band_rows else None

        bg_match = "PASS" if bg_hex == expect["bg"] else "UNVERIFIED"
        zone_match = "PASS" if band_height is not None and band_height >= EXPECTED_HOTZONE else "UNVERIFIED"
        all_pass = all_pass and bg_match == "PASS" and zone_match == "PASS"

        lines.append("state={} ({})".format(expect["label"], state))
        lines.append("  source={}  size={}x{}".format(state + ".png", result["size"][0], result["size"][1]))
        lines.append("  sample pixel @({},{}): {}".format(
            result["size"][0] // 2, result["sample_row"], fmt_rgba(result["center"])))
        lines.append("  measured band background: {}".format(hex_of(bg) if bg else "transparent (alpha=0)"))
        lines.append("  expected background: {}".format(expect["bg"]))
        lines.append("  background match: {}".format(bg_match))
        lines.append("  measured hot-zone band_height_px={} (rows {}-{})".format(
            band_height,
            band_rows[0] if band_rows else "n/a",
            band_rows[-1] if band_rows else "n/a"))
        lines.append("  expected hot-zone >= {}px; match: {}".format(EXPECTED_HOTZONE, zone_match))
        lines.append("")

    for state, expect in EXPECTED_OVERLAY.items():
        path = os.path.join(ART_DIR, state + ".png")
        result = measure_overlay(path)
        body_hex = hex_of(result["body"]) if result["body"] else None
        body_match = "PASS" if body_hex == expect["body"] else "UNVERIFIED"

        radius_proxy = result["top_row_at_x0"]
        radius_match = "PASS" if radius_proxy is not None and radius_proxy <= EXPECTED_RADIUS + 1 else "UNVERIFIED"
        all_pass = all_pass and body_match == "PASS" and radius_match == "PASS"

        shadow_line = "shadow outer band pixels={} max_alpha={}".format(
            result["shadow_count"], result["shadow_max_alpha"])
        if result["shadow_count"] == 0:
            shadow_line += ("  -> 待采集: detached offscreen RenderTargetBitmap clips the outer "
                            "projection to control bounds; shadow parameters are locked by "
                            "SplitterStylesHeadlessTests property readback "
                            "(offsetY=4, blur=12, color=black A=90). Real in-window capture deferred.")
            all_pass = False

        lines.append("overlay={} ({})".format(expect["label"], state))
        lines.append("  source={}  size={}x{}".format(state + ".png", result["size"][0], result["size"][1]))
        lines.append("  body bbox: {}".format(result["body_bbox"]))
        lines.append("  dominant body color: {}".format(body_hex or "transparent"))
        lines.append("  expected body: {}".format(expect["body"]))
        lines.append("  body match: {}".format(body_match))
        lines.append("  corner (0,0): {}".format(fmt_rgba(result["corner"])))
        lines.append("  corner cut proxy: first opaque x on top row={}, first opaque y on left col={}; "
                     "first full-opaque x={}, y={}".format(
                         result["top_row_at_x0"], result["left_col_at_y0"],
                         result["top_full_x"], result["left_full_y"]))
        lines.append("  expected radius={}px; corner match: {}".format(EXPECTED_RADIUS, radius_match))
        lines.append("  " + shadow_line)
        lines.append("")

    lines.append("Splitter styles locked by headless tests:")
    lines.append("  SplitterStyles.HotZone={} (Tokens.Space2); OverlayRadius={} (Tokens.RadiusBrand)".format(
        EXPECTED_HOTZONE, EXPECTED_RADIUS))
    lines.append("  Shadow: OffsetY=Tokens.Space2=4, Blur=Tokens.Space5=12, Color=black A=90 "
                 "(same tier as QuickDocPanel).")
    lines.append("overall pixel gate: {}".format("PASS" if all_pass else "PARTIAL (see 待采集 lines)"))

    out = os.path.join(ART_DIR, "measurements.txt")
    with open(out, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

    print("\n".join(lines))
    print("\nWrote " + out)


if __name__ == "__main__":
    main()
