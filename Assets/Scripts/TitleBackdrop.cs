using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Décor des écrans hors partie (proposition B3, « arène circulaire »), tout en pixel art dessiné par le code :
/// dalles en cercles autour du centre, rayons dorés vers les 4 places, braises qui montent.
/// Écran titre : bougie vue de dessus au centre et, face à chaque joueur, le logo MELTOUT en cire fondue
/// (ses deux T sont des bougies, flamme rouge et flamme bleue) avec « Appuyez sur un bouton ».
/// Grille de 640 × 360 pixels d'art (1920 × 1080 px), origine en haut à gauche.
/// </summary>
public class TitleBackdrop
{
    const int P = Pix.P, W = 640, H = 360, CX = 320, CY = 180;
    /// <summary>Taille d'une case des lettres du logo et épaisseur de son contour (pixels d'art).</summary>
    const int S = 6, O = 2;
    /// <summary>Centre du logo et de l'invitation, depuis le centre de l'écran : places du bas et du haut, puis des côtés.</summary>
    const int LogoNear = 124, PromptNear = 88, LogoFar = 248, PromptFar = 208;

    public readonly RectTransform root;
    readonly GameObject titleLayer;
    readonly Image floor, centerHalo, centerFlame;
    readonly Sprite[] floors = new Sprite[2], topFlames = new Sprite[3];
    readonly GameObject[] prompts = new GameObject[4];

    class Flame { public Image img, halo; public Pix.Pal pal; public float phase; public int scale; }
    readonly List<Flame> flames = new();

    struct Ember { public Image img; public float x, y, speed; }
    readonly Ember[] embers = new Ember[40];

    static readonly Color Mortar = Pix.Hex("0b0d10"), Ring = Pix.Hex("101216");
    static readonly Color[] ToneA = { Pix.Hex("171a1f"), Pix.Hex("1a1d23") }, ToneB = { Pix.Hex("1c1f25"), Pix.Hex("20232a") };

    static readonly string[][] Letters =
    {
        new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" }, // M
        new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" }, // E
        new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" }, // L
        new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" }, // T
        new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" }, // O
        new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" }, // U
        new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" }, // T
    };

    public TitleBackdrop(Transform canvas)
    {
        root = UI.Rect(canvas, "Backdrop", Vector2.zero, new Vector2(W * P, H * P));
        var t = root.transform;

        floors[0] = FloorSprite(0);
        floors[1] = FloorSprite(1);
        floor = Pix.Pic(t, "Floor", 0, 0, floors[0]);

        for (int i = 0; i < embers.Length; i++)
        {
            var pal = Hash(i, 4) < 0.5f ? Pix.Red : Pix.Blue;
            embers[i] = new Ember { img = Pix.Solid(t, "Ember", 0, 0, 2, 2, pal.flameMid), x = Hash(i, 1) * W, y = Hash(i, 2) * H, speed = 0.3f + Hash(i, 3) * 0.7f };
        }

        // ----- Écran titre -----
        titleLayer = Pix.Box(t, "Title", 0, 0, W, H).gameObject;
        var tl = titleLayer.transform;
        centerHalo = Pix.Pic(tl, "CenterHalo", CX - 40, CY - 40, HaloSprite(40, Pix.Hex("ffa53a")));
        Pix.Pic(tl, "CenterCandle", CX - 44, CY - 44, TopCandleSprite(44));
        for (int f = 0; f < 3; f++) topFlames[f] = TopFlameSprite(f);
        centerFlame = Pix.Pic(tl, "CenterFlame", CX - 7, CY - 7, topFlames[0]);

        // Un logo et une invitation par place, tournés vers le joueur (bas, haut, gauche, droite)
        float[] rotation = { 0f, 180f, -90f, 90f };
        for (int seat = 0; seat < 4; seat++)
        {
            var pal = seat < 2 ? Pix.Red : Pix.Blue;
            bool near = seat < 2;
            var side = Pix.Box(tl, "Seat" + (seat + 1), CX, CY, 0, 0);
            side.localRotation = Quaternion.Euler(0, 0, rotation[seat]);
            AddLogo(side, 0, near ? LogoNear : LogoFar);
            var tab = Pix.Sliced(side, "Prompt", -66, (near ? PromptNear : PromptFar) - 8, 132, 16, Pix.Frame(pal.main, Pix.PanelBg, 1));
            var label = Pix.Label(tab.transform, 0, 0, 132, 16, 26, Pix.Ink, true, TextAnchor.MiddleCenter);
            label.text = "APPUYEZ SUR UN BOUTON";
            UI.Drop(label, Color.black);
            prompts[seat] = tab.gameObject;
        }
    }

