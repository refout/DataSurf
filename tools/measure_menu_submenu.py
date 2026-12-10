"""Measure menu submenu geometry, checked state and overlay container evidence (#66).

Inputs:
  artifacts/menu-submenu/evidence-window.png  (dark host, CopyFromScreen or RTB fallback)
  artifacts/menu-submenu/geometry.txt        (control readback: brushes, geometry, shadow)
  artifacts/menu-submenu/submenu-child.png   (offscreen single-item sample)
  artifacts/menu-submenu/menu-checked.png    (offscreen checked sample)
  artifacts/menu-submenu/menu-separator.png  (offscreen separator sample)

Outputs:
  artifacts/menu-submenu/measurements.txt

Two evidence layers:
  1. Readback: control instance brushes and layout values from geometry.txt, compared
     against declared constants. These are locked by headless assertions as well.
  2. Pixel bands: scanned from PNG frames. The real flyout popup lives in a detached
     top-level; if the session screen DC is unavailable the popup body is not painted
     into the host RTB frame, and the band is marked NOT MEASURED with the reason
     instead of filling a declared value in as a measurement. Offscreen sample frames
     supplement glyph/foreground scans but do not represent real popup layout.

Declared constants:
  overlay body #1E1F23 (SurfaceAlt), radius 4, shadow OffsetY=4 Blur=12 A=90,
  item height 24, padding 8,0,8,0, font 12, foreground #C5C8CE (Text).
  Separator: no DataGrip declared spec; measured color recorded without comparison.

Run from the repository root:  python tools/measure_menu_submenu.py --outdir <dir>
"""

import argparse
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_DIR = os.path.join(ROOT, "artifacts", "menu-submenu")

# Dark palette.
DECLARED_BODY = np.array([30, 31, 35])        # Palette.SurfaceAlt #1E1F23
DECLARED_TEXT = np.array([197, 200, 206])     # Palette.Text #C5C8CE
DECLARED_HEIGHT = 24.0
DECLARED_PADDING = (8.0, 0.0, 8.0, 0.0)
DECLARED_FONT = 12.0
DECLARED_RADIUS = 4.0
DECLARED_SHADOW_OFFSET_Y = 4.0
DECLARED_SHADOW_BLUR = 12.0
DECLARED_SHADOW_ALPHA = 90

COLOR_TOL = 8


def parse_geom(path):
    geom = {}
    if not os.path.isfile(path):
        return geom
    with open(path, encoding="utf-8-sig") as f:
        for raw in f:
            line = raw.strip()
            if "=" in line:
                key, value = line.split("=", 1)
                geom[key.strip()] = value.strip()
    return geom


def hex_to_rgb(value):
    if not value or value == "none":
        return None
    token = value.split()[0].lstrip("#")
    if len(token) < 6:
        return None
    return np.array([int(token[0:2], 16), int(token[2:4], 16), int(token[4:6], 16)])


def channel_delta(measured, declared):
    if measured is None:
        return "n/a"
    return int(np.max(np.abs(measured - declared)))


def load_png(path):
    if not os.path.isfile(path):
        return None
    img = Image.open(path).convert("RGBA")
    return np.array(img)


def light_mask(px):
    return px[:, :, :3].astype(int).mean(axis=2) >= 140


def percentile_color(px, mask, q=75):
    pts = px[:, :, :3][mask]
    if pts.size == 0:
        return None
    return np.percentile(pts, q, axis=0).astype(int)


def median_color(px, mask):
    pts = px[:, :, :3][mask]
    if pts.size == 0:
        return None
    return np.median(pts, axis=0).astype(int)


def hex_str(color):
    if color is None:
        return "n/a"
    return "#{:02X}{:02X}{:02X}".format(int(color[0]), int(color[1]), int(color[2]))


def readback_float(geom, key):
    value = geom.get(key)
    try:
        return float(value)
    except (TypeError, ValueError):
        return None


