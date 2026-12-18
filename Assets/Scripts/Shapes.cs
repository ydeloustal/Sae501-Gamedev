using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Sprites procéduraux (formes + icônes du HUD) et matériaux URP 2D. Aucun asset requis.</summary>
public static class Shapes
{
    public static Sprite Square, Circle, Ring, ThinRing, DashRing, Triangle, Arc, Glow;
    /// <summary>Halo doux (cœur lumineux + longue traîne) pour le matériau additif ; bord d'écran assombri (vignette).</summary>
    public static Sprite Halo, Vignette;
    /// <summary>Rectangle aux coins arrondis, découpé en 9 (Image.Type.Sliced) : rayon de 24 px UI avec pixelsPerUnitMultiplier = 1.</summary>
    public static Sprite Rounded;
    public const float RoundedRadius = 24f;
    public static Material Lit, Unlit;
    /// <summary>Décor texturé : lumière en paliers tramés comme le concept.</summary>
    public static Material LitBanded;
    /// <summary>Mélange additif : les halos éclaircissent ce qui est dessous (équivalent léger d'un bloom, sans post-traitement).</summary>
    public static Material Additive;
    static readonly Dictionary<string, Sprite> icons = new();

    public static void Init()
    {
        if (Square != null) return;

        Lit = Resources.Load<Material>("SpriteLit");
        Unlit = Resources.Load<Material>("SpriteUnlit");
        if (Lit == null) Lit = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default"));
        if (Unlit == null) Unlit = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
        // Rendu des concepts V2 : sprites éclairés « plats » (personnages, effets) ; le décor texturé utilise la variante en paliers (MapArt)
        var concept = Resources.Load<Shader>("ConceptLit");
        if (concept != null)
        {
            Lit = new Material(concept) { name = "ConceptLitFlat" };
            Lit.SetFloat("_Banded", 0f);
            LitBanded = new Material(concept) { name = "ConceptLitBanded" };
            LitBanded.SetFloat("_Banded", 1f);
        }
        else LitBanded = Lit;
        var add = Resources.Load<Shader>("GlowAdditive");
        Additive = add != null ? new Material(add) { name = "GlowAdditive" } : Unlit;

        Square = Make("square", 8, p => 1f);
        Circle = Make("circle", 64, p => Fill(p.magnitude - 0.97f, 64));
        Ring = Make("ring", 64, p => Fill(Mathf.Abs(p.magnitude - 0.85f) - 0.12f, 64));
        ThinRing = Make("thinring", 128, p => Fill(Mathf.Abs(p.magnitude - 0.93f) - 0.04f, 128));
        DashRing = Make("dashring", 64, p =>
        {
            float a = Mathf.Atan2(p.y, p.x);
            float dash = Mathf.Sin(a * 6f) > 0f ? 1f : 0f;
            return dash * Fill(Mathf.Abs(p.magnitude - 0.85f) - 0.1f, 64);
        });
        Triangle = Make("triangle", 64, p => Fill(Tri(p, new Vector2(0, 0.95f), new Vector2(-0.82f, -0.7f), new Vector2(0.82f, -0.7f)), 64));
        Arc = Make("arc", 64, p => p.y < -0.05f ? 0f : Fill(Mathf.Abs(p.magnitude - 0.85f) - 0.13f, 64));
        Glow = Make("glow", 64, p => { float r = Mathf.Clamp01(1f - p.magnitude); return r * r; });
        Halo = Make("halo", 128, p => HaloAlpha(p.magnitude));
        // vignette du concept : 0,45 × (hypot(1,25·x, y) / 0,8)³ sur le cadre (le sprite couvre deux fois le cadre)
        Vignette = Make("vignette", 128, p => { float r = Mathf.Sqrt(p.x * 1.25f * p.x * 1.25f + p.y * p.y) / 0.8f; return 0.45f * r * r * r; });
        Rounded = MakeRounded();

        BuildIcons();
    }

    /// <summary>Profil du halo : d = distance au centre (1 = bord du sprite).</summary>
    public static float HaloAlpha(float d)
    {
        float r = Mathf.Clamp01(1f - d);
        return r * r * 0.7f + Mathf.Exp(-d * d * 12f) * 0.3f;
    }

    public static Sprite Icon(string name) => icons.TryGetValue(name, out var s) ? s : Square;

    // ---------- Rendu ----------

    public static SpriteRenderer Sprite(Transform parent, string name, Sprite sprite, Color color, int order, bool lit, Vector2 localPos = default, float scale = 1f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        sr.sharedMaterial = lit ? Lit : Unlit;
        return sr;
    }

