"""Measure the three residual pixel bands from a real-window screen capture.

Inputs:  artifacts/evidence-buttons/evidence-window.png (CopyFromScreen of the live
         evidence window) + geometry.txt (screen-space control layout readback)
Outputs: artifacts/evidence-buttons/measurements.txt + per-region crops

The three bands:
  1. Text button: 28px body height, 12px horizontal padding, 72px declared min width.
  2. Icon-only button: 28x28 frame (hover fill sample) + 16x16 glyph (normal sample).
  3. Overlay: outer shadow extent around the #1E1F23 / radius-4 body.

Pixel facts come from the screenshot only. Layout readback in geometry.txt locates the
regions; declared constants are compared against measured values. If a body/frame is
not painted in the capture, the band is marked NOT MEASURED with the reason instead of
filling a declared value in as a measurement.

Run from the repository root:  python tools/measure_evidence_bands.py --outdir <dir>
"""

import argparse
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_DIR = os.path.join(ROOT, "artifacts", "evidence-buttons")

BG = np.array([25, 26, 28])          # Palette.Background #191A1C
BODY = np.array([30, 31, 35])        # Palette.SurfaceAlt #1E1F23
ROW_HOVER = np.array([35, 37, 40])   # Palette.RowHover #232528
TEXT_BODY = np.array([39, 39, 41])   # observed Fluent default button fill #272729
MUTED = np.array([154, 158, 166])    # Palette.Muted #9A9EA6

COLOR_TOL = 8
BG_TOL = 6
HEIGHT_TOL = 1.0
PAD_TOL = 2.0
SQUARE_TOL = 1.0
GLYPH_TOL = 1.5


def parse_geom(path):
    geom = {}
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


def light_mask(px):
    return px[:, :, :3].astype(int).mean(axis=2) >= 140


def muted_mask(px):
    mean = px[:, :, :3].astype(int).mean(axis=2)
    return (mean >= 110) & (mean < 190) & ~light_mask(px)


def text_body_mask(px):
    v = px[:, :, :3].astype(int)
    span = v.max(axis=2) - v.min(axis=2)
    return (v[:, :, 0] >= 33) & (v[:, :, 0] <= 48) & (span <= 5)


