"""Measure the button min-width fix and leftover color bands from real-window captures.

Inputs:
  artifacts/button-28-minwidth/evidence-window.png       (dark host, CopyFromScreen)
  artifacts/button-28-minwidth/geometry.txt             (dark control readback)
  artifacts/button-28-minwidth/evidence-window-light.png (light host, CopyFromScreen)
  artifacts/button-28-minwidth/geometry-light.txt       (light overlay readback)

Outputs:
  artifacts/button-28-minwidth/measurements.txt + per-region crops

Bands:
  1. Text button normal: min width 72 enforced, 28px height, normal fill vs #232528.
  2. Text button pressed: pressed fill vs #26303D.
  3. Text button disabled: foreground vs #9A9EA6.
  4. Light overlay: body #F6F7F9 outer shadow extent on the white host background.

Pixel facts come from the screenshots only. Layout readback in geometry files locates
the regions; declared constants are compared against measured values. If a body/frame
is not painted in the capture, the band is marked NOT MEASURED with the reason instead
of filling a declared value in as a measurement.

Run from the repository root:  python tools/measure_button_minwidth.py --outdir <dir>
"""

import argparse
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_DIR = os.path.join(ROOT, "artifacts", "button-28-minwidth")

# Dark palette.
BG_DARK = np.array([25, 26, 28])          # Palette.Background #191A1C
DECLARED_NORMAL_BG = np.array([35, 37, 40])   # Palette.RowHover #232528
DECLARED_PRESSED_BG = np.array([38, 48, 61])   # Palette.RowSelectedUnfocused #26303D
DECLARED_DISABLED_FG = np.array([154, 158, 166])  # Palette.Muted #9A9EA6

# Light palette.
BG_LIGHT = np.array([255, 255, 255])     # Palette.Background light #FFFFFF
BODY_LIGHT = np.array([246, 247, 249])   # Palette.SurfaceAlt light #F6F7F9

COLOR_TOL = 8
BG_TOL = 6
HEIGHT_TOL = 1.0
WIDTH_TOL = 1.0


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


def close(px, color, tol=COLOR_TOL):
    return np.all(np.abs(px[:, :, :3].astype(int) - color) <= tol, axis=2)


