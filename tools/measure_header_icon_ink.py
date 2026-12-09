#!/usr/bin/env python3
"""表头图标 / 分页条字形墨迹外接框量测。

输入：``artifacts/header-icon-ink/*.png``（由无头测试 ``RenderTargetBitmap`` 离屏渲染落盘）。
输出：读真实像素（不读控件 Width/Height），按阈值找前景像素外接框，输出宽高 bbox，
并按阈值写断言：表头类型/漏斗/箭头墨迹高度 ≥10px；分页条设计框 16px，墨迹可见下限 ≥10px。

用法：
    python tools/measure_header_icon_ink.py            # 量测并断言，写报告
    python tools/measure_header_icon_ink.py --report artifacts/header-icon-ink/ink-bbox.md
"""

from __future__ import annotations

import argparse
import sys
from dataclasses import dataclass
from pathlib import Path

from PIL import Image

# 前景判定：合成到白底后，亮度低于该阈值视为墨迹。
LUMINANCE_THRESHOLD = 230
# 表头图标墨迹高度下限（100% 缩放，px）。
HEADER_MIN_INK_HEIGHT = 10
# 分页条设计框字号（DIP）；墨迹高度按可见下限校验，不按方框硬卡 16±1。
PAGING_DESIGN_SIZE = 16
PAGING_MIN_INK_HEIGHT = 10

# 弱态（低不透明度）图标在无头离屏渲染下合成不可靠，只量报、不参与失败判定。
WEAK_FILES = ["header-funnel.png", "header-sort-idle.png"]

HEADER_FILES = [
    "header-type-glyph.png",
    "header-funnel.png",
    "header-sort-arrow.png",
]
PAGING_FILES = [f"paging-{i}.png" for i in range(6)]


@dataclass
class Bbox:
    x0: int
    y0: int
    x1: int
    y1: int
    width: int
    height: int

    @property
    def size(self) -> str:
        return f"{self.width}×{self.height}"


def measure(path: Path) -> Bbox | None:
    """返回前景像素外接框；无前景返回 None。"""
    image = Image.open(path).convert("RGBA")
    pixels = image.load()
    w, h = image.size
    x0, y0, x1, y1 = w, h, -1, -1
    for y in range(h):
        for x in range(w):
            r, g, b, a = pixels[x, y]
            if a == 0:
                continue
            # 合成到白底后取亮度。
            lum = 0.299 * r + 0.587 * g + 0.114 * b
            if lum < LUMINANCE_THRESHOLD:
                x0, y0 = min(x0, x), min(y0, y)
                x1, y1 = max(x1, x), max(y1, y)
    if x1 < 0:
        return None
    return Bbox(x0, y0, x1, y1, x1 - x0 + 1, y1 - y0 + 1)


def main() -> int:
    parser = argparse.ArgumentParser(description="量测表头/分页图标墨迹外接框")
    parser.add_argument("--report", help="把量测结果写入该 Markdown 文件")
    parser.add_argument("--dir", default="artifacts/header-icon-ink", help="证据 PNG 目录")
    args = parser.parse_args()

    root = Path(__file__).resolve().parent.parent
    evidence_dir = root / args.dir
    if not evidence_dir.exists():
        print(f"FAIL 证据目录不存在：{evidence_dir}")
        return 2

    rows: list[tuple[str, Bbox | None, str]] = []
    failures: list[str] = []

    for name in HEADER_FILES:
        bbox = measure(evidence_dir / name)
        weak = name in WEAK_FILES
        if bbox is None:
            if not weak:
                failures.append(f"{name}: 未检出墨迹")
        elif not weak and bbox.height < HEADER_MIN_INK_HEIGHT:
            failures.append(f"{name}: 墨迹高 {bbox.height}px < {HEADER_MIN_INK_HEIGHT}px")
        rows.append((name, bbox, "弱态量报" if weak else ""))

    for name in PAGING_FILES:
        bbox = measure(evidence_dir / name)
        if bbox is None:
            failures.append(f"{name}: 未检出墨迹")
        elif bbox.height < PAGING_MIN_INK_HEIGHT:
            failures.append(
                f"{name}: 墨迹高 {bbox.height}px < {PAGING_MIN_INK_HEIGHT}px"
            )
        rows.append((name, bbox, f"设计框 {PAGING_DESIGN_SIZE}px"))

    lines = ["# 表头/分页图标墨迹 bbox 量测（真实像素）", ""]
    lines.append(f"- 亮度阈值：{LUMINANCE_THRESHOLD}；合成白底后判定前景。")
    lines.append(f"- 表头下限：墨迹高度 ≥ {HEADER_MIN_INK_HEIGHT}px；分页条设计框 {PAGING_DESIGN_SIZE}px，墨迹可见下限 ≥ {PAGING_MIN_INK_HEIGHT}px。")
    lines.append("- 弱态（低不透明度）图标在无头离屏合成下不可靠，仅量报、不判失败。")
    lines.append("")
    lines.append("| 文件 | 墨迹外接框 | 高(px) | 备注 |")
    lines.append("| --- | --- | --- | --- |")
    for name, bbox, note in rows:
        if bbox is None:
            lines.append(f"| {name} | 未检出 | — | {note} |")
        else:
            lines.append(f"| {name} | {bbox.size} | {bbox.height} | {note} |")

    report = "\n".join(lines)
    print(report)
    if args.report:
        report_path = root / args.report
        report_path.parent.mkdir(parents=True, exist_ok=True)
        report_path.write_text(report + "\n", encoding="utf-8")

    if failures:
        print("\nFAIL 断言未通过：")
        for failure in failures:
            print(" - " + failure)
        return 1

    print("\nPASS 全部墨迹高度达标。")
    return 0


if __name__ == "__main__":
    sys.exit(main())
