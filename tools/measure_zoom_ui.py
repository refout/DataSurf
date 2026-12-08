"""量测设置界面在三档缩放下的排版尺寸比例。

取设置左侧导航树的文本行间距与复选框边长，比较 100/150/200 三档的实际像素值。
"""
import os
from PIL import Image
import numpy as np

BASE = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "artifacts", "datagrip-ref", "capture-20261208"))


def cluster_centers(prof, thresh):
    rows = np.where(prof > thresh)[0]
    groups = []
    for y in rows:
        if groups and y - groups[-1][-1] <= 2:
            groups[-1].append(int(y))
        else:
            groups.append([int(y)])
    return [sum(g) / len(g) for g in groups if len(g) >= 2]


def median(xs):
    xs = sorted(xs)
    n = len(xs)
    if not n:
        return None
    return xs[n // 2] if n % 2 else (xs[n // 2 - 1] + xs[n // 2]) / 2


for name in ("zoom-100.png", "zoom-150.png", "zoom-200.png"):
    a = np.array(Image.open(os.path.join(BASE, name)).convert("L"))
    h, w = a.shape
    # 设置对话框左侧导航树文字列（避开右侧说明文字）
    band = a[:, 405:700]
    prof = (band < 160).sum(axis=1)
    centers = cluster_centers(prof, 2)
    diffs = [round(centers[i + 1] - centers[i], 1) for i in range(len(centers) - 1)]
    # 只取密集区（导航树是等距的）中间段
    core = [d for d in diffs if 5 <= d <= 60]
    print(f"{name}: 文本行数={len(centers)} 行距中位数={median(core)} 行距样本={core[:14]}")