def compare_float(name, measured, declared, tol=0.5):
    if measured is None:
        return f"  {name}: readback missing", "residual"
    delta = abs(measured - declared)
    verdict = "PASS" if delta <= tol else "FAIL"
    return f"  {name}: measured={measured:.1f} declared={declared:.1f} delta={delta:.1f}", verdict


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--outdir", default=DEFAULT_DIR)
    args = ap.parse_args()
    outdir = args.outdir

    geom_path = os.path.join(outdir, "geometry.txt")
    geom = parse_geom(geom_path)
    capture = geom.get("capture", "screen")

    failures = []
    residuals = []
    lines = [
        "DataSurf menu submenu / checked-state / overlay container evidence (#66)",
        "Readback comes from geometry.txt control instance values; pixel bands are scanned",
        "from PNG frames only. Offscreen sample frames supplement but do not replace popup capture.",
        "",
        "Declared constants:",
        "  overlay body #1E1F23 (SurfaceAlt), radius 4, shadow OffsetY=4 Blur=12 A=90,",
        "  item height 24, padding 8,0,8,0, font 12, foreground #C5C8CE (Text).",
        "  Separator: no DataGrip declared spec; measured color recorded without comparison.",
        "",
        f"capture mode: {capture}",
        "",
    ]

    # 1. Readback: presenter overlay.
    lines.append("[1] Presenter overlay container (readback)")
    body_rgb = hex_to_rgb(geom.get("presenter.background", "none"))
    body_delta = channel_delta(body_rgb, DECLARED_BODY)
    if body_rgb is None:
        failures.append("presenter-body-readback")
        lines.append("  body: readback missing")
    else:
        verdict = "PASS" if body_delta != "n/a" and int(body_delta) <= COLOR_TOL else "FAIL"
        lines.append(f"  body: measured={hex_str(body_rgb)} declared=#1E1F23 max channel delta={body_delta}")
        if verdict == "FAIL":
            failures.append("presenter-body-readback")

    line, verdict = compare_float("radius", readback_float(geom, "presenter.radius"), DECLARED_RADIUS)
    lines.append(line)
    if verdict == "FAIL":
        failures.append("presenter-radius-readback")

    shadow_count = geom.get("presenter.shadowCount")
    line, verdict = compare_float("shadow OffsetY", readback_float(geom, "presenter.shadowOffsetY"), DECLARED_SHADOW_OFFSET_Y)
    lines.append(line)
    if verdict == "FAIL":
        failures.append("shadow-offset-readback")
    line, verdict = compare_float("shadow Blur", readback_float(geom, "presenter.shadowBlur"), DECLARED_SHADOW_BLUR)
    lines.append(line)
    if verdict == "FAIL":
        failures.append("shadow-blur-readback")

    shadow_alpha = readback_float(geom, "presenter.shadowAlpha")
    line, verdict = compare_float("shadow Alpha", shadow_alpha, float(DECLARED_SHADOW_ALPHA))
    lines.append(line)
    if verdict == "FAIL":
        failures.append("shadow-alpha-readback")
    lines.append(f"  shadow count: {shadow_count}")
    if shadow_count in (None, "0", "n/a"):
        residuals.append("presenter-shadow-pixel")
    lines.append("")

    # 2. Readback: submenu child row geometry and foreground.
    lines.append("[2] Submenu child row (readback)")
    line, verdict = compare_float("item height", readback_float(geom, "submenu.child.minHeight"), DECLARED_HEIGHT)
    lines.append(line)
    if verdict == "FAIL":
        failures.append("child-height-readback")
    line, verdict = compare_float("font size", readback_float(geom, "submenu.child.fontSize"), DECLARED_FONT)
    lines.append(line)
    if verdict == "FAIL":
        failures.append("child-font-readback")

    padding = geom.get("submenu.child.padding")
    if padding == "8,0,8,0":
        lines.append(f"  padding: measured={padding} declared=8,0,8,0 delta=0")
    else:
        lines.append(f"  padding: measured={padding} declared=8,0,8,0 delta=NOT EQUAL")
        failures.append("child-padding-readback")

    fg_rgb = hex_to_rgb(geom.get("submenu.child.foreground", "none"))
    fg_delta = channel_delta(fg_rgb, DECLARED_TEXT)
    if fg_rgb is None:
        failures.append("child-fg-readback")
        lines.append("  foreground: readback missing")
    else:
        lines.append(f"  foreground: measured={hex_str(fg_rgb)} declared=#C5C8CE max channel delta={fg_delta}")
        if int(fg_delta) > COLOR_TOL:
            failures.append("child-fg-readback")
    lines.append("")

    # 3. Readback: checked item.
    lines.append("[3] Checked item (readback)")
    checked_fg = hex_to_rgb(geom.get("checked.foreground", "none"))
    checked_delta = channel_delta(checked_fg, DECLARED_TEXT)
    if checked_fg is None:
        failures.append("checked-fg-readback")
        lines.append("  foreground: readback missing")
    else:
        lines.append(f"  foreground: measured={hex_str(checked_fg)} declared=#C5C8CE max channel delta={checked_delta}")
        if int(checked_delta) > COLOR_TOL:
            failures.append("checked-fg-readback")
    lines.append(f"  toggle visible: {geom.get('checked.toggleVisible', 'n/a')}")
    lines.append(f"  checkmark fill readback: {geom.get('checked.checkmarkFill', 'n/a')}")
    if geom.get("checked.checkmarkFill", "none") == "none":
        residuals.append("checkmark-fill-readback-detached")
        lines.append("  note: detached popup session did not materialize the toggle template Shape;")
        lines.append("        checkmark Fill binds the item Foreground in the Fluent template, locked")
        lines.append("        by the headless checked-state assertion.")
    lines.append("")

    # 4. Pixel bands from available frames.
    lines.append("[4] Pixel bands")
    host = load_png(os.path.join(outdir, "evidence-window.png"))
    child_sample = load_png(os.path.join(outdir, "submenu-child.png"))
    checked_sample = load_png(os.path.join(outdir, "menu-checked.png"))
    separator_sample = load_png(os.path.join(outdir, "menu-separator.png"))

    if geom.get("submenu.child.bounds", "n/a") == "n/a":
        residuals.append("submenu-row-pixel")
        lines.append("  submenu row: NOT MEASURED (popup row not attached to the host visual tree;")
        lines.append("               host RTB frame does not paint the detached flyout body)")
    elif host is None:
        residuals.append("submenu-row-pixel")
        lines.append("  submenu row: NOT MEASURED (no host frame)")
    else:
        lines.append("  submenu row: pixel region located in host frame (see geometry bounds)")

    if child_sample is not None:
        glyph = light_mask(child_sample)
        sample_fg = percentile_color(child_sample, glyph, 75)
        lines.append(f"  submenu sample glyph foreground: {hex_str(sample_fg)} (offscreen single-item frame)")
    else:
        residuals.append("submenu-sample-frame")
        lines.append("  submenu sample frame: absent")

    if geom.get("checked.bounds", "n/a") == "n/a":
        residuals.append("checked-pixel")
        lines.append("  checked item: NOT MEASURED (checked row not attached to the host visual tree)")
    elif host is None:
        residuals.append("checked-pixel")
        lines.append("  checked item: NOT MEASURED (no host frame)")

    if checked_sample is not None:
        glyph = light_mask(checked_sample)
        sample_fg = percentile_color(checked_sample, glyph, 75)
        toggle_ink = median_color(checked_sample[:, :24, :], light_mask(checked_sample[:, :24, :]))
        lines.append(f"  checked sample glyph foreground: {hex_str(sample_fg)} (offscreen frame)")
        lines.append(f"  checked sample toggle-column ink: {hex_str(toggle_ink)} (offscreen frame)")
    else:
        residuals.append("checked-sample-frame")
        lines.append("  checked sample frame: absent")

    if separator_sample is not None:
        sep_px = separator_sample[:, :, :3].reshape(-1, 3)
        sep_color = np.median(sep_px, axis=0).astype(int) if sep_px.size else None
        lines.append(f"  separator measured: {hex_str(sep_color)} (no declared spec; Fluent default retained)")
    else:
        residuals.append("separator-sample-frame")
        lines.append("  separator sample frame: absent")

    lines.append("")
    lines.append("Residual (pixel bands pending a real attached popup / screen session):")
    for item in residuals:
        lines.append("  - " + item)

    lines.append("")
    if failures:
        lines.append("OVERALL=FAIL (" + ", ".join(failures) + ")")
        code = 1
    else:
        lines.append("OVERALL=PASS (readback wiring matches declared; pixel residuals listed above)")
        code = 0

    with open(os.path.join(outdir, "measurements.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

    print("\n".join(lines))
    return code


if __name__ == "__main__":
    sys.exit(main())
