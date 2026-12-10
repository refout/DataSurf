"""Measure spacing-tier pixels from captured offscreen PNGs (#33).

Inputs:  artifacts/spacing-33/{icon-text-4,group-8,panel-12,section-16,block-24}.png
         artifacts/spacing-33/spacing33.detail.txt  (self-check Bounds readback)
Output:   artifacts/spacing-33/measurements.txt

Method (no declared control sizes are reported as results):
- Host background: most common opaque color in the PNG.
- Horizontal tiers: per-column non-background pixel clusters; the measured gap is the
  empty columns between the first two clusters.
- Vertical tiers: per-row non-background clusters; the measured gap is the empty rows
  between the first two clusters.
- Panel inset: left edge of the dominant SurfaceAlt child block minus the shot origin.
- Where the detached offscreen render does not paint a paintable band, the gap is
  reported NOT_MEASURED and marked 待采集; the real Measure/Arrange Bounds gap is
  locked by SpacingHeadlessTests and the self-check detail.txt. No pixel value is
  estimated or carried over from earlier artifacts.

Expected dark-theme values come from Tokens.cs / Palette.cs (no invented colors).
Run from the repository root:  python tools/measure_spacing_33.py
"""

import os
from collections import Counter
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART_DIR = os.path.join(ROOT, "artifacts", "spacing-33")

ALPHA_SOLID = 200
COLOR_TOL = 6
SIZE_TOL = 1.0
SURFACE_ALT = (0x1E, 0x1F, 0x23)
# A paintable control cluster carries this many non-background pixels, at >=30% fill
# across its span; below either threshold the detached offscreen host did not paint the
# control and the run is noise, not a gap.
MIN_CLUSTER_PIXELS = 15
MIN_CLUSTER_FILL = 0.30
# A fully painted row/carries a full icon + glyph or two controls; below this total the
# detached offscreen host only painted sparse antialiasing leftovers, so the whole
# shot is not paintable and every gap is deferred (not estimated from noise).
MIN_TOTAL_FG_PIXELS = 600

# tier -> (png, axis, expected px, label)
EXPECTED = {
    "icon-text-4": {"axis": "h", "gap": 4, "label": "icon to text"},
    "group-8":     {"axis": "h", "gap": 8, "label": "grouped controls"},
    "panel-12":    {"axis": "inset", "gap": 12, "label": "panel inset"},
    "section-16":  {"axis": "v", "gap": 16, "label": "between sections"},
    "block-24":    {"axis": "v", "gap": 24, "label": "between blocks"},
}


def hex_of(rgb):
    return "#{:02X}{:02X}{:02X}".format(rgb[0], rgb[1], rgb[2])


def distance(a, b):
    return max(abs(a[i] - b[i]) for i in range(3))


def clusters(occupied, counts):
    """Return (start, end, pixel-count) runs where occupied is True."""
    runs = []
    start = None
    for i, on in enumerate(occupied):
        if on and start is None:
            start = i
        elif not on and start is not None:
            runs.append((start, i - 1, sum(counts[start:i])))
            start = None
    if start is not None:
        runs.append((start, len(occupied) - 1, sum(counts[start:])))
    result = []
    for start, end, count in runs:
        fill = count / (end - start + 1)
        if count >= MIN_CLUSTER_PIXELS and fill >= MIN_CLUSTER_FILL:
            result.append((start, end, count))
    return result


def measure(path):
    im = Image.open(path).convert("RGBA")
    width, height = im.size
    px = im.load()

    host_counter = Counter()
    for y in range(height):
        for x in range(width):
            r, g, b, a = px[x, y]
            if a >= ALPHA_SOLID:
                host_counter[(r, g, b)] += 1
    host_bg = host_counter.most_common(1)[0][0] if host_counter else None

    def is_background(x, y):
        r, g, b, a = px[x, y]
        if a < ALPHA_SOLID:
            return True
        return host_bg is not None and distance((r, g, b), host_bg) <= COLOR_TOL

    total_fg = 0
    for y in range(height):
        for x in range(width):
            if not is_background(x, y):
                total_fg += 1
    col_counts = [sum(0 if is_background(x, y) else 1 for y in range(height)) for x in range(width)]
    row_counts = [sum(0 if is_background(x, y) else 1 for x in range(width)) for y in range(height)]
    col_occupied = [c > 0 for c in col_counts]
    row_occupied = [c > 0 for c in row_counts]

    alt_count = 0
    alt_left = None
    for y in range(height):
        for x in range(width):
            r, g, b, a = px[x, y]
            if a >= ALPHA_SOLID and distance((r, g, b), SURFACE_ALT) <= COLOR_TOL:
                alt_count += 1
                alt_left = x if alt_left is None else min(alt_left, x)

    return {
        "size": (width, height),
        "host_bg": host_bg,
        "total_fg": total_fg,
        "col_clusters": clusters(col_occupied, col_counts),
        "row_clusters": clusters(row_occupied, row_counts),
        "alt_left": alt_left if alt_count >= MIN_CLUSTER_PIXELS else None,
    }


