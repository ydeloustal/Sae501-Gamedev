# Génère Deploy/cover.png (1600×900) : image de présentation (Sparkly, réseaux).
# Deux équipes de bougies empilées (pilote + combattant) face à face autour de la grande flamme.
# Usage : python3 Tools/make_cover.py
import math
import os
import random

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

W, H = 1600, 900
K = 2                      # sur-échantillonnage (anti-crénelage)
SW, SH = W * K, H * K
random.seed(11)

FONT = "/usr/share/fonts/truetype/ubuntu/UbuntuSans[wdth,wght].ttf"
BLUE = (80, 150, 255)
RED = (255, 90, 75)


def font(size, style="Condensed ExtraBold"):
    f = ImageFont.truetype(FONT, size * K)
    try:
        f.set_variation_by_name(style)
    except Exception:
        pass
    return f


def P(x, y):
    return (x * K, y * K)


def glow_layer(center, radius, color, strength=1.0, steps=60):
    layer = Image.new("RGB", (SW, SH), (0, 0, 0))
    ld = ImageDraw.Draw(layer)
    cx, cy = P(*center)
    for k in range(steps, 0, -1):
        r = radius * K * k / steps
        a = strength * (1 - k / steps) ** 1.8
        ld.ellipse([cx - r, cy - r, cx + r, cy + r], fill=tuple(int(v * a) for v in color))
    return layer


# ---------- Fond ----------
img = Image.new("RGB", (SW, SH), (8, 6, 14))
d = ImageDraw.Draw(img)
# dégradé vertical
for y in range(SH):
    t = y / SH
    col = (int(10 + 14 * t), int(7 + 6 * t), int(20 + 4 * t))
    d.line([(0, y), (SW, y)], fill=col)
# sol : dalles du labyrinthe en perspective légère
floor_y = 640
for i in range(-12, 13):
    x0 = 800 + i * 120
    d.line([P(800 + i * 30, floor_y), P(x0 * 1.0 + i * 160 - 0, 900)], fill=(30, 24, 34), width=2 * K)
for j in range(6):
    y = floor_y + (j ** 1.6) * 18
    d.line([P(0, y), P(1600, y)], fill=(30, 24, 34), width=2 * K)
# murs du labyrinthe en silhouette à l'horizon
for side in (-1, 1):
    for i in range(7):
        x = 800 + side * (330 + i * 90)
        h = random.randint(70, 170)
        w = random.randint(50, 80)
        d.rectangle([P(x - w / 2, floor_y - h), P(x + w / 2, floor_y + 4)], fill=(22, 18, 28))

# lumières : grande flamme centrale + équipes
for g in (glow_layer((800, 430), 620, (255, 170, 90), 1.0),
          glow_layer((370, 470), 430, BLUE, 0.75),
          glow_layer((1230, 470), 430, RED, 0.75)):
    img = ImageChops.add(img, g)
d = ImageDraw.Draw(img)


# ---------- Dessin des bougies ----------
def flame(cx, cy, size, inner=(255, 245, 200), outer=(255, 140, 40), lean=0.0):
    """Flamme en goutte : cy = base de la flamme."""
    pts_o, pts_i = [], []
    for k in range(60):
        a = k / 60 * 2 * math.pi
        # goutte : rayon plus pointu vers le haut
        r = size * (0.55 + 0.45 * math.sin(a / 2) ** 0.6) if False else size * 0.5
        x = math.sin(a) * r * (1 - 0.55 * max(0, math.cos(a)))
        y = -math.cos(a) * size * (0.95 if math.cos(a) > 0 else 0.45)
        x += lean * size * max(0, math.cos(a)) * 0.6
        pts_o.append(P(cx + x, cy - size * 0.45 + y))
        pts_i.append(P(cx + x * 0.5, cy - size * 0.3 + y * 0.5))
    d.polygon(pts_o, fill=outer)
    d.polygon(pts_i, fill=inner)


def wax_body(cx, top, bottom, width, color, team, drips=3):
    """Corps de bougie (vue de côté) avec coulures et reflets."""
    x0, x1 = cx - width / 2, cx + width / 2
    d.rounded_rectangle([P(x0, top), P(x1, bottom)], radius=14 * K, fill=color)
    # haut fondu
    d.ellipse([P(x0, top - 12), P(x1, top + 14)], fill=tuple(min(255, v + 18) for v in color))
    # coulures
    rnd = random.Random(int(cx))
    for i in range(drips):
        dx = x0 + 10 + rnd.random() * (width - 20)
        ln = 20 + rnd.random() * 45
        d.rounded_rectangle([P(dx - 7, top), P(dx + 7, top + ln)], radius=7 * K, fill=tuple(min(255, v + 12) for v in color))
        d.ellipse([P(dx - 8, top + ln - 8), P(dx + 8, top + ln + 6)], fill=tuple(min(255, v + 12) for v in color))
    # reflet
    d.rounded_rectangle([P(x0 + 9, top + 18), P(x0 + 19, bottom - 16)], radius=5 * K, fill=tuple(min(255, v + 35) for v in color))
    # bande d'équipe
    d.rectangle([P(x0, bottom - 34), P(x1, bottom - 20)], fill=team)


