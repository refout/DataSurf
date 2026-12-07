# -*- coding: utf-8 -*-
"""对 DataSurf 实机截图做竖向色带与采样色分析。

用法: python analyze_ours.py <png路径> [--x 列号]
输出: 沿指定列的竖向色带、若干采样点颜色、树/网格行步长。
"""
from PIL import Image
import sys
from collections import Counter

path = sys.argv[1]
xcol = int(sys.argv[sys.argv.index("--x") + 1]) if "--x" in sys.argv else 700
img = Image.open(path).convert("RGB")
w, h = img.size
px = img.load()
print(f"file={path}\nsize={w}x{h}")

def hexc(c):
    return "#%02X%02X%02X" % c

samples = {
    "顶栏工具条 (700,17)": (700, 17),
    "左栏标题行 (150,40)": (150, 40),
    "左栏工具行 (150,78)": (150, 78),
    "编辑器页签条 (700,128)": (700, 128),
    "编辑器工具条 (700,158)": (700, 158),
    "结果页签条 (700,648)": (700, 648),
    "状态栏 (700,884)": (700, 884),
}
print("\n== 采样点 ==")
for name, (x, y) in samples.items():
    if x < w and y < h:
        print(f"{name}: {hexc(px[x, y])} rgb={px[x, y]}")

def band_column(x, tol=4, min_len=2):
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
    return [r for r in runs if r[1] - r[0] >= min_len - 1]

print(f"\n== x={xcol} 竖向色带 ==")
for a, b, c in band_column(xcol):
    print(f"y {a:3d}-{b:3d}  h={b-a+1:2d}  {hexc(c)} rgb={c}")

# 左侧树行步长（x 20..280）
dark_rows = []
for y in range(h):
    n = 0
    for x in range(20, 280):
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
centers = [(a + b) / 2 for a, b in clusters if b - a <= 20]
print("\n== 左栏文字行簇中心 ==")
print([round(c, 1) for c in centers])
if len(centers) >= 2:
    steps = [round(centers[i+1] - centers[i], 1) for i in range(len(centers)-1)]
    print("相邻步长:", steps)

counter = Counter()
for y in range(0, h, 2):
    for x in range(0, w, 2):
        counter[px[x, y]] += 1
print("\n== 整窗 TOP8 主色 ==")
for c, n in counter.most_common(8):
    print(f"{hexc(c)} rgb={c}  count={n}")