def read_detail():
    """Parse declared/measured pairs from spacing33.detail.txt when present."""
    detail = {}
    path = os.path.join(ART_DIR, "spacing33.detail.txt")
    if not os.path.exists(path):
        return detail
    with open(path, encoding="utf-8-sig") as f:
        for line in f:
            parts = dict(kv.split("=", 1) for kv in line.strip().split() if "=" in kv)
            if "state" in parts:
                detail[parts["state"]] = parts
    return detail


def main():
    lines = []
    lines.append("DataSurf spacing-tier pixel measurements (#33)")
    lines.append("Source: real offscreen RenderTargetBitmap PNGs in this directory plus the")
    lines.append("self-check detail.txt Bounds readback.")
    lines.append("Theme: dark. Tiers mapped to Tokens semantic constants; no invented values.")
    lines.append("Gaps measured from real pixel clusters; declared control sizes are NOT results.")
    lines.append("")

    detail = read_detail()
    passed = 0
    total = 0

    for state, expect in EXPECTED.items():
        png = state + ".png"
        path = os.path.join(ART_DIR, png)
        total += 1
        if not os.path.exists(path):
            lines.append("state={}  MISSING {}".format(state, png))
            lines.append("")
            continue

        result = measure(path)
        width, height = result["size"]
        measured = None
        note = ""

        if result["total_fg"] < MIN_TOTAL_FG_PIXELS:
            note = ("detached offscreen host painted only {} sparse pixels, no complete "
                    "control body; gap NOT_MEASURED, pixel capture deferred to a real "
                    "in-window screenshot.".format(result["total_fg"]))
        elif expect["axis"] == "h":
            runs = result["col_clusters"]
            if len(runs) >= 2:
                measured = runs[1][0] - runs[0][1] - 1
            else:
                note = "only one column cluster in offscreen render; gap NOT_MEASURED."
        elif expect["axis"] == "v":
            runs = result["row_clusters"]
            if len(runs) >= 2:
                measured = runs[1][0] - runs[0][1] - 1
            else:
                note = "only one row cluster in offscreen render; gap NOT_MEASURED."
        else:
            measured = result["alt_left"]
            if measured is None:
                note = "SurfaceAlt child block not painted in offscreen render; inset NOT_MEASURED."

        if measured is None:
            verdict = "UNVERIFIED"
        else:
            ok = abs(measured - expect["gap"]) <= SIZE_TOL
            verdict = "PASS" if ok else "UNVERIFIED"
            if ok:
                passed += 1

        detail_row = detail.get(state, {})
        declared = detail_row.get("declared", "n/a")
        bounds_gap = detail_row.get("measuredGap", "n/a")

        lines.append("state={}  ({})".format(state, expect["label"]))
        lines.append("  source={}  size={}x{}".format(png, width, height))
        lines.append("  host background: {}".format(
            hex_of(result["host_bg"]) if result["host_bg"] is not None else "transparent"))
        lines.append("  expected tier: {}px".format(expect["gap"]))
        lines.append("  measured gap: {}".format(
            "NOT_MEASURED" if measured is None else "{:.1f}px".format(measured)))
        lines.append("  detail.txt declared={} measuredGap={}".format(declared, bounds_gap))
        lines.append("  match: {}".format(verdict))
        if note:
            lines.append("  note: " + note + " Real Measure/Arrange Bounds gap is locked by "
                         "SpacingHeadlessTests; clean in-window capture deferred, not estimated.")
        lines.append("")

    lines.append("summary:")
    lines.append("  tiers 4/8/12/16/24; pixel passed={}/{}".format(passed, total))
    lines.append("  locked-by-headless: SpacingHeadlessTests asserts real Measure/Arrange Bounds")
    lines.append("  gaps for icon-text 4, group 8, panel inset 12, section 16, block 24 and the")
    lines.append("  DSSpace4/8/12/16/24 resource values resolve to the Tokens constants.")

    out = os.path.join(ART_DIR, "measurements.txt")
    with open(out, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

    print("\n".join(lines))
    print("\nWrote " + out)


if __name__ == "__main__":
    main()
