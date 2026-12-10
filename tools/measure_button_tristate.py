"""Measure the text button hover / pressed / disabled brush fix from a real-window capture.

Inputs:
  artifacts/button-tristate/evidence-window.png  (dark host, CopyFromScreen)
  artifacts/button-tristate/geometry.txt         (dark control readback)

Outputs:
  artifacts/button-tristate/measurements.txt + per-state crops

Bands:
  1. Text button normal: record fill and foreground as the baseline reference.
  2. Text button hover: hover fill vs #232528 (RowHover).
  3. Text button pressed: pressed fill vs #26303D (RowSelectedUnfocused).
  4. Text button disabled: foreground vs #9A9EA6 (Muted).

Pixel facts come from the screenshot only. Layout readback in geometry.txt locates
the regions; declared constants are compared against measured values. If a body/frame
is not painted in the capture, the band is marked NOT MEASURED with the reason
instead of filling a declared value in as a measurement.

Run from the repository root:  python tools/measure_button_tristate.py --outdir <dir>
"""

import argparse
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_DIR = os.path.join(ROOT, "artifacts", "button-tristate")

# Dark palette.
BG_DARK = np.array([25, 26, 28])              # Palette.Background #191A1C
DECLARED_HOVER_BG = np.array([35, 37, 40])    # Palette.RowHover #232528
DECLARED_PRESSED_BG = np.array([38, 48, 61])  # Palette.RowSelectedUnfocused #26303D
DECLARED_DISABLED_FG = np.array([154, 158, 166])  # Palette.Muted #9A9EA6

COLOR_TOL = 8
BG_TOL = 6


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


def bounds(geom, key, host_x, host_y):
    value = geom.get(key, "n/a")
    if value == "n/a" or not value:
        return None
    parts = [float(p) for p in value.split(",")]
    if len(parts) != 4:
        return None
    sx, sy, w, h = parts
    return sx - host_x, sy - host_y, w, h


def region_box(geom, state, capture, host_x, host_y):
    # Offscreen RTB frame carries window-relative .rel bounds; the OS screen frame
    # carries screen-space .bounds that must be shifted by the host origin.
    if capture == "offscreen-rtb":
        value = geom.get(state + ".rel", "n/a")
        if value == "n/a" or not value:
            return None
        parts = [float(p) for p in value.split(",")]
        if len(parts) != 4:
            return None
        return parts[0], parts[1], parts[2], parts[3]
    return bounds(geom, state + ".bounds", host_x, host_y)


def crop_region(arr, box, pad, img_w, img_h):
    if box is None:
        return None, None
    x, y, w, h = box
    x0 = max(0, int(round(x)) - pad)
    y0 = max(0, int(round(y)) - pad)
    x1 = min(img_w, int(round(x + w)) + pad)
    y1 = min(img_h, int(round(y + h)) + pad)
    if x1 <= x0 or y1 <= y0:
        return None, None
    return arr[y0:y1, x0:x1], (x0, y0, x1, y1)


def bbox(mask):
    ys, xs = np.where(mask)
    if xs.size == 0:
        return None
    return int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1


def close(px, color, tol=BG_TOL):
    return np.all(np.abs(px[:, :, :3].astype(int) - color) <= tol, axis=2)


def median_color(px, mask):
    pts = px[:, :, :3][mask]
    if pts.size == 0:
        return None
    return np.median(pts, axis=0).astype(int)


def percentile_color(px, mask, q=75):
    # Glyph stroke cores are the brightest pixels; median over the AA band
    # skews toward the dark body. Take the q-th percentile instead.
    pts = px[:, :, :3][mask]
    if pts.size == 0:
        return None
    return np.percentile(pts, q, axis=0).astype(int)


def hex_str(color):
    if color is None:
        return "n/a"
    return "#{:02X}{:02X}{:02X}".format(int(color[0]), int(color[1]), int(color[2]))


def channel_delta(measured, declared):
    if measured is None:
        return "n/a"
    return int(np.max(np.abs(measured - declared)))


def light_mask(px):
    return px[:, :, :3].astype(int).mean(axis=2) >= 140


