#!/usr/bin/env python3
"""DataGrip 五个原生图标重绘件的墨迹外接框量测。

输入：``artifacts/dg-icons/*.png``（宿主自检 ``DS_UI_DGICONS=1`` 用真实 Skia 离屏渲染后按控件实测矩形裁出）。
输出：读真实像素，按亮度阈值找前景外接框，并按每个图标在 16×16 viewBox 里的原始几何写宽高区间断言。
区间不是照抄控件声明宽高，而是 SVG 路径本身的外接框（如级别条 6×12、绿三角 10×12），留 1–2px 抗锯齿余量。

用法：
    python tools/measure_dg_icons.py
    python tools/measure_dg_icons.py --report artifacts/dg-icons/dg-icons-bbox.md
"""

from __future__ import annotations

import argparse
import sys
from dataclasses import dataclass
from pathlib import Path

from PIL import Image

LUMINANCE_THRESHOLD = 230
THEME = "light"

# 名称 -> (宽下限, 宽上限, 高下限, 高上限)；区间来自 SVG 路径外接框 + 抗锯齿余量。
EXPECTED = {
    "level-auto": (5, 8, 10, 14),
    "level-1": (5, 8, 11, 14),
    "level-2": (5, 8, 11, 14),
    "level-3": (4, 8, 11, 14),
    "level-inherited": (5, 8, 11, 14),
    "preview-changes": (13, 16, 11, 15),
    "dump-dialog": (9, 12, 11, 14),
    "scope-import": (10, 14, 10, 14),
    "scope-export": (10, 14, 10, 14),
    "color-swatch": (11, 15, 11, 15),
}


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
    image = Image.open(path).convert("RGBA")
    pixels = image.load()
    w, h = image.size
    x0, y0, x1, y1 = w, h, -1, -1
    for y in range(h):
        for x in range(w):
            r, g, b, a = pixels[x, y]
            if a == 0:
                continue
            lum = 0.299 * r + 0.587 * g + 0.114 * b
            if lum < LUMINANCE_THRESHOLD:
                x0, y0 = min(x0, x), min(y0, y)
                x1, y1 = max(x1, x), max(y1, y)
    if x1 < 0:
        return None
    return Bbox(x0, y0, x1, y1, x1 - x0 + 1, y1 - y0 + 1)


def main() -> int:
    parser = argparse.ArgumentParser(description="量测 DataGrip 原生图标重绘件的墨迹外接框")
    parser.add_argument("--report", help="把量测结果写入该 Markdown 文件")
    parser.add_argument("--dir", default="artifacts/dg-icons", help="证据 PNG 目录")
    args = parser.parse_args()

    root = Path(__file__).resolve().parent.parent
    evidence_dir = root / args.dir
    if not evidence_dir.exists():
        print(f"FAIL 证据目录不存在：{evidence_dir}")
        return 2

    rows: list[tuple[str, Bbox | None, tuple[int, int, int, int]]] = []
    failures: list[str] = []

    for name, expected in EXPECTED.items():
        path = evidence_dir / f"{THEME}-{name}.png"
        bbox = measure(path)
        rows.append((name, bbox, expected))
        if bbox is None:
            failures.append(f"{name}: 未检出墨迹")
            continue
        min_w, max_w, min_h, max_h = expected
        if not (min_w <= bbox.width <= max_w and min_h <= bbox.height <= max_h):
            failures.append(
                f"{name}: 墨迹 {bbox.size} 不在 {min_w}–{max_w}×{min_h}–{max_h} 区间"
            )

    lines = ["# DataGrip 原生图标重绘件墨迹 bbox 量测（真实像素）", ""]
    lines.append(f"- 亮度阈值：{LUMINANCE_THRESHOLD}；合成到浅色背景后判定前景。")
    lines.append("- 区间取自 SVG 路径在 16×16 viewBox 内的外接框，留 1–2px 抗锯齿余量。")
    lines.append("")
    lines.append("| 图标 | 墨迹外接框 | 高(px) | 允许区间(宽×高) |")
    lines.append("| --- | --- | --- | --- |")
    for name, bbox, expected in rows:
        size = bbox.size if bbox is not None else "未检出"
        height = str(bbox.height) if bbox is not None else "—"
        lines.append(
            f"| {name} | {size} | {height} | {expected[0]}–{expected[1]}×{expected[2]}–{expected[3]} |"
        )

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

    print("\nPASS 全部图标墨迹落在原始几何区间内。")
    return 0


if __name__ == "__main__":
    sys.exit(main())
