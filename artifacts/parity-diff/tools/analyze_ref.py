# -*- coding: utf-8 -*-
"""对 DataGrip 2026.3 参考主窗做竖向带高与采样色分析。

输入：artifacts/datagrip-ref/dg2026.3_main_window_light_100.png
输出：stdout 人读报告；数值写进 pixel-diff.md 时以本脚本结果为准。
坐标均为截图像素（虚拟坐标），不是物理显示器像素，interaction-notes.md §1 已注明。
"""
from PIL import Image
import sys
from collections import Counter

PATH = r"C:\ds-wt-parity\artifacts\datagrip-ref\dg2026.3_main_window_light_100.png"
img = Image.open(PATH).convert("RGB")
w, h = img.size
px = img.load()
print(f"size={w}x{h}")

def hexc(c):
    return "#%02X%02X%02X" % c

# 1) 笔记 §2.1 采样点复核
samples = {
    "标题/页签条背景 (320,16)": (320, 16),
    "资源管理器头/工具行 (120,64)": (120, 64),
    "工具栏背景 (120,92)": (120, 92),
    "结构树行 (200,128)": (200, 128),
    "右侧栏背景 (620,200)": (620, 200),
    "状态栏背景 (200,436)": (200, 436),
    "工具行下沿分隔线 (300,91)": (300, 91),
    "顶栏最上细条 (300,3)": (300, 3),
}
print("\n== 采样点 ==")
for name, (x, y) in samples.items():
    print(f"{name}: {hexc(px[x, y])} rgb={px[x, y]}")

# 2) 沿 x=300 竖向色带检测：把相邻同色（容差 3）归并
def band_column(x, tol=4):
    runs = []
    start = 0
    cur = px[x, 0]
    for y in range(1, h):
        c = px[x, y]
        if max(abs(c[i] - cur[i]) for i in range(3)) > tol:
            runs.append((start, y - 1, cur))
            start = y
            cur = c
    runs.append((start, h - 1, cur))
    return runs

print("\n== x=300 竖向色带（长度>=2） ==")
for a, b, c in band_column(300):
    if b - a >= 1:
        print(f"y {a:3d}-{b:3d}  h={b-a+1:2d}  {hexc(c)} rgb={c}")

# 3) 左侧树区文字簇步长：在 x 40..300 范围内统计每行深色像素数，聚类行中心
dark_rows = []
for y in range(h):
    n = 0
    for x in range(40, 300):
        r, g, b = px[x, y]
        if r < 150 and g < 150 and b < 160:
            n += 1
    dark_rows.append(n)

clusters = []
in_c = False
for y, n in enumerate(dark_rows):
    if n >= 2 and not in_c:
        s = y
        in_c = True
    elif n < 2 and in_c:
        clusters.append((s, y - 1))
        in_c = False
if in_c:
    clusters.append((s, h - 1))

print("\n== 树区文字行簇（x 40..300） ==")
centers = []
for a, b in clusters:
    if b - a <= 20:
        centers.append((a + b) / 2)
        print(f"y {a:3d}-{b:3d}  center={(a+b)/2:.1f}  h={b-a+1}")
if len(centers) >= 2:
    steps = [round(centers[i+1] - centers[i], 1) for i in range(len(centers)-1)]
    print("相邻步长:", steps)
    print("步长均值: %.1f" % (sum(steps)/len(steps)))

# 4) 整窗主色众数（浅色层级核对）
counter = Counter()
for y in range(0, h, 2):
    for x in range(0, w, 2):
        counter[px[x, y]] += 1
print("\n== 整窗 TOP10 主色 ==")
for c, n in counter.most_common(10):
    print(f"{hexc(c)} rgb={c}  count={n}")
