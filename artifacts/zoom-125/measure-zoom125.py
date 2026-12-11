"""P2-2 125% zoom-tier evidence measurements.

Raster-only pixel statistics over the frames in this directory. No layout
inference; DIP figures are conversions of measured pixels using the declared
render scale. Frames:
  - main-window-125.png: real zoomPercent=125 shell frame, offscreen RTB.
  - settings-*-125.png / dialog-*-125.png: RTB resolution scale-up at 1.25.

Usage:
    python artifacts/zoom-125/measure-zoom125.py
"""
import os
import statistics

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
BRIGHT = 100


def load(path):
    return np.array(Image.open(path).convert("L"))


def text_clusters(band, min_pixels=2, min_height=2):
    """Cluster bright text pixels by row; return (clusters, centers)."""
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


def ink_heights(clusters):
    return [c[-1] - c[0] + 1 for c in clusters]


def tree_row_spacing(arr, x0=0, x1=310, y_start=130):
    band = arr[y_start:, x0:x1]
    clusters, centers = text_clusters(band)
    centers = [c + y_start for c in centers]
    if len(centers) < 3:
        return [], []
    diffs = [round(centers[i + 1] - centers[i], 2) for i in range(len(centers) - 1)]
    return centers, diffs


def label_row_spacing(arr, x0, x1, y0=0, y1=None):
    h = arr.shape[0]
    y1 = y1 or h
    band = arr[y0:y1, x0:x1]
    clusters, centers = text_clusters(band)
    centers = [c + y0 for c in centers]
    if len(centers) < 3:
        return clusters, centers, []
    diffs = [round(centers[i + 1] - centers[i], 2) for i in range(len(centers) - 1)]
    return clusters, centers, diffs


def median(values):
    return round(statistics.median(values), 2) if values else None


def main():
    lines = []
    out = lines.append

    # --- Main shell, real zoomPercent=125 -------------------------------------
    main = os.path.join(HERE, "main-window-125.png")
    if os.path.exists(main):
        a = load(main)
        h, w = a.shape
        band = a[130:, 0:310]
        clusters, centers = text_clusters(band)
        centers = [c + 130 for c in centers]
        if len(centers) >= 3:
            diffs = [round(centers[i + 1] - centers[i], 2) for i in range(len(centers) - 1)]
        else:
            diffs = []
        out(f"== main-window-125.png ({w}x{h}), real zoomPercent=125, capture=offscreen-rtb")
        out(f"  tree node rows detected: {len(centers)}")
        out(f"  tree row center spacing px: {diffs}")
        if diffs:
            out(f"  tree row center spacing median px: {median(diffs)}")
            out(f"  tree row center spacing median DIP (/1.25): {round(median(diffs)/1.25, 2)}")
        ink = ink_heights(clusters)
        if ink:
            out(f"  tree label ink height px: {ink} median: {median(ink)}")
        out("  note: 496.5 px gap is the empty-body region below the tree (no text rows).")
        out("")

    # --- Settings pages, RTB scale 1.25 --------------------------------------
    for slug in ("appearance", "keymap", "editor", "data-sources", "sql-execution",
                 "grid-export", "diagnostics"):
        f = os.path.join(HERE, f"settings-{slug}-125.png")
        if not os.path.exists(f):
            continue
        a = load(f)
        h, w = a.shape
        clusters, centers, diffs = label_row_spacing(a, x0=300, x1=760, y0=120)
        out(f"== settings-{slug}-125.png ({w}x{h}), RTB scale=1.25")
        out(f"  field label rows detected: {len(centers)}")
        out(f"  label row center spacing px: {diffs}")
        if diffs:
            out(f"  label row center spacing median px: {median(diffs)}")
            out(f"  label row center spacing median DIP (/1.25): {round(median(diffs)/1.25, 2)}")
        ink = ink_heights(clusters)
        if ink:
            out(f"  label ink height px: {ink} median: {median(ink)}")
        out("  note: clusters mix group headings, subtitles and field labels; the median")
        out("        is a mixed row pitch, not a pure field-label pitch.")
        out("")

    # --- Connect dialog, RTB scale 1.25 ---------------------------------------
    for slug in ("general", "options"):
        f = os.path.join(HERE, f"dialog-{slug}-125.png")
        if not os.path.exists(f):
            continue
        a = load(f)
        h, w = a.shape
        clusters, centers, diffs = label_row_spacing(a, x0=350, x1=430, y0=120)
        out(f"== dialog-{slug}-125.png ({w}x{h}), RTB scale=1.25")
        out(f"  field label rows detected: {len(centers)}")
        out(f"  label row center spacing px: {diffs}")
        if diffs:
            out(f"  label row center spacing median px: {median(diffs)}")
            out(f"  label row center spacing median DIP (/1.25): {round(median(diffs)/1.25, 2)}")
        ink = ink_heights(clusters)
        if ink:
            out(f"  label ink height px: {ink} median: {median(ink)}")
        out("")

    report = "\n".join(lines)
    print(report)
    with open(os.path.join(HERE, "measurements.txt"), "w", encoding="utf-8", newline="\r\n") as fh:
        fh.write(report + "\n")


if __name__ == "__main__":
    main()
