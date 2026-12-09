# Génère Deploy/cover_abstract.png (1600×900) : cover abstraite dans la DA du jeu.
# Vue de dessus, obscurité totale : le labyrinthe n'apparaît que là où les bougies éclairent.
# Usage : python3 Tools/make_cover_abstract.py
import math
import os
import random

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

W, H = 1600, 900
K = 2
SW, SH = W * K, H * K
random.seed(5)
FONT = "/usr/share/fonts/truetype/ubuntu/UbuntuSans[wdth,wght].ttf"
BLUE = (80, 150, 255)
RED = (255, 90, 75)
WARM = (255, 185, 110)


def P(x, y):
    return (int(x * K), int(y * K))


def font(size, style):
    f = ImageFont.truetype(FONT, size * K)
    f.set_variation_by_name(style)
    return f


def radial(center, radius, color, gamma=1.6, steps=70, size=(SW, SH)):
    layer = Image.new("RGB", size, (0, 0, 0))
    ld = ImageDraw.Draw(layer)
    cx, cy = P(*center)
    for k in range(steps, 0, -1):
        r = radius * K * k / steps
        a = (1 - k / steps) ** gamma
        ld.ellipse([cx - r, cy - r, cx + r, cy + r], fill=tuple(int(v * a) for v in color))
    return layer


