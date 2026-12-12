"""P2-7 token 与设计值冲突裁定量测（BlockGap / ToolbarRowHeight）。

证据分层（与既有自检口径一致，不把声明值当像素结果）：
- 几何回读：既有无头自检产物（``artifacts/spacing-33/spacing33.detail.txt``、
  ``artifacts/toolbar-32/measure.json``），由 Measure/Arrange Bounds 实测，
  非栅格像素；数值与无头断言互锁。
- 栅格探测：对仓内已入库真实窗帧尝试量工具条整行高 / 卡片块间距。
  背景与相邻区融合、上下边界不可稳定自动判定的帧记 ``NOT_MEASURED``，
  不伪造像素值；缺帧需求写入输出报告的未解冲突段。

输出：``artifacts/token-conflicts/measurements.txt``。

Run from repo root:  python tools/measure_token_conflicts.py
"""
import glob
import json
import os
import statistics

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART = os.path.join(ROOT, "artifacts")
OUT = os.path.join(ART, "token-conflicts")

BG = np.array([25, 26, 28])
SA = np.array([30, 31, 35])
TOL = 5

# 真实主窗 / 表数据页帧（工具条整行高候选）。
TOOLBAR_FRAMES = [
    os.path.join("grid-baseline", "open-table-after.png"),
    os.path.join("renderbands", "main-window.png"),
    os.path.join("ui-shell-final.png"),
    os.path.join("zoom-125", "main-window-125.png"),
    os.path.join("connect-dialog-parity", "main-window-1440x900.png"),
]

# 设置页帧（卡片块间距候选）。
SETTINGS_GLOBS = [
    os.path.join("ui-settings", "*-100.png"),
    os.path.join("settings-full", "*.png"),
]


def _abs_path(rel):
    return os.path.join(ART, rel)


def _dominant(region, color):
    return np.all(np.abs(region.astype(int) - color) <= TOL, axis=2).mean(axis=1)


