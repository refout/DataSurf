# -*- coding: utf-8 -*-
"""从已落盘的主窗截图离线裁出八区域；不启动任何应用。"""
from PIL import Image
from pathlib import Path

BASE = Path(r"C:\ds-wt-parity\artifacts\parity-diff")

# (名称, 裁切框 left, upper, right, lower)；坐标对应 1440×900 实机截图
REGIONS = [
    ("r1-main-toolbar",   0,   0, 1440,  34),
    ("r2-nav-header",     0,  35,  300,  96),
    ("r3-nav-tree",        0,  97,  300, 550),
    ("r4-editor-tabs",   300,  35, 1440,  61),
    ("r5-editor-body",   300,  63, 1440, 550),
    ("r6-result-grid",   300, 551, 1440, 875),
    ("r7-status-bar",     0, 876, 1440, 899),
    ("r8-frame-full",     0,   0, 1440, 900),
]

for shot_dir, src_name in [("shots-light", "main-light-100.png"), ("shots-dark", "main-dark-100.png")]:
    src = BASE / shot_dir / src_name
    if not src.exists():
        print(f"missing {src}")
        continue
    img = Image.open(src).convert("RGB")
    out_dir = BASE / shot_dir / "regions"
    out_dir.mkdir(parents=True, exist_ok=True)
    for name, l, u, r, d in REGIONS:
        img.crop((l, u, r, d)).save(out_dir / f"{name}.png")
    print(f"cropped {shot_dir}: {len(REGIONS)} regions")