    /// <param name="title">Écran titre (logos, bougie) ; sinon seulement le sol et les braises, sous les menus.</param>
    public void Update(bool show, bool title)
    {
        root.gameObject.SetActive(show);
        if (!show) return;
        titleLayer.SetActive(title);
        float time = Time.time;
        floor.sprite = floors[Mathf.FloorToInt(time * 3f) % 2];

        for (int i = 0; i < embers.Length; i++)
        {
            ref var e = ref embers[i];
            float y = Mathf.Repeat(e.y - time * 28f * e.speed, H);
            float x = e.x + Mathf.Sin(time + e.y) * 6f;
            e.img.rectTransform.anchoredPosition = new Vector2(Mathf.Round(x) * P, -Mathf.Round(y) * P);
        }

        foreach (var f in flames)
        {
            if (!f.img.gameObject.activeInHierarchy) continue;
            int frame = Mathf.FloorToInt(time * 8f + f.phase) % 3;
            f.img.sprite = Pix.Flame(f.pal, frame, false);
            f.halo.color = new Color(1f, 1f, 1f, Mathf.FloorToInt(time * 4f + f.phase) % 2 == 0 ? 1f : 0.8f);
        }

        if (title)
        {
            centerFlame.sprite = topFlames[Mathf.FloorToInt(time * 8f) % 3];
            centerHalo.color = new Color(1f, 1f, 1f, Mathf.FloorToInt(time * 4f) % 2 == 0 ? 1f : 0.75f);
            bool on = Mathf.Repeat(time, 1.2f) < 0.8f;
            foreach (var p in prompts) p.SetActive(on);
        }
    }

    // ---------- Logo et bougies (aussi utilisés par le centre des menus) ----------

    /// <summary>Logo MELTOUT centré sur (cx, cy), en pixels d'art depuis le coin haut gauche de <paramref name="parent"/>.</summary>
    public void AddLogo(Transform parent, int cx, int cy)
    {
        var logo = LogoSprite();
        int x0 = cx - (41 * S) / 2 - O, y0 = cy - (7 * S) / 2 - O;
        Pix.Pic(parent, "Logo", x0, y0, logo);
        // Les deux T sont des bougies : mèche et flamme au-dessus de leur barre (rouge puis bleue)
        int top = y0 + O;
        int[] letter = { 3, 6 };
        for (int k = 0; k < 2; k++)
        {
            int fx = x0 + O + letter[k] * 6 * S + 2 * S + S / 2;
            AddFlame(parent, fx, top - 5, k == 0 ? Pix.Red : Pix.Blue, 2, k * 1.3f);
            Pix.Solid(parent, "Wick", fx - 1, top - 6, 2, 6, Pix.Wick);
        }
    }

    /// <summary>Bougie vue de face : pied, cire et bande de couleur, flamme animée. <paramref name="baseY"/> = bas de la cire.</summary>
    public void AddCandle(Transform parent, int cx, int baseY, int h, Pix.Pal pal)
    {
        AddFlame(parent, cx, baseY - h - 3, pal, 2, cx * 0.1f, 3);
        Pix.Solid(parent, "Holder", cx - 12, baseY, 26, 4, Pix.Holder);
        Pix.Solid(parent, "HolderTop", cx - 12, baseY, 26, 2, Pix.HolderTop);
        Pix.Solid(parent, "Wax", cx - 10, baseY - h, 22, h, Pix.Wax);
        Pix.Solid(parent, "WaxLight", cx - 8, baseY - h + 2, 4, h - 2, Pix.WaxLight);
        Pix.Solid(parent, "WaxShade", cx + 6, baseY - h + 2, 4, h - 2, Pix.WaxShade);
        Pix.Solid(parent, "WaxTop", cx - 10, baseY - h, 22, 2, Pix.WaxTop);
        Pix.Solid(parent, "Band", cx - 10, baseY - h + 10, 22, 4, pal.main);
        Pix.Solid(parent, "Drip", cx + 8, baseY - h + 2, 2, 10, Pix.Wax);
        Pix.Solid(parent, "Wick", cx - 1, baseY - h - 4, 2, 4, Pix.Wick);
    }

