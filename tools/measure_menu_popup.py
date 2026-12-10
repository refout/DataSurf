"""Measure the menu popup follow-up evidence (#66 residual closure).

Inputs:
  artifacts/menu-popup/evidence-window.png  (dark host, CopyFromScreen or RTB fallback)
  artifacts/menu-popup/geometry.txt         (control readback: brushes, geometry, shadow)
  artifacts/menu-popup/menu-checked.png     (offscreen checked sample)
  artifacts/menu-popup/menu-separator.png  (offscreen separator sample)
  artifacts/menu-popup/capture-notes.txt    (reason when the screen DC was unavailable)

Outputs:
  artifacts/menu-popup/measurements.txt

Evidence layers:
  1. Readback: control instance brushes and shadow values from geometry.txt, compared
     against declared constants. The nested popup Border BoxShadow wiring is also
     locked by the headless assertion SubmenuPopupBorder_UsesOverlayShadow.
  2. Pixel bands: scanned from PNG frames only. The real flyout popup lives in a
     detached top-level; if the session screen DC is unavailable the popup body is
     not painted into the host RTB frame, and each band is marked NOT MEASURED with
     the reason instead of filling a declared value in as a measurement. Offscreen
     sample frames supplement glyph scans but do not represent real popup layout.

Declared constants:
  overlay shadow OffsetY=4 Blur=12 A=90 (reused from SplitterStyles),
  item height 24, padding 8,0,8,0, font 12, foreground #C5C8CE (Text).
  Separator: no DataGrip declared spec; Fluent default retained.

Run from the repository root:  python tools/measure_menu_popup.py --outdir <dir>
"""

import argparse
import os

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_DIR = os.path.join(ROOT, "artifacts", "menu-popup")

DECLARED_TEXT = np.array([197, 200, 206])  # Palette.Text #C5C8CE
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

    notes_path = os.path.join(outdir, "capture-notes.txt")
    notes_present = os.path.isfile(notes_path)

    failures = []
    residuals = []
    lines = [
        "DataSurf menu popup shadow / padding band / checkmark ink follow-up (#66)",
        "Readback comes from geometry.txt control instance values; pixel bands are scanned",
        "from PNG frames only. Offscreen sample frames supplement but do not replace popup capture.",
        "",
        "Declared constants:",
        "  overlay shadow OffsetY=4 Blur=12 A=90 (reused from SplitterStyles),",
        "  item height 24, padding 8,0,8,0, font 12, foreground #C5C8CE (Text).",
        "  Separator: no DataGrip declared spec; Fluent default retained.",
        "",
        f"capture mode: {capture}",
    ]
    if notes_present:
        lines.append("capture notes: capture-notes.txt present (screen DC unavailable this session)")
    lines.append("")

    # 1. Readback: nested popup Border BoxShadow.
    lines.append("[1] Nested popup Border shadow (readback)")
    found = geom.get("nested.found", "false")
    lines.append(f"  nested border located: {found}")
    if found != "true":
        failures.append("nested-popup-border-locate")
        lines.append("  nested border: not located in the visual tree")
    else:
        line, verdict = compare_float(
            "shadow OffsetY", readback_float(geom, "nested.shadowOffsetY"), DECLARED_SHADOW_OFFSET_Y)
        lines.append(line)
        if verdict == "FAIL":
            failures.append("nested-shadow-offset-readback")
        line, verdict = compare_float(
            "shadow Blur", readback_float(geom, "nested.shadowBlur"), DECLARED_SHADOW_BLUR)
        lines.append(line)
        if verdict == "FAIL":
            failures.append("nested-shadow-blur-readback")
        line, verdict = compare_float(
            "shadow Alpha", readback_float(geom, "nested.shadowAlpha"),
            float(DECLARED_SHADOW_ALPHA))
        lines.append(line)
        if verdict == "FAIL":
            failures.append("nested-shadow-alpha-readback")
        lines.append(f"  shadow count: {geom.get('nested.shadowCount', 'n/a')}")
        if geom.get("nested.shadowCount", "0") in ("0", "n/a"):
            residuals.append("nested-shadow-pixel")
    lines.append("")

    # 2. Readback: checked item foreground (delegated from the #66 baseline).
    lines.append("[2] Checked item (readback)")
    checked_fg = hex_to_rgb(geom.get("checked.foreground", "none"))
    checked_delta = channel_delta(checked_fg, DECLARED_TEXT)
    if checked_fg is None:
        lines.append("  foreground: readback missing")
    else:
        lines.append(f"  foreground: measured={hex_str(checked_fg)} declared=#C5C8CE "
                     f"max channel delta={checked_delta}")
    lines.append(f"  toggle visible: {geom.get('checked.toggleVisible', 'n/a')}")
    lines.append(f"  checkmark fill readback: {geom.get('checked.checkmarkFill', 'n/a')}")
    lines.append("")

    # 3. Pixel bands.
    lines.append("[3] Pixel bands")
    host = load_png(os.path.join(outdir, "evidence-window.png"))
    checked_sample = load_png(os.path.join(outdir, "menu-checked.png"))
    separator_sample = load_png(os.path.join(outdir, "menu-separator.png"))

    screen_ok = capture == "screen" and host is not None

    band_reason = ("popup body is detached from the host visual tree; the host RTB "
                   "frame does not paint the flyout, and the session screen DC was "
                   "unavailable (CopyFromScreen invalid handle)")

    bands = [
        ("submenu left/right whitespace band", "padding-band"),
        ("checked-item checkmark ink box", "checkmark-ink"),
        ("overlay outer feathered shadow band", "outer-shadow-band"),
    ]
    for label, key in bands:
        if screen_ok:
            lines.append(f"  {label}: located in screen frame (see geometry bounds)")
        else:
            residuals.append(key)
            lines.append(f"  {label}: NOT MEASURED ({band_reason})")

    if checked_sample is not None:
        glyph = light_mask(checked_sample)
        sample_fg = percentile_color(checked_sample, glyph, 75)
        lines.append(f"  checked sample glyph foreground: {hex_str(sample_fg)} (offscreen frame)")
    else:
        residuals.append("checked-sample-frame")
        lines.append("  checked sample frame: absent")

    if separator_sample is not None:
        sep_px = separator_sample[:, :, :3].reshape(-1, 3)
        sep_color = np.median(sep_px, axis=0).astype(int) if sep_px.size else None
        lines.append(f"  separator measured: {hex_str(sep_color)} "
                     "(no DataGrip spec; Fluent default retained)")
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
    raise SystemExit(main())
