"""树侧数据库筛选浮层：DataGrip 参考图与本实现并排对比图生成。

用法：在仓库根目录执行 `python artifacts/connect-dialog-parity/compare-tree-filter.py`。
输入：tree-schema-filter-datagrip.png（参考）、tree-filter-ours-1440x900.png（本实现实拍）。
输出：tree-filter-compare.png。
"""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

BASE = Path(__file__).resolve().parent
REF = BASE / "tree-schema-filter-datagrip.png"
OURS = BASE / "tree-filter-ours-1440x900.png"
OUT = BASE / "tree-filter-compare.png"

FONT_CANDIDATES = [
    r"C:\Windows\Fonts\msyh.ttc",
    r"C:\Windows\Fonts\msyhbd.ttc",
    r"C:\Windows\Fonts\simhei.ttf",
]


def load_font(size: int) -> ImageFont.FreeTypeFont:
    for candidate in FONT_CANDIDATES:
        if Path(candidate).exists():
            return ImageFont.truetype(candidate, size)
    return ImageFont.load_default()


def crop_nonwhite(image: Image.Image, padding: int = 16) -> Image.Image:
    grayscale = image.convert("L")
    bbox = grayscale.point(lambda pixel: 0 if pixel > 245 else 255).getbbox()
    if bbox is None:
        return image
    left, top, right, bottom = bbox
    left = max(0, left - padding)
    top = max(0, top - padding)
    right = min(image.width, right + padding)
    bottom = min(image.height, bottom + padding)
    return image.crop((left, top, right, bottom))


def scale_to_height(image: Image.Image, height: int) -> Image.Image:
    ratio = height / image.height
    width = max(1, round(image.width * ratio))
    return image.resize((width, height), Image.Resampling.LANCZOS)


def main() -> None:
    reference = Image.open(REF).convert("RGB")
    ours = crop_nonwhite(Image.open(OURS).convert("RGB"))

    target_height = 683
    reference_s = scale_to_height(reference, target_height)
    ours_s = scale_to_height(ours, target_height)

    gap = 32
    header = 46
    canvas_width = reference_s.width + gap + ours_s.width
    canvas_height = target_height + header

    canvas = Image.new("RGB", (canvas_width, canvas_height), "#FFFFFF")
    draw = ImageDraw.Draw(canvas)
    font = load_font(20)
    small_font = load_font(14)

    ref_x = 0
    ours_x = reference_s.width + gap
    title_y = 10

    draw.text((ref_x, title_y), "DataGrip 参考（tree-schema-filter-datagrip.png）", font=font, fill="#222222")
    draw.text((ours_x, title_y), "DataSurf 本实现（tree-filter-ours-1440x900.png）", font=font, fill="#222222")

    canvas.paste(reference_s, (ref_x, header))
    canvas.paste(ours_s, (ours_x, header))

    note = "左：参考；右：本实现。标题「0 个连接」含义未证实；「添加模式」为只读入口（TODO(evidence)）。"
    draw.text((ours_x, header + ours_s.height - 22), note, font=small_font, fill="#666666")

    canvas.save(OUT, "PNG")
    print(f"COMPARE={OUT} {canvas.width}x{canvas.height}")


if __name__ == "__main__":
    main()