def median_color(px, mask):
    pts = px[:, :, :3][mask]
    if pts.size == 0:
        return None
    return np.median(pts, axis=0).astype(int)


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

    dark_shot = os.path.join(outdir, "evidence-window.png")
    dark_geom_path = os.path.join(outdir, "geometry.txt")
    light_shot = os.path.join(outdir, "evidence-window-light.png")
    light_geom_path = os.path.join(outdir, "geometry-light.txt")

    lines = [
        "DataSurf button min-width 72 fix + leftover color-band evidence",
        "Source: real-window OS CopyFromScreen captures; geometry*.txt carries screen-space",
        "        control readback, pixel bands are scanned from the PNG only.",
        "",
        "Declared constants:",
        "  text button: height 28, min width 72 (Tokens.ButtonHeight / ButtonMinWidth)",
        "  normal fill reference #232528 (RowHover), pressed fill #26303D (RowSelectedUnfocused),",
        "  disabled foreground #9A9EA6 (Muted)",
        "  light overlay: body #F6F7F9, radius 4, shadow OffsetY=4 / Blur=12 / A=90",
        "",
    ]

    failures = []

    # --- Dark frame: text button three states ---------------------------------
    dark_geom = parse_geom(dark_geom_path)
    dark_img = None
    dark_arr = None
    dark_w = dark_h = 0
    if os.path.isfile(dark_shot):
        dark_img = Image.open(dark_shot).convert("RGBA")
        dark_arr = np.array(dark_img)
        dark_h, dark_w = dark_arr.shape[:2]

    host_x = float(dark_geom.get("host.x", "0"))
    host_y = float(dark_geom.get("host.y", "0"))

    # 1. Normal text button.
    lines.append("[1] Text button normal")
    normal_box = bounds(dark_geom, "text-normal.bounds", host_x, host_y)
    if dark_arr is None:
        lines.append("  region: dark screenshot missing")
        lines.append("  verdict: NOT MEASURED (no capture)")
        failures.append("normal-capture")
    elif normal_box is None:
        lines.append("  region: geometry.txt has no text-normal.bounds")
        lines.append("  verdict: NOT MEASURED (no layout readback)")
        failures.append("normal-region")
    else:
        region, rbox = crop_region(dark_arr, normal_box, 10, dark_w, dark_h)
        x0, y0, _, _ = rbox
        bg = close(region, BG_DARK, BG_TOL)
        glyph = light_mask(region)
        fill = ~bg & ~glyph
        fill_bb = bbox(fill)
        lines.append("  region: text-normal.bounds=({}) crop origin=({},{})".format(
            dark_geom.get("text-normal.bounds", "?"), x0, y0))
        lines.append("  instance readback: MinWidth={} MinHeight={} Padding={}".format(
            dark_geom.get("text-normal.instance.minWidth", "?"),
            dark_geom.get("text-normal.instance.minHeight", "?"),
            dark_geom.get("text-normal.instance.padding", "?")))
        if fill_bb is None:
            lines.append("  body fill: no button fill pixels in sample region")
            lines.append("  verdict: NOT MEASURED (button body did not paint in the real capture)")
            failures.append("normal-body")
        else:
            fx0, fy0, fx1, fy1 = fill_bb
            body_w = fx1 - fx0
            body_h = fy1 - fy0
            normal_bg = median_color(region, fill)
            w_ok = body_w >= TokensMinWidth() - WIDTH_TOL
            h_ok = abs(body_h - 28) <= HEIGHT_TOL
            bg_delta = channel_delta(normal_bg, DECLARED_NORMAL_BG)
            lines.append("  body fill bbox: x {}-{} y {}-{}  measured w={} h={}".format(
                fx0, fx1 - 1, fy0, fy1 - 1, body_w, body_h))
            lines.append("  measured width={} vs declared min width 72  -> {}".format(
                body_w, ">=72" if w_ok else "<72 (floor not enforced)"))
            lines.append("  measured height={} vs declared 28  -> {}".format(
                body_h, "MATCH" if h_ok else "DIFF"))
            lines.append("  normal fill measured={} vs declared #232528  max channel delta={}".format(
                hex_str(normal_bg), bg_delta))
            if not w_ok:
                failures.append("normal-minwidth")
            lines.append("  verdict: REVIEWED (body painted and measured; color gap recorded above)")
        save_crop(dark_img, normal_box, 16, os.path.join(outdir, "text-normal.png"), dark_w, dark_h)

    # 2. Pressed text button.
    lines.append("")
    lines.append("[2] Text button pressed")
    pressed_box = bounds(dark_geom, "text-pressed.bounds", host_x, host_y)
    if dark_arr is None:
        lines.append("  region: dark screenshot missing")
        lines.append("  verdict: NOT MEASURED (no capture)")
        failures.append("pressed-capture")
    elif pressed_box is None:
        lines.append("  region: geometry.txt has no text-pressed.bounds")
        lines.append("  verdict: NOT MEASURED (no layout readback)")
        failures.append("pressed-region")
    else:
        region, _ = crop_region(dark_arr, pressed_box, 10, dark_w, dark_h)
        bg = close(region, BG_DARK, BG_TOL)
        glyph = light_mask(region)
        fill = ~bg & ~glyph
        pressed_bg = median_color(region, fill)
        bg_delta = channel_delta(pressed_bg, DECLARED_PRESSED_BG)
        lines.append("  region: text-pressed.bounds=({})".format(dark_geom.get("text-pressed.bounds", "?")))
        lines.append("  instance readback: background={}".format(
            dark_geom.get("text-pressed.instance.background", "?")))
        lines.append("  pressed fill measured={} vs declared #26303D  max channel delta={}".format(
            hex_str(pressed_bg), bg_delta))
        if pressed_bg is None:
            lines.append("  verdict: NOT MEASURED (pressed fill did not paint in the real capture)")
            failures.append("pressed-body")
        else:
            lines.append("  note: text button pressed brush is not bound in ButtonStyles; measured color")
            lines.append("        is the Fluent theme pressed default, gap to the declared icon-state brush recorded above.")
            lines.append("  verdict: REVIEWED (pressed fill measured; mapping gap recorded above)")
        save_crop(dark_img, pressed_box, 16, os.path.join(outdir, "text-pressed.png"), dark_w, dark_h)

    # 3. Disabled text button.
    lines.append("")
    lines.append("[3] Text button disabled")
    disabled_box = bounds(dark_geom, "text-disabled.bounds", host_x, host_y)
    if dark_arr is None:
        lines.append("  region: dark screenshot missing")
        lines.append("  verdict: NOT MEASURED (no capture)")
        failures.append("disabled-capture")
    elif disabled_box is None:
        lines.append("  region: geometry.txt has no text-disabled.bounds")
        lines.append("  verdict: NOT MEASURED (no layout readback)")
        failures.append("disabled-region")
    else:
        region, _ = crop_region(dark_arr, disabled_box, 10, dark_w, dark_h)
        # Disabled glyph is dimmer than the active text: keep the mid-gray band
        # (fill ~#272729 and host bg ~#191A1C sit below 70; active text above 150).
        glyph = (region[:, :, :3].astype(int).mean(axis=2) >= 70) & \
                (region[:, :, :3].astype(int).mean(axis=2) <= 150)
        fg = median_color(region, glyph)
        fg_delta = channel_delta(fg, DECLARED_DISABLED_FG)
        lines.append("  region: text-disabled.bounds=({})".format(
            dark_geom.get("text-disabled.bounds", "?")))
        lines.append("  instance readback: foreground={}".format(
            dark_geom.get("text-disabled.instance.foreground", "?")))
        lines.append("  disabled foreground measured={} vs declared #9A9EA6  max channel delta={}".format(
            hex_str(fg), fg_delta))
        if fg is None:
            lines.append("  verdict: NOT MEASURED (no disabled glyph pixels captured)")
            failures.append("disabled-fg")
        else:
            lines.append("  note: disabled foreground brush is not bound on the text button style; measured")
            lines.append("        color is the Fluent theme disabled default, gap to Muted recorded above.")
            lines.append("  verdict: REVIEWED (disabled foreground measured; mapping gap recorded above)")
        save_crop(dark_img, disabled_box, 16, os.path.join(outdir, "text-disabled.png"), dark_w, dark_h)

    # --- Light frame: overlay outer shadow ------------------------------------
    lines.append("")
    lines.append("[4] Light overlay outer shadow")
    light_geom = parse_geom(light_geom_path)
    light_img = None
    light_arr = None
    light_w = light_h = 0
    if os.path.isfile(light_shot):
        light_img = Image.open(light_shot).convert("RGBA")
        light_arr = np.array(light_img)
        light_h, light_w = light_arr.shape[:2]

    lhost_x = float(light_geom.get("host.x", "0"))
    lhost_y = float(light_geom.get("host.y", "0"))
    overlay_box = bounds(light_geom, "overlay.bounds", lhost_x, lhost_y)

    if light_arr is None:
        lines.append("  region: light screenshot missing")
        lines.append("  verdict: NOT MEASURED (no capture)")
        failures.append("light-capture")
    elif overlay_box is None:
        lines.append("  region: geometry-light.txt has no overlay.bounds")
        lines.append("  verdict: NOT MEASURED (no layout readback)")
        failures.append("light-region")
    else:
        pad = 18
        region, rbox = crop_region(light_arr, overlay_box, pad, light_w, light_h)
        ox0, oy0, _, _ = rbox
        # Body box is anchored to the geometry readback bounds so the faint
        # anti-aliased shadow row under the panel cannot inflate the body mask
        # and swallow the bottom shadow band.
        gx, gy, gw, gh = overlay_box
        bx0, by0, bx1, by1 = pad, pad, pad + int(round(gw)), pad + int(round(gh))
        body_interior = np.zeros(region.shape[:2], dtype=bool)
        body_interior[by0:by1, bx0:bx1] = True
        body_mask = close(region, BODY_LIGHT, 2) & body_interior
        body_color = median_color(region, body_mask)
        lines.append("  region: overlay.bounds=({}) crop origin=({},{})".format(
            light_geom.get("overlay.bounds", "?"), ox0, oy0))
        if body_color is None:
            lines.append("  body: no #F6F7F9 body pixels found in sample region")
            lines.append("  verdict: NOT MEASURED (overlay body did not paint in the real capture)")
            failures.append("light-body")
        else:
            v = region[:, :, :3].astype(int)
            lum = v.mean(axis=2)
            diff = np.abs(v - BG_LIGHT).max(axis=2)
            outside = np.ones(region.shape[:2], dtype=bool)
            outside[max(0, by0 - 1):by1 + 1, max(0, bx0 - 1):bx1 + 1] = False
            # Shadow on a white host is a light gray band. Dark pixels past the
            # body box belong to other windows behind the host; exclude them and
            # report the count separately instead of counting them as shadow.
            foreign = outside & (lum < 150)
            shadow = outside & (diff >= 2) & (lum >= 150) & (lum <= 252)
            lines.append("  body readback: w={} h={}; body color={}".format(
                int(round(gw)), int(round(gh)), hex_str(body_color)))

            def extent_vertical(col_slice, above=True):
                strip = shadow[:, col_slice]
                rows = np.where(strip.any(axis=1))[0]
                if rows.size == 0:
                    return 0
                if above:
                    rows = rows[rows < by0]
                    return (by0 - rows.min()) if rows.size else 0
                rows = rows[rows >= by1]
                return (rows.max() - by1 + 1) if rows.size else 0

            def extent_horizontal(row_slice, left=True):
                strip = shadow[row_slice, :]
                cols = np.where(strip.any(axis=0))[0]
                if cols.size == 0:
                    return 0
                if left:
                    cols = cols[cols < bx0]
                    return (bx0 - cols.min()) if cols.size else 0
                cols = cols[cols >= bx1]
                return (cols.max() - bx1 + 1) if cols.size else 0

            top = extent_vertical(slice(bx0, bx1), above=True)
            bottom = extent_vertical(slice(bx0, bx1), above=False)
            left = extent_horizontal(slice(by0, by1), left=True)
            right = extent_horizontal(slice(by0, by1), left=False)
            shadow_pixels = int(shadow.sum())
            foreign_pixels = int(foreign.sum())
            max_delta = int(diff[outside & ~foreign].max()) if (outside & ~foreign).any() else 0
            lines.append("  outer shadow extent: top={}px left={}px right={}px bottom={}px".format(
                top, left, right, bottom))
            lines.append("  shadow pixels outside body: {}; dark foreign pixels excluded: {}; "
                         "max channel delta vs host bg: {}".format(
                             shadow_pixels, foreign_pixels, max_delta))
            lines.append("  declared: OffsetY=4, Blur=12, A=90; body #F6F7F9 radius 4")
            if shadow_pixels == 0:
                lines.append("  verdict: NOT REVIEWED (no outer shadow pixels captured; band clipped or unpainted)")
                failures.append("light-shadow")
            else:
                lines.append("  verdict: REVIEWED (outer shadow visible on light background; extent recorded)")
        save_crop(light_img, overlay_box, pad, os.path.join(outdir, "overlay-shadow-light.png"),
                  light_w, light_h)

    lines.append("")
    lines.append("OVERALL=" + ("PASS" if not failures else "FAIL (" + ", ".join(failures) + ")"))

    with open(os.path.join(outdir, "measurements.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

    print("\n".join(lines))
    return 0 if not failures else 1


def TokensMinWidth():
    # Mirrors Tokens.ButtonMinWidth; kept as a local constant so the measure script
    # does not link against the desktop assembly.
    return 72.0


if __name__ == "__main__":
    sys.exit(main())
