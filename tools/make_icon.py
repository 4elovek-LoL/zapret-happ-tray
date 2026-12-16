"""Generates src/app.ico. Requires Python 3 and Pillow."""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont


def rounded_rect_mask(size, box, radius):
    mask = Image.new("L", size, 0)
    draw = ImageDraw.Draw(mask)
    draw.rounded_rectangle(box, radius=radius, fill=255)
    return mask


def render_base():
    size = 1024
    image = Image.new("RGBA", (size, size), (0, 0, 0, 0))

    gradient = Image.new("RGBA", (size, size))
    top = (20, 33, 58)
    bottom = (6, 11, 24)
    pixels = gradient.load()
    for y in range(size):
        t = y / (size - 1)
        color = (
            int(top[0] + (bottom[0] - top[0]) * t),
            int(top[1] + (bottom[1] - top[1]) * t),
            int(top[2] + (bottom[2] - top[2]) * t),
            255,
        )
        for x in range(size):
            pixels[x, y] = color

    mask = rounded_rect_mask(
        (size, size),
        (int(size * 0.035), int(size * 0.035), int(size * 0.965), int(size * 0.965)),
        int(size * 0.21),
    )
    image.paste(gradient, (0, 0), mask)

    draw = ImageDraw.Draw(image)
    border_box = (
        int(size * 0.055),
        int(size * 0.055),
        int(size * 0.945),
        int(size * 0.945),
    )
    draw.rounded_rectangle(
        border_box,
        radius=int(size * 0.195),
        outline=(51, 65, 85, 255),
        width=int(size * 0.018),
    )

    font_path = Path(r"C:\Windows\Fonts\segoeuib.ttf")
    if not font_path.exists():
        font_path = Path(r"C:\Windows\Fonts\arialbd.ttf")
    font = ImageFont.truetype(str(font_path), int(size * 0.64))

    glow = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    glow_draw = ImageDraw.Draw(glow)
    glow_draw.text(
        (size * 0.5, size * 0.50),
        "Z",
        font=font,
        fill=(34, 211, 238, 80),
        anchor="mm",
    )
    glow = glow.filter(ImageFilter.GaussianBlur(size * 0.035))
    image = Image.alpha_composite(image, glow)

    draw = ImageDraw.Draw(image)
    draw.text(
        (size * 0.5, size * 0.50),
        "Z",
        font=font,
        fill=(34, 211, 238, 255),
        anchor="mm",
    )

    return image


def main():
    out_dir = Path(__file__).resolve().parent.parent / "src"
    out_dir.mkdir(parents=True, exist_ok=True)
    base = render_base()
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    base.save(out_dir / "app.ico", format="ICO", sizes=[(s, s) for s in sizes])
    print("Wrote", out_dir / "app.ico")


if __name__ == "__main__":
    main()
