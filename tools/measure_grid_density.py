"""Measure type-glyph header ink and density-tier row heights from the frames
captured by tools/capture-grid-density.ps1.

Inputs:  artifacts/grid-density/density-24|28|32|36.png (table-document grid),
         artifacts/grid-density/types-*.png (typed-column samples),
         artifacts/grid-density/capture.txt (capture method marker).
Outputs: measurements.txt (declared-vs-measured table + verdict),
         geometry.txt (raw bands, border lines, pitches, ink bboxes),
         crops/ (header strips saved next to the frames).

What is measured from the raster only (no layout math back-computed):
- Body row interior height: border-line to border-line band.
- Body row pitch: center-to-center distance of consecutive border lines.
- Body cell ink height: text ink band in the first data column.
- Header type-glyph ink bboxes: narrow faint clusters at the left of each
  column label. The 12 DIP glyph slot itself is not painted and is not
  reported as a measured pixel value.

Declared references (code, 100% zoom => 1 DIP = 1 px at 96 DPI):
- UiSettings.GridRowHeight tiers 24 / 28 / 32 / 36 DIP (SettingsWindow.GridExport.cs)
- ResultGridView.RowHeight default 28 DIP; CellFontSize 12 DIP
- ResultGridView.BaseTypeGlyphFontSize = 9 DIP; header glyph slot
  HeaderIconMetrics.IconBoxSize = 12 DIP

Run from repo root:  python tools/measure_grid_density.py
"""
import os
import re
import statistics

import numpy as np
from PIL import Image

BASE = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                    "artifacts", "grid-density")
BRIGHT = 100   # 亮色正文 / 表头标签文字
MUTED = 60     # 弱态类型字形 / 排序漏斗
TOL = 1.0

GRID_X0, GRID_X1 = 340, 999
BODY_X0, BODY_X1 = 360, 900

DECLARED = {
    "type_glyph_font_dip": 9.0,
    "type_glyph_slot_dip": 12.0,
    "cell_font_dip": 12.0,
}

# Per-frame expected columns and type glyphs (from capture.txt notes).
TYPE_FRAMES = {
    "types-event.png": [
        ("id", "bigint", "#"), ("customer_id", "bigint", "#"),
        ("kind", "text", "A"), ("payload", "jsonb", "{}"),
        ("at", "timestamptz", "◷"),
    ],
    "types-event-sql.png": [
        ("id", "bigint", "#"), ("kind", "text", "A"),
        ("at", "timestamptz", "◷"), ("payload", "jsonb", "{}"),
    ],
    "types-users.png": [
        ("id", "bigint", "#"), ("name", "text", "A"),
        ("email", "text", "A"), ("status", "text", "A"),
        ("is_active", "boolean", "◑"), ("created_at", "timestamptz", "◷"),
    ],
    "types-users-sql.png": [
        ("id", "bigint", "#"), ("name", "text", "A"),
        ("is_active", "boolean", "◑"), ("created_at", "timestamptz", "◷"),
    ],
}

DENSITY_TIERS = [24, 28, 32, 36]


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


def border_lines(rgb, x0, x1, y0, y1, frac=0.85):
    body = rgb[y0:y1, x0:x1]
    mask = ((np.abs(body[:, :, 0].astype(int) - 47) <= 4)
            & (np.abs(body[:, :, 1].astype(int) - 49) <= 4)
            & (np.abs(body[:, :, 2].astype(int) - 54) <= 4))
    fraction = mask.mean(axis=1)
    rows = [y0 + i for i, f in enumerate(fraction) if f > frac]
    groups = []
    for y in rows:
        if groups and y - groups[-1][-1] <= 1:
            groups[-1].append(y)
        else:
            groups.append([y])
    return [round(sum(g) / len(g), 1) for g in groups]


def cluster_boxes(band, x_offset, y_offset, threshold, min_w=2, max_w=999):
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


def select_body_lines(lines):
    """Keep the consecutive repeated row band: two consecutive gaps in
    [20, 40] px. Toolbar / filter separators and the header row have other
    gaps and are dropped."""
    if len(lines) < 3:
        return lines
    for i in range(len(lines) - 2):
        g1 = lines[i + 1] - lines[i]
        g2 = lines[i + 2] - lines[i + 1]
        if 20 <= g1 <= 40 and 20 <= g2 <= 40:
            return lines[i:]
    return lines