    /// <summary>Halo additif (lueur autour d'une source de lumière). La couleur et son alpha règlent la force de la lueur.</summary>
    public static SpriteRenderer GlowSprite(Transform parent, string name, Color color, int order, Vector2 localPos = default, float scale = 1f)
    {
        var sr = Sprite(parent, name, Halo, color, order, false, localPos, scale);
        sr.sharedMaterial = Additive;
        return sr;
    }

    // ---------- Génération ----------

    static float Fill(float signedDist, int px) => Mathf.Clamp01(0.5f - signedDist * px * 0.5f);

    static Sprite Make(string name, int px, Func<Vector2, float> alpha)
    {
        var tex = new Texture2D(px, px, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var cols = new Color32[px * px];
        for (int y = 0; y < px; y++)
        for (int x = 0; x < px; x++)
        {
            var p = new Vector2((x + 0.5f) / px * 2f - 1f, (y + 0.5f) / px * 2f - 1f);
            byte a = (byte)(Mathf.Clamp01(alpha(p)) * 255f);
            cols[y * px + x] = new Color32(255, 255, 255, a);
        }
        tex.SetPixels32(cols);
        tex.Apply(false, false);   // reste lisible : Pix.Pixelate en tire la version pixel art du HUD
        var s = UnityEngine.Sprite.Create(tex, new Rect(0, 0, px, px), new Vector2(0.5f, 0.5f), px, 0, SpriteMeshType.FullRect);
        s.name = name;
        return s;
    }

    static Sprite MakeRounded()
    {
        const int px = 64;
        const float r = 24f;
        var tex = new Texture2D(px, px, TextureFormat.RGBA32, false) { name = "rounded", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var cols = new Color32[px * px];
        for (int y = 0; y < px; y++)
        for (int x = 0; x < px; x++)
        {
            // distance au rectangle arrondi (en pixels)
            float qx = Mathf.Max(Mathf.Abs(x + 0.5f - px / 2f) - (px / 2f - r), 0f);
            float qy = Mathf.Max(Mathf.Abs(y + 0.5f - px / 2f) - (px / 2f - r), 0f);
            float d = Mathf.Sqrt(qx * qx + qy * qy) - r;
            cols[y * px + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
        }
        tex.SetPixels32(cols);
        tex.Apply(false, true);
        var s = UnityEngine.Sprite.Create(tex, new Rect(0, 0, px, px), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        s.name = "rounded";
        return s;
    }

    // Distances signées (négatif = dedans), coordonnées [-1, 1]
    static float Seg(Vector2 p, Vector2 a, Vector2 b, float w)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
        return (pa - ba * h).magnitude - w;
    }

    static float Disc(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

    static float Box(Vector2 p, Vector2 c, Vector2 half)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x - c.x) - half.x, Mathf.Abs(p.y - c.y) - half.y);
        return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0);
    }

