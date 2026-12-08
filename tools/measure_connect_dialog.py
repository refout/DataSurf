"""程序化量测 DataGrip 数据源对话框参考截图的表单几何（附录 D 数据来源）。

只做像素统计与坐标提取，不做布局推断；输出原始坐标、白框区间与候选尺寸，
交人工判读，不把量测值回填为源码依据。

字段框判定：DataGrip 面板底色 247/248/249，字段内部为白色（灰度 > 250），
脚本按白色像素成段区间提取框体内部范围；边框厚度不做推断。

用法:
    python tools/measure_connect_dialog.py
    python tools/measure_connect_dialog.py --image <png> --out artifacts/connect-dialog-measure

参考图（ClipboardTemp）:
    e7a7d2a0-ccf9-470a-b9c4-e61bb9354305.png  常规页
    f2e7cb93-b577-4d9d-ad52-65f5f958fe06.png  架构页
"""
import argparse
import json
import os

import numpy as np
from PIL import Image

DEFAULT_IMAGES = [
    r"C:\Users\xizxi\AppData\Local\DoubaoWork\User Data\ClipboardTemp\e7a7d2a0-ccf9-470a-b9c4-e61bb9354305.png",
    r"C:\Users\xizxi\AppData\Local\DoubaoWork\User Data\ClipboardTemp\f2e7cb93-b577-4d9d-ad52-65f5f958fe06.png",
]

WHITE = 250
DARK = 170


def runs(idx, min_gap=2):
    out = []
    prev = None
    for v in idx:
        if prev is None or v - prev > min_gap:
            out.append(int(v))
        prev = v
    return out


def band_spans(mask_1d, min_count, min_len=4):
    idx = np.where(mask_1d >= min_count)[0]
    groups = []
    for y in idx:
        if groups and y - groups[-1][-1] <= 2:
            groups[-1].append(int(y))
        else:
            groups.append([int(y)])
    return [(g[0], g[-1]) for g in groups if len(g) >= min_len]


def col_runs(white_row, min_len=6):
    idx = np.where(white_row)[0]
    groups = []
    for x in idx:
        if groups and x - groups[-1][-1] <= 2:
            groups[-1].append(int(x))
        else:
            groups.append([int(x)])
    return [(g[0], g[-1], g[-1] - g[0] + 1) for g in groups if len(g) >= min_len]


def measure(path):
    im = Image.open(path).convert("L")
    g = np.array(im)
    h, w = g.shape
    white = g > WHITE
    res = {"file": os.path.basename(path), "width": int(w), "height": int(h)}

    # 右栏从 x=300 起（左栏图标轨 + 名称列在截图左侧）
    x0 = 300
    right_white = white[:, x0:]
    row_white_count = right_white.sum(axis=1)
    spans = band_spans(row_white_count, min_count=40, min_len=4)

    fields = []
    for top, bottom in spans:
        row_white = white[top:bottom + 1, x0:].sum(axis=0) > (bottom - top + 1) * 0.5
        runs_x = col_runs(row_white)
        runs_x.sort(key=lambda r: -r[2])
        main = runs_x[0] if runs_x else None
        second = runs_x[1] if len(runs_x) > 1 else None
        fields.append(
            {
                "y_top": top,
                "y_bottom": bottom,
                "interior_height": bottom - top + 1,
                "main_field": (
                    {"x": x0 + main[0], "width": main[2]} if main else None
                ),
                "second_field": (
                    {"x": x0 + second[0], "width": second[2]} if second else None
                ),
            }
        )
    res["right_fields"] = fields

    heights = [f["interior_height"] for f in fields]
    res["field_interior_height_median"] = float(np.median(heights)) if heights else None
    gaps = [
        fields[i + 1]["y_top"] - fields[i]["y_bottom"] - 1
        for i in range(len(fields) - 1)
    ]
    res["field_row_gaps"] = gaps

    # 标签列起点：在每个字段行带内、主字段左缘之前找最左暗文本列
    dark = g < DARK
    label_xs = []
    for f in fields:
        if not f["main_field"]:
            continue
        band = dark[f["y_top"]:f["y_bottom"] + 1, x0:f["main_field"]["x"]]
        col_dark = band.sum(axis=0)
        cols = runs(np.where(col_dark >= 1)[0])
        if cols:
            label_xs.append(x0 + cols[0])
    res["label_first_x"] = int(np.median(label_xs)) if label_xs else None
    res["label_first_x_samples"] = label_xs

    # 主字段右界（最宽框的右缘中位数）
    right_edges = [f["main_field"]["x"] + f["main_field"]["width"] for f in fields if f["main_field"]]
    res["field_right_edge_median"] = float(np.median(right_edges)) if right_edges else None

    # 左栏列表行：左侧 300px 内暗文本投影
    left_dark = dark[:, :x0].sum(axis=1)
    left_spans = band_spans(left_dark, min_count=2, min_len=2)
    left_centers = [round((t + b) / 2, 1) for t, b in left_spans]
    res["left_list_row_centers"] = left_centers
    res["left_list_row_gaps"] = [
        round(left_centers[i + 1] - left_centers[i], 1)
        for i in range(len(left_centers) - 1)
    ]

    # 图标轨：最左 50px 内暗像素列分布
    rail = dark[:, :50]
    rail_col = rail.sum(axis=0)
    rail_cols = runs(np.where(rail_col >= 2)[0])
    res["icon_rail_columns"] = rail_cols[:10]
    return res


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--image", action="append", default=None)
    ap.add_argument(
        "--out",
        default=os.path.join(os.path.dirname(__file__), "..", "artifacts", "connect-dialog-measure"),
    )
    args = ap.parse_args()

    images = args.image or DEFAULT_IMAGES
    out_dir = os.path.abspath(args.out)
    os.makedirs(out_dir, exist_ok=True)

    summary = []
    for path in images:
        if not os.path.exists(path):
            print(f"[skip] 不存在: {path}")
            continue
        res = measure(path)
        summary.append(res)
        base = os.path.splitext(res["file"])[0]
        with open(os.path.join(out_dir, base + ".json"), "w", encoding="utf-8") as f:
            json.dump(res, f, ensure_ascii=False, indent=2)
        print(json.dumps(res, ensure_ascii=False, indent=2))

    with open(os.path.join(out_dir, "summary.json"), "w", encoding="utf-8") as f:
        json.dump(summary, f, ensure_ascii=False, indent=2)
    print(f"\n输出目录: {out_dir}")


if __name__ == "__main__":
    main()
