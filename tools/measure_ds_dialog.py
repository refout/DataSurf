"""从 DataGrip 数据源对话框实拍图量取布局几何。

思路：输入框/下拉框都有 1px 浅灰描边，用「连续水平边框段」定位每个控件的上下沿与左右沿，
再用标签文字列的行投影定位每一行。输出原始坐标与推导出的间距，供 1:1 复刻使用。
"""
import sys
from PIL import Image
import numpy as np

path = sys.argv[1]
img = Image.open(path).convert("RGB")
a = np.array(img)
h, w, _ = a.shape
print(f"size={w}x{h}")

# 描边色：找占比最高、且偏灰的中浅色
flat = a.reshape(-1, 3)
uniq, cnt = np.unique(flat, axis=0, return_counts=True)
order = np.argsort(-cnt)[:12]
print("高频色:", [(tuple(int(v) for v in uniq[i]), int(cnt[i])) for i in order])

gray = a.mean(axis=2)

# 水平边框：每行中，灰度在 [180,215] 的像素占比
row_ratio = (((gray > 175) & (gray < 220))).sum(axis=1) / w
cand = np.where(row_ratio > 0.25)[0]
groups = []
for y in cand:
    if groups and y - groups[-1][-1] <= 2:
        groups[-1].append(int(y))
    else:
        groups.append([int(y)])
print("候选横线 y:", [g[0] for g in groups])

# 竖直边框：每列
col_ratio = (((gray > 175) & (gray < 220))).sum(axis=0) / h
vc = np.where(col_ratio > 0.15)[0]
vg = []
for x in vc:
    if vg and x - vg[-1][-1] <= 2:
        vg[-1].append(int(x))
    else:
        vg.append([int(x)])
print("候选竖线 x:", [g[0] for g in vg])

# 标签列文字行：x 300-372 的暗像素投影
band = gray[:, 300:372]
prof = (band < 120).sum(axis=1)
rows = np.where(prof > 1)[0]
tg = []
for y in rows:
    if tg and y - tg[-1][-1] <= 2:
        tg[-1].append(int(y))
    else:
        tg.append([int(y)])
print("标签文字行 y 区间:", [(g[0], g[-1]) for g in tg if len(g) >= 3])