def measure_density(frame, declared_tier):
    path = os.path.join(BASE, frame)
    im = Image.open(path).convert("RGB")
    rgb = np.array(im)
    gray = np.array(im.convert("L"))
    w, h = im.size

    lines = border_lines(rgb, BODY_X0, BODY_X1, 160, 700)
    body_lines = select_body_lines([y for y in lines if y >= 150])
    interiors = [round(body_lines[i + 1] - body_lines[i] - 1, 1)
                 for i in range(len(body_lines) - 1)]
    pitches = [round(body_lines[i + 1] - body_lines[i], 1)
               for i in range(len(body_lines) - 1)]
    interior = median(interiors)
    pitch = median(pitches)

    # Cell ink height in the first data column across body rows.
    cell_ink = []
    if body_lines:
        for i in range(len(body_lines) - 1):
            y0 = int(body_lines[i]) + 1
            y1 = int(body_lines[i + 1])
            col = gray[y0:y1, 365:560]
            rows = [r for r in range(col.shape[0]) if (col[r] > BRIGHT).sum() >= 1]
            if rows:
                cell_ink.append(rows[-1] - rows[0] + 1)
    cell_ink_h = median(cell_ink)

    return {
        "frame": frame, "size": f"{w}x{h}", "declared": declared_tier,
        "border_lines": body_lines, "interiors": interiors, "pitches": pitches,
        "interior": interior, "pitch": pitch, "cell_ink_h": cell_ink_h,
    }


def measure_type(frame):
    path = os.path.join(BASE, frame)
    im = Image.open(path).convert("RGB")
    rgb = np.array(im)
    gray = np.array(im.convert("L"))
    w, h = im.size

    lines = border_lines(rgb, BODY_X0, BODY_X1, 120, 820)
    body_lines = select_body_lines([y for y in lines if y >= 150])
    if not body_lines:
        return {"frame": frame, "error": "no body border found"}
    header_bottom = int(body_lines[0])
    header_top = max(120, header_bottom - 28)
    hdr = gray[header_top:header_bottom, GRID_X0:GRID_X1]

    label_boxes = cluster_boxes(hdr, GRID_X0, header_top, BRIGHT, min_w=6)
    glyph_all = cluster_boxes(hdr, GRID_X0, header_top, MUTED, min_w=3, max_w=8)
    label_ranges = [(b[0], b[1]) for b in label_boxes]

    def overlaps_label(box):
        return any(not (box[1] < a or box[0] > b) for a, b in label_ranges)

    glyph_boxes = [b for b in glyph_all if not overlaps_label(b)]
    label_text = [b for b in label_boxes if b[4] >= 6]

    return {
        "frame": frame, "size": f"{w}x{h}",
        "header_band": (header_top, header_bottom),
        "glyph_boxes": glyph_boxes,
        "label_boxes": label_text,
        "glyph_w": median([b[4] for b in glyph_boxes]),
        "glyph_h": median([b[5] for b in glyph_boxes]),
        "label_h": median([b[5] for b in label_text]),
        "expected": TYPE_FRAMES[frame],
    }


def verdict(measured, declared):
    if measured is None:
        return "未采集"
    if abs(measured - declared) <= TOL:
        return "一致"
    return "差异登记"


