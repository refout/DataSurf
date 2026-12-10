"""Measure the bytea `▣` header glyph ink box from the frames captured by
tools/capture-grid-bytea.ps1, alongside the # / A / ◷ glyphs in the same
header band.

Inputs:  artifacts/grid-bytea/bytea-table.png (table document grid),
         artifacts/grid-bytea/bytea-sql.png (SQL result grid),
         artifacts/grid-bytea/capture.txt (capture method marker).
Outputs: measurements.txt (declared-vs-measured table + verdict),
         geometry.txt (raw border lines, glyph / label ink bboxes),
         crops/ (header strips saved next to the frames).

What is measured from the raster only (no layout math back-computed):
- Header glyph ink bboxes: narrow faint clusters at the left of each column
  label. The 12 DIP glyph slot itself is not painted and is not reported as a
  measured pixel value.
- Header label ink height.

Declared references (code, 100% zoom => 1 DIP = 1 px at 96 DPI):
- ResultGridView.BaseTypeGlyphFontSize = 9 DIP; header glyph slot
  HeaderIconMetrics.IconBoxSize = 12 DIP (slot not painted).
- TypeGlyph mapping: bool -> ◑, date/time -> ◷, json -> {},
  int/numeric/decimal/real/double/serial -> #, bytea/blob -> ▣, else -> A
  (ResultGridView.Rendering.cs:22-53).

Prior five-glyph pooled ink boxes come from artifacts/grid-density/measurements.txt
(median w 5.0-6.0, h 5.5-7.0 px); they are quoted, not re-measured here.

Run from repo root:  python tools/measure_grid_bytea.py
"""
import os
import re
import statistics

import numpy as np
from PIL import Image

BASE = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                    "artifacts", "grid-bytea")
BRIGHT = 100   # 表头标签文字
MUTED = 38     # 弱态类型字形（含 ▣ 外框抗锯齿边；背景 31）
TOL = 1.0

GRID_X0, GRID_X1 = 340, 999
BODY_X0, BODY_X1 = 360, 900

DECLARED = {
    "type_glyph_font_dip": 9.0,
    "type_glyph_slot_dip": 12.0,
}

# Per-frame expected columns in left-to-right display order.
FRAMES = {
    "bytea-table.png": [
        ("id", "bigint", "#"),
        ("label", "text", "A"),
        ("payload", "bytea", "▣"),
        ("created_at", "timestamptz", "◷"),
    ],
    "bytea-sql.png": [
        ("id", "bigint", "#"),
        ("label", "text", "A"),
        ("payload", "bytea", "▣"),
        ("created_at", "timestamptz", "◷"),
    ],
}

# Prior pooled medians from artifacts/grid-density/measurements.txt.
PRIOR_POOLED = {"w": "5.0–6.0", "h": "5.5–7.0", "source": "grid-density"}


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


def measure_frame(frame):
    path = os.path.join(BASE, frame)
    im = Image.open(path).convert("RGB")
    rgb = np.array(im)
    gray = np.array(im.convert("L"))
    w, h = im.size

    lines = border_lines(rgb, BODY_X0, BODY_X1, 120, 820)
    body_lines = select_body_lines([y for y in lines if y >= 150])
    if not body_lines:
        return {"frame": frame, "error": "no body border found", "lines": lines}

    header_bottom = int(body_lines[0])
    header_top = max(120, header_bottom - 28)
    hdr = gray[header_top:header_bottom, GRID_X0:GRID_X1]

    label_boxes = cluster_boxes(hdr, GRID_X0, header_top, BRIGHT, min_w=6)
    glyph_all = cluster_boxes(hdr, GRID_X0, header_top, MUTED, min_w=3, max_w=10)
    label_ranges = [(b[0], b[1]) for b in label_boxes]

    def overlaps_label(box):
        return any(not (box[1] < a or box[0] > b) for a, b in label_ranges)

    # 类型字形墨框高 5–7px；标签文字竖笔高 10–13px，按高度剔除泄漏簇。
    glyph_boxes = [b for b in glyph_all if not overlaps_label(b) and b[5] <= 8]

    # Assign glyph clusters to expected columns in left-to-right order.
    expected = FRAMES[frame]
    assigned = []
    glyph_sorted = sorted(glyph_boxes, key=lambda b: b[0])
    for idx, (col, typ, glyph) in enumerate(expected):
        box = glyph_sorted[idx] if idx < len(glyph_sorted) else None
        label = next((b for b in sorted(label_boxes, key=lambda b: b[0])
                      if idx < len(sorted(label_boxes, key=lambda b: b[0]))), None)
        assigned.append({
            "column": col, "type": typ, "glyph": glyph, "box": box,
        })

    return {
        "frame": frame, "size": f"{w}x{h}",
        "header_band": (header_top, header_bottom),
        "body_lines": body_lines,
        "glyph_boxes": glyph_boxes,
        "label_boxes": label_boxes,
        "assigned": assigned,
    }


def glyph_wh(box):
    if box is None:
        return None, None
    return box[4], box[5]