def eyes(cx, cy, facing, angry=True):
    for s in (-1, 1):
        ex = cx + s * 15 + facing * 6
        d.ellipse([P(ex - 8, cy - 9), P(ex + 8, cy + 9)], fill=(255, 255, 255))
        d.ellipse([P(ex - 4 + facing * 3, cy - 4), P(ex + 4 + facing * 3, cy + 6)], fill=(20, 16, 24))
        # sourcils froncés : extérieur haut, intérieur bas
        d.line([P(ex + 12 * s, cy - 20), P(ex - 7 * s, cy - 9)], fill=(40, 26, 30), width=(6 if angry else 5) * K)
    mx = cx + facing * 6
    if angry:   # dents serrées
        d.rounded_rectangle([P(mx - 13, cy + 13), P(mx + 13, cy + 25)], radius=4 * K, fill=(255, 255, 255), outline=(40, 26, 30), width=3 * K)
        d.line([P(mx, cy + 13), P(mx, cy + 25)], fill=(40, 26, 30), width=2 * K)
    else:
        d.line([P(mx - 10, cy + 18), P(mx + 10, cy + 15)], fill=(40, 26, 30), width=4 * K)


def limb(a, b, color, w=11):
    d.line([P(*a), P(*b)], fill=color, width=w * K)
    r = w / 2
    for p in (a, b):
        d.ellipse([P(p[0] - r, p[1] - r), P(p[0] + r, p[1] + r)], fill=color)


def hand(p, color, r=11):
    d.ellipse([P(p[0] - r, p[1] - r), P(p[0] + r, p[1] + r)], fill=color)


