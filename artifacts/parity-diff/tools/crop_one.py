# -*- coding: utf-8 -*-
"""通用离线裁切：python crop_one.py <src.png> <dst.png> <left> <upper> <right> <lower>。

只做离线像素裁切，不启动任何应用；缩放比例由调用方按 Scale/100 换算后传入坐标。
"""
import sys
from pathlib import Path
from PIL import Image

src, dst = sys.argv[1], sys.argv[2]
l, u, r, d = (int(x) for x in sys.argv[3:7])
out = Path(dst)
out.parent.mkdir(parents=True, exist_ok=True)
img = Image.open(src).convert("RGB")
img.crop((l, u, r, d)).save(out)
print(f"crop {src} -> {dst} box=({l},{u},{r},{d})")
