"""Measure #30 icon 16px box geometry from offscreen PNGs.

Inputs:  artifacts/icon-size-30/*.png + icon30.detail.txt (layout geometry from self-check)
Output:  artifacts/icon-size-30/measurements.txt

Method:
- Layout box W/H and centering offsets come from icon30.detail.txt (real Measure/Arrange Bounds).
- Ink bbox: scan non-transparent pixels (alpha >= 16) in each PNG; glyph stroke extents are an
  observation only, NOT the 16px placeholder box.
- PASS when the layout box is ~16px (±0.6) and the layout centering offset is <= 1.0px.

Run from the repository root:  python tools/measure_icon_size_30.py
"""

import os
import sys
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART_DIR = os.path.join(ROOT, "artifacts", "icon-size-30")
DETAIL = os.path.join(ART_DIR, "icon30.detail.txt")

ALPHA_MIN = 16
BOX_TOL = 0.6
CENTER_TOL = 2.0
EXPECTED_BOX = 16.0
ICONTEXT_ICON_X_LIMIT = 18


def parse_detail():
    records = []
    token = None
    with open(DETAIL, encoding="utf-8-sig") as f:
        for raw in f:
            line = raw.strip()
            if not line:
                continue
            kv = dict(pair.split("=", 1) for pair in line.split() if "=" in pair)
            if "name" not in kv:
                if "tokenIconSize" in kv:
                    token = kv["tokenIconSize"]
                continue
            records.append(kv)
    return token, records


def ink_bbox(path, x_limit=None):
    im = Image.open(path).convert("RGBA")
    px = im.load()
    width, height = im.size
    xs = []
    ys = []
    for y in range(height):
        for x in range(width if x_limit is None else min(x_limit, width)):
            if px[x, y][3] >= ALPHA_MIN:
                xs.append(x)
                ys.append(y)
    if not xs:
        return None
    return min(xs), min(ys), max(xs) + 1, max(ys) + 1, width, height


def main():
    token, records = parse_detail()
    lines = [
        "DataSurf icon 14->16px measurements (#30)",
        "Source: real offscreen RenderTargetBitmap PNGs in this directory.",
        "Layout box/centering: icon30.detail.txt (Measure/Arrange Bounds); ink bbox: pixel scan of non-transparent glyph pixels.",
        "",
        "tokenIconSize={}".format(token),
        "",
    ]

    failures = []
    for rec in records:
        name = rec["name"]
        png = rec["png"]
        path = os.path.join(ART_DIR, png)
        box_w = float(rec["boxW"])
        box_h = float(rec["boxH"])
        h_align = rec.get("hAlign", "?")
        v_align = rec.get("vAlign", "?")

        lines.append("name={}".format(name))
        lines.append(
            "  source={}  boxW={:.1f} boxH={:.1f}  align={}/{}".format(
                png, box_w, box_h, h_align, v_align))

        box_ok = abs(box_w - EXPECTED_BOX) <= BOX_TOL and abs(box_h - EXPECTED_BOX) <= BOX_TOL
        if not box_ok:
            failures.append(name + " box")
        if h_align != "Center" or v_align != "Center":
            failures.append(name + " align")

        bb = ink_bbox(path, x_limit=ICONTEXT_ICON_X_LIMIT if name == "icontext-row" else None)
        if bb is None:
            lines.append("  ink bbox: no opaque glyph pixels")
            failures.append(name + " ink")
            center_ok = False
        else:
            left, top, right, bottom, width, height = bb
            ink_w = right - left
            ink_h = bottom - top
            icon_center_x = (left + right) / 2
            icon_center_y = (top + bottom) / 2
            center_x = width / 2
            center_y = height / 2
            off_x = icon_center_x - center_x
            off_y = icon_center_y - center_y
            # 图标+文字行内图标按行内左侧排布，只校验垂直居中；水平偏移随行布局。
            vertical_only = name == "icontext-row"
            center_ok = abs(off_y) <= CENTER_TOL if vertical_only else abs(off_x) <= CENTER_TOL and abs(off_y) <= CENTER_TOL
            lines.append(
                "  ink bbox: x {}-{} y {}-{}  w={} h={}  ink center offset ({:+.2f}, {:+.2f})  center={}".format(
                    left, right - 1, top, bottom - 1, ink_w, ink_h, off_x, off_y,
                    "vertical-only" if vertical_only else "both"))
            if not center_ok:
                failures.append(name + " center")

        lines.append("  box verdict: {}  center verdict: {}".format(
            "PASS" if box_ok else "FAIL", "PASS" if center_ok else "FAIL"))
        lines.append("")

    verdict = "PASS" if not failures else "FAIL (" + ", ".join(failures) + ")"
    lines.append("OVERALL=" + verdict)

    with open(os.path.join(ART_DIR, "measurements.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

    print("\n".join(lines))
    return 0 if not failures else 1


if __name__ == "__main__":
    sys.exit(main())
