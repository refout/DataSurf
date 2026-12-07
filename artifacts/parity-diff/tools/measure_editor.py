# -*- coding: utf-8 -*-
"""编辑器区域静态量测：行号栏宽/底色、正文底色、当前行带、字号行高、折叠槽位置。"""
from PIL import Image
import sys

img = Image.open(sys.argv[1]).convert("RGB")
w, h = img.size
px = img.load()
print(f"size={w}x{h}")

def hexc(c): return "#%02X%02X%02X" % c

# 取正文区一列（x=700）竖向色带
x = 700
runs = []
start = 0
cur = px[x, 0]
for y in range(1, h):
    c = px[x, y]
    if max(abs(c[i]-cur[i]) for i in range(3)) > 4:
        runs.append((start, y-1, cur)); start = y; cur = c
runs.append((start, h-1, cur))
print("== x=700 竖向色带 ==")
for a, b, c in runs:
    if b-a >= 1:
        print(f"y {a:3d}-{b:3d} h={b-a+1:2d} {hexc(c)} {c}")

# 行号栏：扫描 y=100 一行，找左侧底色段与文字段
y = 100
row = [px[x, y] for x in range(w)]
print("\n== y=100 左侧 0..120 颜色 ==")
for x in range(0, 120, 4):
    print(f"x={x:3d} {hexc(row[x])} {row[x]}")

# 采样点
for name, (x, y) in {
    "行号栏底 (30,100)": (30, 100),
    "正文底 (700,100)": (700, 100),
    "当前行带 (700,30)": (700, 30),
    "正文底2 (700,200)": (700, 200),
}.items():
    print(f"{name}: {hexc(px[x,y])} {px[x,y]}")

# 行高：找文字行中心（深色像素聚类）在 x 120..1400
dark = []
for yy in range(h):
    n = sum(1 for xx in range(120, 1400) if sum(px[xx, yy]) < 380)
    dark.append(n)
clusters, in_c, s = [], False, 0
for yy, n in enumerate(dark):
    if n >= 2 and not in_c: s, in_c = yy, True
    elif n < 2 and in_c: clusters.append((s, yy-1)); in_c = False
if in_c: clusters.append((s, h-1))
print("\n== 文字行簇 ==")
for a, b in clusters:
    print(f"y {a:3d}-{b:3d} center={(a+b)/2:.1f} h={b-a+1}")
