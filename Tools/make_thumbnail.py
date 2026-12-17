# Génère Deploy/thumbnail.png (1024×1024) : labyrinthe sombre, deux bougies et la grande flamme centrale.
# Usage : python3 Tools/make_thumbnail.py
import math
import os
import random

from PIL import Image, ImageChops, ImageDraw, ImageFont

S = 1024
random.seed(7)
img = Image.new("RGB", (S, S), (6, 6, 12))
d = ImageDraw.Draw(img)

# Sol des deux camps
d.rectangle([0, 0, S // 2, S], fill=(22, 24, 34))
d.rectangle([S // 2, 0, S, S], fill=(32, 22, 22))

# Murs (grille symétrique)
t = 64
wall = (70, 64, 58)
for i in range(0, S // t + 1, 3):
    for j in range(0, S // t + 1):
        if random.random() < 0.55:
            x, y = i * t, j * t
            d.rectangle([x, y, x + t, y + t], fill=wall)
            d.rectangle([S - x - t, y, S - x, y + t], fill=wall)
for j in range(0, S // t + 1, 3):
    for i in range(0, S // t // 2):
        if random.random() < 0.45:
            x, y = i * t, j * t
            d.rectangle([x, y, x + t, y + t], fill=wall)
            d.rectangle([S - x - t, y, S - x, y + t], fill=wall)
c = S // 2
d.rectangle([c - 220, c - 220, c + 220, c + 220], fill=(30, 26, 26))


def glow(center, radius, color, strength=1.0):
    layer = Image.new("RGB", (S, S), (0, 0, 0))
    ld = ImageDraw.Draw(layer)
    for k in range(40, 0, -1):
        r = radius * k / 40
        a = strength * (1 - k / 40) ** 1.6
        col = tuple(int(v * a) for v in color)
        ld.ellipse([center[0] - r, center[1] - r, center[0] + r, center[1] + r], fill=col)
    return layer


# Assombrir puis éclairer
img = Image.blend(img, Image.new("RGB", (S, S), (0, 0, 0)), 0.55)
for g in (glow((c, c), 420, (255, 200, 150), 1.0),
          glow((250, 610), 300, (120, 170, 255), 0.9),
          glow((780, 420), 300, (255, 120, 100), 0.9)):
    img = ImageChops.add(img, g)

d = ImageDraw.Draw(img)
# Zone + grande bougie
d.ellipse([c - 200, c - 200, c + 200, c + 200], outline=(255, 140, 90), width=6)
for k in range(28):
    a = math.pi / 2 - k * 2 * math.pi / 28
    x, y = c + math.cos(a) * 222, c + math.sin(a) * 222
    col = (255, 110, 90) if k < 17 else (90, 90, 100)
    d.ellipse([x - 7, y - 7, x + 7, y + 7], fill=col)
d.ellipse([c - 70, c - 70, c + 70, c + 70], fill=(240, 225, 205))
flame = Image.new("RGBA", (S, S), (0, 0, 0, 0))
fd = ImageDraw.Draw(flame)
fd.ellipse([c - 46, c - 40, c + 46, c + 52], fill=(255, 110, 80, 255))
fd.polygon([(c, c - 120), (c - 42, c - 5), (c + 42, c - 5)], fill=(255, 110, 80, 255))
fd.ellipse([c - 20, c - 10, c + 20, c + 30], fill=(255, 240, 200, 255))
img.paste(flame, (0, 0), flame)


def candle(x, y, color, angle):
    light = tuple(int(v + (255 - v) * 0.45) for v in color)
    d.ellipse([x - 44, y - 44, x + 44, y + 44], fill=light, outline=color, width=10)
    a = math.radians(angle)
    tip = (x + math.cos(a) * 80, y - math.sin(a) * 80)
    l = (x + math.cos(a + 0.5) * 55, y - math.sin(a + 0.5) * 55)
    r = (x + math.cos(a - 0.5) * 55, y - math.sin(a - 0.5) * 55)
    d.polygon([tip, l, r], fill=color)
    d.ellipse([x - 14, y - 14, x + 14, y + 14], fill=(255, 170, 60))
    d.ellipse([x - 7, y - 7, x + 7, y + 7], fill=(255, 245, 200))


candle(250, 610, (77, 153, 255), 20)
candle(780, 420, (255, 89, 77), 200)
# Cire
for (x, y, col) in [(400, 820, (255, 240, 200)), (640, 200, (115, 255, 242)), (150, 300, (255, 240, 200))]:
    d.ellipse([x - 22, y - 22, x + 22, y + 22], fill=col)

# Titre
try:
    font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 92)
except OSError:
    font = ImageFont.load_default()
txt = "DUEL DE BOUGIES"
w = d.textlength(txt, font=font)
d.text(((S - w) / 2 + 4, 64 + 4), txt, font=font, fill=(0, 0, 0))
d.text(((S - w) / 2, 64), txt, font=font, fill=(255, 215, 140))

out = os.path.join(os.path.dirname(__file__), "..", "Deploy", "thumbnail.png")
img.save(out)
print("ok", os.path.abspath(out))
