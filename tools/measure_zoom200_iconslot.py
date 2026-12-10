"""Measure #34 follow-up: 200% tier row pitch and icon slot linearity.

Inputs:  zoom-<tier>.png rendered by the product self-check entry point
         (DS_UI_SHOT), one real frame per tier, saved under
         artifacts/zoom-200-iconslot/ by tools/capture-zoom200.ps1.
Outputs: measurements.txt written next to the captured frames.

What is measured from the raster:
- Tree row pitch: median center-to-center distance of consecutive text-row
  bands in the left schema tree (same method as artifacts/zoom-90-tier).
- Label ink height: median height of a steady tree text band (font-size proxy).
- Tree node icon ink bbox: the second column cluster in each row (chevron is
  the first). The 16px layout slot itself is not painted, so only the glyph
  ink extents are observable; the slot box is locked by headless Bounds
  readback in artifacts/icon-size-30.
- Top toolbar icon ink bbox: reference fixed-control band (these toolbar
  glyphs do not route through UiScale.Apply).

Linearity verdict: observed icon ink ratio vs the 100% tier stays within
+/-0.15 of the zoom factor for both width and height -> "近似线性"; any
larger deviation is recorded as a registered gap. Ink extents follow glyph
stroke shapes, not the slot box, so the verdict covers ink scaling only.

Run from the repository root:  python tools/measure_zoom200_iconslot.py
"""
import os
import statistics

from PIL import Image

BASE = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                    "artifacts", "zoom-200-iconslot")
TIERS = [90, 100, 150, 200]
BRIGHT = 100
DECLARED_SLOT = 16.0
LINEAR_TOL = 0.15
PITCH_MIN, PITCH_MAX = 18.0, 48.0

TREE_BAND = (slice(100, 560), slice(20, 340))
TOOLBAR_BAND = (slice(4, 36), slice(0, 300))


def bands_1d(profile, gap=2, min_count=1):
    groups = []
    for i, count in enumerate(profile):
        if count >= min_count:
            if groups and i - groups[-1][-1] <= gap:
                groups[-1].append(i)
            else:
                groups.append([i])
    return groups


def measure_tree(gray):
    band = gray[TREE_BAND]
    profile = (band > BRIGHT).sum(axis=1)
    row_groups = bands_1d(profile, 2, 2)
    centers = [100 + sum(g) / len(g) for g in row_groups]
    pitches = [round(centers[i + 1] - centers[i], 1)
               for i in range(len(centers) - 1)]
    steady = [p for p in pitches if PITCH_MIN <= p <= PITCH_MAX]
    pitch = round(statistics.median(steady), 1) if steady else None

    icon_w, icon_h, band_h = [], [], []
    icon_boxes = []
    for group in row_groups:
        y0, y1 = group[0], group[-1]
        sub = band[y0:y1 + 1, :]
        col_profile = (sub > BRIGHT).sum(axis=0)
        clusters = bands_1d(col_profile, 3, 1)
        clusters = [(c[0], c[-1]) for c in clusters if c[-1] - c[0] + 1 >= 3]
        rows = [r for r in range(sub.shape[0]) if sub[r].sum() >= 1]
        band_h.append(rows[-1] - rows[0] + 1)
        # Skip the leading chevron cluster; the next cluster is the node icon.
        if len(clusters) >= 2:
            ix0, ix1 = clusters[1]
            w = ix1 - ix0 + 1
            h = rows[-1] - rows[0] + 1
            if 6 <= w <= 24:
                icon_w.append(w)
                icon_h.append(h)
                icon_boxes.append((ix0, ix1, rows[0], rows[-1]))

    def median(values):
        return round(statistics.median(values), 1) if values else None

    return {
        "pitch": pitch,
        "centers": [round(c, 1) for c in centers],
        "pitches": pitches,
        "icon_w": median(icon_w),
        "icon_h": median(icon_h),
        "band_h": median(band_h),
        "icon_boxes": icon_boxes,
        "icon_n": len(icon_w),
    }


def measure_toolbar(gray):
    band = gray[TOOLBAR_BAND]
    mask = band > BRIGHT
    col_profile = mask.sum(axis=0)
    clusters = bands_1d(col_profile, 3, 1)
    boxes = []
    for cluster in clusters:
        sub = mask[:, cluster[0]:cluster[-1] + 1]
        rows = [r for r in range(sub.shape[0]) if sub[r].sum() >= 1]
        if not rows:
            continue
        w = cluster[-1] - cluster[0] + 1
        h = rows[-1] - rows[0] + 1
        if w >= 6 and h >= 6:
            boxes.append((w, h))
    if not boxes:
        return None, None, []
    return (round(statistics.median(b[0] for b in boxes), 1),
            round(statistics.median(b[1] for b in boxes), 1), boxes)


rows = {}
lines = []
lines.append("# #34 follow-up: 200% tier + icon slot linearity measurements")
lines.append("")
lines.append("Frames are saved by DS_UI_SHOT after the sqlite smoke2 chain. "
             "All numbers below are measured from the raster; no layout math "
             "is back-computed. Declared references: Tokens.IconSize=16 "
             "(`src/DataSurf.Desktop/Shell/Chrome/Tokens.cs`), tree node glyph "
             "size routed through UiScale.Apply in "
             "`src/DataSurf.Desktop/Schema/Tree/SchemaTree.Nodes.cs`.")