def main():
    capture_marker = "unknown"
    capture_reason = ""
    cap_path = os.path.join(BASE, "capture.txt")
    ddl = query = cleanup = ""
    if os.path.exists(cap_path):
        for line in open(cap_path, encoding="utf-8"):
            s = line.strip()
            m = re.match(r"capture=(\S+)", s)
            if m:
                capture_marker = m.group(1)
            if s.startswith("reason="):
                capture_reason = s
            if s.startswith("ddl="):
                ddl = s[4:]
            if s.startswith("query="):
                query = s[6:]
            if s.startswith("cleanup="):
                cleanup = s[8:]

    results = []
    for frame in FRAMES:
        if os.path.exists(os.path.join(BASE, frame)):
            results.append(measure_frame(frame))

    crop_dir = os.path.join(BASE, "crops")
    os.makedirs(crop_dir, exist_ok=True)
    for r in results:
        if "header_band" in r:
            im = Image.open(os.path.join(BASE, r["frame"])).convert("RGB")
            y0, y1 = r["header_band"]
            im.crop((GRID_X0, y0, 999, y1 + 1)).save(
                os.path.join(crop_dir, r["frame"].replace(".png", "-header.png")))

    # Pooled ▣ ink boxes across frames.
    bytea_w, bytea_h = [], []
    for r in results:
        if "assigned" not in r:
            continue
        for a in r["assigned"]:
            if a["glyph"] == "▣" and a["box"] is not None:
                bytea_w.append(a["box"][4])
                bytea_h.append(a["box"][5])
    bytea_w_med = median(bytea_w)
    bytea_h_med = median(bytea_h)

    lines = []
    lines.append("# 网格 bytea ▣ 类型图标量测（债台账 B11 收尾批）")
    lines.append("")
    lines.append(f"- 采集方式：{capture_marker}；100% 缩放，96 DPI 下 1 DIP = 1 px。")
    if capture_reason:
        lines.append(f"- {capture_reason}")
    lines.append("- 实测值全部来自栅格墨带 / 边界线；声明值取自代码常量，不填成实测。")
    lines.append("")
    lines.append("## 一、样本表与查询（PG `datasurf_probe`）")
    lines.append("")
    lines.append(f"- DDL：`{ddl}`")
    lines.append(f"- 查询：`{query}`")
    lines.append(f"- 清理：{cleanup}")
    lines.append("")

    lines.append("## 二、表头类型字形墨框（本批两帧）")
    lines.append("")
    lines.append(f"- 声明：类型字形字号 {DECLARED['type_glyph_font_dip']:.0f} DIP，图标槽 "
                 f"{DECLARED['type_glyph_slot_dip']:.0f} DIP（槽未上漆，栅格不可见）。")
    lines.append("")
    lines.append("| 帧 | 列 | 类型 | 字形 | 字形墨框 宽×高 (px) | 备注 |")
    lines.append("| --- | --- | --- | --- | --- | --- |")
    for r in results:
        if "error" in r:
            lines.append(f"| {r['frame']} | 未采到表头 | - | - | - | - |")
            continue
        for a in r["assigned"]:
            gw, gh = glyph_wh(a["box"])
            wh = f"{gw}×{gh}" if gw is not None else "未采集"
            lines.append(f"| {r['frame']} | {a['column']} | {a['type']} | "
                         f"{a['glyph']} | {wh} | 墨框为笔画墨色范围，不等同字号 em |")
    lines.append("")
    lines.append(f"- bytea `▣` 字形墨框中位：宽 {bytea_w_med}、高 {bytea_h_med} px"
                 f"（{len(bytea_w)} 个样本簇）。")
    lines.append(f"- 既有五类字形（# / A / {{}} / ◷ / ◑）池化墨框中位宽 {PRIOR_POOLED['w']}、"
                 f"高 {PRIOR_POOLED['h']} px（出处 `artifacts/grid-density/measurements.txt`，本批未重测）。")
    lines.append("")
    lines.append("## 三、未闭环项")
    lines.append("- DG 2026.3 网格绝对像素（行高 / 表头 / 图标槽外部对照）：外部不具备 DataGrip "
                 "2026.3 环境，本批未取到，不反推代码值，定格为外部对照缺口。")

    geom = ["# geometry.txt — 原始量测坐标"]
    geom.append(f"capture={capture_marker}")
    for r in results:
        geom.append("")
        geom.append(f"[{r['frame']}]")
        if "error" in r:
            geom.append(f"  error={r['error']} lines={r['lines']}")
            continue
        geom.append(f"  size={r['size']} body_lines(y)={r['body_lines']}")
        geom.append(f"  header_band(y)={r['header_band']}")
        geom.append(f"  glyph_boxes(x0,x1,y0,y1,w,h)={r['glyph_boxes']}")
        geom.append(f"  label_boxes(x0,x1,y0,y1,w,h)={r['label_boxes']}")
        for a in r["assigned"]:
            geom.append(f"  assign col={a['column']} type={a['type']} glyph={a['glyph']} box={a['box']}")
    geom.append("")
    geom.append(f"bytea glyph median w={bytea_w_med} h={bytea_h_med}")

    with open(os.path.join(BASE, "measurements.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    with open(os.path.join(BASE, "geometry.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(geom) + "\n")

    print("\n".join(lines))
    print("\n--- geometry ---")
    print("\n".join(geom))


if __name__ == "__main__":
    main()