def raster_toolbar():
    """尝试在真实帧定位工具条承载条；返回 (samples, notes)。

    承载条背景需在该行占比 >0.85，且上下各有一行可辨过渡；不满足则不计入样本。
    """
    samples = []
    notes = []
    for rel in TOOLBAR_FRAMES:
        path = _abs_path(rel)
        if not os.path.exists(path):
            notes.append(f"缺帧：{rel}")
            continue
        im = Image.open(path).convert("RGB")
        a = np.array(im)
        h, w, _ = a.shape
        region = a[:, max(80, w // 6): w - max(80, w // 6)]
        bg_frac = _dominant(region, BG)
        sa_frac = _dominant(region, SA)
        # 承载条为 BG 或 SA 主导的连续纵向带；取顶部首个连续带（标题栏之下）。
        dom = np.maximum(bg_frac, sa_frac)
        rows = [y for y in range(h) if dom[y] > 0.85]
        bands = []
        for y in rows:
            if bands and y - bands[-1][-1] <= 1:
                bands[-1].append(y)
            else:
                bands.append([y])
        bands = [b for b in bands if len(b) >= 8]
        if len(bands) >= 1:
            top, bottom = bands[0][0], bands[0][-1]
            height = bottom - top + 1
            # 工具条整行高候选：落在 28–36 区间才计入；否则视为标题/页签条。
            if 28 <= height <= 36:
                samples.append((rel, height, top, bottom))
            else:
                notes.append(f"{rel}：顶部连续带 {top}..{bottom}={height}px，不在工具条行高区间，未计入")
        else:
            notes.append(f"{rel}：背景融合，未检测到可辨承载条边界")
    return samples, notes


def raster_block_gap():
    """量设置页相邻卡片之间的 BG 间隙；返回 (samples, notes)。"""
    files = []
    for g in SETTINGS_GLOBS:
        files.extend(glob.glob(os.path.join(ART, g)))
    samples = []
    notes = []
    for path in sorted(files):
        rel = os.path.relpath(path, ART)
        im = Image.open(path).convert("RGB")
        a = np.array(im)
        h, w, _ = a.shape
        region = a[:, max(260, w // 2): w - 5]
        sa_frac = _dominant(region, SA)
        cards = [y for y in range(h) if sa_frac[y] > 0.6]
        groups = []
        for y in cards:
            if groups and y - groups[-1][-1] <= 2:
                groups[-1].append(y)
            else:
                groups.append([y])
        gaps = []
        for g0, g1 in zip(groups, groups[1:]):
            gap = g1[0] - g0[-1] - 1
            if 8 <= gap <= 30:
                gaps.append(gap)
        if gaps:
            samples.append((rel, statistics.median(gaps), len(gaps)))
        else:
            notes.append(f"{rel}：卡片间隔不可辨或超出常见区间")
    return samples, notes


def geo_block_gap():
    """读 spacing-33 自检底板 block-24 几何回读。"""
    p = os.path.join(ART, "spacing-33", "spacing33.detail.txt")
    if not os.path.exists(p):
        return None
    for line in open(p, encoding="utf-8"):
        if "block-24" in line:
            parts = dict(kv.split("=") for kv in line.strip().split() if "=" in kv)
            return {"declared": float(parts["declared"]), "measured": float(parts["measuredGap"])}
    return None


def geo_toolbar():
    """读 toolbar-32 自检几何回读。"""
    p = os.path.join(ART, "toolbar-32", "measure.json")
    if not os.path.exists(p):
        return None
    data = json.load(open(p, encoding="utf-8"))
    shell = data.get("shell", {})
    table = data.get("table", {})
    return {
        "barHeight": shell.get("barHeight"),
        "chipHeight": shell.get("chipHeight"),
        "marginTop": shell.get("marginTop"),
        "marginBottom": shell.get("marginBottom"),
        "centerDiff": shell.get("centerDiff"),
        "tableRowHeight": table.get("rowHeight"),
    }


def main():
    os.makedirs(OUT, exist_ok=True)
    block = geo_block_gap()
    toolbar = geo_toolbar()
    tb_samples, tb_notes = raster_toolbar()
    bg_samples, bg_notes = raster_block_gap()

    lines = []
    lines.append("# P2-7 token 与设计值冲突裁定量测")
    lines.append("")
    lines.append("口径：几何回读来自无头自检 Measure/Arrange Bounds（非栅格像素）；")
    lines.append("栅格探测仅在真实窗帧边界可辨时计入，量不到记 NOT_MEASURED，不伪造像素值。")
    lines.append("")

    # --- BlockGap -------------------------------------------------------
    lines.append("## 1. BlockGap（页面级大区块间距）")
    lines.append("")
    if block:
        lines.append(f"- 几何回读：declared={block['declared']:.0f}，measuredGap={block['measured']:.1f}（`artifacts/spacing-33/spacing33.detail.txt` block-24）。")
    else:
        lines.append("- 几何回读：spacing-33 detail 缺失。")
    raster_gaps = [s[1] for s in bg_samples]
    if raster_gaps:
        lines.append(f"- 栅格探测：设置页 {len(bg_samples)} 帧，卡片间隔中位 {statistics.median(raster_gaps)}px（样本：{', '.join(f'{os.path.basename(s[0])}={s[1]}' for s in bg_samples)}）。")
        lines.append("- 注：该间隔落在 SectionGap=16 量级；现有真实页面布局尚未消费 BlockGap=24，未观测到 24 的大区块间隔。")
    else:
        lines.append("- 栅格探测：NOT_MEASURED（设置页卡片间隔不可辨）。")
    lines.append("")

    # --- ToolbarRowHeight ------------------------------------------------
    lines.append("## 2. ToolbarRowHeight（编辑器 / 表数据页工具条整行高）")
    lines.append("")
    if toolbar:
        lines.append(f"- 几何回读：barHeight={toolbar['barHeight']}，chipHeight={toolbar['chipHeight']}，"
                     f"上留白={toolbar['marginTop']}，下留白={toolbar['marginBottom']}，中心线差={toolbar['centerDiff']}；"
                     f"table.rowHeight={toolbar['tableRowHeight']}（`artifacts/toolbar-32/measure.json`）。")
    else:
        lines.append("- 几何回读：toolbar-32 measure.json 缺失。")
    tb_heights = [s[1] for s in tb_samples]
    if len(tb_heights) >= 2:
        lines.append(f"- 栅格探测：{len(tb_samples)} 帧，工具条行高中位 {statistics.median(tb_heights)}px（样本：{', '.join(f'{os.path.basename(s[0])}={s[1]}' for s in tb_samples)}）。")
    else:
        lines.append("- 栅格探测：NOT_MEASURED（真实帧工具条背景与相邻区融合，承载条上下边界不可稳定自动判定）。")
        for s in tb_samples:
            tb_notes.append(f"{s[0]}：单帧候选 {s[1]}px，边界融合，不作为定案像素值")
    lines.append("")

    # --- 未解 / 证据不足 --------------------------------------------------
    lines.append("## 3. 未解冲突与补帧需求")
    lines.append("")
    unresolved = []
    if len(tb_heights) < 2:
        unresolved.append(
            "工具条整行高 32：现有真实帧未栅格复现（仅单帧候选，边界融合）。需补 96dpi 1:1、"
            "工具条上下边界清晰的主窗 / 表数据页整帧与 4× 裁片，便于逐边量 barTop / barBottom。")
    if not raster_gaps or statistics.median(raster_gaps) < 22:
        unresolved.append(
            "块间距 24：现有真实页面未消费 BlockGap=24（设置卡片间隔为 SectionGap=16 量级）。"
            "若 24 用于某大区块布局，需补该状态整帧；在补帧前 24 仅作第五档预留刻度，几何回读 24.0 由自检底板锁定。")
    if unresolved:
        for u in unresolved:
            lines.append(f"- {u}")
    else:
        lines.append("- 无未解项。")
    lines.append("")

    lines.append("## 4. 栅格探测备注")
    lines.append("")
    for note in tb_notes + bg_notes:
        lines.append(f"- {note}")
    if not (tb_notes or bg_notes):
        lines.append("- 无。")

    out_path = os.path.join(OUT, "measurements.txt")
    with open(out_path, "w", encoding="utf-8", newline="\r\n") as f:
        f.write("\n".join(lines) + "\n")

    print("\n".join(lines))
    print(f"\nwritten: {out_path}")


if __name__ == "__main__":
    main()
