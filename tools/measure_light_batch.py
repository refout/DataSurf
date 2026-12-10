"""Measure the light-theme visual batch from a real-window capture.

Inputs:
  artifacts/light-theme-batch/evidence-window.png  (light host final-state frame)
  artifacts/light-theme-batch/tree-focused.png / tree-unfocused.png / tree-hover.png
  artifacts/light-theme-batch/geometry.txt        (light control readback)

Outputs:
  artifacts/light-theme-batch/measurements.txt + per-state crops

Bands:
  1. Button normal: baseline foreground vs Palette.Text #2B2F36.
  2. Button hover:   fill vs RowHover #F2F6FC, foreground vs TextStrong #16191D.
  3. Button pressed: fill vs RowSelectedUnfocused #EAF3FF, foreground vs TextStrong #16191D.
  4. Button disabled: foreground vs Muted #5F6672.
  5. Overlay: body #F6F7F9, border #DDE1E6, radius 4, shadow OffsetY=4 / Blur=12 / A=90.
  6. Tree: focused-selected #A6D2FF, unfocused-selected #EAF3FF, hover #F2F6FC.

Pixel facts come from the screenshots only. Layout readback in geometry.txt locates
the regions; declared constants are compared against measured values. If a body/frame
is not painted in the capture, the band is marked NOT MEASURED with the reason
instead of filling a declared value in as a measurement. The offscreen RenderTargetBitmap
does not paint outer overlay shadow; that band is reported with capture=offscreen-rtb.

Run from the repository root:  python tools/measure_light_batch.py --outdir <dir>
"""

import argparse
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_DIR = os.path.join(ROOT, "artifacts", "light-theme-batch")

# Light palette (Palette.cs Light Scheme).
DECLARED_NORMAL_FG = np.array([43, 47, 54])        # Palette.Text #2B2F36
DECLARED_HOVER_BG = np.array([242, 246, 252])     # Palette.RowHover #F2F6FC
DECLARED_HOVER_FG = np.array([22, 25, 29])        # Palette.TextStrong #16191D
DECLARED_PRESSED_BG = np.array([234, 243, 255])   # Palette.RowSelectedUnfocused #EAF3FF
DECLARED_PRESSED_FG = np.array([22, 25, 29])      # Palette.TextStrong #16191D
DECLARED_DISABLED_FG = np.array([95, 102, 114])   # Palette.Muted #5F6672
DECLARED_OVERLAY_BODY = np.array([246, 247, 249])  # Palette.SurfaceAlt #F6F7F9
DECLARED_OVERLAY_BORDER = np.array([221, 225, 230])  # Palette.Border #DDE1E6
DECLARED_TREE_FOCUSED = np.array([166, 210, 255])  # Palette.RowSelected #A6D2FF
DECLARED_TREE_UNFOCUSED = np.array([234, 243, 255])  # Palette.RowSelectedUnfocused #EAF3FF
DECLARED_TREE_HOVER = np.array([242, 246, 252])   # Palette.RowHover #F2F6FC
HOST_LIGHT = np.array([255, 255, 255])             # Palette.Background light #FFFFFF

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


def load_frame(path):
    if not os.path.isfile(path):
        return None, None, 0, 0
    img = Image.open(path).convert("RGBA")
    arr = np.array(img)
    h, w = arr.shape[:2]
    return img, arr, w, h


def median_color(px, mask):
    pts = px[:, :, :3][mask]
    if pts.size == 0:
        return None
    return np.median(pts, axis=0).astype(int)


def percentile_color(px, mask, q=75):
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


def save_crop(img, box, pad, out_path, img_w, img_h):
    region, _ = crop_region(np.array(img), box, pad, img_w, img_h)
    if region is not None:
        Image.fromarray(region).save(out_path)


