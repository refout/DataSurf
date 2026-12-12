"""P2-5 dark high-zoom evidence measurements.

Raster-only pixel statistics over the frames in this directory. No layout
inference; DIP figures are conversions of measured pixels using the declared
render scale.

Frames:
  - main-dark-solid-100/150/200.png, main-dark-system-100.png: real
    zoomPercent shell frames, offscreen RTB.
  - settings-*-dark-150/200.png: settings window RTB resolution scale-up
    at 1.5 / 2.0; controls lay out at 100% logic size.

Usage:
    python artifacts/zoom-dark-hi/measure-dark-hi.py
"""
import os
import statistics

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
BRIGHT = 100

MAIN_FRAMES = [
    ("main-dark-solid-100.png", 1.0),
    ("main-dark-solid-150.png", 1.5),
    ("main-dark-solid-200.png", 2.0),
    ("main-dark-system-100.png", 1.0),
]

SETTING_FRAMES = [
    ("settings-editor-dark-150.png", 1.5),
    ("settings-data-sources-dark-150.png", 1.5),
    ("settings-sql-execution-dark-150.png", 1.5),
    ("settings-grid-export-dark-150.png", 1.5),
    ("settings-diagnostics-dark-150.png", 1.5),
    ("settings-editor-dark-200.png", 2.0),
    ("settings-data-sources-dark-200.png", 2.0),
    ("settings-sql-execution-dark-200.png", 2.0),
    ("settings-grid-export-dark-200.png", 2.0),
    ("settings-diagnostics-dark-200.png", 2.0),
]


def load(path):
    return np.array(Image.open(path).convert("L"))


def text_clusters(band, min_pixels=2, min_height=2):
    prof = (band > BRIGHT).sum(axis=1)
    rows = np.where(prof >= min_pixels)[0]
    clusters = []
    for y in rows:
        if clusters and y - clusters[-1][-1] <= 2:
            clusters[-1].append(int(y))
        else:
            clusters.append([int(y)])
    clusters = [c for c in clusters if len(c) >= min_height]
    centers = [(c[0] + c[-1]) / 2 for c in clusters]
    return clusters, centers


def median(values):
    return round(statistics.median(values), 2) if values else None


def measure_main(filename, factor):
    path = os.path.join(HERE, filename)
    if not os.path.exists(path):
        return None
    a = load(path)
    h, w = a.shape
    size_bytes = os.path.getsize(path)
    band = a[130:, 0:310]
    clusters, centers = text_clusters(band)
    centers = [c + 130 for c in centers]
    if len(centers) >= 3:
        diffs = [round(centers[i + 1] - centers[i], 2) for i in range(len(centers) - 1)]
    else:
        diffs = []
    ink = [c[-1] - c[0] + 1 for c in clusters]
    return {
        "file": filename,
        "size": (w, h),
        "bytes": size_bytes,
        "factor": factor,
        "rows": len(centers),
        "centers": centers,
        "pitches": diffs,
        "pitch_px": median(diffs),
        "pitch_dip": round(median(diffs) / factor, 2) if diffs else None,
        "ink_px": ink,
        "ink_median": median(ink),
        "clusters": clusters,
    }


def measure_setting(filename, factor):
    path = os.path.join(HERE, filename)
    if not os.path.exists(path):
        return None
    a = load(path)
    h, w = a.shape
    size_bytes = os.path.getsize(path)
    clusters, centers = text_clusters(a[120:, 300:760])
    centers = [c + 120 for c in centers]
    if len(centers) >= 3:
        diffs = [round(centers[i + 1] - centers[i], 2) for i in range(len(centers) - 1)]
    else:
        diffs = []
    ink = [c[-1] - c[0] + 1 for c in clusters]
    return {
        "file": filename,
        "size": (w, h),
        "bytes": size_bytes,
        "factor": factor,
        "rows": len(centers),
        "pitches": diffs,
        "pitch_px": median(diffs),
        "pitch_dip": round(median(diffs) / factor, 2) if diffs else None,
        "ink_px": ink,
        "ink_median": median(ink),
        "clusters": clusters,
    }


def main():
    main = [m for m in (measure_main(f, fct) for f, fct in MAIN_FRAMES) if m]
    settings = [m for m in (measure_setting(f, fct) for f, fct in SETTING_FRAMES) if m]

    lines = []
    geo = []
    for m in main:
        lines.append(
            f"== {m['file']} ({m['size'][0]}x{m['size'][1]}), real zoomPercent="
            f"{int(m['factor']*100)}, capture=offscreen-rtb"
        )
        lines.append(f"  tree node rows detected: {m['rows']}")
        lines.append(f"  tree row center spacing px: {m['pitches']}")
        if m["pitches"]:
            lines.append(f"  tree row center spacing median px: {m['pitch_px']}")
            lines.append(f"  tree row center spacing median DIP (/{m['factor']}): {m['pitch_dip']}")
        lines.append(f"  tree label ink height px: {m['ink_px']} median: {m['ink_median']}")
        lines.append("")
        geo.append(
            f"== {m['file']} {m['size'][0]}x{m['size'][1]} {m['bytes']}B, factor={m['factor']}"
        )
        geo.append(f"  tree centers: {m['centers']}")
        geo.append(f"  label ink boxes (y0,y1): {[(c[0], c[-1]) for c in m['clusters']]}")
        geo.append("")

    for m in settings:
        lines.append(
            f"== {m['file']} ({m['size'][0]}x{m['size'][1]}), RTB scale={m['factor']}"
        )
        lines.append(f"  field label rows detected: {m['rows']}")
        lines.append(f"  label row center spacing px: {m['pitches']}")
        if m["pitches"]:
            lines.append(f"  label row center spacing median px: {m['pitch_px']}")
            lines.append(f"  label row center spacing median DIP (/{m['factor']}): {m['pitch_dip']}")
        lines.append(f"  label ink height px: {m['ink_px']} median: {m['ink_median']}")
        lines.append(
            "  note: clusters mix group headings, subtitles and field labels; the median"
        )
        lines.append("        is a mixed row pitch, not a pure field-label pitch.")
        lines.append("")
        geo.append(
            f"== {m['file']} {m['size'][0]}x{m['size'][1]} {m['bytes']}B, scale={m['factor']}"
        )
        geo.append(f"  label pitches: {m['pitches']}")
        geo.append(f"  label ink heights: {m['ink_px']}")
        geo.append(f"  label ink boxes (y0,y1): {[(c[0], c[-1]) for c in m['clusters']]}")
        geo.append("")

    measurements = "\n".join(lines).rstrip() + "\n"
    geometry = "\n".join(geo).rstrip() + "\n"
    with open(os.path.join(HERE, "measurements.txt"), "w", encoding="utf-8", newline="\r\n") as fh:
        fh.write(measurements)
    with open(os.path.join(HERE, "geometry.txt"), "w", encoding="utf-8", newline="\r\n") as fh:
        fh.write(geometry)
    print(measurements)


if __name__ == "__main__":
    main()