def save_crop(img, box, pad, out_path, img_w, img_h):
    region, _ = crop_region(np.array(img), box, pad, img_w, img_h)
    if region is not None:
        Image.fromarray(region).save(out_path)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--outdir", default=DEFAULT_DIR)
    args = ap.parse_args()
    outdir = args.outdir

    shot = os.path.join(outdir, "evidence-window.png")
    geom_path = os.path.join(outdir, "geometry.txt")

    lines = [
        "DataSurf text button hover / pressed / disabled brush fix evidence",
        "Source: real opened window; frame is either an OS CopyFromScreen screen capture",
        "        (capture=screen) or a harness RenderTargetBitmap fallback frame",
        "        (capture=offscreen-rtb, used when the session screen DC is unavailable).",
        "        geometry.txt carries control readback; pixel bands are scanned from the PNG only.",
        "",
        "Declared constants:",
        "  hover fill #232528 (RowHover), pressed fill #26303D (RowSelectedUnfocused),",
        "  disabled foreground #9A9EA6 (Muted)",
        "",
    ]

    failures = []

    geom = parse_geom(geom_path)
    img = None
    arr = None
    img_w = img_h = 0
    if os.path.isfile(shot):
        img = Image.open(shot).convert("RGBA")
        arr = np.array(img)
        img_h, img_w = arr.shape[:2]

    host_x = float(geom.get("host.x", "0"))
    host_y = float(geom.get("host.y", "0"))
    capture = geom.get("capture", "screen")
    lines.append("capture mode: " + capture)
    lines.append("")

    # 1. Normal text button (baseline reference only).
    lines.append("[1] Text button normal")
    normal_box = region_box(geom, "text-normal", capture, host_x, host_y)
    if arr is None:
        lines.append("  region: screenshot missing")
        lines.append("  verdict: NOT MEASURED (no capture)")
        failures.append("normal-capture")
    elif normal_box is None:
        lines.append("  region: geometry.txt has no text-normal.bounds")
        lines.append("  verdict: NOT MEASURED (no layout readback)")
        failures.append("normal-region")
    else:
        region, rbox = crop_region(arr, normal_box, 10, img_w, img_h)
        x0, y0, _, _ = rbox
        bg = close(region, BG_DARK)
        glyph = light_mask(region)
        fill = ~bg & ~glyph
        normal_fill = median_color(region, fill)
        normal_fg = median_color(region, glyph)
        lines.append("  region: text-normal.bounds=({}) crop origin=({},{})".format(
            geom.get("text-normal.bounds", "?"), x0, y0))
        lines.append("  instance readback: foreground={} background={}".format(
            geom.get("text-normal.instance.foreground", "?"),
            geom.get("text-normal.instance.background", "?")))
        lines.append("  normal fill measured={} (baseline reference; no declared fill compared)".format(
            hex_str(normal_fill)))
        lines.append("  normal foreground measured={}".format(hex_str(normal_fg)))
        lines.append("  verdict: REVIEWED (baseline recorded)")
        save_crop(img, normal_box, 16, os.path.join(outdir, "text-normal.png"), img_w, img_h)

    # 2. Hover text button.
    lines.append("")
    lines.append("[2] Text button hover")
    hover_box = region_box(geom, "text-hover", capture, host_x, host_y)
    if arr is None:
        lines.append("  region: screenshot missing")
        lines.append("  verdict: NOT MEASURED (no capture)")
        failures.append("hover-capture")
    elif hover_box is None:
        lines.append("  region: geometry.txt has no text-hover.bounds")
        lines.append("  verdict: NOT MEASURED (no layout readback)")
        failures.append("hover-region")
    else:
        region, _ = crop_region(arr, hover_box, 10, img_w, img_h)
        bg = close(region, BG_DARK)
        glyph = light_mask(region)
        fill = ~bg & ~glyph
        hover_bg = median_color(region, fill)
        hover_delta = channel_delta(hover_bg, DECLARED_HOVER_BG)
        lines.append("  region: text-hover.bounds=({})".format(geom.get("text-hover.bounds", "?")))
        lines.append("  instance readback: presenter background={}".format(
            geom.get("text-hover.instance.background", "?")))
        lines.append("  hover fill measured={} vs declared #232528  max channel delta={}".format(
            hex_str(hover_bg), hover_delta))
        if hover_bg is None:
            lines.append("  verdict: NOT MEASURED (hover fill did not paint in the real capture)")
            failures.append("hover-body")
        elif int(hover_delta) > COLOR_TOL:
            lines.append("  verdict: FAIL (hover fill outside tol {}; residual gap recorded)".format(COLOR_TOL))
            failures.append("hover-fill")
        else:
            lines.append("  verdict: PASS (hover fill matches RowHover within tol {})".format(COLOR_TOL))
        save_crop(img, hover_box, 16, os.path.join(outdir, "text-hover.png"), img_w, img_h)

    # 3. Pressed text button.
    lines.append("")
    lines.append("[3] Text button pressed")
    pressed_box = region_box(geom, "text-pressed", capture, host_x, host_y)
    if arr is None:
        lines.append("  region: screenshot missing")
        lines.append("  verdict: NOT MEASURED (no capture)")
        failures.append("pressed-capture")
    elif pressed_box is None:
        lines.append("  region: geometry.txt has no text-pressed.bounds")
        lines.append("  verdict: NOT MEASURED (no layout readback)")
        failures.append("pressed-region")
    else:
        region, _ = crop_region(arr, pressed_box, 10, img_w, img_h)
        bg = close(region, BG_DARK)
        glyph = light_mask(region)
        fill = ~bg & ~glyph
        pressed_bg = median_color(region, fill)
        pressed_delta = channel_delta(pressed_bg, DECLARED_PRESSED_BG)
        lines.append("  region: text-pressed.bounds=({})".format(geom.get("text-pressed.bounds", "?")))
        lines.append("  instance readback: presenter background={}".format(
            geom.get("text-pressed.instance.background", "?")))
        lines.append("  pressed fill measured={} vs declared #26303D  max channel delta={}".format(
            hex_str(pressed_bg), pressed_delta))
        if pressed_bg is None:
            lines.append("  verdict: NOT MEASURED (pressed fill did not paint in the real capture)")
            failures.append("pressed-body")
        elif int(pressed_delta) > COLOR_TOL:
            lines.append("  verdict: FAIL (pressed fill outside tol {}; residual gap recorded)".format(COLOR_TOL))
            failures.append("pressed-fill")
        else:
            lines.append("  verdict: PASS (pressed fill matches RowSelectedUnfocused within tol {})".format(COLOR_TOL))
        save_crop(img, pressed_box, 16, os.path.join(outdir, "text-pressed.png"), img_w, img_h)

    # 4. Disabled text button.
    lines.append("")
    lines.append("[4] Text button disabled")
    disabled_box = region_box(geom, "text-disabled", capture, host_x, host_y)
    if arr is None:
        lines.append("  region: screenshot missing")
        lines.append("  verdict: NOT MEASURED (no capture)")
        failures.append("disabled-capture")
    elif disabled_box is None:
        lines.append("  region: geometry.txt has no text-disabled.bounds")
        lines.append("  verdict: NOT MEASURED (no layout readback)")
        failures.append("disabled-region")
    else:
        region, _ = crop_region(arr, disabled_box, 10, img_w, img_h)
        # Disabled glyph is dimmer than the active text: keep the mid-gray band
        # (fill ~#272729 and host bg ~#191A1C sit below 70; active text above 175;
        # Muted #9A9EA6 mean ~159 sits inside this band).
        glyph = (region[:, :, :3].astype(int).mean(axis=2) >= 70) & \
                (region[:, :, :3].astype(int).mean(axis=2) <= 175)
        fg = percentile_color(region, glyph, 75)
        fg_delta = channel_delta(fg, DECLARED_DISABLED_FG)
        lines.append("  region: text-disabled.bounds=({})".format(geom.get("text-disabled.bounds", "?")))
        lines.append("  instance readback: foreground={}".format(
            geom.get("text-disabled.instance.foreground", "?")))
        lines.append("  disabled foreground measured={} vs declared #9A9EA6  max channel delta={}".format(
            hex_str(fg), fg_delta))
        if fg is None:
            lines.append("  verdict: NOT MEASURED (no disabled glyph pixels captured)")
            failures.append("disabled-fg")
        elif int(fg_delta) > COLOR_TOL:
            lines.append("  verdict: FAIL (disabled foreground outside tol {}; residual gap recorded)".format(COLOR_TOL))
            failures.append("disabled-fg")
        else:
            lines.append("  verdict: PASS (disabled foreground matches Muted within tol {})".format(COLOR_TOL))
        save_crop(img, disabled_box, 16, os.path.join(outdir, "text-disabled.png"), img_w, img_h)

    lines.append("")
    lines.append("OVERALL=" + ("PASS" if not failures else "FAIL (" + ", ".join(failures) + ")"))

    with open(os.path.join(outdir, "measurements.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

    print("\n".join(lines))
    return 0 if not failures else 1


if __name__ == "__main__":
    sys.exit(main())