def stack(cx, facing, team, wax_low, wax_top, kind):
    """Deux bougies : celle du dessous marche et porte celle du dessus par les pieds."""
    dark = tuple(int(v * 0.55) for v in team)
    ground = floor_y + 70
    # ombre au sol
    sh = Image.new("L", (SW, SH), 0)
    ImageDraw.Draw(sh).ellipse([P(cx - 110, ground - 14), P(cx + 110, ground + 18)], fill=150)
    sh = sh.filter(ImageFilter.GaussianBlur(12 * K))
    img.paste((0, 0, 0), (0, 0), sh)

    # --- bougie du dessous (pilote) ---
    low_top, low_bot = ground - 230, ground - 52
    # jambes en marche
    limb((cx - 22, low_bot - 6), (cx - 42 + facing * 10, ground - 6), dark, 14)
    limb((cx + 22, low_bot - 6), (cx + 30 + facing * 22, ground - 10), dark, 14)
    d.ellipse([P(cx - 66 + facing * 10, ground - 16), P(cx - 26 + facing * 10, ground + 2)], fill=dark)
    d.ellipse([P(cx + 8 + facing * 22, ground - 20), P(cx + 50 + facing * 22, ground - 2)], fill=dark)
    wax_body(cx, low_top, low_bot, 112, wax_low, team, 3)
    eyes(cx, low_top + 70, facing, angry=False)
    if kind == "tank":   # armure du Tank
        d.rounded_rectangle([P(cx - 62, low_top + 100), P(cx + 62, low_top + 140)], radius=10 * K, fill=(150, 158, 170))
        for i in range(5):
            x = cx - 48 + i * 24
            d.ellipse([P(x - 4, low_top + 116), P(x + 4, low_top + 124)], fill=(220, 224, 232))
    else:                # cape étoilée du Magicien
        d.polygon([P(cx - 56, low_top + 30), P(cx - 90 - facing * 10, low_bot + 10), P(cx - 40, low_bot - 30)], fill=(110, 60, 180))
        d.polygon([P(cx + 56, low_top + 30), P(cx + 90 - facing * 10, low_bot + 10), P(cx + 40, low_bot - 30)], fill=(110, 60, 180))
        for (sx, sy) in ((cx - 70, low_bot - 30), (cx + 72, low_bot - 10)):
            star(sx, sy, 10, (255, 225, 120))

    # bras qui tiennent les pieds de celle du dessus
    top_bot = low_top - 6
    limb((cx - 56, low_top + 60), (cx - 34, top_bot - 6), dark, 12)
    limb((cx + 56, low_top + 60), (cx + 34, top_bot - 6), dark, 12)

    # --- bougie du dessus (combattant) ---
    top_top = top_bot - 150
    # jambes posées sur les épaules
    limb((cx - 20, top_bot - 10), (cx - 34, top_bot + 2), dark, 12)
    limb((cx + 20, top_bot - 10), (cx + 34, top_bot + 2), dark, 12)
    hand((cx - 34, top_bot - 4), dark, 12)
    hand((cx + 34, top_bot - 4), dark, 12)
    wax_body(cx, top_top, top_bot - 8, 92, wax_top, team, 2)
    eyes(cx, top_top + 52, facing, angry=True)
    # mèche + flamme
    d.line([P(cx, top_top - 12), P(cx, top_top + 4)], fill=(40, 30, 26), width=4 * K)

    if kind == "tank":
        # Guerrier : cornes + hache levée
        for s in (-1, 1):
            d.polygon([P(cx + s * 40, top_top + 8), P(cx + s * 72, top_top - 34), P(cx + s * 50, top_top + 26)], fill=(240, 232, 210))
        sx, sy = cx + facing * 62, top_top + 70
        limb((cx + facing * 40, top_top + 70), (sx + facing * 20, sy - 50), dark, 12)
        hx, hy = sx + facing * 22, sy - 54
        d.line([P(hx - facing * 10, hy + 60), P(hx + facing * 16, hy - 70)], fill=(120, 82, 50), width=9 * K)
        bx, by = hx + facing * 16, hy - 62
        d.pieslice([P(bx - 46, by - 40), P(bx + 46, by + 40)], 270 if facing > 0 else 90, 90 if facing > 0 else 270, fill=(200, 205, 215))
        d.pieslice([P(bx - 46, by - 40), P(bx + 46, by + 40)], 270 if facing > 0 else 90, 90 if facing > 0 else 270, outline=(240, 244, 250), width=3 * K)
        hand((hx, hy), dark, 11)
        # arme de l'autre bras
        limb((cx - facing * 40, top_top + 72), (cx - facing * 66, top_top + 104), dark, 12)
        hand((cx - facing * 66, top_top + 104), dark, 11)
        flame(cx, top_top - 6, 64, lean=-facing * 0.2)
    else:
        # Mage : chapeau pointu + boule de feu dans la main
        d.polygon([P(cx - 58, top_top + 10), P(cx + 58, top_top + 10), P(cx + 28, top_top - 2), P(cx - facing * 30, top_top - 120), P(cx - 28, top_top - 2)],
                  fill=(55, 70, 170))
        d.rounded_rectangle([P(cx - 66, top_top + 2), P(cx + 66, top_top + 20)], radius=8 * K, fill=(45, 58, 150))
        star(cx - 4, top_top - 40, 12, (255, 225, 120))
        limb((cx + facing * 40, top_top + 70), (cx + facing * 100, top_top + 40), dark, 12)
        fx, fy = cx + facing * 128, top_top + 32
        flame(fx, fy + 22, 58, inner=(255, 250, 210), outer=(255, 110, 30), lean=facing * 0.3)
        hand((cx + facing * 100, top_top + 40), dark, 11)
        limb((cx - facing * 40, top_top + 72), (cx - facing * 70, top_top + 98), dark, 12)
        hand((cx - facing * 70, top_top + 98), dark, 11)


def star(cx, cy, r, color):
    pts = []
    for k in range(10):
        a = -math.pi / 2 + k * math.pi / 5
        rr = r if k % 2 == 0 else r * 0.45
        pts.append(P(cx + math.cos(a) * rr, cy + math.sin(a) * rr))
    d.polygon(pts, fill=color)


