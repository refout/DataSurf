"""Measure the 100% grid baseline frame captured by tools/capture-grid-baseline.ps1.

Inputs:  artifacts/grid-baseline/open-table-after.png (real DS_UI_SMOKE2 window
         frame; fallback open-table-edge.png if the after frame is missing).
Outputs: measurements.txt (declared-vs-measured table + verdict),
         geometry.txt (raw bands, centers, pitches, ink bboxes),
         crops/ (grid, header, row strips) saved next to the frame.

What is measured from the raster (no layout math back-computed):
- Body data-row pitch: median center-to-center distance of consecutive row
  text bands in the label column.
- Body row interior height: border-line to border-line row band height.
- Header glyph ink bboxes (idle sort/filter glyphs are muted, measured at a
  lower brightness threshold); the 12 DIP click slot itself is not painted.
- Header label / body cell / row-number glyph ink extents.

Declared references (code, 100% zoom => 1 DIP = 1 px at 96 DPI):
- ResultGridView.RowHeight = 28 DIP (ResultGridView.cs:51)
- ResultGridView.BaseHeaderHeight = 26 DIP (ResultGridView.cs:56)
- HeaderIconMetrics.IconBoxSize = 12, IconGlyphFontSize = 16,
  HeaderLabelFontSize = 13 (HeaderIconMetrics.cs:13,16,22)
- ResultGridView.CellFontSize = 12 (ResultGridView.cs:53)

Run from repo root:  python tools/measure_grid_baseline.py
"""
import os
import statistics

import numpy as np
from PIL import Image

BASE = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                    "artifacts", "grid-baseline")
BRIGHT = 100   # 亮色正文/表头文字
MUTED = 60     # 弱态（低不透明度）排序/漏斗字形
TOL = 1.0

# Grid observation window in the 1000x900 frame (row-number column starts ~x340).
GRID_X0, GRID_X1 = 340, 999
BODY_Y0, BODY_Y1 = 179, 300
LABEL_X0, LABEL_X1 = 455, 620
HDR_Y0, HDR_Y1 = 146, 178

DECLARED = {
    "row_height_dip": 28.0,
    "header_height_dip": 26.0,
    "icon_slot_dip": 12.0,
    "icon_glyph_font_dip": 16.0,
    "header_label_font_dip": 13.0,
    "cell_font_dip": 12.0,
}


def bands_1d(profile, gap=2, min_count=1):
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


def cluster_boxes(band, x_offset, y_offset, threshold, min_w=2, max_w=999):
    """Return ink bboxes (x0,x1,y0,y1,w,h) for bright column clusters in band."""
    col_profile = (band > threshold).sum(axis=0)
    out = []
    for cluster in bands_1d(col_profile, 3, 1):
        cw = cluster[-1] - cluster[0] + 1
        if cw < min_w or cw > max_w:
            continue
        sub = band[:, cluster[0]:cluster[-1] + 1]
        rows = [r for r in range(sub.shape[0]) if (sub[r] > threshold).sum() >= 1]
        if not rows:
            continue
        out.append((x_offset + cluster[0], x_offset + cluster[-1],
                    y_offset + rows[0], y_offset + rows[-1],
                    cw, rows[-1] - rows[0] + 1))
    return out


