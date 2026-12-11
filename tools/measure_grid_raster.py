"""Measure the grid raster matrix captured by tools/capture-grid-raster.ps1.

Inputs:  artifacts/grid-raster/{light-100,dark-100,dark-150,dark-200}.png
Outputs: measurements.txt (declared-vs-measured, px + base-100 DIP),
         geometry.txt (raw border lines, bands, ink bboxes, selected-row sample).

All pixel values are read off the raster only; no layout value is back-computed
to match a token. The host window renders offscreen at 96 DPI, so 1 render px
equals 1 Avalonia logical px; base-100 DIP = measured px / zoom factor.

Declared references (code, 100% zoom):
- ResultGridView.RowHeight = 28 DIP; BaseHeaderHeight = 26 DIP
- CellFontSize 12 DIP; BaseTypeGlyphFontSize 9 DIP; type glyph slot 12 DIP
- HeaderIconMetrics.IconBoxSize 12 DIP; IconGlyphFontSize 16 DIP
"""
import os
import re
import statistics
from collections import Counter

import numpy as np
from PIL import Image

BASE = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                    "artifacts", "grid-raster")

FRAMES = {
    "light-100.png": dict(theme="light", zoom=100, factor=1.0, header_bottom=178),
    "dark-100.png":   dict(theme="dark",  zoom=100, factor=1.0, header_bottom=178),
    "dark-150.png":   dict(theme="dark",  zoom=150, factor=1.5, header_bottom=191),
    "dark-200.png":   dict(theme="dark",  zoom=200, factor=2.0, header_bottom=204),
}

LINE_TARGET = {
    "dark":  ((47, 49, 54), 6),
    "light": ((220, 222, 226), 8),
}

GRID_X0, GRID_X1 = 380, 1300
BODY_X0, BODY_X1 = 420, 1200
Y0, Y1 = 150, 760

BRIGHT = 100
MUTED = 55
TOL_PX = 1.0


def bands_1d(profile, gap=3, min_count=1):
    groups = []
    for i, count in enumerate(profile):
        if count >= min_count:
            if groups and i - groups[-1][-1] <= gap:
                groups[-1].append(i)
            else:
                groups.append([i])
    return groups


def median(values):
    return round(statistics.median(values), 1) if values else None


def line_centers(rgb, theme, frac=0.55):
    target, tol = LINE_TARGET[theme]
    body = rgb[Y0:Y1, BODY_X0:BODY_X1]
    t = np.array(target)
    mask = (np.abs(body - t).max(axis=2) <= tol)
    fraction = mask.mean(axis=1)
    rows = [Y0 + i for i, f in enumerate(fraction) if f > frac]
    groups = []
    for y in rows:
        if groups and y - groups[-1][-1] <= 1:
            groups[-1].append(y)
        else:
            groups.append([y])
    return [round(sum(g) / len(g), 1) for g in groups]


def ink_band(gray, theme):
    # Dark theme: light ink on dark; light theme: dark ink on light.
    if theme == "light":
        return gray < 170
    return gray > BRIGHT


def cluster_boxes(ink, x_offset, y_offset, min_w=2, max_w=999):
    col_profile = ink.sum(axis=0)
    out = []
    for cluster in bands_1d(col_profile, 3, 1):
        cw = cluster[-1] - cluster[0] + 1
        if cw < min_w or cw > max_w:
            continue
        sub = ink[:, cluster[0]:cluster[-1] + 1]
        rows = [r for r in range(sub.shape[0]) if sub[r].sum() >= 1]
        if not rows:
            continue
        out.append((x_offset + cluster[0], x_offset + cluster[-1],
                     y_offset + rows[0], y_offset + rows[-1],
                     cw, rows[-1] - rows[0] + 1))
    return out


def mode_color(strip):
    cnt = Counter(map(tuple, strip.reshape(-1, 3)))
    return tuple(int(v) for v in cnt.most_common(1)[0][0])