# ---------- Grande bougie centrale ----------
gx, gtop, gbot = 800, 420, floor_y + 80
sh = Image.new("L", (SW, SH), 0)
ImageDraw.Draw(sh).ellipse([P(gx - 150, gbot - 16), P(gx + 150, gbot + 22)], fill=170)
img.paste((0, 0, 0), (0, 0), sh.filter(ImageFilter.GaussianBlur(14 * K)))
d = ImageDraw.Draw(img)
# chandelier
d.polygon([P(gx - 140, gbot), P(gx + 140, gbot), P(gx + 100, gbot - 34), P(gx - 100, gbot - 34)], fill=(150, 110, 55))
d.rectangle([P(gx - 110, gbot - 46), P(gx + 110, gbot - 30)], fill=(190, 145, 70))
wax_body(gx, gtop, gbot - 40, 150, (245, 232, 210), (255, 200, 120), 4)
d.line([P(gx, gtop - 22), P(gx, gtop + 4)], fill=(40, 30, 26), width=6 * K)
# flamme moitié bleue / moitié rouge
big = Image.new("RGBA", (SW, SH), (0, 0, 0, 0))
img_rgba = img.convert("RGBA")
d = ImageDraw.Draw(img_rgba)
flame(gx, gtop - 10, 165, inner=(255, 250, 225), outer=(255, 170, 60))
img = img_rgba.convert("RGB")
d = ImageDraw.Draw(img)
# halo bicolore sur la flamme
tint = Image.new("RGB", (SW, SH), (0, 0, 0))
ImageDraw.Draw(tint).ellipse([P(gx - 150, gtop - 230), P(gx - 10, gtop - 20)], fill=tuple(int(v * 0.35) for v in BLUE))
ImageDraw.Draw(tint).ellipse([P(gx + 10, gtop - 230), P(gx + 150, gtop - 20)], fill=tuple(int(v * 0.35) for v in RED))
img = ImageChops.add(img, tint.filter(ImageFilter.GaussianBlur(30 * K)))
d = ImageDraw.Draw(img)

# ---------- Les deux équipes ----------
stack(370, 1, BLUE, (205, 220, 250), (225, 235, 255), "mage")
stack(1230, -1, RED, (250, 210, 200), (255, 228, 218), "tank")

# ---------- Braises ----------
emb = Image.new("RGB", (SW, SH), (0, 0, 0))
ed = ImageDraw.Draw(emb)
for _ in range(140):
    x, y = random.uniform(0, 1600), random.uniform(80, 700)
    r = random.uniform(1.5, 4.5)
    c = random.choice([(255, 180, 80), (255, 120, 60), (255, 220, 150)])
    ed.ellipse([P(x - r, y - r), P(x + r, y + r)], fill=c)
img = ImageChops.add(img, emb.filter(ImageFilter.GaussianBlur(1.2 * K)))
img = ImageChops.add(img, emb.filter(ImageFilter.GaussianBlur(6 * K)))

# vignette
vig = Image.new("L", (SW, SH), 0)
ImageDraw.Draw(vig).ellipse([P(-250, -200), P(1850, 1100)], fill=255)
vig = vig.filter(ImageFilter.GaussianBlur(120 * K))
img = Image.composite(img, Image.new("RGB", (SW, SH), (0, 0, 0)), vig)
d = ImageDraw.Draw(img)


# ---------- Textes ----------
def text_glow(xy, txt, f, fill, glow_col, anchor="mm", stroke=0):
    layer = Image.new("RGB", (SW, SH), (0, 0, 0))
    ImageDraw.Draw(layer).text(P(*xy), txt, font=f, fill=glow_col, anchor=anchor, stroke_width=stroke * K + 6 * K, stroke_fill=glow_col)
    global img, d
    img = ImageChops.add(img, layer.filter(ImageFilter.GaussianBlur(18 * K)))
    d = ImageDraw.Draw(img)
    d.text(P(*xy), txt, font=f, fill=fill, anchor=anchor, stroke_width=stroke * K, stroke_fill=(30, 10, 10))


text_glow((800, 118), "MELTOUT", font(150), (255, 236, 200), (255, 110, 30), stroke=5)
text_glow((800, 200), "DEUX BOUGIES  ·  QUATRE JOUEURS  ·  UNE SEULE FLAMME", font(34, "Condensed Bold"), (255, 255, 255), (120, 60, 20), stroke=2)

# bandeau bas
d.rounded_rectangle([P(470, 800), P(1130, 860)], radius=30 * K, fill=(18, 12, 20), outline=(255, 170, 70), width=3 * K)
d.text(P(800, 830), "2 VS 2 SUR TABLE COCKTAIL  ·  JOUABLE EN LIGNE", font=font(28, "Condensed Bold"), fill=(255, 210, 150), anchor="mm")
# étiquettes d'équipe
d.text(P(370, 760), "ÉQUIPE BLEUE", font=font(30), fill=BLUE, anchor="mm", stroke_width=3 * K, stroke_fill=(8, 8, 20))
d.text(P(1230, 760), "ÉQUIPE ROUGE", font=font(30), fill=RED, anchor="mm", stroke_width=3 * K, stroke_fill=(20, 8, 8))

out = os.path.join(os.path.dirname(__file__), "..", "Deploy", "cover.png")
img.resize((W, H), Image.LANCZOS).save(out)
print("OK", os.path.abspath(out))
