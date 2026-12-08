"""量测 DataGrip 三档缩放实拍图的行高/列宽/分隔线间距。

只做像素统计，不做任何推断；输出原始 y/x 坐标与差值，交人工判读。
用法: python tools/measure_zoom.py
"""
import os
from PIL import Image
import numpy as np

BASE = os.path.join(os.path.dirname(__file__), "..", "artifacts", "datagrip-ref", "capture-20261208")


def runs(idx, min_gap=2):
    """把递增索引压成连续区间的起点，用于统计分隔线数量。"""
    out = []
    prev = None
    for v in idx:
        if prev is None or v - prev > min_gap:
            out.append(int(v))
        prev = v
    return out


def profile(img_arr, x0, x1):
    """返回每一行的暗像素数（灰度 < 200）。"""
    band = img_arr[:, x0:x1]
    return (band < 200).sum(axis=1)


for name in ("zoom-100.png", "zoom-150.png", "zoom-200.png"):
    path = os.path.abspath(os.path.join(BASE, name))
    im = Image.open(path).convert("L")
    a = np.array(im)
    h, w = a.shape
    print(f"=== {name}  {w}x{h} ===")

    # 1) 找竖直方向上的长横线：整行暗像素占比 > 35%
    row_dark = (a < 210).sum(axis=1) / w
    cand = np.where(row_dark > 0.35)[0]
    print("  长横线 y:", runs(cand)[:40], "共", len(runs(cand)))

    # 2) 表格数据区：取右侧 60% 宽度做行投影，找文本行
    x0 = int(w * 0.40)
    prof = profile(a, x0, w - 5)
    thresh = max(3, prof.max() * 0.12)
    text_rows = np.where(prof > thresh)[0]
    clusters = []
    for y in text_rows:
        if clusters and y - clusters[-1][-1] <= 2:
            clusters[-1].append(int(y))
        else:
            clusters.append([int(y)])
    centers = [sum(c) / len(c) for c in clusters if len(c) >= 2]
    print("  文本行数:", len(centers))
    if len(centers) > 3:
        diffs = [round(centers[i + 1] - centers[i], 2) for i in range(len(centers) - 1)]
        print("  相邻行中心距:", diffs[:25])

    # 3) 竖直分隔线：整列暗像素占比 > 25%
    col_dark = (a < 210).sum(axis=0) / h
    vcand = np.where(col_dark > 0.25)[0]
    print("  竖线 x:", runs(vcand)[:40], "共", len(runs(vcand)))
    vr = runs(vcand)
    if len(vr) > 1:
        print("  列宽:", [vr[i + 1] - vr[i] for i in range(len(vr) - 1)][:20])
    print()
