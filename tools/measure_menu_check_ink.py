#!/usr/bin/env python3
"""U2 菜单勾选态墨框量测（真实像素，离屏 RenderTargetBitmap 帧）。

输入：
  ``artifacts/menu-check-ink/checked-item.png``   勾选态整条目帧
  ``artifacts/menu-check-ink/unchecked-item.png`` 未勾选态整条目帧
  ``artifacts/menu-check-ink/geometry.txt``       自检回读的 DIP 几何 / 画刷实例

输出：
  ``measurements.txt`` 勾选栏宽、对勾墨框外接矩形 px、对勾与文字基线关系、勾选/未勾选差异；
  ``checked-checkmark-4x.png``、``unchecked-toggle-4x.png`` 4 倍放大裁片。

口径：只量离屏条目帧上的可见墨迹；弹出层容器（背景 / 边框 / 圆角 / 阴影 / 左右留白）
属独立 Popup 顶层，未挂入宿主视觉树，不在本脚本量测范围（卡点见 docs/menu-check-ink.md）。
不把控件声明尺寸当作像素结果；几何回读来自 geometry.txt，与像素值分列。

用法：
    python tools/measure_menu_check_ink.py [--outdir artifacts/menu-check-ink]
"""

from __future__ import annotations

import argparse
import os
from dataclasses import dataclass
from pathlib import Path

from PIL import Image

# 左切换栏判定 x 界（DIP≈px，96 DPI 离屏帧）：对勾列在左、标题文字在右。
TOGGLE_COLUMN_X = 24
# 前景判定：合成白底后亮度低于该阈值视为墨迹。
LUMINANCE_THRESHOLD = 230
ALPHA_SOLID = 128
ZOOM = 4
CROP_PAD = 4


@dataclass
class Bbox:
    x0: int
    y0: int
    x1: int
    y1: int

    @property
    def width(self) -> int:
        return self.x1 - self.x0 + 1

    @property
    def height(self) -> int:
        return self.y1 - self.y0 + 1

    @property
    def cx(self) -> float:
        return (self.x0 + self.x1) / 2

    @property
    def cy(self) -> float:
        return (self.y0 + self.y1) / 2

    @property
    def size(self) -> str:
        return f"{self.width}×{self.height}"


def ink_bbox(image: Image.Image, x_min: int, x_max: int) -> Bbox | None:
    """返回指定 x 区间内前景墨迹外接框；无前景返回 None。"""
    px = image.load()
    w, h = image.size
    x0, y0, x1, y1 = w, h, -1, -1
    for y in range(h):
        for x in range(x_min, min(x_max, w)):
            r, g, b, a = px[x, y]
            if a < ALPHA_SOLID:
                continue
            lum = 0.299 * r + 0.587 * g + 0.114 * b
            if lum < LUMINANCE_THRESHOLD:
                x0, y0 = min(x0, x), min(y0, y)
                x1, y1 = max(x1, x), max(y1, y)
    if x1 < 0:
        return None
    return Bbox(x0, y0, x1, y1)


def parse_geom(path: Path) -> dict[str, str]:
    geom: dict[str, str] = {}
    if not path.is_file():
        return geom
    for raw in path.read_text(encoding="utf-8-sig").splitlines():
        line = raw.strip()
        if not line or "=" not in line:
            continue
        state = None
        for token in line.split():
            if "=" not in token:
                continue
            key, value = token.split("=", 1)
            key = key.strip()
            if key == "png":
                continue
            if key.endswith(".png"):
                state = key[:-4]
                geom[f"{state}.png"] = value.strip()
                continue
            if state is not None:
                geom[f"{state}.{key}"] = value.strip()
    return geom


def save_zoom_crop(image: Image.Image, bbox: Bbox | None, out: Path, full_height: int) -> None:
    if bbox is None:
        # 未勾选态不预留切换栏；裁左缘内边距空白带，便于目视确认无对勾笔画。
        box = (0, 0, 12, full_height)
    else:
        box = (
            max(0, bbox.x0 - CROP_PAD),
            max(0, bbox.y0 - CROP_PAD),
            min(image.width, bbox.x1 + CROP_PAD + 1),
            min(full_height, bbox.y1 + CROP_PAD + 1),
        )
    crop = image.crop(box)
    crop = crop.resize((crop.width * ZOOM, crop.height * ZOOM), Image.NEAREST)
    crop.save(out)