def main():
    capture_marker = "unknown"
    capture_reason = ""
    cap_path = os.path.join(BASE, "capture.txt")
    if os.path.exists(cap_path):
        for line in open(cap_path, encoding="utf-8"):
            m = re.match(r"capture=(\S+)", line.strip())
            if m:
                capture_marker = m.group(1)
            if line.strip().startswith("reason="):
                capture_reason = line.strip()

    density = []
    for tier in DENSITY_TIERS:
        frame = f"density-{tier}.png"
        if os.path.exists(os.path.join(BASE, frame)):
            density.append(measure_density(frame, tier))

    types = []
    for frame in TYPE_FRAMES:
        if os.path.exists(os.path.join(BASE, frame)):
            types.append(measure_type(frame))

    crop_dir = os.path.join(BASE, "crops")
    os.makedirs(crop_dir, exist_ok=True)
    for t in types:
        if "header_band" in t:
            im = Image.open(os.path.join(BASE, t["frame"])).convert("RGB")
            y0, y1 = t["header_band"]
            im.crop((GRID_X0, y0, 999, y1 + 1)).save(
                os.path.join(crop_dir, t["frame"].replace(".png", "-header.png")))

    lines = []
    lines.append("# 网格类型图标 + 密度档量测（债台账 B11 续批）")
    lines.append("")
    lines.append(f"- 采集方式：{capture_marker}；100% 缩放，96 DPI 下 1 DIP = 1 px。")
    if capture_reason:
        lines.append(f"- {capture_reason}")
    lines.append("- 实测值全部来自栅格墨带 / 边界线；声明值取自代码常量，不填成实测。")
    lines.append("")

    lines.append("## 一、密度档行高（表 public.demo_order，5 列）")
    lines.append("")
    lines.append("| 档位声明 (DIP) | 行内高实测 (px) | 行间距 pitch (px) | 行内高差 | 判定 | 单元格墨高 (px) |")
    lines.append("| --- | --- | --- | --- | --- | --- |")
    for d in density:
        diff = round(d["interior"] - d["declared"], 1) if d["interior"] is not None else "-"
        lines.append(
            f"| {d['declared']} | {d['interior']} | {d['pitch']} | {diff} | "
            f"{verdict(d['interior'], d['declared'])} | {d['cell_ink_h']} |")
    lines.append("")
    lines.append("行间距 pitch = 行内高 + 1 px 边框线；行内高逐档跟随设置值。")

    lines.append("")
    lines.append("## 二、表头类型图标（栅格墨框）")
    lines.append("")
    lines.append(f"- 声明：类型字形字号 {DECLARED['type_glyph_font_dip']:.0f} DIP，图标槽 "
                 f"{DECLARED['type_glyph_slot_dip']:.0f} DIP（槽未上漆，栅格不可见）。")
    lines.append("")
    lines.append("| 帧 | 期望列（类型 → 字形） | 候选字形簇数 | 字形墨框中位 宽×高 (px) | 表头标签墨高 (px) |")
    lines.append("| --- | --- | --- | --- | --- |")
    for t in types:
        if "error" in t:
            lines.append(f"| {t['frame']} | 未采到表头 | - | - | - |")
            continue
        expect = "、".join(f"{c} {ty} {g}" for c, ty, g in t["expected"])
        glyph_wh = (f"{t['glyph_w']}×{t['glyph_h']}" if t["glyph_w"] is not None else "未采集")
        lines.append(f"| {t['frame']} | {expect} | {len(t['glyph_boxes'])} | {glyph_wh} | {t['label_h']} |")

    lines.append("")
    lines.append("## 三、未闭环项")
    lines.append("- DG 2026.3 网格绝对像素（行高 / 表头 / 图标槽外部对照）本批未取到，"
                 "留作外部对照缺口，不反推代码值。")
    lines.append("- bytea ▣ 字形本批样本表未纳入；映射口径见 ResultGridView.Rendering.cs TypeGlyph。")

    geom = ["# geometry.txt — 原始量测坐标"]
    geom.append(f"capture={capture_marker}")
    for d in density:
        geom.append("")
        geom.append(f"[{d['frame']}] size={d['size']} declared={d['declared']}")
        geom.append(f"  border_lines(y)={d['border_lines']}")
        geom.append(f"  interiors={d['interiors']} median={d['interior']}")
        geom.append(f"  pitches={d['pitches']} median={d['pitch']}")
        geom.append(f"  cell_ink_h median={d['cell_ink_h']}")
    for t in types:
        geom.append("")
        geom.append(f"[{t['frame']}]")
        if "error" in t:
            geom.append(f"  error={t['error']}")
            continue
        geom.append(f"  header_band(y)={t['header_band']}")
        geom.append(f"  glyph_boxes(x0,x1,y0,y1,w,h)={t['glyph_boxes']}")
        geom.append(f"  label_boxes(x0,x1,y0,y1,w,h)={t['label_boxes']}")
        geom.append(f"  glyph median w={t['glyph_w']} h={t['glyph_h']}; label median h={t['label_h']}")

    with open(os.path.join(BASE, "measurements.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    with open(os.path.join(BASE, "geometry.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(geom) + "\n")

    print("\n".join(lines))
    print("\n--- geometry ---")
    print("\n".join(geom))


if __name__ == "__main__":
    main()
