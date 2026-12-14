"""按 artifacts/toolbar-32/measure.json（无头布局 Bounds 实测）绘制工具条左/右两组放大示意，
并用 PIL 回量控件 bbox 与中心线，标注像素值。

注意：headless 内建绘制模式不暴露可捕获帧，本图不是真实像素栅格化，而是依据 C# 无头布局
量到的 Bounds 几何绘制的示意图；独立几何值以 measure.json 为准。

用法：
    python tools/measure_toolbar32.py [repo_root]
"""
import json
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

SCALE = 3
PAD_X = 18
PAD_TOP = 26
PAD_BOTTOM = 20
ROW_H = 32

# 中性灰阶示意配色（非 DataGrip 取色，仅用于区分控件）
ROW_BG = (247, 247, 248)
BTN_BG = (236, 236, 239)
BTN_OUTLINE = (209, 211, 217)
GLYPH = (60, 63, 72)
CHIP_BG = (232, 240, 233)
CHIP_OUTLINE = (176, 208, 182)
CENTER_LINE = (196, 72, 72)
GUIDE_LINE = (96, 132, 196)
TEXT = (40, 42, 50)


def load(root):
    with open(os.path.join(root, "artifacts", "toolbar-32", "measure.json"), encoding="utf-8") as f:
        return json.load(f)


def child_rects(children, group_h):
    """过滤零尺寸占位，返回 (x, y, w, h, kind)，坐标为组内逻辑坐标。"""
    rects = []
    for c in children:
        if c["Width"] <= 0 or c["Height"] <= 0:
            continue
        rects.append((c["X"], c["Y"], c["Width"], c["Height"], c["Kind"]))
    return rects


def draw_side(payload, side, out_path, font):
    shell = payload["shell"]
    group = shell[side]
    children = child_rects(shell[f"{side}Children"], group["Height"])
    group_w = int(group["Width"])
    group_h = int(group["Height"])

    canvas_w = PAD_X * 2 + group_w * SCALE
    canvas_h = PAD_TOP + ROW_H * SCALE + PAD_BOTTOM
    img = Image.new("RGB", (canvas_w, canvas_h), ROW_BG)
    draw = ImageDraw.Draw(img)

    row_top = PAD_TOP
    row_bottom = row_top + ROW_H * SCALE
    group_top = row_top + int((ROW_H - group_h) * SCALE / 2)

    # 行背景与上下边框引导线
    draw.rectangle([PAD_X, row_top, canvas_w - PAD_X, row_bottom], fill=ROW_BG, outline=BTN_OUTLINE)
    draw.line([PAD_X, row_top, canvas_w - PAD_X, row_top], fill=GUIDE_LINE, width=1)
    draw.line([PAD_X, row_bottom, canvas_w - PAD_X, row_bottom], fill=GUIDE_LINE, width=1)

    for x, y, w, h, kind in children:
        x0 = PAD_X + int(x * SCALE)
        y0 = group_top + int(y * SCALE)
        x1 = x0 + int(w * SCALE)
        y1 = y0 + int(h * SCALE)
        if kind == "text" and side == "right" and x == 0:
            fill, outline = CHIP_BG, CHIP_OUTLINE
        else:
            fill, outline = BTN_BG, BTN_OUTLINE
        draw.rectangle([x0, y0, x1, y1], fill=fill, outline=outline)
        # 图标键：居中画 16px 字形方块
        if kind == "icon":
            gw = gh = 16
            gx0 = x0 + (int(w * SCALE) - gw) // 2
            gy0 = y0 + (int(h * SCALE) - gh) // 2
            draw.rectangle([gx0, gy0, gx0 + gw, gy0 + gh], outline=GLYPH, width=2)

    # 中心线（行中点）
    center_y = row_top + ROW_H * SCALE // 2
    draw.line([PAD_X, center_y, canvas_w - PAD_X, center_y], fill=CENTER_LINE, width=1)

    # 标注像素值（ASCII，避免位图字体缺 CJK 字形）
    bar_top = shell["barTop"]
    bar_bottom = shell["barBottom"]
    chip_top = shell["chipTop"]
    chip_bottom = shell["chipBottom"]
    draw.text((PAD_X, 4), f"row top={bar_top} bottom={bar_bottom} h={shell['barHeight']:.0f}",
              fill=TEXT, font=font)
    draw.text((PAD_X, center_y + 3), f"center={shell['chipCenterY']:.0f}", fill=CENTER_LINE, font=font)
    if side == "right":
        draw.text((PAD_X, row_bottom + 4),
                  f"chip {chip_top:.0f}..{chip_bottom:.0f} h={shell['chipHeight']:.0f} "
                  f"margin {shell['marginTop']:.0f}/{shell['marginBottom']:.0f}",
                  fill=TEXT, font=font)
    else:
        draw.text((PAD_X, row_bottom + 4),
                  f"icon center={shell['iconCenterY']:.0f} centerDiff={shell['centerDiff']:.1f}px",
                  fill=TEXT, font=font)

    img.save(out_path)

    # PIL 回量：非背景像素的 bbox 与字形中心线
    arr = np.array(img)
    bg = np.array(ROW_BG)
    ink = np.any(np.abs(arr.astype(int) - bg) > 12, axis=2)
    ys, xs = np.where(ink)
    bbox = (int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max()))
    center_readback = int(round((bbox[1] + bbox[3]) / 2))
    return {
        "side": side,
        "image": os.path.basename(out_path),
        "ink_bbox_px": bbox,
        "ink_center_y_px": center_readback,
        "children": [
            {"x": x, "y": y, "w": w, "h": h, "kind": kind} for x, y, w, h, kind in children
        ],
    }


def main():
    root = sys.argv[1] if len(sys.argv) > 1 else os.getcwd()
    payload = load(root)
    out_dir = os.path.join(root, "artifacts", "toolbar-32")
    os.makedirs(out_dir, exist_ok=True)
    font = ImageFont.load_default()

    results = []
    for side, name in (("left", "shell-toolbar-left-pil.png"), ("right", "shell-toolbar-right-pil.png")):
        results.append(draw_side(payload, side, os.path.join(out_dir, name), font))

    readback = {
        "source": "measure.json (headless layout Bounds); diagram rendered by PIL, not real rasterization",
        "shell": {k: payload["shell"][k] for k in (
            "tabStripBottom", "barTop", "barBottom", "barHeight", "chipTop", "chipBottom",
            "chipHeight", "iconCenterY", "chipCenterY", "marginTop", "marginBottom",
            "marginDiff", "centerDiff")},
        "images": results,
    }
    with open(os.path.join(out_dir, "measure-readback.json"), "w", encoding="utf-8") as f:
        json.dump(readback, f, ensure_ascii=False, indent=2)

    print(json.dumps(readback, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