def measure(frame, cfg):
    path = os.path.join(BASE, frame)
    im = Image.open(path).convert("RGB")
    rgb = np.array(im).astype(int)
    gray = np.array(im.convert("L"))
    w, h = im.size

    lines = line_centers(rgb, cfg["theme"])
    body_lines = []
    for i, y in enumerate(lines):
        if i + 2 < len(lines):
            g1 = lines[i + 1] - y
            g2 = lines[i + 2] - lines[i + 1]
            if 20 <= g1 <= 60 and 20 <= g2 <= 60:
                body_lines = lines[i:]
                break
    if not body_lines:
        body_lines = lines
    # Header/body separator can be missed on the light theme; prepend it so the
    # first body row (selected row 1) is sampled from the correct band.
    if body_lines and cfg["header_bottom"] < body_lines[0] - 1:
        body_lines = [float(cfg["header_bottom"])] + body_lines

    pitches = [round(body_lines[i + 1] - body_lines[i], 1)
               for i in range(len(body_lines) - 1)]
    pitch = median(pitches)
    interior = round(pitch - 1, 1) if pitch is not None else None

    hb = cfg["header_bottom"]
    hdr_gray = gray[160:hb, GRID_X0:GRID_X1]
    hdr_ink = ink_band(hdr_gray, cfg["theme"])
    label_boxes = cluster_boxes(hdr_ink, GRID_X0, 160, min_w=6)
    # Muted type glyphs are fainter than labels; split by local ink strength.
    glyph_all = cluster_boxes(hdr_ink, GRID_X0, 160, min_w=3, max_w=9)
    label_ranges = [(b[0], b[1]) for b in label_boxes]

    def overlaps(box):
        return any(not (box[1] < a or box[0] > b) for a, b in label_ranges)

    glyph_boxes = [b for b in glyph_all if not overlaps(b)]
    label_h = median([b[5] for b in label_boxes])

    # Selected-row background: mode color of the first body row strip.
    sel = None
    if len(body_lines) >= 2:
        y0, y1 = int(body_lines[0]) + 1, int(body_lines[1])
        sel = mode_color(rgb[y0:y1, BODY_X0:BODY_X1])

    # Body cell ink height: use row 3 onward (skip the selected first row).
    cell_ink = []
    if len(body_lines) >= 4:
        for i in range(2, len(body_lines) - 1):
            y0i = int(body_lines[i]) + 1
            y1i = int(body_lines[i + 1])
            col = gray[y0i:y1i, 430:620]
            col_ink = ink_band(col, cfg["theme"])
            rows = [r for r in range(col_ink.shape[0]) if col_ink[r].sum() >= 1]
            if rows:
                cell_ink.append(rows[-1] - rows[0] + 1)
    cell_ink_h = median(cell_ink)

    return {
        "frame": frame, "size": f"{w}x{h}", "theme": cfg["theme"], "zoom": cfg["zoom"],
        "factor": cfg["factor"], "body_lines": body_lines, "pitches": pitches,
        "pitch": pitch, "interior": interior, "header_bottom": hb,
        "glyph_boxes": glyph_boxes, "label_boxes": label_boxes, "label_h": label_h,
        "sel_bg": sel, "cell_ink_h": cell_ink_h,
        "glyph_w": median([b[4] for b in glyph_boxes]),
        "glyph_h": median([b[5] for b in glyph_boxes]),
    }


def dip(px, factor):
    return round(px / factor, 1) if px is not None else None


