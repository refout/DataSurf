"""Measure #31 tab close-hit-area and overflow dropdown pixels/geometry from captured offscreen PNGs.

Inputs:  artifacts/tab-spec-31/*.png + tab-spec.detail.txt (real Measure/Arrange Bounds)
Output:  artifacts/tab-spec-31/measurements.txt

Method (no declared control sizes are reported as results):
- Close hit area: scan the close-hover PNG for the TabHover state band (#232528); the band
  bbox width/height is the measured clickable hot area. The 12px glyph ink bbox is reported
  separately, NOT used as the hot-area size.
- Overflow dropdown item: item height comes from the real Arrange Bounds recorded in
  tab-spec.detail.txt; the PNG ink-row scan confirms the item band renders inside the shot.
- Geometry/PASS must come from this script's real output or the real screenshots; missing
  measurements are written as NOT_MEASURED, never estimated or carried over.

Expected dark-theme values come from the existing Palette.cs / Tokens.cs (no invented colors).
Run from the repository root:  python tools/measure_tab_spec_31.py
"""

import os
from collections import Counter
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART_DIR = os.path.join(ROOT, "artifacts", "tab-spec-31")
DETAIL = os.path.join(ART_DIR, "tab-spec.detail.txt")

TAB_HOVER = "#232528"
ALPHA_SOLID = 200
COLOR_TOL = 6
SIZE_TOL = 1.0
MIN_BAND_PIXELS = 60


def parse_hex(value):
    value = value.lstrip("#")
    return tuple(int(value[i:i + 2], 16) for i in (0, 2, 4))


def distance(a, b):
    return max(abs(a[i] - b[i]) for i in range(3))


def parse_detail():
    tokens = {}
    records = {}
    if not os.path.exists(DETAIL):
        return tokens, records
    with open(DETAIL, encoding="utf-8-sig") as f:
        for raw in f:
            line = raw.strip()
            if not line:
                continue
            kv = dict(pair.split("=", 1) for pair in line.split() if "=" in pair)
            if "state" not in kv:
                tokens.update(kv)
                continue
            records[kv["state"]] = kv
    return tokens, records


def load(path):
    im = Image.open(path).convert("RGBA")
    width, height = im.size
    px = im.load()
    host_counter = Counter()
    for y in range(height):
        for x in range(width):
            r, g, b, a = px[x, y]
            if a >= ALPHA_SOLID:
                host_counter[(r, g, b)] += 1
    host_bg = host_counter.most_common(1)[0][0] if host_counter else None
    return im, px, width, height, host_bg


def color_bbox(px, width, height, expected_bg):
    """Bbox of pixels painted with the expected state color; None when absent."""
    target = parse_hex(expected_bg)
    xs, ys = [], []
    matched = 0
    for y in range(height):
        for x in range(width):
            if distance(px[x, y][:3], target) <= COLOR_TOL and px[x, y][3] >= ALPHA_SOLID:
                xs.append(x)
                ys.append(y)
                matched += 1
    if not xs or matched < MIN_BAND_PIXELS:
        return None
    return min(ys), max(ys), min(xs), max(xs)


def ink_bbox(px, width, height, host_bg):
    xs, ys = [], []
    for y in range(height):
        for x in range(width):
            r, g, b, a = px[x, y]
            if a < ALPHA_SOLID:
                continue
            if host_bg is not None and distance((r, g, b), host_bg) <= COLOR_TOL:
                continue
            xs.append(x)
            ys.append(y)
    if not xs:
        return None
    return min(xs), min(ys), max(xs) + 1, max(ys) + 1


def as_float(record, key, default=0.0):
    try:
        return float(record.get(key, default))
    except (TypeError, ValueError):
        return default


