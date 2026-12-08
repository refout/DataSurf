"""用描边色定位对话框里每个输入框/下拉框的矩形，输出几何。

DataGrip 输入控件描边色实测为 (209,211,217)。把该颜色的水平长段与竖直段配对成框，
输出每个框的 (x0,y0,x1,y1)、高度、行距，供 1:1 复刻取参。
"""
import sys
from PIL import Image
import numpy as np

path = sys.argv[1]
a = np.array(Image.open(path).convert("RGB"))
h, w, _ = a.shape
border = np.all(np.abs(a.astype(int) - np.array([209, 211, 217])) <= 6, axis=2)

rows = np.where(border.sum(axis=1) > 120)[0]
groups = []
for y in rows:
    if groups and y - groups[-1][-1] <= 1:
        groups[-1].append(int(y))
    else:
        groups.append([int(y)])
tops = [g[0] for g in groups if len(g) <= 3]
print("横边框 y:", tops)

boxes = []
i = 0
while i + 1 < len(tops):
    y0, y1 = tops[i], tops[i + 1]
    if 18 <= y1 - y0 <= 40:
        band = border[y0:y1 + 1]
        cols = np.where(band.sum(axis=0) > (y1 - y0) * 0.6)[0]
        if len(cols) >= 2:
            boxes.append((int(cols[0]), y0, int(cols[-1]), y1))
            i += 2
            continue
    i += 1

print(f"\n识别到 {len(boxes)} 个控件框：")
prev = None
for x0, y0, x1, y1 in boxes:
    gap = "" if prev is None else f"  与上一个框间距={y0 - prev}"
    print(f"  x={x0}..{x1} (宽{x1 - x0})  y={y0}..{y1} (高{y1 - y0}){gap}")
    prev = y1

if boxes:
    print(f"\n控件高度集合: {sorted(set(b[3] - b[1] for b in boxes))}")
    print(f"控件左边界集合: {sorted(set(b[0] for b in boxes))}")
