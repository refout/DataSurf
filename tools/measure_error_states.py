"""Measure the error-state frames captured by tools/capture-error-states.ps1.

Inputs:  artifacts/error-states/{*.png, messages.txt}
Outputs: measurements.txt (error ink foreground ARGB, band background / border,
         icon ink bbox, ink height; px + base-100 DIP),
         geometry.txt (raw red-pixel clusters, sampled colors, coordinates).

All pixel values are read off the raster only; no layout value is back-computed
to match a token. The host window renders offscreen at 96 DPI, so 1 render px
equals 1 Avalonia logical px; base-100 DIP = measured px / zoom factor.

Declared references (Palette.cs):
- Error light  #C0392B (192, 57, 43); Error dark #DB5C5C (219, 92, 92)
- Surface light #FFFFFF; Surface dark #2B2D31
- Error text/label foreground uses the Error brush; the dialog has no dedicated
  filled error banner, so band background is sampled from the surrounding surface.
"""
import os
import re
import statistics
from collections import Counter

import numpy as np
from PIL import Image

BASE = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                    "artifacts", "error-states")

# name: group, theme, zoom, factor, sql
FRAMES = {
    "failure-light-100.png":   dict(group="dialog", theme="light", zoom=100, factor=1.0, sql=""),
    "failure-light-150.png":   dict(group="dialog", theme="light", zoom=150, factor=1.5, sql=""),
    "failure-light-200.png":    dict(group="dialog", theme="light", zoom=200, factor=2.0, sql=""),
    "failure-dark-150.png":     dict(group="dialog", theme="dark",  zoom=150, factor=1.5, sql=""),
    "failure-dark-200.png":     dict(group="dialog", theme="dark",  zoom=200, factor=2.0, sql=""),
    "grid-rel-light-100.png":   dict(group="grid", theme="light", zoom=100, factor=1.0, sql="select * from p26_no_such_table_xyz"),
    "grid-rel-dark-100.png":    dict(group="grid", theme="dark",  zoom=100, factor=1.0, sql="select * from p26_no_such_table_xyz"),
    "grid-type-light-100.png":  dict(group="grid", theme="light", zoom=100, factor=1.0, sql="select 'abc'::integer"),
    "grid-type-dark-100.png":   dict(group="grid", theme="dark",  zoom=100, factor=1.0, sql="select 'abc'::integer"),
    "editor-diag-light-100.png": dict(group="editor", theme="light", zoom=100, factor=1.0, sql="select * from p26_no_such_table_xyz"),
    "editor-diag-dark-100.png":  dict(group="editor", theme="dark",  zoom=100, factor=1.0, sql="select * from p26_no_such_table_xyz"),
    "failure-mysql-light-100.png":     dict(group="dialog", theme="light", zoom=100, factor=1.0, sql=""),
    "failure-mysql-dark-100.png":      dict(group="dialog", theme="dark",  zoom=100, factor=1.0, sql=""),
    "failure-sqlserver-light-100.png": dict(group="dialog", theme="light", zoom=100, factor=1.0, sql=""),
    "failure-sqlserver-dark-100.png":  dict(group="dialog", theme="dark",  zoom=100, factor=1.0, sql=""),
    "failure-sqlite-light-100.png":  dict(group="dialog", theme="light", zoom=100, factor=1.0, sql=""),
    "failure-sqlite-dark-100.png":   dict(group="dialog", theme="dark",  zoom=100, factor=1.0, sql=""),
    "failure-redis-light-100.png":    dict(group="dialog", theme="light", zoom=100, factor=1.0, sql=""),
    "failure-redis-dark-100.png":    dict(group="dialog", theme="dark",  zoom=100, factor=1.0, sql=""),
    "grid-rel-light-150.png":  dict(group="grid", theme="light", zoom=150, factor=1.5, sql="select * from p26_no_such_table_xyz"),
    "grid-rel-light-200.png":  dict(group="grid", theme="light", zoom=200, factor=2.0, sql="select * from p26_no_such_table_xyz"),
    "grid-type-light-150.png": dict(group="grid", theme="light", zoom=150, factor=1.5, sql="select 'abc'::integer"),
    "grid-type-light-200.png": dict(group="grid", theme="light", zoom=200, factor=2.0, sql="select 'abc'::integer"),
    "grid-rel-dark-150.png":   dict(group="grid", theme="dark",  zoom=150, factor=1.5, sql="select * from p26_no_such_table_xyz"),
    "grid-rel-dark-200.png":   dict(group="grid", theme="dark",  zoom=200, factor=2.0, sql="select * from p26_no_such_table_xyz"),
    "grid-type-dark-150.png":  dict(group="grid", theme="dark",  zoom=150, factor=1.5, sql="select 'abc'::integer"),
    "grid-type-dark-200.png":  dict(group="grid", theme="dark",  zoom=200, factor=2.0, sql="select 'abc'::integer"),
    "grid-rel-mysql-light-100.png":    dict(group="grid", theme="light", zoom=100, factor=1.0, sql="select * from p26_no_such_table_xyz"),
    "grid-rel-mysql-dark-100.png":     dict(group="grid", theme="dark",  zoom=100, factor=1.0, sql="select * from p26_no_such_table_xyz"),
    "grid-type-mysql-light-100.png":   dict(group="grid", theme="light", zoom=100, factor=1.0, sql="select * from p26_no_such_table_xyz where"),
    "grid-type-mysql-dark-100.png":  dict(group="grid", theme="dark",  zoom=100, factor=1.0, sql="select * from p26_no_such_table_xyz where"),
    "grid-rel-sqlserver-light-100.png": dict(group="grid", theme="light", zoom=100, factor=1.0, sql="select * from p26_no_such_table_xyz"),
    "grid-rel-sqlserver-dark-100.png": dict(group="grid", theme="dark",  zoom=100, factor=1.0, sql="select * from p26_no_such_table_xyz"),
    "grid-type-sqlserver-light-100.png": dict(group="grid", theme="light", zoom=100, factor=1.0, sql="select cast('abc' as int)"),
    "grid-type-sqlserver-dark-100.png": dict(group="grid", theme="dark",  zoom=100, factor=1.0, sql="select cast('abc' as int)"),
    "grid-rel-sqlite-light-100.png":   dict(group="grid", theme="light", zoom=100, factor=1.0, sql="select * from p26_no_such_table_xyz"),
    "grid-rel-sqlite-dark-100.png":    dict(group="grid", theme="dark",  zoom=100, factor=1.0, sql="select * from p26_no_such_table_xyz"),
}