    /// <summary>Flamme (bas en <paramref name="bottom"/>) agrandie <paramref name="scale"/> fois, avec son halo en paliers.</summary>
    void AddFlame(Transform parent, int cx, int bottom, Pix.Pal pal, int scale, float phase, int haloScale = 2)
    {
        int hs = 27 * haloScale;
        var halo = Pix.Solid(parent, "Halo", cx - hs / 2, bottom - 5 * scale - hs / 2, hs, hs, Color.white);
        halo.sprite = Pix.Halo(pal);
        var img = Pix.Solid(parent, "Flame", cx - 7 * scale / 2, bottom - 10 * scale, 7 * scale, 10 * scale, Color.white);
        img.sprite = Pix.Flame(pal, 0, false);
        flames.Add(new Flame { img = img, halo = halo, pal = pal, phase = phase, scale = scale });
    }

    // ---------- Textures ----------

    static float Hash(int x, int y)
    {
        unchecked
        {
            uint n = (uint)(x * 374761393 + y * 668265263);
            n = (n ^ (n >> 13)) * 1274126177u;
            return (n ^ (n >> 16)) / 4294967295f;
        }
    }

    static Color32 Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

    /// <summary>Sol : dalles décalées, teintes en anneaux, joints circulaires, rayons dorés (2 temps pour l'animation), vignette en paliers.</summary>
    static Sprite FloorSprite(int pulse)
    {
        var grid = new Color[W * H];
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            int row = y / 24, o = row % 2 == 1 ? 16 : 0;
            int lx = x + 32 - o, col = lx / 32, mx = lx % 32, my = y % 24;
            Color c;
            if (mx >= 30 || my >= 22) c = Mortar;
            else
            {
                float tx = col * 32 - 32 + o + 16, ty = row * 24 + 12;
                float d = Mathf.Sqrt((tx - CX) * (tx - CX) + (ty - CY) * 1.2f * ((ty - CY) * 1.2f));
                bool v = Hash(col * 32 + o, row) < 0.5f;
                c = Mathf.FloorToInt(d / 28f) % 2 == 1 ? ToneA[v ? 0 : 1] : ToneB[v ? 0 : 1];
                float dp = Mathf.Sqrt((x / 2 * 2 - CX) * (x / 2 * 2 - CX) + (y / 2 * 2 - CY) * (y / 2 * 2 - CY));
                if (dp < 240f && Mathf.Abs(dp % 44f - 22f) < 1.6f) c = Ring;
            }
            grid[y * W + x] = c;
        }

        // Rayons pointillés vers les 4 places (plus longs vers les côtés, l'écran est plus large que haut)
        int[,] dirs = { { 0, 1 }, { 0, -1 }, { 1, 0 }, { -1, 0 } };
        for (int k = 0; k < 4; k++)
        {
            int dx = dirs[k, 0], dy = dirs[k, 1], len = dx == 0 ? 144 : 300;
            for (int r = 60; r < len; r += 6)
            {
                var col = ((r / 6) + pulse) % 4 < 2 ? Pix.Gold : Pix.GoldShade;
                int x0 = CX + dx * r - (dx < 0 ? 3 : 0) - (dx == 0 ? 1 : 0), y0 = CY + dy * r - (dy < 0 ? 3 : 0) - (dy == 0 ? 1 : 0);
                for (int yy = 0; yy < 4; yy++)
                for (int xx = 0; xx < 4; xx++)
                    grid[(y0 + yy) * W + x0 + xx] = col;
            }
        }

