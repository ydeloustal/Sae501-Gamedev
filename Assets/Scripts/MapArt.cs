using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Textures V2 des cartes (Assets/Resources/MapTextures/Labyrinthe|Foret), en pixel art à résolution native.
/// Échelle commune : 16 px d'art = une tuile de la grille (tileSize). Les sprites sont créés à la demande et gardés en cache.
/// </summary>
public static class MapArt
{
    static readonly Dictionary<string, Sprite> cache = new();

    public static float PixelsPerUnit => 16f / GameManager.I.settings.tileSize;
    /// <summary>Taille d'un pixel d'art en unités monde.</summary>
    public static float Px => GameManager.I.settings.tileSize / 16f;

    public static string Folder(MapKind k) => k == MapKind.Maze ? "Labyrinthe/" : "Foret/";

    /// <summary>Sprite entier (pivot au centre), ou null si la texture manque.</summary>
    public static Sprite Get(string path) => Get(path, null, new Vector2(0.5f, 0.5f));

    /// <summary>Sprite d'une partie de la texture (rect en pixels, origine en bas à gauche).</summary>
    public static Sprite Get(string path, RectInt? part, Vector2 pivot) => Get(path, part, pivot, false, false);

    /// <summary>
    /// Sprite (partie de texture optionnelle, retourné ou non), avec sa carte de normales en texture secondaire « _NormalMap ».
    /// Le retournement se fait sur des copies des textures (normales corrigées) : URP ne retourne pas les normales avec flipX/flipY.
    /// </summary>
    public static Sprite Get(string path, RectInt? part, Vector2 pivot, bool flipX, bool flipY)
    {
        string key = $"{path}|{(part.HasValue ? $"{part.Value.x},{part.Value.y},{part.Value.width},{part.Value.height}" : "all")}|{pivot.x},{pivot.y}|{flipX}{flipY}";
        if (cache.TryGetValue(key, out var s) && s != null) return s;
        var tex = Load(path, flipX, flipY, false);
        if (tex == null)
        {
            Debug.LogWarning("Texture de carte introuvable : MapTextures/" + path);
            return null;
        }
        var nrm = Load(NormalPath(path), flipX, flipY, true);
        var r = part ?? new RectInt(0, 0, tex.width, tex.height);
        var rect = new Rect(r.x, r.y, r.width, r.height);
        s = nrm != null
            ? Sprite.Create(tex, rect, pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect, Vector4.zero, false,
                new[] { new SecondarySpriteTexture { name = "_NormalMap", texture = nrm } })
            : Sprite.Create(tex, rect, pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
        s.name = path;
        cache[key] = s;
        return s;
    }

    static string NormalPath(string path)
    {
        int i = path.LastIndexOf('/');
        return path.Substring(0, i + 1) + "Normals/" + path.Substring(i + 1);
    }

    static readonly Dictionary<string, Texture2D> texCache = new();

    /// <summary>Texture chargée (ou sa copie retournée). Pour une carte de normales retournée, la composante retournée change de signe.</summary>
    static Texture2D Load(string path, bool flipX, bool flipY, bool normal)
    {
        string key = path + "|" + flipX + flipY;
        if (texCache.TryGetValue(key, out var t) && t != null) return t;
        var src = Resources.Load<Texture2D>("MapTextures/" + path);
        if (src == null) return null;
        src.filterMode = FilterMode.Point;
        if (!flipX && !flipY) { texCache[key] = src; return src; }
        if (!src.isReadable) { Debug.LogWarning("Texture non lisible (retournement impossible) : " + path); texCache[key] = src; return src; }
        int w = src.width, h = src.height;
        var a = src.GetPixels32();
        var b = new Color32[a.Length];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            var c = a[(flipY ? h - 1 - y : y) * w + (flipX ? w - 1 - x : x)];
            if (normal)
            {
                if (flipX) c.r = (byte)(255 - c.r);
                if (flipY) c.g = (byte)(255 - c.g);
            }
            b[y * w + x] = c;
        }
        t = new Texture2D(w, h, TextureFormat.RGBA32, false, normal) { name = src.name + (flipX ? "_fx" : "") + (flipY ? "_fy" : ""), filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(b);
        t.Apply(false, true);
        texCache[key] = t;
        return t;
    }

    // ---------- Émission (le glow() du concept) ----------

    static readonly Dictionary<Texture2D, Texture2D> emissionTex = new();
    static readonly Dictionary<Sprite, Sprite> emissionSprite = new();

    /// <summary>
    /// Pixels émissifs d'une texture : couleurs vives et saturées (flammes, braises, runes rouges, fissures de cire, couleurs d'équipe),
    /// comme les pixels que le concept fait briller. Or, jaune pâle, mousse et pierre restent mats. Null si la texture n'a aucun pixel émissif.
    /// </summary>
    static Texture2D EmissionOf(Texture2D src)
    {
        if (src == null || !src.isReadable) return null;
        if (emissionTex.TryGetValue(src, out var e)) return e;
        var a = src.GetPixels32();
        var b = new Color32[a.Length];
        int lit = 0;
        for (int i = 0; i < a.Length; i++)
        {
            var c = a[i];
            float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) / 255f, mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b)) / 255f;
            float sat = mx > 0f ? (mx - mn) / mx : 0f;
            bool cyan = c.g > c.r * 1.6f && c.b > c.r * 1.4f;
            float k = Mathf.Clamp01((sat - (cyan ? 0.6f : 0.78f)) / 0.12f) * Mathf.Clamp01((mx - 0.55f) / 0.2f) * (c.a / 255f);
            if (k > 0.02f) lit++;
            b[i] = new Color32(c.r, c.g, c.b, (byte)(k * 255f));
        }
        if (lit == 0) { emissionTex[src] = null; return null; }
        e = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false) { name = src.name + "_emission", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        e.SetPixels32(b);
        e.Apply(false, true);
        emissionTex[src] = e;
        return e;
    }

    static Sprite EmissionOf(Sprite s)
    {
        if (s == null) return null;
        if (emissionSprite.TryGetValue(s, out var e)) return e;
        var t = EmissionOf(s.texture);
        e = t == null ? null : Sprite.Create(t, s.rect, new Vector2(s.pivot.x / s.rect.width, s.pivot.y / s.rect.height), s.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        emissionSprite[s] = e;
        return e;
    }

    /// <summary>Ajoute (ou remplace) la couche émissive additive d'un sprite texturé : ses pixels vifs brillent dans le noir.</summary>
    public static SpriteRenderer AddGlow(SpriteRenderer sr, float strength = 1f)
    {
        var old = sr.transform.Find("Emission");
        if (old != null) Object.Destroy(old.gameObject);
        var e = EmissionOf(sr.sprite);
        if (e == null || strength <= 0f) return null;
        var g = Shapes.Sprite(sr.transform, "Emission", e, new Color(1f, 1f, 1f, Mathf.Clamp01(strength)), sr.sortingOrder + 1, false);
        g.sharedMaterial = Shapes.Additive;
        if (sr.drawMode != SpriteDrawMode.Simple) { g.drawMode = sr.drawMode; g.tileMode = sr.tileMode; g.size = sr.size; }
        g.flipX = sr.flipX;
        g.flipY = sr.flipY;
        return g;
    }

    /// <summary>Change le sprite d'un sprite texturé en gardant sa couche émissive à jour.</summary>
    public static void SetSprite(SpriteRenderer sr, Sprite sp, float glow = 1f)
    {
        sr.sprite = sp;
        AddGlow(sr, glow);
    }

    /// <summary>Applique le rendu du concept (lumière en paliers) à un sprite texturé éclairé.</summary>
    public static SpriteRenderer Banded(SpriteRenderer sr)
    {
        if (Shapes.LitBanded != null) sr.sharedMaterial = Shapes.LitBanded;
        return sr;
    }

    /// <summary>Sprite posé et mis à l'échelle pour que la texture entière mesure worldSize (côté le plus long).</summary>
    public static SpriteRenderer Place(Transform parent, string name, string path, int order, Vector2 localPos, float worldSize, bool lit = true)
    {
        var sp = Get(path);
        var sr = Shapes.Sprite(parent, name, sp != null ? sp : Shapes.Square, Color.white, order, lit, localPos);
        if (lit) Banded(sr);
        if (sp != null) sr.transform.localScale = Vector3.one * worldSize / (Mathf.Max(sp.rect.width, sp.rect.height) / PixelsPerUnit);
        else sr.transform.localScale = Vector3.one * worldSize;
        if (lit && sp != null) AddGlow(sr);
        return sr;
    }

    /// <summary>Sprite répété (mode Tiled) sur un rectangle de taille size, à l'échelle commune.</summary>
    public static SpriteRenderer Tiled(Transform parent, string name, string path, int order, Vector2 localPos, Vector2 size, bool lit = true)
    {
        var sp = Get(path);
        var sr = Shapes.Sprite(parent, name, sp != null ? sp : Shapes.Square, Color.white, order, lit, localPos);
        if (lit) Banded(sr);
        if (sp == null) { sr.transform.localScale = new Vector3(size.x, size.y, 1f); return sr; }
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.tileMode = SpriteTileMode.Continuous;
        sr.size = size;
        if (lit) AddGlow(sr);
        return sr;
    }

    /// <summary>Remplace le sprite d'un SpriteRenderer en gardant sa taille monde (côté le plus long = worldSize).</summary>
    public static void Swap(SpriteRenderer sr, string path, float worldSize)
    {
        var sp = Get(path);
        if (sp == null) return;
        sr.sprite = sp;
        sr.transform.localScale = Vector3.one * worldSize / (Mathf.Max(sp.rect.width, sp.rect.height) / PixelsPerUnit);
    }
}