lines.append("")
lines.append("| tier | frame | size | bytes | tree pitch (px) | label ink h (px) | "
             "tree icon ink w | h | toolbar icon ink w | h |")
lines.append("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |")

for tier in TIERS:
    path = os.path.join(BASE, f"zoom-{tier}.png")
    if not os.path.exists(path):
        lines.append(f"| {tier}% | MISSING | - | - | - | - | - | - | - | - |")
        continue
    im = Image.open(path).convert("L")
    gray = __import__("numpy").array(im)
    w, h = im.size
    tree = measure_tree(gray)
    tb_w, tb_h, tb_boxes = measure_toolbar(gray)
    size_bytes = os.path.getsize(path)
    rows[tier] = {"tree": tree, "tb": (tb_w, tb_h, tb_boxes),
                  "bytes": size_bytes, "size": f"{w}x{h}"}
    lines.append(
        f"| {tier}% | zoom-{tier}.png | {w}x{h} | {size_bytes} | "
        f"{tree['pitch']} | {tree['band_h']} | {tree['icon_w']} | {tree['icon_h']} | "
        f"{tb_w} | {tb_h} |")

lines.append("")
lines.append("## Icon slot linearity check (tree node glyphs)")
lines.append("")
lines.append("Expected layout slot = 16 DIP x factor. Observed figures are glyph "
             "ink medians, not the slot box; the slot itself is not raster-"
             "observable in this headless chain.")
lines.append("")
lines.append("| tier | factor | expected slot DIP | observed ink w | ink h | "
             "ink w ratio vs 100% | ink h ratio vs 100% | w delta vs factor | "
             "h delta vs factor | verdict |")
lines.append("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |")

base = rows.get(100)
for tier in TIERS:
    if tier not in rows:
        lines.append(f"| {tier}% | - | - | - | - | - | - | - | - | frame missing |")
        continue
    factor = tier / 100.0
    tree = rows[tier]["tree"]
    expected = round(DECLARED_SLOT * factor, 1)
    if base and base["tree"]["icon_w"]:
        rw = round(tree["icon_w"] / base["tree"]["icon_w"], 2)
        rh = round(tree["icon_h"] / base["tree"]["icon_h"], 2)
        dw = round(abs(rw - factor), 2)
        dh = round(abs(rh - factor), 2)
        verdict = "近似线性" if dw <= LINEAR_TOL and dh <= LINEAR_TOL else "偏离登记"
    else:
        rw = rh = dw = dh = "-"
        verdict = "基线缺失"
    lines.append(
        f"| {tier}% | {factor} | {expected} | {tree['icon_w']} | {tree['icon_h']} | "
        f"{rw} | {rh} | {dw} | {dh} | {verdict} |")

lines.append("")
lines.append("## 200% tier row pitch against established tiers")
lines.append("")
established = {90: 21.9, 100: 24.2, 125: 29.5, 150: 36.0}
lines.append("| tier | pitch this batch (px) | established pitch (px) |")
lines.append("| --- | --- | --- |")
for tier in TIERS:
    pitch = rows[tier]["tree"]["pitch"] if tier in rows else None
    prev = established.get(tier, "-")
    lines.append(f"| {tier}% | {pitch} | {prev} |")
if 200 in rows:
    lines.append("")
    lines.append(f"- 200% expected row height: BaseRowHeight 24 DIP x 2 = 48px; "
                 f"observed pitch {rows[200]['tree']['pitch']}px.")

lines.append("")
lines.append("Notes:")
lines.append("- Tree row pitch is the median center-to-center distance of "
             "consecutive tree text bands; raw centers/pitches are below.")
lines.append("- The tree icon ink cluster is the second column cluster after "
             "the leading chevron; glyph stroke shapes vary per icon, so ink "
             "extents are an observation only, not the 16px placeholder box.")
lines.append("- Top toolbar glyphs are sized by Tokens.IconSize directly and "
             "do not route through UiScale.Apply; their ink stays near the "
             "100% size across tiers, which is the fixed-control reference "
             "band, not a scaling sample.")
lines.append("- Supported tiers are 90/100/125/150/200; 125% was not "
             "re-captured in this batch, its established pitch stays in "
             "artifacts/zoom-90-tier/measurements.txt.")

for tier in TIERS:
    if tier not in rows:
        continue
    tree = rows[tier]["tree"]
    lines.append("")
    lines.append(f"## zoom-{tier}.png")
    lines.append(f"- tree centers: {tree['centers']}")
    lines.append(f"- tree pitches: {tree['pitches']} -> median {tree['pitch']}")
    lines.append(f"- label ink heights: n={tree['icon_n']} median={tree['band_h']}")
    lines.append(f"- tree icon ink boxes (x0,x1,y0,y1): {tree['icon_boxes']}")
    lines.append(f"- toolbar icon ink boxes (w,h): {rows[tier]['tb'][2]}")

out = os.path.join(BASE, "measurements.txt")
with open(out, "w", encoding="utf-8") as f:
    f.write("\n".join(lines) + "\n")
print("wrote", out)
for line in lines:
    print(line)