def main() -> int:
    ap = argparse.ArgumentParser(description="量测菜单勾选态对勾墨框")
    ap.add_argument("--outdir", default="artifacts/menu-check-ink")
    args = ap.parse_args()

    root = Path(__file__).resolve().parent.parent
    outdir = root / args.outdir
    if not outdir.is_dir():
        print(f"FAIL 证据目录不存在：{outdir}")
        return 2

    geom = parse_geom(outdir / "geometry.txt")

    checked = Image.open(outdir / "checked-item.png").convert("RGBA")
    unchecked = Image.open(outdir / "unchecked-item.png").convert("RGBA")
    full_h = checked.height

    check_bbox = ink_bbox(checked, 0, TOGGLE_COLUMN_X)
    check_text = ink_bbox(checked, TOGGLE_COLUMN_X, checked.width)
    uncheck_text = ink_bbox(unchecked, 0, unchecked.width)

    save_zoom_crop(checked, check_bbox, outdir / "checked-checkmark-4x.png", full_h)
    save_zoom_crop(unchecked, None, outdir / "unchecked-toggle-4x.png", full_h)

    lines = [
        "DataSurf 菜单勾选态墨框量测（U2，离屏 RenderTargetBitmap 帧，96 DPI）",
        "前景判定：alpha≥128 且合成白底亮度 < {0}；墨迹外接框按可见笔画范围，不等同字号 em。".format(
            LUMINANCE_THRESHOLD),
        "弹出层容器（背景/边框/圆角/阴影/左右留白）不在本帧量测范围，卡点见 docs/menu-check-ink.md。",
        "",
        f"capture={geom.get('capture', 'offscreen-rtb')}  scale={geom.get('scale', '1.0')}",
        f"frame size={checked.width}×{full_h}",
        "",
    ]

    # 勾选态：对勾墨框 + 文字基线关系。
    if check_bbox is None:
        lines.append("[checked] 对勾墨框：未检出墨迹")
    else:
        lines.append(
            "[checked] 对勾墨框 bbox=({x0},{y0})-({x1},{y1}) size={size} "
            "center=({cx:.1f},{cy:.1f})".format(
                x0=check_bbox.x0, y0=check_bbox.y0, x1=check_bbox.x1, y1=check_bbox.y1,
                size=check_bbox.size, cx=check_bbox.cx, cy=check_bbox.cy))
    if check_text is None:
        lines.append("[checked] 标题文字墨框：未检出")
    else:
        lines.append(
            "[checked] 标题文字墨框 bbox=({x0},{y0})-({x1},{y1}) size={size} "
            "center=({cx:.1f},{cy:.1f})".format(
                x0=check_text.x0, y0=check_text.y0, x1=check_text.x1, y1=check_text.y1,
                size=check_text.size, cx=check_text.cx, cy=check_text.cy))

    if check_bbox is not None and check_text is not None:
        cy_offset = check_bbox.cy - check_text.cy
        text_left = check_text.x0
        toggle_span = text_left - check_bbox.x0
        lines.append(
            f"[checked] 对勾中心相对文字中心纵向偏移={cy_offset:+.1f}px；"
            f"对勾右缘到文字左缘间距={text_left - check_bbox.x1}px；"
            f"左切换栏墨迹跨度={toggle_span}px")
    lines.append("")

    # 未勾选态：对勾是否渲染以 geometry.txt 回读为准；未勾选不预留切换栏，标题文字左移。
    uncheck_checkmark = geom.get("unchecked.checkmark.bounds", "n/a")
    if uncheck_text is None:
        lines.append("[unchecked] 未检出标题墨迹")
    else:
        lines.append(
            "[unchecked] 标题文字墨框 bbox=({x0},{y0})-({x1},{y1}) size={size}，"
            "左缘 x={x0}（未勾选不预留切换栏，标题相对勾选态左移）".format(
                x0=uncheck_text.x0, y0=uncheck_text.y0, x1=uncheck_text.x1,
                y1=uncheck_text.y1, size=uncheck_text.size))
    lines.append(f"[unchecked] 对勾 Shape 回读 bounds={uncheck_checkmark}（n/a 即未渲染对勾）")
    lines.append("")

    # 自检回读几何 / 画刷（与像素分列，不作像素结果）。
    lines.append("[readback] geometry.txt 回读")
    for key in ("checked", "unchecked"):
        prefix = key
        for field in ("item.bounds", "toggle.bounds", "checkmark.bounds", "header.bounds",
                      "checkmark.fill", "item.foreground"):
            geom_key = f"{prefix}.{field}"
            if geom_key in geom:
                lines.append(f"  {geom_key}={geom[geom_key]}")
    lines.append("")
    lines.append("裁片：checked-checkmark-4x.png（对勾 4×）、unchecked-toggle-4x.png（未勾选栏 4×）。")

    (outdir / "measurements.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("\n".join(lines))
    print("\nWrote " + str(outdir / "measurements.txt"))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