def main():
    tokens, records = parse_detail()
    lines = [
        "DataSurf tab close-hit-area / overflow dropdown measurements (#31)",
        "Source: real offscreen RenderTargetBitmap PNGs in this directory plus",
        "tab-spec.detail.txt (real Measure/Arrange Bounds).",
        "Theme: dark. Colors mapped to existing Palette brushes; no invented colors.",
        "",
        "tokenTabHeight={} tokenTabCloseHotSize={} tokenTabCloseIconSize={} tokenTabMaxWidth={}".format(
            tokens.get("tokenTabHeight", "?"), tokens.get("tokenTabCloseHotSize", "?"),
            tokens.get("tokenTabCloseIconSize", "?"), tokens.get("tokenTabMaxWidth", "?")),
        "",
    ]

    failures = []

    # 常态页签条：行高来自 detail Bounds。
    normal = records.get("strip-normal", {})
    normal_png = normal.get("png", "strip-normal.png")
    normal_path = os.path.join(ART_DIR, normal_png)
    row_height = as_float(normal, "rowHeight")
    if os.path.exists(normal_path):
        _, _, w, h, _ = load(normal_path)
        row_ok = abs(row_height - as_float(tokens, "tokenTabHeight", 28.0)) <= SIZE_TOL
        lines.append("state=strip-normal  source={}  shot={}x{}".format(normal_png, w, h))
        lines.append("  measured rowHeight={:.1f}px  verdict={}".format(row_height, "PASS" if row_ok else "FAIL"))
        if not row_ok:
            failures.append("strip-normal rowHeight")
    else:
        lines.append("state=strip-normal  MISSING {}".format(normal_png))
        failures.append("strip-normal missing")

    # 关闭钮悬停态：像素扫描 TabHover 色带得到热区边长；图标墨色框单独记录。
    hover = records.get("close-hover", {})
    hover_png = hover.get("png", "close-hover.png")
    hover_path = os.path.join(ART_DIR, hover_png)
    if os.path.exists(hover_path):
        _, px, w, h, host_bg = load(hover_path)
        band = color_bbox(px, w, h, TAB_HOVER)
        icon_w = as_float(hover, "closeIconW")
        icon_h = as_float(hover, "closeIconH")
        if band is None:
            hot_w = hot_h = None
            lines.append("state=close-hover  source={}  shot={}x{}".format(hover_png, w, h))
            lines.append("  close hot area: NOT_MEASURED (no TabHover state band in offscreen render)")
            failures.append("close-hover hot area not measured")
        else:
            top, bottom, left, right = band
            hot_w = right - left + 1
            hot_h = bottom - top + 1
            hot_ok = hot_w >= as_float(tokens, "tokenTabCloseHotSize", 16.0) - SIZE_TOL
            hot_ok = hot_ok and hot_h >= as_float(tokens, "tokenTabCloseHotSize", 16.0) - SIZE_TOL
            lines.append("state=close-hover  source={}  shot={}x{}".format(hover_png, w, h))
            lines.append("  measured close hot area: width_px={}  height_px={}".format(hot_w, hot_h))
            lines.append("  measured close icon ink: w={:.1f} h={:.1f} (icon 12px, not the hot area)".format(icon_w, icon_h))
            lines.append("  hot area verdict: {}".format("PASS" if hot_ok else "FAIL"))
            if not hot_ok:
                failures.append("close-hover hot area")
            icon_ok = abs(icon_w - as_float(tokens, "tokenTabCloseIconSize", 12.0)) <= SIZE_TOL
            icon_ok = icon_ok and abs(icon_h - as_float(tokens, "tokenTabCloseIconSize", 12.0)) <= SIZE_TOL
            if not icon_ok:
                failures.append("close-hover icon size")
    else:
        lines.append("state=close-hover  MISSING {}".format(hover_png))
        failures.append("close-hover missing")

    # 溢出页签条：隐藏页签数与下拉条目数必须一致。
    overflow = records.get("overflow-strip", {})
    hidden_count = int(as_float(overflow, "hiddenCount"))
    flyout_count = int(as_float(overflow, "flyoutItemCount"))
    count_ok = hidden_count > 0 and hidden_count == flyout_count
    lines.append("state=overflow-strip  hiddenCount={} flyoutItemCount={}  verdict={}".format(
        hidden_count, flyout_count, "PASS" if count_ok else "FAIL"))
    if not count_ok:
        failures.append("overflow-strip count")

    # 溢出下拉条目：项高来自 detail Arrange Bounds；PNG 墨色行确认条目带渲染在shot 内。
    item = records.get("overflow-item", {})
    item_png = item.get("png", "overflow-item.png")
    item_path = os.path.join(ART_DIR, item_png)
    item_height = as_float(item, "itemHeight")
    if os.path.exists(item_path):
        _, px, w, h, host_bg = load(item_path)
        ink = ink_bbox(px, w, h, host_bg)
        item_ok = abs(item_height - 24.0) <= SIZE_TOL
        lines.append("state=overflow-item  source={}  shot={}x{}".format(item_png, w, h))
        lines.append("  measured itemHeight={:.1f}px  verdict={}".format(item_height, "PASS" if item_ok else "FAIL"))
        if ink is None:
            lines.append("  ink bbox: no opaque glyph pixels in shot")
            failures.append("overflow-item ink")
        else:
            left, top, right, bottom = ink
            lines.append("  ink bbox: x {}-{} y {}-{} w={} h={}".format(
                left, right - 1, top, bottom - 1, right - left, bottom - top))
        if not item_ok:
            failures.append("overflow-item height")
    else:
        lines.append("state=overflow-item  MISSING {}".format(item_png))
        failures.append("overflow-item missing")

    # 长标题截断：maxWidth 与省略号。
    trunc = records.get("truncated-tab", {})
    max_width = as_float(trunc, "maxWidth")
    trimming = trunc.get("trimming", "")
    trunc_ok = abs(max_width - as_float(tokens, "tokenTabMaxWidth", 168.0)) <= SIZE_TOL
    trunc_ok = trunc_ok and trimming == "CharacterEllipsis"
    lines.append("state=truncated-tab  maxWidth={:.1f} trimming={}  verdict={}".format(
        max_width, trimming, "PASS" if trunc_ok else "FAIL"))
    if not trunc_ok:
        failures.append("truncated-tab")

    lines.append("")
    verdict = "PASS" if not failures else "FAIL (" + ", ".join(failures) + ")"
    lines.append("OVERALL=" + verdict)

    out = os.path.join(ART_DIR, "measurements.txt")
    with open(out, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

    print("\n".join(lines))
    print("\nWrote " + out)
    return 0 if not failures else 1


if __name__ == "__main__":
    raise SystemExit(main())
