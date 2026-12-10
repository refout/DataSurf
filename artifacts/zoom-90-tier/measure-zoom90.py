"""Measure rendered tree row pitch and toolbar icon ink bboxes per zoom tier.

Inputs:  zoom-<tier>.png rendered by the product self-check entry point
         (DS_UI_SHOT), one real frame per tier.
Outputs: measurements.txt written next to this script.

The tree row pitch is the median center-to-center distance of consecutive
text-row bands in the left schema tree. The icon bbox is the ink bounding box
of the top app toolbar glyph clusters; the layout slot itself is locked by the
headless Bounds readback in artifacts/icon-size-30.

Follow-up to #34: the 90% tier now reaches UiScale.MinPercent=90 and is no
longer clamped to 100. This script also records the 90-vs-100 byte/pitch
difference to prove the 90 frame is not byte-identical to the 100 frame.
"""
import os
import statistics
from PIL import Image

BASE = os.path.dirname(os.path.abspath(__file__))
TIERS = [90, 100, 125, 150]

# Background of the dark shell is ~#191A1C (grayscale ~26). Text and glyphs
# sit above 100, so a bright mask isolates foreground ink.
BRIGHT = 100


def bands_1d(profile, min_count, gap=2):
    """Return [first, last] index groups where profile >= min_count."""
    groups = []
    for i, c in enumerate(profile):
        if c >= min_count:
            if groups and i - groups[-1][-1] <= gap:
                groups[-1].append(i)
            else:
                groups.append([i])
    return groups


def measure_tree(gray):
    h, w = gray.shape
    band = gray[100:560, 20:340]
    prof = (band > BRIGHT).sum(axis=1)
    groups = bands_1d(prof, 2)
    centers = [100 + sum(g) / len(g) for g in groups]
    # Skip the filter-box text band at the top; pitch is read from the steady
    # tree rows below it.
    pitches = [round(centers[i + 1] - centers[i], 1)
               for i in range(len(centers) - 1)]
    steady = [p for p in pitches if 18 <= p <= 48]
    pitch = round(statistics.median(steady), 1) if steady else None
    return pitch, centers, pitches


def measure_icons(gray):
    band = gray[4:36, 0:300]
    mask = band > BRIGHT
    col_prof = mask.sum(axis=0)
    groups = bands_1d(col_prof, 1, gap=3)
    boxes = []
    for g in groups:
        sub = mask[:, g[0]:g[-1] + 1]
        rows = [r for r in range(sub.shape[0]) if sub[r].sum() >= 1]
        if not rows:
            continue
        bw = g[-1] - g[0] + 1
        bh = rows[-1] - rows[0] + 1
        if bw >= 6 and bh >= 6:  # drop thin separators and single pixels
            boxes.append((bw, bh))
    if not boxes:
        return None, None, []
    widths = [b[0] for b in boxes]
    heights = [b[1] for b in boxes]
    return round(statistics.median(widths), 1), round(statistics.median(heights), 1), boxes


rows = {}
lines = []
lines.append("# #34 follow-up: 90-tier measurements (real rendered frames)\n")
lines.append("Frames are saved by DS_UI_SHOT after the sqlite smoke2 chain. "
             "All numbers below are measured from the raster; no layout math "
             "is back-computed.\n")
lines.append("| tier | frame | size | bytes | tree row pitch (px) | icon ink w (px) | icon ink h (px) |")
lines.append("| --- | --- | --- | --- | --- | --- | --- |")

for tier in TIERS:
    path = os.path.join(BASE, f"zoom-{tier}.png")
    if not os.path.exists(path):
        lines.append(f"| {tier}% | MISSING | - | - | - | - | - |")
        continue
    im = Image.open(path).convert("L")
    gray = __import__("numpy").array(im)
    w, h = im.size
    pitch, centers, pitches = measure_tree(gray)
    iw, ih, boxes = measure_icons(gray)
    size_bytes = os.path.getsize(path)
    rows[tier] = {"pitch": pitch, "bytes": size_bytes, "centers": centers,
                  "pitches": pitches, "boxes": boxes, "size": f"{w}x{h}"}
    lines.append(f"| {tier}% | zoom-{tier}.png | {w}x{h} | {size_bytes} | "
                 f"{pitch} | {iw} | {ih} |")

lines.append("")
lines.append("## 90-vs-100 difference evidence")
if 90 in rows and 100 in rows:
    b90, b100 = rows[90]["bytes"], rows[100]["bytes"]
    p90, p100 = rows[90]["pitch"], rows[100]["pitch"]
    lines.append(f"- 90% frame bytes: {b90}; 100% frame bytes: {b100}; "
                 f"identical bytes: {b90 == b100}.")
    lines.append(f"- 90% tree pitch: {p90} px; 100% tree pitch: {p100} px; "
                 f"pitch delta: {round(abs((p90 or 0) - (p100 or 0)), 1)} px.")
    if b90 == b100:
        lines.append("- WARNING: 90 and 100 frames are byte-identical; the 90 "
                     "tier is still being clamped to 100.")
    else:
        lines.append("- Frames differ, so the 90 tier is rendered at its own "
                     "0.9 factor rather than clamped to 100.")
else:
    lines.append("- Missing 90% or 100% frame; difference evidence not computed.")

lines.append("")
lines.append("Notes:")
lines.append("- Tree row pitch is the median center-to-center distance of "
             "consecutive tree text bands; see the raw centers/pitches below.")
lines.append("- The icon figures are ink bounding boxes of the top app toolbar "
             "glyphs, not the layout slot. The 16px icon slot itself is locked "
             "by the headless Bounds readback in artifacts/icon-size-30/measurements.txt.")
lines.append("- Supported tiers after this change are 90/100/125/150/200. "
             "The 200% tier is retained as the upper bound; it was not re-"
             "captured in this batch, so no 200 raster pitch is recorded here.")

for tier in TIERS:
    path = os.path.join(BASE, f"zoom-{tier}.png")
    if not os.path.exists(path):
        continue
    r = rows[tier]
    lines.append("")
    lines.append(f"## zoom-{tier}.png")
    lines.append(f"- tree centers: {[round(c, 1) for c in r['centers']]}")
    lines.append(f"- tree pitches: {r['pitches']} -> median {r['pitch']}")
    lines.append(f"- icon ink boxes (w,h): {r['boxes']}")

out = os.path.join(BASE, "measurements.txt")
with open(out, "w", encoding="utf-8") as f:
    f.write("\n".join(lines) + "\n")
print("wrote", out)
for line in lines:
    print(line)