ERROR_RGB = {
    "light": (192, 57, 43),
    "dark": (219, 92, 92),
}
SURFACE_RGB = {
    "light": (255, 255, 255),
    "dark": (43, 45, 49),
}
# 红墨像素判定：距离声明 Error 色（浅/深）足够近；橙黄语法高亮不算错误墨。
RED_TOLERANCE = 40


def _dist(a, b):
    return sum((int(x) - int(y)) ** 2 for x, y in zip(a, b)) ** 0.5


def red_mask(rgb, theme):
    target = ERROR_RGB[theme]
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    dist = np.sqrt((r - target[0]) ** 2 + (g - target[1]) ** 2 + (b - target[2]) ** 2)
    return dist <= RED_TOLERANCE


def clusters(rows, cols, x_off, y_off, min_w=1, max_w=999, gap=3):
    out = []
    if len(cols) == 0:
        return out
    col_profile = Counter(cols)
    clusters_x = []
    for x in sorted(col_profile):
        if clusters_x and x - clusters_x[-1][-1] <= gap:
            clusters_x[-1].append(x)
        else:
            clusters_x.append([x])
    for cx in clusters_x:
        x0, x1 = int(cx[0]), int(cx[-1])
        w = x1 - x0 + 1
        if w < min_w or w > max_w:
            continue
        sub = rows[(cols >= x0) & (cols <= x1)]
        if len(sub) == 0:
            continue
        y0, y1 = int(sub.min()), int(sub.max())
        out.append((x_off + x0, x_off + x1, y_off + y0, y_off + y1,
                    w, y1 - y0 + 1))
    return out