def main():
    frame = "open-table-after.png"
    path = os.path.join(BASE, frame)
    if not os.path.exists(path):
        frame = "open-table-edge.png"
        path = os.path.join(BASE, frame)
    if not os.path.exists(path):
        raise SystemExit("grid baseline frame missing under artifacts/grid-baseline/")

    im = Image.open(path).convert("RGB")
    rgb = np.array(im)
    gray = np.array(im.convert("L"))
    w, h = im.size

    # --- body row bands: text ink in the label column ---------------------
    label_band = gray[BODY_Y0:BODY_Y1, LABEL_X0:LABEL_X1]
    profile = (label_band > BRIGHT).sum(axis=1)
    row_groups = bands_1d(profile, 2, 2)
    centers = [BODY_Y0 + sum(g) / len(g) for g in row_groups]
    pitches = [round(centers[i + 1] - centers[i], 1)
               for i in range(len(centers) - 1)]
    steady_pitches = [p for p in pitches if 18.0 <= p <= 48.0]
    row_pitch = median(steady_pitches)

    # Border lines across the grid body: rows that are mostly border color.
    body = rgb[BODY_Y0:BODY_Y1, GRID_X0:GRID_X1]
    border_mask = (np.abs(body[:, :, 0].astype(int) - 47) <= 4)
    border_frac = border_mask.mean(axis=1)
    border_rows = [BODY_Y0 + i for i, f in enumerate(border_frac) if f > 0.9]
    border_lines = []
    for y in border_rows:
        if not border_lines or y - border_lines[-1][-1] > 1:
            border_lines.append([y])
        else:
            border_lines[-1].append(y)
    border_centers = [round(sum(g) / len(g), 1) for g in border_lines]
    interiors = [round(border_centers[i + 1] - border_centers[i] - 1, 1)
                 for i in range(len(border_centers) - 1)]
    row_interior = median(interiors)

    # Body cell ink height: per-row local label text band height.
    cell_ink = []
    for group in row_groups:
        y0, y1 = group[0], group[-1]
        sub = label_band[y0:y1 + 1, :]
        rows = [r for r in range(sub.shape[0]) if (sub[r] > BRIGHT).sum() >= 1]
        if rows:
            cell_ink.append(rows[-1] - rows[0] + 1)
    cell_ink_h = median(cell_ink)

    # Row-number glyph ink (first narrow cluster in each body row).
    rownum_boxes = []
    rownum_w, rownum_h = [], []
    for group in row_groups:
        y0, y1 = group[0], group[-1]
        sub = gray[BODY_Y0 + y0:BODY_Y0 + y1 + 1, GRID_X0:LABEL_X0]
        boxes = cluster_boxes(sub, GRID_X0, BODY_Y0 + y0, BRIGHT)
        if boxes:
            rownum_boxes.append(boxes[0])
            rownum_w.append(boxes[0][4])
            rownum_h.append(boxes[0][5])

    # --- header band ------------------------------------------------------
    hdr = gray[HDR_Y0:HDR_Y1, GRID_X0:GRID_X1]
    # Label text clusters (bright).
    label_boxes = cluster_boxes(hdr, GRID_X0, HDR_Y0, BRIGHT)
    # Idle glyph clusters: muted threshold, narrow boxes, exclude label text.
    glyph_all = cluster_boxes(hdr, GRID_X0, HDR_Y0, MUTED, min_w=3, max_w=14)
    label_x_ranges = [(b[0], b[1]) for b in label_boxes]

    def overlaps_label(box):
        return any(not (box[1] < a or box[0] > b) for a, b in label_x_ranges)

    glyph_boxes = [b for b in glyph_all if not overlaps_label(b)]

    hdr_rows = [r for r in range(hdr.shape[0]) if hdr[r].sum() >= 1]
    hdr_label_ink_h = None
    label_text_boxes = [b for b in label_boxes if b[4] >= 6]
    if label_text_boxes:
        hdr_label_ink_h = median([b[5] for b in label_text_boxes])
    hdr_band_h = HDR_Y1 - HDR_Y0

    # --- crops ------------------------------------------------------------
    crop_dir = os.path.join(BASE, "crops")
    os.makedirs(crop_dir, exist_ok=True)
    im.crop((GRID_X0, 100, w, 300)).save(os.path.join(crop_dir, "grid-full.png"))
    im.crop((GRID_X0, HDR_Y0, w, HDR_Y1 + 1)).save(os.path.join(crop_dir, "header.png"))
    im.crop((GRID_X0, BODY_Y0, w, BODY_Y1)).save(os.path.join(crop_dir, "rows.png"))

    def verdict(measured, declared):
        if measured is None:
            return "未采集"
        if abs(measured - declared) <= TOL:
            return "一致"
        return "差异登记"

    glyph_w = median([b[4] for b in glyph_boxes])
    glyph_h = median([b[5] for b in glyph_boxes])

    lines = []
    lines.append("# 网格 100% 基线帧量测（债台账 B11）")
    lines.append("")
    lines.append(f"- 帧：{frame}（{w}x{h}，DS_UI_SMOKE2 open-table 后真实窗帧）")
    lines.append("- 探针库：见 capture.txt；100% 缩放，96 DPI 下 1 DIP = 1 px。")
    lines.append("- 下表实测值全部来自栅格墨带/边界；声明值取自代码常量，不填成实测。")
    lines.append("")
    lines.append("| 项 | 声明口径 (DIP) | 栅格实测 (px) | 偏差 | 判定 |")
    lines.append("| --- | --- | --- | --- | --- |")
    lines.append(
        f"| 数据行高（行间距 pitch） | {DECLARED['row_height_dip']:.0f} | "
        f"{row_pitch} | "
        f"{round(row_pitch - DECLARED['row_height_dip'], 1) if row_pitch else '-'} | "
        f"{verdict(row_pitch, DECLARED['row_height_dip'])} |")
    lines.append(
        f"| 数据行内高（边界到边界） | {DECLARED['row_height_dip']:.0f} | "
        f"{row_interior} | "
        f"{round(row_interior - DECLARED['row_height_dip'], 1) if row_interior else '-'} | "
        f"{verdict(row_interior, DECLARED['row_height_dip'])} |")
    lines.append(
        f"| 表头行高（观察带） | {DECLARED['header_height_dip']:.0f} | "
        f"{hdr_band_h}（含上下留白；DIP 回读 26.0 见既有 grid-geometry detail） | "
        f"{round(hdr_band_h - DECLARED['header_height_dip'], 1)} | 观察带口径，见 geometry.txt |")
    lines.append(
        f"| 表头列名字号墨高 | {DECLARED['header_label_font_dip']:.0f} | "
        f"{hdr_label_ink_h} | - | 墨高随字形，不按字号硬卡 |")
    lines.append(
        f"| 单元格字号墨高 | {DECLARED['cell_font_dip']:.0f} | "
        f"{cell_ink_h} | - | 墨高随字形，不按字号硬卡 |")
    lines.append(
        f"| 表头图标槽（点击热区） | {DECLARED['icon_slot_dip']:.0f} | "
        f"槽未上漆，栅格不可见 | - | 槽尺寸以 HeaderIconMetrics 为准 |")
    lines.append(
        f"| 表头图标字形墨框（宽×高） | 字形字号 {DECLARED['icon_glyph_font_dip']:.0f} | "
        f"{len(glyph_boxes)} 簇，中位 {glyph_w}×{glyph_h} | - | 见 geometry.txt 墨框清单 |")

    lines.append("")
    lines.append("## 说明")
    lines.append("- 探针表仅 id / label 两列，正文行内无类型图标；行内图标只观测到表头排序/筛选字形。")
    lines.append("- 表头/行高的 DIP 回读另见既有 grid-geometry detail（header 26.0 / row 28.0 / 行号栏 44.0），"
                 "本帧栅格量测用于补 100% 同框基线，不替代无头回读。")
    lines.append("- 正文类型图标、三档密度（24/28/32/36）行高不在本帧范围。")

    geom = []
    geom.append("# geometry.txt — 原始量测坐标")
    geom.append(f"frame={frame} size={w}x{h}")
    geom.append(f"row text centers (y): {[round(c, 1) for c in centers]}")
    geom.append(f"row pitches: {pitches} -> median {row_pitch}")
    geom.append(f"body border lines (y): {border_centers}")
    geom.append(f"row interiors: {interiors} -> median {row_interior}")
    geom.append(f"body cell ink heights: n={len(cell_ink)} median={cell_ink_h}")
    geom.append(f"row-number glyph boxes (x0,x1,y0,y1,w,h): {rownum_boxes}")
    geom.append(f"header band: y {HDR_Y0}..{HDR_Y1} = {hdr_band_h}px; label ink median h={hdr_label_ink_h}")
    geom.append(f"header label boxes: {label_boxes}")
    geom.append(f"header glyph boxes (x0,x1,y0,y1,w,h): {glyph_boxes}")

    with open(os.path.join(BASE, "measurements.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    with open(os.path.join(BASE, "geometry.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(geom) + "\n")

    print("\n".join(lines))
    print("\n--- geometry ---")
    print("\n".join(geom))


if __name__ == "__main__":
    main()
