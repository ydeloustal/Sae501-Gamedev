using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pixel art du HUD (maquette A2) : palette, icônes 12 × 12 dessinées en texte, cadres à coins coupés découpés en 9,
/// flamme animée, halo. Tout est généré par code en filtrage « Point » : 1 pixel d'art = <see cref="P"/> px d'écran
/// (référence 1920 × 1080, l'écran de la borne).
/// </summary>
public static class Pix
{
    public const int P = 3;

    /// <summary>Pixelify Sans (Assets/Resources/Fonts) si présente, sinon la police du reste du HUD.</summary>
    public static Font Font, FontBold;
    public static Sprite White;

    // ---------- Palette (maquette A2) ----------

    public class Pal
    {
        public Color main, light, shade, bg, line, flameMid, flameCore;
        public string hex;
    }

    public static Color Hex(string h)
    {
        ColorUtility.TryParseHtmlString("#" + h, out var c);
        return c;
    }

    public static readonly Pal Red = new Pal
    {
        main = Hex("ff5a36"), light = Hex("ff9d80"), shade = Hex("c2452a"), bg = Hex("2b1510"), line = Hex("5e2619"),
        flameMid = Hex("ffa53a"), flameCore = Hex("fff1bf"), hex = "#ff5a36",
    };
    public static readonly Pal Blue = new Pal
    {
        main = Hex("3d9bff"), light = Hex("9ccaff"), shade = Hex("2a6cc0"), bg = Hex("0f1b2b"), line = Hex("1e4170"),
        flameMid = Hex("8fd3ff"), flameCore = Hex("ffffff"), hex = "#3d9bff",
    };
    public static Pal For(Team t) => t.index == 0 ? Blue : Red;

    public static readonly Color
        PanelBg = Hex("12161b"), CardBg = Hex("1a1f26"), CardLine = Hex("2c333d"),
        Ink = Hex("f2ede4"), Dim = Hex("8f98a4"), Mute = Hex("5d6570"), PipOff = Hex("353c46"),
        Gold = Hex("f0b545"), GoldLight = Hex("ffd47a"), GoldShade = Hex("a87822"), GoldBg = Hex("2a2213"), GoldLine = Hex("6e5521"),
        Crit = Hex("ffd34d"), Track = Hex("0c0f13"), CdFill = Hex("5b636e"), Outline = Hex("0a0c0f"),
        Wax = Hex("ece2c8"), WaxLight = Hex("fff7e3"), WaxShade = Hex("c8bb98"), WaxTop = Hex("f7efda"),
        Wick = Hex("3a2a20"), Smoke = Hex("8a8f96"), Tick = Hex("3d434c"),
        Plaque = Hex("5a4632"), PlaqueLine = Hex("3a2c20"), PlaqueLight = Hex("76604a"), Holder = Hex("b3a586"), HolderTop = Hex("ddd0b2");

    static readonly Color IconLight = Hex("f6f1e7"), IconSilver = Hex("b9bfc8"), IconGrey = Hex("7b838e"),
        IconCream = Hex("ffe8b0"), IconOrange = Hex("ff8a3d"), IconRed = Hex("e8452c"),
        IconWood = Hex("8a5a34"), IconWoodDark = Hex("5a3820"), IconInk = Hex("1c140a"), IconSky = Hex("9cd3ff");

    // ---------- Initialisation ----------

    static bool ready;
    static readonly Dictionary<string, Sprite> cache = new();