def main():
    capture_marker = "unknown"
    cap_path = os.path.join(BASE, "capture.txt")
    if os.path.exists(cap_path):
        for line in open(cap_path, encoding="utf-8"):
            m = re.match(r"capture=(\S+)", line.strip())
            if m:
                capture_marker = m.group(1)

    results = [measure(f, cfg) for f, cfg in FRAMES.items()]

    lines = []
    lines.append("# 结果网格栅格矩阵量测（P2-4 / P2-5）")
    lines.append("")
    lines.append(f"- 采集方式：{capture_marker}；宿主窗离屏 RTB，96 DPI，1 渲染 px = 1 逻辑 px。")
    lines.append("- base-100 DIP = 实测 px / 缩放系数（100→1.0，150→1.5，200→2.0）。")
    lines.append("- 实测值全部来自栅格边界线 / 墨带 / 墨框；声明值取自代码常量，不向 token 取值靠拢。")
    lines.append("")

    lines.append("## 一、行高与表头（px 实测 / base-100 DIP 实测）")
    lines.append("")
    lines.append("| 帧 | 主题 | 缩放 | 行内高 px | pitch px | 行内高 DIP | 声明行高 DIP | 表头底边线 y | 表头标签墨高 px | 单元格墨高 px | 选中行底色 RGB |")
    lines.append("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |")
    for r in results:
        lines.append(
            f"| {r['frame']} | {r['theme']} | {r['zoom']}% | {r['interior']} | {r['pitch']} | "
            f"{dip(r['interior'], r['factor'])} | 28 | {r['header_bottom']} | {r['label_h']} | "
            f"{r['cell_ink_h']} | {r['sel_bg']} |")

    lines.append("")
    lines.append("## 二、表头类型图标墨框（栅格外接矩形）")
    lines.append("")
    lines.append("- 声明：类型字形字号 9 DIP，图标槽 12 DIP（槽未上漆，栅格不可见）。")
    lines.append("- 注：150/200% 帧内细长簇含排序漏斗竖线，字形墨框以 100% 帧为准。")
    lines.append("")
    lines.append("| 帧 | 字形簇数 | 墨框中位 宽×高 (px) | base-DIP 宽×高 | 表头标签墨高 px |")
    lines.append("| --- | --- | --- | --- | --- |")
    for r in results:
        wh = f"{r['glyph_w']}×{r['glyph_h']}" if r["glyph_w"] is not None else "未采集"
        dipwh = (f"{dip(r['glyph_w'], r['factor'])}×{dip(r['glyph_h'], r['factor'])}"
                 if r["glyph_w"] is not None else "未采集")
        lines.append(f"| {r['frame']} | {len(r['glyph_boxes'])} | {wh} | {dipwh} | {r['label_h']} |")

    lines.append("")
    lines.append("## 三、对照声明（100% 基值）")
    lines.append("")
    lines.append("| 项 | 声明 DIP | 口径 |")
    lines.append("| --- | --- | --- |")
    lines.append("| 数据行高 | 28 | ResultGridView.RowHeight |")
    lines.append("| 表头高 | 26 | ResultGridView.BaseHeaderHeight |")
    lines.append("| 单元格字号 | 12 | ResultGridView.CellFontSize |")
    lines.append("| 类型字形字号 | 9 | ResultGridView.BaseTypeGlyphFontSize |")
    lines.append("| 类型图标槽 | 12 | HeaderIconMetrics.IconBoxSize（槽不上漆） |")

    lines.append("")
    lines.append("## 四、未采集 / 观察项")
    lines.append("")
    lines.append("- 类型药丸（类型标签 chip）在附件网格本体未渲染，宽高未取到。")
    lines.append("- 表头整段边框到边框的高度未做全自动边界线识别；表头条高按声明 26 DIP 对照，实测仅登记标签墨高。")
    lines.append("- 单元格水平内边距未在本批做稳定墨量测量，留待后续。")

    geom = ["# geometry.txt — 原始量测坐标", f"capture={capture_marker}"]
    for r in results:
        geom.append("")
        geom.append(f"[{r['frame']}] size={r['size']} theme={r['theme']} zoom={r['zoom']} factor={r['factor']}")
        geom.append(f"  body_lines(y)={r['body_lines']}")
        geom.append(f"  pitches={r['pitches']} median pitch={r['pitch']} interior={r['interior']}")
        geom.append(f"  header_bottom={r['header_bottom']} label_h={r['label_h']} cell_ink_h={r['cell_ink_h']}")
        geom.append(f"  selected_row_bg={r['sel_bg']}")
        geom.append(f"  glyph_boxes(x0,x1,y0,y1,w,h)={r['glyph_boxes']}")
        geom.append(f"  label_boxes(x0,x1,y0,y1,w,h)={r['label_boxes']}")

    with open(os.path.join(BASE, "measurements.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    with open(os.path.join(BASE, "geometry.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(geom) + "\n")

    print("\n".join(lines))
    print("\n--- geometry ---")
    print("\n".join(geom))


if __name__ == "__main__":
    main()