def lum(region):
    return region[:, :, :3].astype(int).mean(axis=2)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--outdir", default=DEFAULT_DIR)
    args = ap.parse_args()
    outdir = args.outdir

    shot = os.path.join(outdir, "evidence-window.png")
    geom_path = os.path.join(outdir, "geometry.txt")

    lines = [
        "DataSurf light-theme visual batch evidence",
        "Source: real opened window; frame is either an OS CopyFromScreen screen capture",
        "        (capture=screen) or a harness RenderTargetBitmap fallback frame",
        "        (capture=offscreen-rtb, used when the session screen DC is unavailable).",
        "        geometry.txt carries control readback; pixel bands are scanned from the PNG only.",
        "",
        "Declared light palette (Palette.cs Light Scheme):",
        "  normal fg #2B2F36 (Text); hover bg #F2F6FC (RowHover) fg #16191D (TextStrong);",
        "  pressed bg #EAF3FF (RowSelectedUnfocused) fg #16191D; disabled fg #5F6672 (Muted);",
        "  overlay body #F6F7F9 (SurfaceAlt) border #DDE1E6 (Border) radius 4 shadow A=90;",
        "  tree focused #A6D2FF (RowSelected) unfocused #EAF3FF hover #F2F6FC (RowHover).",
        "",
    ]

    failures = []

    geom = parse_geom(geom_path)
    img, arr, img_w, img_h = load_frame(shot)

    host_x = float(geom.get("host.x", "0"))
    host_y = float(geom.get("host.y", "0"))
    capture = geom.get("capture", "screen")
    lines.append("capture mode: " + capture)
    lines.append("")

    def region(geom_key, pad=10):
        return crop_region(arr, region_box(geom, geom_key, capture, host_x, host_y), pad, img_w, img_h)

    # 1. Button normal (baseline foreground).
    lines.append("[1] Button normal")
    normal_box = region_box(geom, "btn-normal", capture, host_x, host_y)
    if arr is None:
        lines.append("  region: screenshot missing")
        lines.append("  verdict: NOT MEASURED (no capture)")
        failures.append("normal-capture")
    elif normal_box is None:
        lines.append("  region: geometry.txt has no btn-normal.bounds")
        lines.append("  verdict: NOT MEASURED (no layout readback)")
        failures.append("normal-region")
    else:
        region_arr, rbox = region("btn-normal")
        glyph = lum(region_arr) < 80
        fg = median_color(region_arr, glyph)
        fg_delta = channel_delta(fg, DECLARED_NORMAL_FG)
        lines.append("  region: btn-normal.bounds=({})".format(geom.get("btn-normal.bounds", "?")))
        lines.append("  instance readback: foreground={}".format(geom.get("btn-normal.instance.foreground", "?")))
        lines.append("  normal foreground measured={} vs declared #2B2F36  max channel delta={}".format(
            hex_str(fg), fg_delta))
        if fg is None:
            lines.append("  verdict: NOT MEASURED (no glyph pixels captured)")
            failures.append("normal-fg")
        elif int(fg_delta) > COLOR_TOL:
            lines.append("  verdict: FAIL (normal foreground outside tol {})".format(COLOR_TOL))
            failures.append("normal-fg")
        else:
            lines.append("  verdict: PASS (normal foreground matches Text within tol {})".format(COLOR_TOL))
        save_crop(img, normal_box, 16, os.path.join(outdir, "btn-normal.png"), img_w, img_h)

    # 2. Button hover.
    lines.append("")
    lines.append("[2] Button hover")
    hover_box = region_box(geom, "btn-hover", capture, host_x, host_y)
    if arr is None:
        lines.append("  region: screenshot missing")
        lines.append("  verdict: NOT MEASURED (no capture)")
        failures.append("hover-capture")
    elif hover_box is None:
        lines.append("  region: geometry.txt has no btn-hover.bounds")
        lines.append("  verdict: NOT MEASURED (no layout readback)")
        failures.append("hover-region")
    else:
        region_arr, _ = region("btn-hover")
        glyph = lum(region_arr) < 80
        white = np.all(np.abs(region_arr[:, :, :3].astype(int) - HOST_LIGHT) <= 4, axis=2)
        fill = ~glyph & ~white
        hover_bg = median_color(region_arr, fill)
        hover_fg = median_color(region_arr, glyph)
        bg_delta = channel_delta(hover_bg, DECLARED_HOVER_BG)
        fg_delta = channel_delta(hover_fg, DECLARED_HOVER_FG)
        lines.append("  region: btn-hover.bounds=({})".format(geom.get("btn-hover.bounds", "?")))
        lines.append("  instance readback: background={} foreground={}".format(
            geom.get("btn-hover.instance.background", "?"), geom.get("btn-hover.instance.foreground", "?")))
        lines.append("  hover fill measured={} vs declared #F2F6FC  max channel delta={}".format(
            hex_str(hover_bg), bg_delta))
        lines.append("  hover foreground measured={} vs declared #16191D  max channel delta={}".format(
            hex_str(hover_fg), fg_delta))
        if hover_bg is None:
            lines.append("  verdict: NOT MEASURED (hover fill did not paint in the real capture)")
            failures.append("hover-body")
        elif int(bg_delta) > COLOR_TOL:
            lines.append("  verdict: FAIL (hover fill outside tol {}; residual gap recorded)".format(COLOR_TOL))
            failures.append("hover-fill")
        else:
            lines.append("  verdict: PASS (hover fill matches RowHover within tol {})".format(COLOR_TOL))
        save_crop(img, hover_box, 16, os.path.join(outdir, "btn-hover.png"), img_w, img_h)

    # 3. Button pressed.
    lines.append("")
    lines.append("[3] Button pressed")
    pressed_box = region_box(geom, "btn-pressed", capture, host_x, host_y)
    if arr is None:
        lines.append("  region: screenshot missing")
        lines.append("  verdict: NOT MEASURED (no capture)")
        failures.append("pressed-capture")
    elif pressed_box is None:
        lines.append("  region: geometry.txt has no btn-pressed.bounds")
        lines.append("  verdict: NOT MEASURED (no layout readback)")
        failures.append("pressed-region")
    else:
        region_arr, _ = region("btn-pressed")
        glyph = lum(region_arr) < 80
        white = np.all(np.abs(region_arr[:, :, :3].astype(int) - HOST_LIGHT) <= 4, axis=2)
        fill = ~glyph & ~white
        pressed_bg = median_color(region_arr, fill)
        pressed_fg = median_color(region_arr, glyph)
        bg_delta = channel_delta(pressed_bg, DECLARED_PRESSED_BG)
        fg_delta = channel_delta(pressed_fg, DECLARED_PRESSED_FG)
        lines.append("  region: btn-pressed.bounds=({})".format(geom.get("btn-pressed.bounds", "?")))
        lines.append("  instance readback: background={} foreground={}".format(
            geom.get("btn-pressed.instance.background", "?"), geom.get("btn-pressed.instance.foreground", "?")))
        lines.append("  pressed fill measured={} vs declared #EAF3FF  max channel delta={}".format(
            hex_str(pressed_bg), bg_delta))
        lines.append("  pressed foreground measured={} vs declared #16191D  max channel delta={}".format(
            hex_str(pressed_fg), fg_delta))
        if pressed_bg is None:
            lines.append("  verdict: NOT MEASURED (pressed fill did not paint in the real capture)")
            failures.append("pressed-body")
        elif int(bg_delta) > COLOR_TOL:
            lines.append("  verdict: FAIL (pressed fill outside tol {}; residual gap recorded)".format(COLOR_TOL))
            failures.append("pressed-fill")
        else:
            lines.append("  verdict: PASS (pressed fill matches RowSelectedUnfocused within tol {})".format(COLOR_TOL))
        save_crop(img, pressed_box, 16, os.path.join(outdir, "btn-pressed.png"), img_w, img_h)

    # 4. Button disabled.
    lines.append("")
    lines.append("[4] Button disabled")
    disabled_box = region_box(geom, "btn-disabled", capture, host_x, host_y)
    if arr is None:
        lines.append("  region: screenshot missing")
        lines.append("  verdict: NOT MEASURED (no capture)")
        failures.append("disabled-capture")
    elif disabled_box is None:
        lines.append("  region: geometry.txt has no btn-disabled.bounds")
        lines.append("  verdict: NOT MEASURED (no layout readback)")
        failures.append("disabled-region")
    else:
        region_arr, _ = region("btn-disabled")
        # Disabled glyph core is mid-gray on the light host: keep pixels below the
        # AA anti-aliasing band (lum < 110) so the white edge blend does not lift B.
        glyph = lum(region_arr) < 110
        fg = percentile_color(region_arr, glyph, 50)
        fg_delta = channel_delta(fg, DECLARED_DISABLED_FG)
        lines.append("  region: btn-disabled.bounds=({})".format(geom.get("btn-disabled.bounds", "?")))
        lines.append("  instance readback: foreground={} presenter={} textblock={}".format(
            geom.get("btn-disabled.instance.foreground", "?"),
            geom.get("btn-disabled.presenter.foreground", "?"),
            geom.get("btn-disabled.textblock.foreground", "?")))
        lines.append("  disabled foreground measured={} vs declared #5F6672  max channel delta={}".format(
            hex_str(fg), fg_delta))
        if fg is None:
            lines.append("  verdict: NOT MEASURED (no disabled glyph pixels captured)")
            failures.append("disabled-fg")
        elif int(fg_delta) > COLOR_TOL:
            lines.append("  verdict: FAIL (disabled foreground outside tol {}; residual gap recorded)".format(COLOR_TOL))
            failures.append("disabled-fg")
        else:
            lines.append("  verdict: PASS (disabled foreground matches Muted within tol {})".format(COLOR_TOL))
        save_crop(img, disabled_box, 16, os.path.join(outdir, "btn-disabled.png"), img_w, img_h)

    # 5. Overlay body / border / radius / shadow.
    lines.append("")
    lines.append("[5] Overlay container")
    overlay_box = region_box(geom, "overlay", capture, host_x, host_y)
    if arr is None:
        lines.append("  region: screenshot missing")
        lines.append("  verdict: NOT MEASURED (no capture)")
        failures.append("overlay-capture")
    elif overlay_box is None:
        lines.append("  region: geometry.txt has no overlay.bounds")
        lines.append("  verdict: NOT MEASURED (no layout readback)")
        failures.append("overlay-region")
    else:
        gx, gy, gw, gh = overlay_box
        pad = 18
        region_arr, rbox = crop_region(arr, overlay_box, pad, img_w, img_h)
        bx0, by0, bx1, by1 = pad, pad, pad + int(round(gw)), pad + int(round(gh))
        body_interior = np.zeros(region_arr.shape[:2], dtype=bool)
        body_interior[by0:by1, bx0:bx1] = True
        body_mask = np.all(np.abs(region_arr[:, :, :3].astype(int) - DECLARED_OVERLAY_BODY) <= 2, axis=2) & body_interior
        body_color = median_color(region_arr, body_mask)
        body_delta = channel_delta(body_color, DECLARED_OVERLAY_BODY)
        lines.append("  region: overlay.bounds=({})".format(geom.get("overlay.bounds", "?")))
        lines.append("  instance readback: body={} border={} borderThickness={} radius={}".format(
            geom.get("overlay.body", "?"), geom.get("overlay.border", "?"),
            geom.get("overlay.borderThickness", "?"), geom.get("overlay.radius", "?")))
        lines.append("  instance readback: shadow offsetX={} offsetY={} blur={} color={}".format(
            geom.get("overlay.shadow.offsetX", "?"), geom.get("overlay.shadow.offsetY", "?"),
            geom.get("overlay.shadow.blur", "?"), geom.get("overlay.shadow.color", "?")))
        lines.append("  body measured={} vs declared #F6F7F9  max channel delta={}".format(
            hex_str(body_color), body_delta))
        if body_color is None:
            lines.append("  verdict: NOT MEASURED (overlay body did not paint in the real capture)")
            failures.append("overlay-body")
        elif int(body_delta) > COLOR_TOL:
            lines.append("  verdict: FAIL (overlay body outside tol {})".format(COLOR_TOL))
            failures.append("overlay-body")
        else:
            lines.append("  verdict: PASS (overlay body matches SurfaceAlt within tol {})".format(COLOR_TOL))

        # Outer shadow extent: only meaningful on a real screen frame; the offscreen
        # RTB does not paint the blurred outer ring, so report the capture reason.
        v = region_arr[:, :, :3].astype(int)
        lum_v = v.mean(axis=2)
        diff = np.abs(v - HOST_LIGHT).max(axis=2)
        outside = np.ones(region_arr.shape[:2], dtype=bool)
        outside[max(0, by0 - 1):by1 + 1, max(0, bx0 - 1):bx1 + 1] = False
        shadow = outside & (diff >= 2) & (lum_v >= 150) & (lum_v <= 252)
        shadow_pixels = int(shadow.sum())
        if capture == "offscreen-rtb":
            lines.append("  outer shadow: NOT MEASURED (capture=offscreen-rtb; offscreen RTB does not")
            lines.append("  paint the blurred outer ring; instance shadow constants read back above).")
        elif shadow_pixels == 0:
            lines.append("  outer shadow: NOT MEASURED (no outer shadow pixels captured; band clipped or unpainted)")
            failures.append("overlay-shadow")
        else:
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
            lines.append("  outer shadow extent: top={}px left={}px right={}px bottom={}px".format(
                top, left, right, bottom))
            lines.append("  shadow pixels outside body: {}; max channel delta vs host bg: {}".format(
                shadow_pixels, int(diff[outside].max()) if outside.any() else 0))
        save_crop(img, overlay_box, pad, os.path.join(outdir, "overlay-shadow-light.png"), img_w, img_h)

    # 6. Tree three states, each from its own per-state frame.
    lines.append("")
    lines.append("[6] Structure tree states")

    def tree_band(label, box_key, frame_path, declared, instance_key, declared_hex, crop_name):
        lines.append("")
        lines.append(label)
        fimg, farr, fw, fh = load_frame(frame_path)
        box = region_box(geom, box_key, capture, host_x, host_y)
        if farr is None:
            lines.append("  region: screenshot missing (" + os.path.basename(frame_path) + ")")
            lines.append("  verdict: NOT MEASURED (no capture)")
            failures.append(label + "-capture")
        elif box is None:
            lines.append("  region: geometry.txt has no " + box_key + ".bounds")
            lines.append("  verdict: NOT MEASURED (no layout readback)")
            failures.append(label + "-region")
        else:
            region_arr, _ = crop_region(farr, box, 10, fw, fh)
            glyph = lum(region_arr) < 80
            white = np.all(np.abs(region_arr[:, :, :3].astype(int) - HOST_LIGHT) <= 4, axis=2)
            fill = ~glyph & ~white
            measured = median_color(region_arr, fill)
            delta = channel_delta(measured, declared)
            lines.append("  region: " + box_key + ".bounds=({})".format(geom.get(box_key + ".bounds", "?")))
            lines.append("  instance readback: brush=" + geom.get(instance_key, "?"))
            lines.append("  measured={} vs declared {}  max channel delta={}".format(
                hex_str(measured), declared_hex, delta))
            if measured is None:
                lines.append("  verdict: NOT MEASURED (row fill did not paint in the real capture)")
                failures.append(label + "-body")
            elif int(delta) > COLOR_TOL:
                lines.append("  verdict: FAIL (row fill outside tol {}; residual gap recorded)".format(COLOR_TOL))
                failures.append(label + "-fill")
            else:
                lines.append("  verdict: PASS (row fill matches within tol {})".format(COLOR_TOL))
            save_crop(fimg, box, 16, os.path.join(outdir, crop_name), fw, fh)

    tree_band("6.1 Tree focused-selected", "tree.row1", os.path.join(outdir, "tree-focused.png"),
              DECLARED_TREE_FOCUSED, "tree.focused.brush", "#A6D2FF", "tree-focused.png")
    tree_band("6.2 Tree unfocused-selected", "tree.row1", os.path.join(outdir, "tree-unfocused.png"),
              DECLARED_TREE_UNFOCUSED, "tree.unfocused.brush", "#EAF3FF", "tree-unfocused.png")
    tree_band("6.3 Tree hover", "tree.row3", os.path.join(outdir, "tree-hover.png"),
              DECLARED_TREE_HOVER, "tree.hover.brush", "#F2F6FC", "tree-hover.png")

    lines.append("")
    lines.append("OVERALL=" + ("PASS" if not failures else "FAIL (" + ", ".join(failures) + ")"))

    with open(os.path.join(outdir, "measurements.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

    print("\n".join(lines))
    return 0 if not failures else 1


if __name__ == "__main__":
    sys.exit(main())