    /// <summary>
    /// À appeler une fois les polices du HUD chargées (GameHUD.Build), à chaque lancement.
    /// Le projet entre en Play sans recharger le domaine : les champs statiques survivent d'une partie à l'autre,
    /// mais les textures créées pendant la précédente sont détruites. On repart donc de zéro si elles ont disparu.
    /// </summary>
    /// <summary>Début de chaque Play (même sans rechargement du domaine) : on oublie les sprites de la partie précédente.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        ready = false;
        White = null;
        cache.Clear();
        pixelated.Clear();
    }

    public static void Init()
    {
        if (ready && White != null) return;
        ready = true;
        cache.Clear();
        pixelated.Clear();
        Font = GameHUD.font;
        FontBold = GameHUD.fontBold;
        UnityEngine.Font.textureRebuilt -= OnFontRebuilt;
        if (Font != null && Font.name.StartsWith("PixelifySans"))
        {
            // Atlas de la police en filtrage Point : lettres nettes, sans flou
            UnityEngine.Font.textureRebuilt += OnFontRebuilt;
            Crisp(Font);
            Crisp(FontBold);
        }
        White = Art("white", new[] { "W" }, _ => Color.white, false);
    }

    static void OnFontRebuilt(UnityEngine.Font f) { if (f == Font || f == FontBold) Crisp(f); }

    // ---------- Pixellisation des formes lisses (Shapes) pour tout le HUD ----------

    static readonly Dictionary<(Sprite, int, int), Sprite> pixelated = new();

    /// <summary>
    /// Version pixel art d'une forme ou d'une icône lisse de <see cref="Shapes"/>, à la taille où elle s'affiche :
    /// 1 texel = P px, bords nets (et halos en paliers). Les sprites déjà en pixel art sont rendus tels quels.
    /// </summary>
    public static Sprite Pixelate(Sprite s, Vector2 size)
    {
        if (s == null || s.texture == null || s.texture.filterMode == FilterMode.Point || !s.texture.isReadable) return s;
        if (s == Shapes.Square) return White != null ? White : s;
        int w = Mathf.Clamp(Mathf.RoundToInt(size.x / P), 2, 160), h = Mathf.Clamp(Mathf.RoundToInt(size.y / P), 2, 160);
        // petite icône : au moins 12 pixels d'art de côté (pixels de 2 px) pour rester lisible
        if (s.name.StartsWith("icon_") && Mathf.Max(w, h) < 12)
        {
            w = Mathf.Clamp(Mathf.RoundToInt(size.x / 2f), 2, 12);
            h = Mathf.Clamp(Mathf.RoundToInt(size.y / 2f), 2, 12);
        }
        var key = (s, w, h);
        if (pixelated.TryGetValue(key, out var done) && done != null) return done;
        bool soft = s == Shapes.Glow || s == Shapes.Halo || s == Shapes.Vignette;
        var tex = s.texture;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            // couverture moyenne du pixel d'art (3 × 3 échantillons) : les traits fins (anneaux) ne disparaissent pas
            float a = 0f;
            for (int sy = 0; sy < 3; sy++)
            for (int sx = 0; sx < 3; sx++)
                a += tex.GetPixelBilinear((x + (sx + 0.5f) / 3f) / w, (y + (sy + 0.5f) / 3f) / h).a;
            a /= 9f;
            a = soft ? Mathf.Floor(a * 4f + 0.3f) / 4f : a >= 0.34f ? 1f : 0f;
            px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
        }
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = s.name + "_px", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(px);
        t.Apply(false, true);
        done = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        done.name = t.name;
        pixelated[key] = done;
        return done;
    }

    /// <summary>Rectangle plein aux coins coupés en escalier : remplace les coins arrondis dans tout le HUD.</summary>
    public static Sprite Rounded(float radius) => Frame(Color.white, Color.white, radius >= 11f ? 2 : 1);

    static void Crisp(Font f)
    {
        if (f != null && f.material != null && f.material.mainTexture != null)
            f.material.mainTexture.filterMode = FilterMode.Point;
    }

    // ---------- Génération des textures ----------

    /// <summary>Sprite depuis un dessin en texte (lignes du haut vers le bas, '.' = transparent).
    /// <paramref name="outline"/> ajoute un contour sombre d'un pixel autour du dessin.</summary>
    public static Sprite Art(string key, string[] rows, Func<char, Color?> color, bool outline, Vector4 border = default)
    {
        if (cache.TryGetValue(key, out var cached) && cached != null) return cached;
        int h = rows.Length, w = 0;
        foreach (var r in rows) w = Mathf.Max(w, r.Length);
        int o = outline ? 1 : 0, tw = w + 2 * o, th = h + 2 * o;
        var px = new Color32[tw * th];
        var solid = new bool[tw * th];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < rows[y].Length; x++)
        {
            char ch = rows[y][x];
            if (ch == '.' || ch == ' ') continue;
            var c = color(ch);
            if (c == null) continue;
            int i = (th - 1 - (y + o)) * tw + x + o;
            px[i] = c.Value;
            solid[i] = c.Value.a > 0f;
        }
        if (outline)
        {
            Color32 oc = Outline;
            for (int y = 0; y < th; y++)
            for (int x = 0; x < tw; x++)
            {
                int i = y * tw + x;
                if (solid[i]) continue;
                bool edge = (x > 0 && solid[i - 1]) || (x < tw - 1 && solid[i + 1]) ||
                            (y > 0 && solid[i - tw]) || (y < th - 1 && solid[i + tw]);
                if (edge) px[i] = oc;
            }
        }
        return Finish(key, tw, th, px, border);
    }

    /// <summary>Sprite dessiné pixel par pixel : <paramref name="f"/>(x, y) avec y compté depuis le haut (mis en cache par clé).</summary>
    public static Sprite Make(string key, int w, int h, Func<int, int, Color32> f)
    {
        if (cache.TryGetValue(key, out var cached) && cached != null) return cached;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            px[(h - 1 - y) * w + x] = f(x, y);
        return Finish(key, w, h, px, default);
    }

    static Sprite Finish(string key, int w, int h, Color32[] px, Vector4 border)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = key, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
        };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        s.name = key;
        cache[key] = s;
        return s;
    }

    /// <summary>Cadre à coins coupés (marche d'escalier de <paramref name="chamfer"/> pixels), découpé en 9.</summary>
    public static Sprite Frame(Color line, Color fill, int chamfer)
    {
        string key = $"frame:{ColorUtility.ToHtmlStringRGBA(line)}:{ColorUtility.ToHtmlStringRGBA(fill)}:{chamfer}";
        if (cache.TryGetValue(key, out var cached) && cached != null) return cached;
        int n = 2 * (chamfer + 1) + 1;
        var rows = new string[n];
        for (int y = 0; y < n; y++)
        {
            var row = new char[n];
            for (int x = 0; x < n; x++)
            {
                int dx = Mathf.Min(x, n - 1 - x), dy = Mathf.Min(y, n - 1 - y);
                row[x] = dx + dy < chamfer ? '.' : dx + dy == chamfer || dx == 0 || dy == 0 ? 'F' : 'B';
            }
            rows[y] = new string(row);
        }
        int b = chamfer + 1;
        return Art(key, rows, ch => ch == 'F' ? line : fill, false, new Vector4(b, b, b, b));
    }

    /// <summary>Halo de la flamme : disques concentriques en paliers (pas de dégradé lisse).</summary>
    public static Sprite Halo(Pal t)
    {
        string key = "halo:" + t.hex;
        if (cache.TryGetValue(key, out var cached) && cached != null) return cached;
        const int n = 27;
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float d = Mathf.Sqrt((x - 13) * (x - 13) + (y - 13) * (y - 13));
            float a = d <= 5.5f ? 0.26f : d <= 9f ? 0.15f : d <= 13f ? 0.07f : 0f;
            px[y * n + x] = new Color(t.main.r, t.main.g, t.main.b, a);
        }
        return Finish(key, n, n, px, default);
    }

    // ---------- Flamme ----------

    static readonly string[][] FlameBig =
    {
        new[] { "...T...", "...T...", "..TTT..", "..TOT..", ".TTOTT.", ".TOOOT.", "TTOCOTT", "TOCCCOT", ".TOCOT.", "..TTT.." },
        new[] { "..T....", "..TT...", "..TTT..", ".TTOT..", ".TOOTT.", ".TOOOT.", "TTOCOTT", "TOCCCOT", ".TOCOT.", "..TTT.." },
        new[] { "....T..", "...TT..", "..TTT..", "..TOTT.", ".TTOOT.", ".TOOOT.", "TTOCOTT", "TOCCCOT", ".TOCOT.", "..TTT.." },
    };
    static readonly string[][] FlameSmall =
    {
        new[] { "..T..", "..T..", ".TOT.", ".TOT.", "TOCOT", ".TTT." },
        new[] { ".T...", ".TT..", ".TOT.", ".TOT.", "TOCOT", ".TTT." },
        new[] { "...T.", "..TT.", ".TOT.", ".TOT.", "TOCOT", ".TTT." },
    };

    public static Sprite Flame(Pal t, int frame, bool small)
    {
        var rows = (small ? FlameSmall : FlameBig)[frame % 3];
        return Art($"flame:{t.hex}:{frame % 3}:{small}", rows,
            ch => ch == 'T' ? t.main : ch == 'O' ? t.flameMid : ch == 'C' ? t.flameCore : (Color?)null, false);
    }

    // ---------- Icônes 12 × 12 ----------
    // T / t : couleur claire / ombre de l'équipe (blanc quand la touche est appuyée), W L G : blanc, argent, gris,
    // Y y : or, C : crème, O : orange, R : rouge, n N : bois, K : encre, b : bleu ciel.

    static readonly string[] TurnLeft =
    {
        "....T.......",
        "...TT.......",
        "..TTTTTTTT..",
        ".TTTTTTTTTt.",
        "..TTTTTTTTt.",
        "...TT..TTTt.",
        "....T..TTTt.",
        ".......TTTt.",
        ".......TTTt.",
        ".......TTTt.",
        ".......tttt.",
        "............",
    };

    static string[] Mirror(string[] rows)
    {
        var m = new string[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            var a = rows[i].ToCharArray();
            Array.Reverse(a);
            m[i] = new string(a);
        }
        return m;
    }

    static readonly Dictionary<string, string[]> Icons = new()
    {
        ["turnL"] = TurnLeft,
        ["turnR"] = Mirror(TurnLeft),
        ["up"] = new[]
        {
            ".....TT.....",
            "....TTTT....",
            "...TTTTTT...",
            "..TTTTTTTT..",
            ".TTTTTTTTTT.",
            "....TTTt....",
            "....TTTt....",
            "....TTTt....",
            "....TTTt....",
            "....TTTt....",
            "....tttt....",
            "............",
        },
        ["move"] = new[]
        {
            ".....TT.....",
            "....TTTT....",
            "...TTTTTT...",
            "..T..TT..T..",
            ".TT..TT..TT.",
            "TTTTTTTTTTTT",
            "TTTTTTTTTTTT",
            ".TT..TT..TT.",
            "..T..TT..T..",
            "...TTTTTT...",
            "....TTTT....",
            ".....TT.....",
        },
        ["sword"] = new[]
        {
            "..........TT",
            ".........TTT",
            "........TTt.",
            ".......TTt..",
            "......TTt...",
            "..Y..TTt....",
            "...YTTt.....",
            "....Yt......",
            "...n.Y......",
            "..n...Y.....",
            ".n..........",
            "Y...........",
        },
        ["kick"] = new[]
        {
            "...TTTT.....",
            "...TTTt.....",
            "...TTTt.....",
            "...TTTt.....",
            "...TTTt.....",
            "...TTTt.....",
            "..TTTTTt....",
            ".TTTTTTTTT..",
            ".TTTTTTTTTT.",
            ".TTTTTTTTTT.",
            ".tttttttttt.",
            "............",
        },
        ["shield"] = new[]
        {
            ".YYYYYYYYYY.",
            ".YYYYCCYYYy.",
            ".YYYYCCYYYy.",
            ".YCCCCCCCCy.",
            ".YCCCCCCCCy.",
            ".YYYYCCYYYy.",
            ".YYYYCCYYYy.",
            "..YYYCCYYy..",
            "..YYYYYYYy..",
            "...YYYYyy...",
            "....YYyy....",
            ".....yy.....",
        },
        ["axe"] = new[]
        {
            "..LWW.nn....",
            ".LWWWWnn....",
            "LWWWWWnN....",
            "LWWWWWnN....",
            ".LWWWWnN....",
            "..LWW.nN....",
            "......nN....",
            "......nN....",
            "......nN....",
            "......nN....",
            "......nN....",
            "......NN....",
        },
        ["rage"] = new[]
        {
            "Y..........Y",
            "YY........YY",
            "YYY......YYY",
            "YYYYYYYYYYYY",
            "YKKYYYYYYKKY",
            "YYKKYYYYKKYY",
            "YYYYYYYYYYYY",
            "YYKYYYYYYKYY",
            "YYYKKKKKKYYY",
            ".YYYYYYYYYY.",
            "..yyyyyyyy..",
            "............",
        },
        ["wind"] = new[]
        {
            "............",
            "WWWWWWWWL...",
            ".........L..",
            "..WWWWWWWWL.",
            "...........L",
            "............",
            "WWWWWWWWWL..",
            "..........L.",
            "......L...L.",
            ".......LLL..",
            "............",
            "............",
        },
        ["gust"] = new[]
        {
            ".WWW...WWW..",
            "............",
            "....TTTt....",
            "....TTTt....",
            "....TTTt....",
            "....TTTt....",
            ".TTTTTTTTTt.",
            "..TTTTTTTt..",
            "...TTTTTt...",
            "....TTTt....",
            ".....Tt.....",
            "............",
        },
        ["fireball"] = new[]
        {
            "......OOOO..",
            ".....OYYYYO.",
            "....OYYCCYYO",
            "...OOYCCCCYO",
            "..ROOYYCCYYO",
            ".RROOOYYYYO.",
            ".RRROOOOOO..",
            "RRRRROOO....",
            "RRRR........",
            "RRR.........",
            "RR..........",
            "R...........",
        },
        ["bolt"] = new[]
        {
            "......YYYY..",
            ".....YYYy...",
            "....YYYy....",
            "...YYYy.....",
            "..YYYYYYYY..",
            ".....YYYy...",
            "....YYYy....",
            "...YYYy.....",
            "..YYy.......",
            ".YYy........",
            "Yy..........",
            "............",
        },
        ["parry"] = new[]
        {
            "W..........W",
            "LW........WL",
            ".LW......WL.",
            "..LW....WL..",
            "...LW..WL...",
            "....LWWL....",
            "....YLLY....",
            "...Y.YY.Y...",
            "..n.Y..Y.n..",
            ".n........n.",
            "n..........n",
            "............",
        },
        ["dagger"] = new[]
        {
            ".....W......",
            "....WWL.....",
            "....WWL.....",
            "....WWL.....",
            "....WWL.....",
            "....WWL.....",
            "....WWL.....",
            "..YYYYYYY...",
            ".....nN.....",
            ".....nN.....",
            ".....nN.....",
            "....YYYY....",
        },
        ["mark"] = new[]
        {
            "....YYYY....",
            "..YY....YY..",
            ".Y........Y.",
            ".Y..YYYY..Y.",
            "Y..Y....Y..Y",
            "Y..Y.RR.Y..Y",
            "Y..Y.RR.Y..Y",
            "Y..Y....Y..Y",
            ".Y..YYYY..Y.",
            ".Y........Y.",
            "..YY....YY..",
            "....YYYY....",
        },
        ["dash"] = new[]
        {
            "............",
            "YY....YY....",
            "YYy...YYy...",
            ".YYy...YYy..",
            "..YYy...YYy.",
            "...YYy...YYy",
            "...YYy...YYy",
            "..YYy...YYy.",
            ".YYy...YYy..",
            "YYy...YYy...",
            "YY....YY....",
            "............",
        },
        ["teleport"] = new[]
        {
            ".....YY.....",
            ".....YY.....",
            "....YYYY....",
            "....YCCY....",
            "..YYCCCCYY..",
            "YYYCCCCCCYYY",
            "YYYCCCCCCYYY",
            "..YYCCCCYY..",
            "....YCCY....",
            "....YYYY....",
            ".....YY.....",
            ".....YY.....",
        },
        ["mask"] = new[]
        {
            "............",
            "............",
            "............",
            ".YYYYYYYYYY.",
            "YYYYYYYYYYYY",
            "YYKKKYYKKKYY",
            "YYKKKYYKKKYY",
            "YYYYYyyYYYYY",
            ".YYYy..yYYY.",
            "..yy....yy..",
            "............",
            "............",
        },
    };

    /// <summary>Icône 12 × 12 (+ contour) aux couleurs de l'équipe ; <paramref name="active"/> : version claire (touche appuyée).</summary>
    public static Sprite Icon(string name, Pal t, bool active)
    {
        if (!Icons.TryGetValue(name, out var rows)) rows = new[] { "W" };
        return Art($"icon:{name}:{t.hex}:{active}", rows, ch => ch switch
        {
            'T' => active ? Ink : t.light,
            't' => active ? IconSilver : t.shade,
            'W' => IconLight,
            'L' => IconSilver,
            'G' => IconGrey,
            'Y' => Gold,
            'y' => GoldShade,
            'C' => IconCream,
            'O' => IconOrange,
            'R' => IconRed,
            'n' => IconWood,
            'N' => IconWoodDark,
            'K' => IconInk,
            'b' => IconSky,
            _ => null,
        }, true);
    }

    // ---------- Construction uGUI en pixels d'art ----------
    // Coordonnées depuis le coin haut-gauche du parent, en pixels d'art (×P à l'écran) : tout tombe sur des pixels entiers.

    public static RectTransform Box(Transform parent, string name, int x, int y, int w, int h)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        Place(rt, x, y, w, h);
        return rt;
    }

    public static void Place(RectTransform rt, int x, int y, int w, int h)
    {
        rt.anchoredPosition = new Vector2(x * P, -y * P);
        rt.sizeDelta = new Vector2(Mathf.Max(0, w) * P, Mathf.Max(0, h) * P);
    }

    public static void Place(Graphic g, int x, int y, int w, int h) => Place(g.rectTransform, x, y, w, h);

    public static Image Solid(Transform parent, string name, int x, int y, int w, int h, Color c)
    {
        var img = Box(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
        img.sprite = White;
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>Cadre découpé en 9 : les bords gardent leur épaisseur en pixels d'art, quelle que soit la taille.</summary>
    public static Image Sliced(Transform parent, string name, int x, int y, int w, int h, Sprite sprite)
    {
        var img = Solid(parent, name, x, y, w, h, Color.white);
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f / P;
        return img;
    }

    /// <summary>Image à sa taille native (chaque texel = P × P px).</summary>
    public static Image Pic(Transform parent, string name, int x, int y, Sprite sprite)
    {
        var img = Solid(parent, name, x, y, 1, 1, Color.white);
        SetPic(img, sprite);
        return img;
    }

    public static void SetPic(Image img, Sprite sprite)
    {
        if (img.sprite == sprite) return;
        img.sprite = sprite;
        img.rectTransform.sizeDelta = sprite.rect.size * P;
    }

    public static Text Label(Transform parent, int x, int y, int w, int h, int size, Color color, bool bold = false,
        TextAnchor anchor = TextAnchor.UpperLeft, bool wrap = false)
    {
        var t = Box(parent, "Text", x, y, w, h).gameObject.AddComponent<Text>();
        t.font = bold ? FontBold : Font;
        t.fontSize = size;
        t.color = color;
        t.alignment = anchor;
        t.supportRichText = true;
        t.lineSpacing = 0.9f;
        t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    /// <summary>Réduit la taille du texte s'il ne tient pas dans sa boîte (sans descendre sous <paramref name="min"/>).</summary>
    public static Text Fit(Text t, int min)
    {
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true;
        t.resizeTextMaxSize = t.fontSize;
        t.resizeTextMinSize = min;
        return t;
    }
}