def merge_rows(boxes, x_gap=40, y_tol=6):
    """把同一行内被字形拆开的红墨簇按行带合并：纵向重叠、横向间隙 < x_gap 视为一行。"""
    if not boxes:
        return []
    boxes = sorted(boxes, key=lambda b: (b[2], b[0]))
    rows = []
    cur = list(boxes[0])
    for b in boxes[1:]:
        x0, x1, y0, y1, w, h = b
        same_row = y0 <= cur[3] + y_tol and cur[2] <= y1 + y_tol
        same_line = same_row and x0 - cur[1] <= x_gap
        if same_line:
            cur[0] = min(cur[0], x0)
            cur[1] = max(cur[1], x1)
            cur[2] = min(cur[2], y0)
            cur[3] = max(cur[3], y1)
            cur[4] = cur[1] - cur[0] + 1
            cur[5] = cur[3] - cur[2] + 1
        else:
            rows.append(tuple(cur))
            cur = list(b)
    rows.append(tuple(cur))
    return rows


def mode_color(strip):
    cnt = Counter(map(tuple, strip.reshape(-1, 3)))
    return tuple(int(v) for v in cnt.most_common(1)[0][0])


def sample(frame, cfg):
    path = os.path.join(BASE, frame)
    im = Image.open(path).convert("RGB")
    rgb = np.array(im).astype(int)
    h, w, _ = rgb.shape
    red = red_mask(rgb, cfg["theme"])
    rows, cols = np.where(red)

    fg = None
    if len(rows) > 0:
        fg = mode_color(rgb[red])

    # 背景：取帧内非红像素的众数色（对话框/主窗表面）。
    bg_mask = ~red
    bg = mode_color(rgb[bg_mask]) if bg_mask.any() else None

    boxes = merge_rows(clusters(rows, cols, 0, 0))
    # 主墨簇：面积最大的红墨簇（弹窗内联错误文案 / 状态条错误行 / 诊断气泡）。
    main = None
    if boxes:
        main = max(boxes, key=lambda b: b[4] * b[5])

    # 墨框整体外接矩形。
    overall = None
    if boxes:
        overall = (int(min(b[0] for b in boxes)), int(max(b[1] for b in boxes)),
                   int(min(b[2] for b in boxes)), int(max(b[3] for b in boxes)))

    # 状态条红点（grid 组）：底部 40px 内的红色簇。
    dot = None
    if cfg["group"] == "grid":
        bottom = red[max(0, h - 40):, :]
        br, bc = np.where(bottom)
        if len(br):
            dot = (int(bc.min()), int(bc.max()), h - 40 + int(br.min()), h - 40 + int(br.max()))

    return {
        "frame": frame, "size": f"{w}x{h}", "group": cfg["group"],
        "theme": cfg["theme"], "zoom": cfg["zoom"], "factor": cfg["factor"],
        "sql": cfg["sql"], "red_pixels": int(red.sum()),
        "fg": fg, "bg": bg, "boxes": boxes, "overall": overall, "main": main, "dot": dot,
    }


def dip(px, factor):
    return round(px / factor, 1) if px is not None else None


def read_messages():
    path = os.path.join(BASE, "messages.txt")
    if not os.path.exists(path):
        return {}
    out = {}
    current = None
    for line in open(path, encoding="utf-8"):
        line = line.rstrip("\n")
        m = re.match(r"^(\S+\.png)\s*$", line)
        if m:
            current = m.group(1)
            out[current] = []
        elif current and line.strip():
            out[current].append(line)
    return {k: "\n".join(v) for k, v in out.items()}


