"""Steam mağaza görsellerini üretir (kapsüller, kütüphane görselleri, ekran görüntüleri).

Girdi: Logs/store/src-*.png (tools/store-shot.ps1 ile alınır) ve Logs/shots/*.png (duman testleri).
Çıktı: docs/steam/magaza/. Kullanım: python tools/steam/store_art.py
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "Logs" / "store"
SHOTS = ROOT / "Logs" / "shots"
OUT = ROOT / "docs" / "steam" / "magaza"
FONT_BOLD = ROOT / "Assets" / "Peron" / "UI" / "Fonts" / "Inter-Bold.ttf"
FONT_SEMI = ROOT / "Assets" / "Peron" / "UI" / "Fonts" / "Inter-SemiBold.ttf"

INK = (46, 48, 71)
PAPER = (250, 247, 240)
# Logodaki hat: oyunun hat renklerinden üçü (metro kırmızısı, vapur mavisi, tramvay yeşili)
STOPS = [(230, 64, 58), (60, 111, 216), (47, 163, 107)]


def logo(height: int, tagline: str | None = None, halo: bool = False) -> Image.Image:
    """'Peron' yazısı + altında üç duraklı hat. Saydam RGBA; height yazı + hat yüksekliğidir."""
    size = int(height * 0.78)
    font = ImageFont.truetype(str(FONT_BOLD), size)
    probe = ImageDraw.Draw(Image.new("L", (1, 1)))
    l, t, r, b = probe.textbbox((0, 0), "Peron", font=font)
    tw, th = r - l, b - t
    line_w = max(4, int(height * 0.075))
    ring = int(height * 0.12)
    gap = int(height * 0.1)
    tag_font = ImageFont.truetype(str(FONT_SEMI), int(height * 0.2)) if tagline else None
    tag_h = 0
    if tagline:
        tl, tt, tr, tb = probe.textbbox((0, 0), tagline, font=tag_font)
        tag_h = int(height * 0.12) + (tb - tt)
        tw = max(tw, tr - tl)
    pad = int(height * 0.18)
    w = tw + 2 * pad
    h = th + gap + ring * 2 + tag_h + 2 * pad
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    x0, y0 = pad, pad
    d.text((x0 - l, y0 - t), "Peron", font=font, fill=INK + (255,))
    ly = y0 + th + gap + ring
    lx0, lx1 = x0 + ring, x0 + (r - l) - ring
    d.line([(lx0, ly), (lx1, ly)], fill=INK + (255,), width=line_w)
    for i, c in enumerate(STOPS):
        cx = lx0 + (lx1 - lx0) * i / (len(STOPS) - 1)
        d.ellipse([cx - ring, ly - ring, cx + ring, ly + ring], fill=PAPER + (255,), outline=c + (255,),
                  width=max(3, int(ring * 0.42)))
    if tagline:
        tl, tt, _, _ = probe.textbbox((0, 0), tagline, font=tag_font)
        d.text((x0 - tl, ly + ring + int(height * 0.12) - tt), tagline, font=tag_font, fill=(107, 110, 133, 255))
    if halo:
        # Harita üstünde okunurluk: yazının çevresine yumuşak kağıt rengi hale
        a = img.split()[3].filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(height * 0.06))
        a = a.point(lambda v: min(255, v * 2))
        base = Image.new("RGBA", img.size, PAPER + (0,))
        base.putalpha(a)
        img = Image.alpha_composite(base, img)
    return img


def cover(src: Image.Image, w: int, h: int, cx: float = 0.5, cy: float = 0.5) -> Image.Image:
    """Kaynağı en-boy oranını koruyarak w×h'yi dolduracak biçimde ölçekleyip (cx, cy) odaklı kırpar."""
    s = max(w / src.width, h / src.height)
    im = src.resize((round(src.width * s), round(src.height * s)), Image.LANCZOS)
    left = min(max(0, round(im.width * cx - w / 2)), im.width - w)
    top = min(max(0, round(im.height * cy - h / 2)), im.height - h)
    return im.crop((left, top, left + w, top + h))


