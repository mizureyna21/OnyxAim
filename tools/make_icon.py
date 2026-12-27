from PIL import Image, ImageDraw, ImageFilter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "assets"
OUT.mkdir(parents=True, exist_ok=True)


def render(size: int = 1024) -> Image.Image:
    s = size
    k = s / 256.0
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # Rounded onyx tile with a subtle vertical gradient.
    tile = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    td = ImageDraw.Draw(tile)
    for y in range(s):
        t = y / max(1, s - 1)
        r = int(19 + (7 - 19) * t)
        g = int(19 + (7 - 19) * t)
        b = int(24 + (10 - 24) * t)
        td.line([(0, y), (s, y)], fill=(r, g, b, 255))
    mask = Image.new("L", (s, s), 0)
    md = ImageDraw.Draw(mask)
    md.rounded_rectangle([int(8 * k), int(8 * k), int(248 * k), int(248 * k)], radius=int(54 * k), fill=255)
    img.alpha_composite(Image.composite(tile, Image.new("RGBA", (s, s), (0, 0, 0, 0)), mask))

    d = ImageDraw.Draw(img)
    # Outer border
    d.rounded_rectangle([int(9 * k), int(9 * k), int(247 * k), int(247 * k)], radius=int(53 * k),
                        outline=(46, 46, 54, 255), width=max(1, int(5 * k)))

    amber = (245, 158, 11, 255)
    amber_light = (253, 224, 71, 255)
    warm = (251, 191, 36, 255)

    # Crosshair arms (cardinal), rounded ends
    arm = max(2, int(11 * k))
    for box in [
        (128 - 5.5, 44, 128 + 5.5, 96),
        (128 - 5.5, 160, 128 + 5.5, 212),
        (44, 128 - 5.5, 96, 128 + 5.5),
        (160, 128 - 5.5, 212, 128 + 5.5),
    ]:
        d.rounded_rectangle([int(box[0] * k), int(box[1] * k), int(box[2] * k), int(box[3] * k)],
                            radius=arm // 2, fill=amber)

    # Broken ring: four arcs leaving gaps at the cardinal directions.
    ring = max(2, int(13 * k))
    r = 66
    box = [int((128 - r) * k), int((128 - r) * k), int((128 + r) * k), int((128 + r) * k)]
    for start in (18, 108, 198, 288):
        d.arc(box, start=start, end=start + 54, fill=amber_light, width=ring)

    # Center diamond (onyx core) with amber rim and hot center.
    cx, cy = 128 * k, 128 * k
    dr = 25 * k
    d.polygon([(cx, cy - dr), (cx + dr, cy), (cx, cy + dr), (cx - dr, cy)], fill=(10, 10, 13, 255),
              outline=amber, width=max(2, int(7 * k)))
    d.ellipse([cx - 7 * k, cy - 7 * k, cx + 7 * k, cy + 7 * k], fill=warm)

    # Small diagonal "aim" tick outside the ring (top-right) for a distinct silhouette.
    d.line([(188 * k, 66 * k), (204 * k, 50 * k)], fill=amber, width=max(2, int(9 * k)))

    return img


def main() -> None:
    base = render(1024)
    png = base.resize((512, 512), Image.LANCZOS)
    png.save(OUT / "onyxaim.png")
    ico_sizes = [16, 24, 32, 48, 64, 128, 256]
    frames = [base.resize((n, n), Image.LANCZOS) for n in ico_sizes]
    # Save multi-resolution ICO from the largest frame, with all frames supplied by PIL.
    frames[-1].save(OUT / "onyxaim.ico", format="ICO", sizes=[(n, n) for n in ico_sizes], append_images=frames[:-1])
    print("wrote", OUT / "onyxaim.ico", (OUT / "onyxaim.ico").stat().st_size)
    print("wrote", OUT / "onyxaim.png", (OUT / "onyxaim.png").stat().st_size)


if __name__ == "__main__":
    main()