def main():
    messages = read_messages()
    results = [sample(f, c) for f, c in FRAMES.items()]

    lines = ["# 错误态帧量测（P2-6）", ""]
    cap_marker = "unknown"
    cap_path = os.path.join(BASE, "capture.txt")
    if os.path.exists(cap_path):
        for line in open(cap_path, encoding="utf-8"):
            m = re.match(r"capture=(\S+)", line.strip())
            if m:
                cap_marker = m.group(1)
    lines.append(f"- 采集方式：{cap_marker}；宿主窗离屏 RTB，96 DPI，1 渲染 px = 1 逻辑 px。")
    lines.append("- base-100 DIP = 实测 px / 缩放系数（100→1.0，150→1.5，200→2.0）。")
    lines.append("- 实测值全部来自栅格红墨像素 / 表面众数色；声明值取自 Palette，不向 token 取值靠拢。")
    lines.append("")

    lines.append("## 一、错误前景 / 背景色（ARGB 实测）")
    lines.append("")
    lines.append("| 帧 | 组 | 主题 | 缩放 | 错误前景 RGB(实测) | 声明 Error RGB | 表面背景 RGB(实测) | 红墨像素数 | 文案全文 |")
    lines.append("| --- | --- | --- | --- | --- | --- | --- | --- | --- |")
    for r in results:
        decl = ERROR_RGB[r["theme"]]
        msg = messages.get(r["frame"], "（未登记）").replace("\n", " / ")
        fg = r["fg"] if r["fg"] else "未检出"
        bg = r["bg"] if r["bg"] else "未检出"
        lines.append(
            f"| {r['frame']} | {r['group']} | {r['theme']} | {r['zoom']}% | {fg} | {decl} | {bg} | {r['red_pixels']} | {msg} |")

    lines.append("")
    lines.append("## 二、错误主墨簇墨框（px 实测 / base-DIP）")
    lines.append("")
    lines.append("- 主墨簇 = 面积最大的红墨连通簇：弹窗为内联错误文案行，网格为状态条错误行，编辑器为诊断气泡墨框。")
    lines.append("- 整帧外接矩形含侧边栏等偶发红色 UI 图标，原始坐标见 geometry.txt。")
    lines.append("")
    lines.append("| 帧 | 组 | 主墨簇 bbox (x0,x1,y0,y1) | 墨宽 px | 墨高 px | 墨高 DIP | 状态条红点 bbox |")
    lines.append("| --- | --- | --- | --- | --- | --- | --- |")
    for r in results:
        m = r["main"]
        if m:
            bbox = (m[0], m[1], m[2], m[3])
            w = m[4]
            h = m[5]
        else:
            bbox = w = h = None
        lines.append(
            f"| {r['frame']} | {r['group']} | {bbox} | {w} | {h} | {dip(h, r['factor'])} | {r['dot']} |")

    lines.append("")
    lines.append("## 三、对照声明（100% 基值）")
    lines.append("")
    lines.append("| 项 | 声明 | 口径 |")
    lines.append("| --- | --- | --- |")
    lines.append("| 错误前景（浅色） | #C0392B (192,57,43) | Palette.Error Light |")
    lines.append("| 错误前景（深色） | #DB5C5C (219,92,92) | Palette.Error Dark |")
    lines.append("| 错误横幅背景 | 产品代码无独立填充横幅；弹窗/主窗表面色 | 观察项，见 docs/p26-error-states.md |")

    lines.append("")
    lines.append("## 四、未采集 / 观察项")
    lines.append("")
    lines.append("- 错误带边框色：当前 UI 无独立错误横幅，未检出边框描边。")
    lines.append("- 错误提示图标（感叹号）墨框：弹窗/状态条是否绘制独立图标需字段级回读复核。")
    lines.append("- 错误文案与正常正文的字号差：本批栅格未做字号 em 回读，仅登记墨高。")

    with open(os.path.join(BASE, "measurements.txt"), "w", encoding="utf-8", newline="") as f:
        f.write("\r\n".join(lines) + "\r\n")

    geom = ["# geometry.txt — 原始量测坐标", f"capture={cap_marker}"]
    for r in results:
        geom.append("")
        geom.append(f"[{r['frame']}] size={r['size']} group={r['group']} theme={r['theme']} zoom={r['zoom']} factor={r['factor']}")
        geom.append(f"  sql={r['sql']}")
        geom.append(f"  red_pixels={r['red_pixels']} fg={r['fg']} bg={r['bg']}")
        geom.append(f"  overall={r['overall']} main={r['main']} dot={r['dot']}")
        geom.append(f"  boxes(x0,x1,y0,y1,w,h)={r['boxes']}")
    with open(os.path.join(BASE, "geometry.txt"), "w", encoding="utf-8", newline="") as f:
        f.write("\r\n".join(geom) + "\r\n")

    print("\n".join(lines))
    print("\n--- geometry ---")
    print("\n".join(geom))


if __name__ == "__main__":
    main()