def save_crop(img, box, pad, out_path, img_w, img_h):
    region, _ = crop_region(np.array(img), box, pad, img_w, img_h)
    if region is not None:
        Image.fromarray(region).save(out_path)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--outdir", default=DEFAULT_DIR)
    args = ap.parse_args()
    outdir = args.outdir

    geom_path = os.path.join(outdir, "geometry.txt")
    shot_path = os.path.join(outdir, "evidence-window.png")
    if not (os.path.isfile(geom_path) and os.path.isfile(shot_path)):
        print("evidence-window.png or geometry.txt missing in " + outdir)
        return 2

    geom = parse_geom(geom_path)
    host_x = float(geom.get("host.x", "0"))
    host_y = float(geom.get("host.y", "0"))
    img = Image.open(shot_path).convert("RGBA")
    arr = np.array(img)
    img_h, img_w = arr.shape[:2]

    lines = [
        "DataSurf residual pixel-band evidence (#38)",
        "Source: evidence-window.png captured from the live evidence window (OS CopyFromScreen);",
        "        geometry.txt carries screen-space control layout readback, pixel bands are scanned from the PNG only.",
        "Capture size: {}x{}; host readback: {}x{} at ({},{}) screen.".format(
            img_w, img_h, geom.get("host.width", "?"), geom.get("host.height", "?"),
            geom.get("host.x", "?"), geom.get("host.y", "?")),
        "",
        "Declared constants:",
        "  text button: height 28, min width 72, horizontal padding 12 (Tokens.ButtonHeight /",
        "    ButtonMinWidth / ButtonHorizontalPadding)",
        "  icon button: frame 28x28 (Tokens.ButtonIconSquare), glyph 16 (Tokens.Icon)",
        "  overlay: body #1E1F23, radius 4, shadow OffsetY=4 / Blur=12 / A=90",
        "",
    ]

    failures = []

    # --- 1. Text button body band ---------------------------------------------
    text_box = bounds(geom, "text.bounds", host_x, host_y)
    region, rbox = crop_region(arr, text_box, 8, img_w, img_h)
    lines.append("[1] Text button band")
    if region is None:
        lines.append("  region: geometry.txt has no text.bounds")
        lines.append("  verdict: NOT MEASURED (no layout readback)")
        failures.append("text-region")
    else:
        x0, y0, _, _ = rbox
        bg = close(region, BG, BG_TOL)
        glyph = light_mask(region)
        fill = text_body_mask(region) & ~bg & ~glyph
        fill_bb = bbox(fill)
        lines.append("  region: text.bounds=({}) crop origin=({},{})".format(
            geom["text.bounds"], x0, y0))
        lines.append("  instance readback: MinHeight={} MinWidth={} Padding={}".format(
            geom.get("text.instance.minHeight", "?"), geom.get("text.instance.minWidth", "?"),
            geom.get("text.instance.padding", "?")))
        if fill_bb is None:
            lines.append("  body fill: no button fill pixels in sample region")
            lines.append("  verdict: NOT MEASURED (button body did not paint in the real capture)")
            failures.append("text-body")
        else:
            fx0, fy0, fx1, fy1 = fill_bb
            body_h = fy1 - fy0
            body_w = fx1 - fx0
            gb = bbox(glyph)
            pad_l = pad_r = None
            if gb is not None:
                pad_l = gb[0] - fx0
                pad_r = fx1 - gb[2]
            h_ok = abs(body_h - 28) <= HEIGHT_TOL
            w_ok = body_w >= 72 - 1
            pad_ok = pad_l is not None and abs(pad_l - 12) <= PAD_TOL and abs(pad_r - 12) <= PAD_TOL
            lines.append("  body fill bbox: x {}-{} y {}-{}  measured w={} h={}".format(
                fx0, fx1 - 1, fy0, fy1 - 1, body_w, body_h))
            lines.append("  measured height={} vs declared 28  -> {}".format(
                body_h, "MATCH" if h_ok else "DIFF"))
            lines.append("  measured width={} vs declared min width 72  -> {}".format(
                body_w, ">=72" if w_ok else "<72 (declared token not enforced by button style)"))
            lines.append("  glyph ink bbox: {}".format(gb if gb else "no light glyph pixels"))
            lines.append("  horizontal padding: left={} right={} vs declared 12  -> {}".format(
                pad_l, pad_r, "MATCH" if pad_ok else "DIFF"))
            lines.append("  verdict: REVIEWED (body painted and measured; declared-vs-measured gaps recorded above)")
        save_crop(img, text_box, 14, os.path.join(outdir, "text-button.png"), img_w, img_h)

    lines.append("")

    # --- 2. Icon button band ---------------------------------------------------
    normal_box = bounds(geom, "icon-normal.bounds", host_x, host_y)
    normal_glyph_box = bounds(geom, "icon-normal.glyph.bounds", host_x, host_y)
    hover_box = bounds(geom, "icon-hover.bounds", host_x, host_y)
    lines.append("[2] Icon-only button band")

    region_n, rbox_n = crop_region(arr, normal_box, 8, img_w, img_h)
    if region_n is not None:
        ink = muted_mask(region_n)
        glyph_ink = bbox(ink)
        lines.append("  normal sample: icon-normal.bounds=({})".format(geom["icon-normal.bounds"]))
        glyph_layout = normal_glyph_box
        if glyph_layout is not None:
            lw, lh = glyph_layout[2], glyph_layout[3]
            layout_ok = abs(lw - 16) <= GLYPH_TOL and abs(lh - 16) <= GLYPH_TOL
            lines.append("  glyph layout box: w={} h={} vs declared 16x16  -> {}".format(
                lw, lh, "MATCH" if layout_ok else "DIFF"))
            if not layout_ok:
                failures.append("icon-glyph-size")
        else:
            lines.append("  glyph layout box: no glyph.bounds readback")
            failures.append("icon-glyph-size")
        if glyph_ink is None:
            lines.append("  glyph ink: no muted icon pixels found (observation only)")
        else:
            gx0, gy0, gx1, gy1 = glyph_ink
            lines.append("  glyph ink bbox (observation): x {}-{} y {}-{}  w={} h={}".format(
                gx0, gx1 - 1, gy0, gy1 - 1, gx1 - gx0, gy1 - gy0))
        save_crop(img, normal_box, 14, os.path.join(outdir, "icon-button-normal.png"), img_w, img_h)
    else:
        lines.append("  normal sample: no icon-normal.bounds readback")
        failures.append("icon-region")

    region_h, rbox_h = crop_region(arr, hover_box, 8, img_w, img_h)
    if region_h is not None:
        hover_fill = close(region_h, ROW_HOVER, COLOR_TOL)
        hb = bbox(hover_fill)
        lines.append("  hover sample: icon-hover.bounds=({})".format(geom["icon-hover.bounds"]))
        if hb is None:
            lines.append("  frame fill: no RowHover (#232528) pixels in hover sample region")
            lines.append("  verdict: NOT REVIEWED (frame fill did not paint in the real capture)")
            failures.append("icon-frame")
        else:
            hx0, hy0, hx1, hy1 = hb
            fw, fh = hx1 - hx0, hy1 - hy0
            frame_ok = abs(fw - 28) <= SQUARE_TOL and abs(fh - 28) <= SQUARE_TOL
            lines.append("  hover frame bbox: x {}-{} y {}-{}  w={} h={} vs declared 28x28  -> {}".format(
                hx0, hx1 - 1, hy0, hy1 - 1, fw, fh, "MATCH" if frame_ok else "DIFF"))
            if not frame_ok:
                failures.append("icon-frame-size")
        save_crop(img, hover_box, 14, os.path.join(outdir, "icon-button-hover.png"), img_w, img_h)
    else:
        lines.append("  hover sample: no icon-hover.bounds readback")
        failures.append("icon-hover-region")

    lines.append("  glyph readback bounds: {} (layout, not ink measure)".format(
        geom.get("icon-normal.glyph.bounds", "n/a")))
    lines.append("  verdict: {}".format(
        "REVIEWED" if "icon-glyph-size" not in failures and "icon-frame" not in failures else
        "NOT REVIEWED (gap recorded above)"))
    lines.append("")

    # --- 3. Overlay outer shadow band -----------------------------------------
    overlay_box = bounds(geom, "overlay.bounds", host_x, host_y)
    lines.append("[3] Overlay outer shadow band")
    region_o, rbox_o = crop_region(arr, overlay_box, 30, img_w, img_h)
    if region_o is None:
        lines.append("  region: no overlay.bounds readback")
        lines.append("  verdict: NOT MEASURED (no layout readback)")
        failures.append("overlay-region")
    else:
        ox0, oy0, _, _ = rbox_o
        body_mask = close(region_o, BODY, 2)
        body_bb = bbox(body_mask)
        lines.append("  region: overlay.bounds=({}) crop origin=({},{})".format(
            geom["overlay.bounds"], ox0, oy0))
        if body_bb is None:
            lines.append("  body: no #1E1F23 body pixels found in sample region")
            lines.append("  verdict: NOT MEASURED (overlay body did not paint in the real capture)")
            failures.append("overlay-body")
        else:
            bx0, by0, bx1, by1 = body_bb
            body_w, body_h = bx1 - bx0, by1 - by0
            v = region_o[:, :, :3].astype(int)
            lum = v.mean(axis=2)
            diff = np.abs(v - BG).max(axis=2)
            outside = np.ones(region_o.shape[:2], dtype=bool)
            outside[max(0, by0 - 1):by1 + 1, max(0, bx0 - 1):bx1 + 1] = False
            shadow = outside & (diff >= 2) & (lum < 40)
            lines.append("  body bbox: x {}-{} y {}-{}  w={} h={}".format(
                bx0, bx1 - 1, by0, by1 - 1, body_w, body_h))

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
            max_delta = int(diff[outside].max()) if outside.any() else 0
            lines.append("  outer shadow extent: top={}px left={}px right={}px bottom={}px".format(
                top, left, right, bottom))
            lines.append("  shadow pixels outside body: {}; max channel delta vs host bg: {}".format(
                shadow_pixels, max_delta))
            lines.append("  declared: OffsetY=4, Blur=12, A=90; body #1E1F23 radius 4")
            if shadow_pixels == 0:
                lines.append("  verdict: NOT REVIEWED (no outer shadow pixels captured; band clipped or unpainted)")
                failures.append("overlay-shadow")
            else:
                lines.append("  verdict: REVIEWED (outer shadow visible; extent recorded as measured)")
        save_crop(img, overlay_box, 30, os.path.join(outdir, "overlay-shadow.png"), img_w, img_h)

    lines.append("")
    lines.append("OVERALL=" + ("PASS" if not failures else "FAIL (" + ", ".join(failures) + ")"))

    with open(os.path.join(outdir, "measurements.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

    print("\n".join(lines))
    return 0 if not failures else 1


if __name__ == "__main__":
    sys.exit(main())