# ---------- Scène « éclairée » : sol + labyrinthe ----------
scene = Image.new("RGB", (SW, SH), (0, 0, 0))
sd = ImageDraw.Draw(scene)
sd.rectangle([0, 0, SW // 2, SH], fill=(58, 62, 84))
sd.rectangle([SW // 2, 0, SW, SH], fill=(84, 58, 60))

t = 64               # cellule du labyrinthe
cols, rows = 13, 15  # demi-carte (gauche), miroir à droite
ox, oy = 800 - cols * t, 450 - rows * t / 2
wall = (165, 150, 132)
cx, cy = 800, 450
# labyrinthe parfait (DFS) sur la moitié gauche
seen = [[False] * rows for _ in range(cols)]
walls = set()
for i in range(cols):
    for j in range(rows):
        walls.add((i, j, 'E'))
        walls.add((i, j, 'S'))
stack = [(0, 0)]
seen[0][0] = True
while stack:
    i, j = stack[-1]
    nb = [(i + di, j + dj, di, dj) for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1))
          if 0 <= i + di < cols and 0 <= j + dj < rows and not seen[i + di][j + dj]]
    if not nb:
        stack.pop()
        continue
    ni, nj, di, dj = random.choice(nb)
    if di == 1: walls.discard((i, j, 'E'))
    if di == -1: walls.discard((ni, nj, 'E'))
    if dj == 1: walls.discard((i, j, 'S'))
    if dj == -1: walls.discard((ni, nj, 'S'))
    seen[ni][nj] = True
    stack.append((ni, nj))
# quelques murs en moins pour des couloirs larges
walls = {w for w in walls if random.random() > 0.22}


def seg(x0, y0, x1, y1):
    for (a, b, c, e) in ((x0, y0, x1, y1), (1600 - x0, y0, 1600 - x1, y1)):
        sd.line([P(a, b), P(c, e)], fill=wall, width=9 * K)
        for (px, py) in ((a, b), (c, e)):
            sd.ellipse([P(px - 4.5, py - 4.5), P(px + 4.5, py + 4.5)], fill=wall)


for (i, j, side) in walls:
    x, y = ox + i * t, oy + j * t
    if side == 'E' and i < cols - 1:
        seg(x + t, y, x + t, y + t)
    if side == 'S':
        seg(x, y + t, x + t, y + t)
# place centrale dégagée
sd.ellipse([P(cx - 250, cy - 250), P(cx + 250, cy + 250)], fill=(68, 60, 66))
# ligne de séparation des camps
sd.line([P(800, 0), P(800, 900)], fill=(40, 36, 44), width=3 * K)

# ---------- Lumière : seules les bougies révèlent la carte ----------
blue_c, red_c = (430, 520), (1170, 380)
light = Image.new("RGB", (SW, SH), (6, 6, 10))
for g in (radial((cx, cy), 360, (255, 225, 190), 1.3),
          radial(blue_c, 330, (170, 200, 255), 1.4),
          radial(red_c, 330, (255, 185, 175), 1.4),
          radial((250, 180), 120, (255, 220, 170), 1.8),     # bougies de décor
          radial((1360, 760), 120, (255, 220, 170), 1.8),
          radial((150, 780), 90, (255, 220, 170), 2.0),
          radial((1470, 150), 90, (255, 220, 170), 2.0)):
    light = ImageChops.add(light, g)
img = ImageChops.multiply(scene, light)

# halos colorés (additifs)
for g in (radial((cx, cy), 300, (140, 90, 40), 2.2),
          radial(blue_c, 260, (25, 60, 140), 2.0),
          radial(red_c, 260, (140, 40, 30), 2.0)):
    img = ImageChops.add(img, g)
d = ImageDraw.Draw(img)

# ---------- Zone de capture : anneau + 28 points (contestée : moitié bleue, moitié rouge) ----------
R = 205
d.ellipse([P(cx - R, cy - R), P(cx + R, cy + R)], outline=(255, 160, 70), width=3 * K)
for k in range(28):
    a = math.pi / 2 - k * 2 * math.pi / 28
    x, y = cx + math.cos(a) * (R + 22), cy - math.sin(a) * (R + 22)
    col = RED if k < 11 else BLUE if k >= 17 else (90, 88, 100)
    d.ellipse([P(x - 6, y - 6), P(x + 6, y + 6)], fill=col)
# grande bougie vue de dessus
d.ellipse([P(cx - 62, cy - 62), P(cx + 62, cy + 62)], fill=(240, 228, 210))
d.ellipse([P(cx - 9, cy - 9), P(cx + 9, cy + 9)], fill=(50, 38, 30))
fl = Image.new("RGB", (SW, SH), (0, 0, 0))
fd = ImageDraw.Draw(fl)
fd.ellipse([P(cx - 34, cy - 34), P(cx + 34, cy + 34)], fill=(255, 150, 60))
fd.ellipse([P(cx - 15, cy - 15), P(cx + 15, cy + 15)], fill=(255, 245, 215))
img = ImageChops.add(img, fl.filter(ImageFilter.GaussianBlur(10 * K)))
img = ImageChops.add(img, fl)
d = ImageDraw.Draw(img)


# ---------- Les deux bougies (comme en jeu : disque, anneau d'équipe, flèche, flamme) ----------
def candle(c, color, angle):
    x, y = c
    body = tuple(int(v + (255 - v) * 0.45) for v in color)
    r = 34
    a = math.radians(angle)
    # hitbox d'attaque translucide devant
    hb = Image.new("RGBA", (SW, SH), (0, 0, 0, 0))
    hd = ImageDraw.Draw(hb)
    fx, fy = x + math.cos(a) * 78, y - math.sin(a) * 78
    w2, h2 = 46, 32
    pts = []
    for (u, v) in ((-w2, -h2), (w2, -h2), (w2, h2), (-w2, h2)):
        # u = perpendiculaire, v = profondeur
        px = fx + (-math.sin(a)) * u + math.cos(a) * v
        py = fy - (math.cos(a)) * u - math.sin(a) * v
        pts.append(P(px, py))
    hd.polygon(pts, fill=color + (70,))
    base = img.convert("RGBA")
    base.alpha_composite(hb)
    d2 = ImageDraw.Draw(base)
    d2.ellipse([P(x - r * 1.08, y - r * 1.08), P(x + r * 1.08, y + r * 1.08)], fill=color)
    d2.ellipse([P(x - r * 0.88, y - r * 0.88), P(x + r * 0.88, y + r * 0.88)], fill=body)
    tip = (x + math.cos(a) * 58, y - math.sin(a) * 58)
    l = (x + math.cos(a + 0.42) * 42, y - math.sin(a + 0.42) * 42)
    rr = (x + math.cos(a - 0.42) * 42, y - math.sin(a - 0.42) * 42)
    d2.polygon([P(*tip), P(*l), P(*rr)], fill=color)
    return base.convert("RGB")


img = candle(blue_c, BLUE, 18)
img = candle(red_c, RED, 198)
for c in (blue_c, red_c):
    fl = Image.new("RGB", (SW, SH), (0, 0, 0))
    fd = ImageDraw.Draw(fl)
    fd.ellipse([P(c[0] - 10, c[1] - 10), P(c[0] + 10, c[1] + 10)], fill=(255, 160, 50))
    fd.ellipse([P(c[0] - 4, c[1] - 4), P(c[0] + 4, c[1] + 4)], fill=(255, 245, 210))
    img = ImageChops.add(img, fl.filter(ImageFilter.GaussianBlur(5 * K)))
    img = ImageChops.add(img, fl)
d = ImageDraw.Draw(img)

# traînée de cire derrière chaque bougie + blobs à ramasser
for (c, ang) in ((blue_c, 18), (red_c, 198)):
    a = math.radians(ang)
    for k in range(1, 5):
        x = c[0] - math.cos(a) * (60 + k * 38)
        y = c[1] + math.sin(a) * (60 + k * 38) + math.sin(k * 1.7) * 8
        r = 9 - k
        d.ellipse([P(x - r, y - r), P(x + r, y + r)], fill=(215, 200, 170))
blobs = Image.new("RGB", (SW, SH), (0, 0, 0))
bd = ImageDraw.Draw(blobs)
for (x, y, r) in ((620, 260, 14), (980, 650, 14), (1290, 560, 10), (300, 380, 10)):
    bd.ellipse([P(x - r, y - r), P(x + r, y + r)], fill=(255, 240, 200))
img = ImageChops.add(img, blobs.filter(ImageFilter.GaussianBlur(9 * K)))
img = ImageChops.add(img, blobs)

# ---------- Grain + vignette ----------
noise = Image.effect_noise((SW, SH), 18).convert("RGB")
img = ImageChops.add(img, ImageChops.multiply(noise, Image.new("RGB", (SW, SH), (10, 10, 10))))
vig = Image.new("L", (SW, SH), 0)
ImageDraw.Draw(vig).ellipse([P(-300, -250), P(1900, 1150)], fill=255)
img = Image.composite(img, Image.new("RGB", (SW, SH), (0, 0, 0)), vig.filter(ImageFilter.GaussianBlur(140 * K)))

# ---------- Typographie minimale ----------
band = Image.new("L", (SW, SH), 0)
ImageDraw.Draw(band).rectangle([0, P(0, 700)[1], SW, SH], fill=200)
band = band.filter(ImageFilter.GaussianBlur(80 * K))
img = Image.composite(Image.new("RGB", (SW, SH), (0, 0, 0)), img, band)
d = ImageDraw.Draw(img)


def spaced(xy, txt, f, fill, spacing):
    x, y = xy
    total = sum(d.textlength(ch, font=f) for ch in txt) + spacing * K * (len(txt) - 1)
    x = x * K - total / 2
    for ch in txt:
        d.text((x, y * K), ch, font=f, fill=fill, anchor="lm")
        x += d.textlength(ch, font=f) + spacing * K


title = font(112, "ExtraBold")
glow = Image.new("RGB", (SW, SH), (0, 0, 0))
d = ImageDraw.Draw(glow)
spaced((800, 778), "MELTOUT", title, (255, 120, 40), 34)
img = ImageChops.add(img, glow.filter(ImageFilter.GaussianBlur(16 * K)))
d = ImageDraw.Draw(img)
spaced((800, 778), "MELTOUT", title, (255, 238, 215), 34)
sub, subf = "2 VS 2  ·  UNE SEULE FLAMME", font(22, "Medium")
spaced((800, 848), sub, subf, (200, 190, 185), 9)
half_w = (sum(d.textlength(ch, font=subf) for ch in sub) + 9 * K * (len(sub) - 1)) / K / 2
for x, col in ((800 - half_w - 26, BLUE), (800 + half_w + 26, RED)):
    d.ellipse([P(x - 6, 842), P(x + 6, 854)], fill=col)

out = os.path.join(os.path.dirname(__file__), "..", "Deploy", "cover_abstract.png")
img.resize((W, H), Image.LANCZOS).save(out)
print("OK", os.path.abspath(out))