def scrim(im: Image.Image, box: tuple[int, int, int, int], strength: int = 215) -> Image.Image:
    """Logonun arkasına yumuşak kenarlı kağıt rengi bant."""
    mask = Image.new("L", im.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle(box, radius=int((box[3] - box[1]) * 0.18), fill=strength)
    mask = mask.filter(ImageFilter.GaussianBlur(max(6, (box[3] - box[1]) * 0.12)))
    paper = Image.new("RGB", im.size, PAPER)
    return Image.composite(paper, im, mask)


def capsule(src: Image.Image, w: int, h: int, logo_h: int, anchor: str, cx=0.5, cy=0.5, tagline=None):
    im = cover(src, w, h, cx, cy).convert("RGB")
    lg = logo(logo_h, tagline)
    if anchor == "left":
        x, y = int(w * 0.04), (h - lg.height) // 2
    elif anchor == "top":
        x, y = (w - lg.width) // 2, int(h * 0.05)
    else:  # center
        x, y = (w - lg.width) // 2, (h - lg.height) // 2
    m = int(logo_h * 0.08)
    im = scrim(im, (x + m, y + m, x + lg.width - m, y + lg.height - m))
    im.paste(lg, (x, y), lg)
    return im


def save(im: Image.Image, name: str, jpg: bool = False):
    path = OUT / name
    path.parent.mkdir(parents=True, exist_ok=True)
    if jpg:
        im.convert("RGB").save(path, "JPEG", quality=92, optimize=True, progressive=True)
    else:
        im.save(path, optimize=True)
    print(f"{name}: {im.width}x{im.height}, {path.stat().st_size // 1024} KB")


def main():
    wide = Image.open(SRC / "src-wide.png").convert("RGB")
    hero = Image.open(SRC / "src-hero.png").convert("RGB")
    night = Image.open(SRC / "src-night.png").convert("RGB")

    # Mağaza kapsülleri (Steamworks > Mağaza Varlıkları)
    save(capsule(wide, 920, 430, 200, "left", cx=0.55, cy=0.45), "capsule/header_capsule_920x430.png")
    save(capsule(wide, 462, 174, 128, "center", cx=0.5, cy=0.45), "capsule/small_capsule_462x174.png")
    save(capsule(wide, 1232, 706, 260, "left", cx=0.55, cy=0.45, tagline="Şehrin raylarını sen döşe"),
         "capsule/main_capsule_1232x706.png")
    save(capsule(wide, 1232, 706, 260, "left", cx=0.55, cy=0.45, tagline="Lay the tracks of the city"),
         "capsule/main_capsule_1232x706_en.png")
    save(capsule(wide, 748, 896, 220, "top", cx=0.42, cy=0.55), "capsule/vertical_capsule_748x896.png")
    # Sayfa arka planı: soluk, metinsiz
    bg = cover(wide, 1438, 810, 0.5, 0.5)
    bg = Image.blend(bg, Image.new("RGB", bg.size, PAPER), 0.55).filter(ImageFilter.GaussianBlur(2))
    save(bg, "capsule/page_background_1438x810.jpg", jpg=True)

    # Kütüphane (Steamworks > Kütüphane Varlıkları)
    save(capsule(wide, 600, 900, 190, "top", cx=0.42, cy=0.55), "library/library_capsule_600x900.png")
    save(capsule(wide, 920, 430, 200, "center", cx=0.55, cy=0.45), "library/library_header_920x430.png")
    save(cover(hero, 3840, 1240), "library/library_hero_3840x1240.jpg", jpg=True)
    lg = logo(560, halo=True)
    canvas = Image.new("RGBA", (1280, 720), (0, 0, 0, 0))
    lg.thumbnail((1200, 680), Image.LANCZOS)
    canvas.paste(lg, ((1280 - lg.width) // 2, (720 - lg.height) // 2), lg)
    save(canvas, "library/library_logo_1280x720.png")

    # Etkinlik/duyuru görselleri
    save(capsule(wide, 800, 450, 190, "left", cx=0.55, cy=0.45), "event/event_cover_800x450.png")
    save(capsule(hero, 1920, 622, 240, "left", cx=0.55, cy=0.5), "event/event_header_1920x622.png")

    # Ekran görüntüleri (1920x1080). Oyun içi arayüzlüler duman testlerinden, ötekiler serbest kameradan.
    shots_tr = ["play-istanbul-today", "night-istanbul", "career-istanbul", "play-izmir-today",
                "play-ankara-today", "ui-tr-1920x1080", "ui-tr-menu"]
    shots_en = ["ui-en-1920x1080", "ui-en-menu"]
    world = [("src-wide", wide), ("src-night", night)]
    n = 1
    for name, im in world:
        save(cover(im, 1920, 1080), f"screenshots/{n:02d}-{name[4:]}.jpg", jpg=True)
        n += 1
    for name in shots_tr:
        save(Image.open(SHOTS / f"{name}.png"), f"screenshots/{n:02d}-{name}.jpg", jpg=True)
        n += 1
    for name in shots_en:
        save(Image.open(SHOTS / f"{name}.png"), f"screenshots/en/{name}.jpg", jpg=True)
    for lm in ["galata", "ayasofya", "bogazici", "kizkulesi", "anitkabir", "saatkulesi"]:
        save(Image.open(SHOTS / f"lm-{lm}.png"), f"screenshots/simge/{lm}.jpg", jpg=True)


if __name__ == "__main__":
    main()