        return Pix.Make("titlefloor:" + pulse, W, H, (x, y) =>
        {
            int e = Mathf.Min(Mathf.Min(x, y), Mathf.Min(W - 1 - x, H - 1 - y));
            float k = e < 12 ? 0.3f : e < 24 ? 0.6f : e < 40 ? 0.85f : 1f;
            return Mul(grid[y * W + x], k);
        });
    }

    /// <summary>Bougie vue de dessus : cire, bord doré, creux fondu autour de la mèche.</summary>
    static Sprite TopCandleSprite(int r)
    {
        int n = 2 * r + 1;
        Color wickCol = Pix.Wick, pool = Pix.Hex("e3d6b4");
        return Pix.Make("topcandle:" + r, n, n, (x, y) =>
        {
            float dx = x - r, dy = y - r, d = Mathf.Sqrt(dx * dx + dy * dy);
            if (d > r) return new Color32(0, 0, 0, 0);
            if (Mathf.Abs(dx) <= 1 && Mathf.Abs(dy) <= 1) return wickCol;
            Color c = d > r - 2.4f ? Pix.Outline : d > r - 7f ? Pix.GoldShade : d > r * 0.55f ? (dx + dy < 0 ? Pix.WaxLight : Pix.Wax) : d > r * 0.35f ? Pix.WaxShade : pool;
            return c;
        });
    }

    /// <summary>Flamme vue de dessus (14 × 14) : cœur blanc qui bouge d'un temps à l'autre.</summary>
    static Sprite TopFlameSprite(int frame)
    {
        int shift = (frame - 1) * 2;
        return Pix.Make("topflame:" + frame, 14, 14, (x, y) =>
        {
            int ex = Mathf.Min(x, 13 - x), ey = Mathf.Min(y, 13 - y);
            if (x >= 5 + shift && x < 9 + shift && y >= 5 && y < 9) return Color.white;
            if (ex >= 4 && ey >= 4) return Pix.Red.flameCore;
            if (ex >= 2 && ey >= 2) return Pix.Red.flameMid;
            return Pix.Hex("ff8a3d");
        });
    }

    /// <summary>Halo en 3 paliers de transparence (pas de dégradé lisse).</summary>
    static Sprite HaloSprite(int r, Color c)
    {
        int n = 2 * r + 1;
        return Pix.Make($"titlehalo:{r}:{ColorUtility.ToHtmlStringRGB(c)}", n, n, (x, y) =>
        {
            float d = Mathf.Sqrt((x - r) * (x - r) + (y - r) * (y - r));
            float a = d <= r * 0.38f ? 0.16f : d <= r * 0.66f ? 0.1f : d <= r ? 0.06f : 0f;
            return new Color(c.r, c.g, c.b, a);
        });
    }

    /// <summary>Logo MELTOUT en cire : lettres 5 × 7 cases, reflets, ombres, contour sombre et coulures sous les lettres.</summary>
    static Sprite LogoSprite()
    {
        int w = 41 * S + 2 * O, h = 7 * S + 5 * S + 2 * O;
        var grid = new Color[w * h];
        var solid = new bool[w * h];
        void Fill(int x, int y, int fw, int fh, Color c)
        {
            for (int yy = y; yy < y + fh; yy++)
            for (int xx = x; xx < x + fw; xx++)
                if (xx >= 0 && yy >= 0 && xx < w && yy < h) { grid[yy * w + xx] = c; solid[yy * w + xx] = true; }
        }
        bool Cell(int i, int r, int k) => r >= 0 && r < 7 && k >= 0 && k < 5 && Letters[i][r][k] == '1';

        // Contours, puis coulures (sous la case la plus basse de chaque colonne), puis lettres
        for (int pass = 0; pass < 3; pass++)
        for (int i = 0; i < 7; i++)
        for (int k = 0; k < 5; k++)
        {
            int lowest = -1;
            for (int r = 0; r < 7; r++) if (Cell(i, r, k)) lowest = r;
            for (int r = 0; r < 7; r++)
            {
                if (!Cell(i, r, k)) continue;
                int x = O + i * 6 * S + k * S, y = O + r * S;
                if (pass == 0) Fill(x - O, y - O, S + 2 * O, S + 2 * O, Pix.Outline);
                else if (pass == 1 && r == lowest && Hash(i * 7 + k, 3) > 0.55f)
                {
                    int len = Mathf.RoundToInt(S * (1f + Hash(i * 7 + k, 3) * 2.4f)), dw = S / 2;
                    Fill(x + S / 4 - O, y + S, dw + 2 * O, len + O, Pix.Outline);
                    Fill(x + S / 4, y + S, dw, len, Pix.Wax);
                    Fill(x + S / 4, y + S + len - 2, dw, 2, Pix.WaxShade);
                }
                else if (pass == 2)
                {
                    int e = S / 3;
                    Fill(x, y, S, S, Pix.Wax);
                    if (!Cell(i, r - 1, k)) Fill(x, y, S, e, Pix.WaxLight);
                    if (!Cell(i, r, k + 1)) Fill(x + S - e, y, e, S, Pix.WaxShade);
                }
            }
        }
        return Pix.Make("titlelogo", w, h, (x, y) => solid[y * w + x] ? (Color32)grid[y * w + x] : new Color32(0, 0, 0, 0));
    }
}