    static float Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        Vector2 g = (a + b + c) / 3f;
        float d = float.MinValue;
        Vector2[] v = { a, b, c };
        for (int i = 0; i < 3; i++)
        {
            Vector2 e0 = v[i], e1 = v[(i + 1) % 3];
            Vector2 n = new Vector2(e1.y - e0.y, e0.x - e1.x).normalized;
            if (Vector2.Dot(n, g - e0) > 0) n = -n;
            d = Mathf.Max(d, Vector2.Dot(p - e0, n));
        }
        return d;
    }

    static float Arrow(Vector2 p, float angleDeg)
    {
        // flèche pointant vers +x puis tournée
        float a = -angleDeg * Mathf.Deg2Rad;
        Vector2 q = new Vector2(p.x * Mathf.Cos(a) - p.y * Mathf.Sin(a), p.x * Mathf.Sin(a) + p.y * Mathf.Cos(a));
        return Mathf.Min(Seg(q, new Vector2(-0.7f, 0), new Vector2(0.1f, 0), 0.15f),
            Tri(q, new Vector2(0.8f, 0), new Vector2(0.05f, 0.55f), new Vector2(0.05f, -0.55f)));
    }

    static void Add(string name, Func<Vector2, float> sdf) => icons[name] = Make("icon_" + name, 64, p => Fill(sdf(p), 64));

    static void BuildIcons()
    {
        Add("left", p => Arrow(p, 180));
        Add("right", p => Arrow(p, 0));
        Add("up", p => Arrow(p, 90));
        Add("down", p => Arrow(p, -90));
        Add("push", p => Mathf.Min(
            Mathf.Min(Seg(p, new Vector2(-0.6f, 0.05f), new Vector2(0, 0.6f), 0.13f), Seg(p, new Vector2(0, 0.6f), new Vector2(0.6f, 0.05f), 0.13f)),
            Mathf.Min(Seg(p, new Vector2(-0.6f, -0.45f), new Vector2(0, 0.1f), 0.13f), Seg(p, new Vector2(0, 0.1f), new Vector2(0.6f, -0.45f), 0.13f))));
        Add("block", p => Mathf.Min(Box(p, new Vector2(0, 0.3f), new Vector2(0.62f, 0.45f)),
            Tri(p, new Vector2(-0.62f, -0.1f), new Vector2(0.62f, -0.1f), new Vector2(0, -0.88f))));
        Func<Vector2, float> sword = p => Mathf.Min(Mathf.Min(
                Seg(p, new Vector2(-0.35f, -0.35f), new Vector2(0.72f, 0.72f), 0.1f),
                Seg(p, new Vector2(-0.62f, -0.08f), new Vector2(-0.08f, -0.62f), 0.09f)),
            Seg(p, new Vector2(-0.4f, -0.4f), new Vector2(-0.78f, -0.78f), 0.09f));
        Add("strike", sword);
        Add("fight", sword);
        Add("switch", p => Mathf.Min(
            Mathf.Min(Seg(p, new Vector2(-0.75f, 0.38f), new Vector2(0.25f, 0.38f), 0.11f), Tri(p, new Vector2(0.8f, 0.38f), new Vector2(0.2f, 0.75f), new Vector2(0.2f, 0.01f))),
            Mathf.Min(Seg(p, new Vector2(0.75f, -0.38f), new Vector2(-0.25f, -0.38f), 0.11f), Tri(p, new Vector2(-0.8f, -0.38f), new Vector2(-0.2f, -0.01f), new Vector2(-0.2f, -0.75f)))));
        Add("escape", p => Mathf.Min(Disc(p, new Vector2(0, 0.25f), 0.52f), Tri(p, new Vector2(0, -0.9f), new Vector2(-0.45f, 0.0f), new Vector2(0.45f, 0.0f))));
        Add("flame", p => Mathf.Min(Disc(p, new Vector2(0, -0.28f), 0.55f), Tri(p, new Vector2(0, 0.95f), new Vector2(-0.48f, -0.05f), new Vector2(0.48f, -0.05f))));
        Add("light", p =>
        {
            float d = Disc(p, Vector2.zero, 0.36f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                d = Mathf.Min(d, Seg(p, dir * 0.55f, dir * 0.85f, 0.08f));
            }
            return d;
        });
        Add("move", p =>
        {
            // volant : anneau + 3 rayons
            float d = Mathf.Abs(p.magnitude - 0.72f) - 0.12f;
            d = Mathf.Min(d, Disc(p, Vector2.zero, 0.18f));
            for (int i = 0; i < 3; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI * 2f / 3f;
                d = Mathf.Min(d, Seg(p, Vector2.zero, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.7f, 0.08f));
            }
            return d;
        });

        // ----- Classes et capacités -----
        Add("star", p =>
        {
            float a = Mathf.Atan2(p.y, p.x) - Mathf.PI / 2f;
            float k = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(5f * a * 0.5f) * Mathf.Cos(5f * a * 0.5f)), 2f);
            return p.magnitude - (0.38f + 0.55f * k);
        });
        Add("tank", p => Mathf.Min(Mathf.Max(Disc(p, new Vector2(0, -0.25f), 0.78f), -(p.y + 0.25f)),
            Box(p, new Vector2(0, -0.36f), new Vector2(0.92f, 0.11f))));
        Add("mask", p => Mathf.Max(Box(p, new Vector2(0, 0.05f), new Vector2(0.92f, 0.3f)),
            -Mathf.Min(Disc(p, new Vector2(-0.38f, 0.05f), 0.15f), Disc(p, new Vector2(0.38f, 0.05f), 0.15f))));
        Add("axe", p => Mathf.Min(Seg(p, new Vector2(-0.15f, -0.88f), new Vector2(0.05f, 0.85f), 0.08f),
            Mathf.Max(Disc(p, new Vector2(0.25f, 0.45f), 0.48f), 0.08f - p.x)));
        Add("hat", p => Mathf.Min(Tri(p, new Vector2(0.1f, 0.95f), new Vector2(-0.45f, -0.3f), new Vector2(0.45f, -0.3f)),
            Box(p, new Vector2(0, -0.42f), new Vector2(0.88f, 0.12f))));
        Add("dagger", p => Mathf.Min(Mathf.Min(Tri(p, new Vector2(0, 0.95f), new Vector2(-0.17f, -0.15f), new Vector2(0.17f, -0.15f)),
            Seg(p, new Vector2(-0.42f, -0.22f), new Vector2(0.42f, -0.22f), 0.07f)), Seg(p, new Vector2(0, -0.3f), new Vector2(0, -0.82f), 0.1f)));
        Add("kick", p => Mathf.Min(Box(p, new Vector2(-0.2f, 0.22f), new Vector2(0.24f, 0.58f)), Box(p, new Vector2(0.12f, -0.48f), new Vector2(0.56f, 0.2f))));
        Add("fireball", p => Mathf.Min(Disc(p, new Vector2(0.22f, 0.22f), 0.48f),
            Tri(p, new Vector2(-0.88f, -0.88f), new Vector2(-0.05f, 0.45f), new Vector2(0.45f, -0.05f))));
        Add("wind", p => Mathf.Min(Mathf.Min(Seg(p, new Vector2(-0.8f, 0.45f), new Vector2(0.5f, 0.45f), 0.09f),
            Seg(p, new Vector2(-0.5f, 0f), new Vector2(0.8f, 0f), 0.09f)), Seg(p, new Vector2(-0.8f, -0.45f), new Vector2(0.35f, -0.45f), 0.09f)));
        Add("gust", p => Mathf.Min(Arrow(new Vector2(p.x, p.y + 0.15f), -90), Seg(p, new Vector2(-0.6f, 0.8f), new Vector2(0.6f, 0.8f), 0.08f)));
        Add("bolt", p => Mathf.Min(Mathf.Min(Seg(p, new Vector2(0.35f, 0.9f), new Vector2(-0.25f, 0.05f), 0.11f),
            Seg(p, new Vector2(-0.25f, 0.05f), new Vector2(0.25f, 0.05f), 0.11f)), Seg(p, new Vector2(0.25f, 0.05f), new Vector2(-0.35f, -0.9f), 0.11f)));
        Add("parry", p => Mathf.Min(sword(p), sword(new Vector2(-p.x, p.y))));
        Add("mark", p => Mathf.Min(Mathf.Min(Mathf.Abs(p.magnitude - 0.6f) - 0.09f, Disc(p, Vector2.zero, 0.16f)),
            Mathf.Min(Seg(p, new Vector2(0, 0.6f), new Vector2(0, 0.95f), 0.07f), Seg(p, new Vector2(0, -0.6f), new Vector2(0, -0.95f), 0.07f))));
        Add("boost", p => Mathf.Min(
            Mathf.Min(Seg(p, new Vector2(-0.6f, 0.05f), new Vector2(0, 0.6f), 0.12f), Seg(p, new Vector2(0, 0.6f), new Vector2(0.6f, 0.05f), 0.12f)),
            Mathf.Min(Seg(p, new Vector2(-0.6f, -0.5f), new Vector2(0, 0.05f), 0.12f), Seg(p, new Vector2(0, 0.05f), new Vector2(0.6f, -0.5f), 0.12f))));
        Add("dash", p => Mathf.Min(Arrow(new Vector2(p.x - 0.15f, p.y), 0),
            Mathf.Min(Seg(p, new Vector2(-0.9f, 0.45f), new Vector2(-0.45f, 0.45f), 0.07f), Seg(p, new Vector2(-0.9f, -0.45f), new Vector2(-0.45f, -0.45f), 0.07f))));
        Add("teleport", p =>
        {
            float d = Mathf.Abs(p.magnitude - 0.45f) - 0.1f;
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 2f + Mathf.PI / 4f;
                d = Mathf.Min(d, Disc(p, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.82f, 0.12f));
            }
            return d;
        });
        Add("maze", p =>
        {
            float d = Mathf.Abs(Box(p, Vector2.zero, new Vector2(0.8f, 0.8f))) - 0.08f;
            d = Mathf.Min(d, Seg(p, new Vector2(-0.4f, 0.8f), new Vector2(-0.4f, -0.3f), 0.08f));
            d = Mathf.Min(d, Seg(p, new Vector2(0.1f, -0.8f), new Vector2(0.1f, 0.3f), 0.08f));
            d = Mathf.Min(d, Seg(p, new Vector2(0.1f, 0.3f), new Vector2(0.5f, 0.3f), 0.08f));
            return d;
        });
        Add("tree", p => Mathf.Min(Mathf.Min(Disc(p, new Vector2(0, 0.25f), 0.55f), Disc(p, new Vector2(-0.4f, -0.05f), 0.35f)),
            Mathf.Min(Disc(p, new Vector2(0.4f, -0.05f), 0.35f), Box(p, new Vector2(0, -0.6f), new Vector2(0.12f, 0.3f)))));
    }
}
