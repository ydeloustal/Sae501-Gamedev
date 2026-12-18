using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Éclairage des concepts V2 (maps_V2/scripts/render-*-V2.js) transposé en jeu :
/// - lumières ponctuelles du concept (couleur, puissance, rayon et hauteur en pixels d'art), avec cartes de normales ;
/// - lumière ambiante #b9ab98 × 0,4 et carte d'occlusion ambiante (sols assombris près des murs) ;
/// - variables globales du shader « MeltOut/Sprite-Lit-Concept » (paliers tramés, courbe de tons).
/// Échelle : 16 px d'art = 1 tuile (1 px = tileSize / 16 unités).
/// </summary>
public static class ConceptLighting
{
    static readonly int AmbientId = Shader.PropertyToID("_ConceptAmbient");
    static readonly int AOParamsId = Shader.PropertyToID("_ConceptAOParams");
    static readonly int AOTexId = Shader.PropertyToID("_ConceptAO");
    static readonly int ArtPixelId = Shader.PropertyToID("_ConceptArtPixel");
    static readonly int ExposureId = Shader.PropertyToID("_ConceptExposure");

    // Les réglages de normales de Light2D ne sont pas modifiables par l'API publique : champs sérialisés lus par réflexion
    static readonly FieldInfo NormalQualityField = typeof(Light2D).GetField("m_NormalMapQuality", BindingFlags.NonPublic | BindingFlags.Instance);
    static readonly FieldInfo NormalDistanceField = typeof(Light2D).GetField("m_NormalMapDistance", BindingFlags.NonPublic | BindingFlags.Instance);

    static Texture2D aoTex;
    static byte[] aoPx;

    public static float ArtPx => GameManager.I.settings.tileSize / 16f;

    /// <summary>Multiplicateur de portée commun à toutes les lumières du concept (1 = rayons d'origine).</summary>
    public static float Spread => GameManager.I.settings.lightSpread;

    /// <summary>Multiplicateur de puissance commun à toutes les lumières du concept (1 = valeurs d'origine).</summary>
    public static float Power => GameManager.I.settings.lightPower;

    // Lumières arrêtées par les murs (pour activer / couper toutes les ombres d'un coup)
    static readonly System.Collections.Generic.List<Light2D> blocked = new();

    /// <summary>Les murs arrêtent complètement cette lumière (ombres 2D, si elles sont activées dans les réglages).</summary>
    public static void BlockByWalls(Light2D l)
    {
        l.shadowsEnabled = GameManager.I.settings.shadows;
        l.shadowIntensity = 1f;   // le concept laissait passer 12 % : en jeu, on voyait la lumière dans le couloir voisin
        if (blocked.Count > 80) blocked.RemoveAll(b => b == null);
        blocked.Add(l);
    }

    /// <summary>Retire les ombres 2D d'une lumière (remplacées par un masque calculé, voir BakedWalls).</summary>
    public static void Unblock(Light2D l)
    {
        blocked.Remove(l);
        l.shadowsEnabled = false;
    }

    public static void SetShadows(bool on)
    {
        blocked.RemoveAll(b => b == null);
        foreach (var l in blocked) l.shadowsEnabled = on;
    }

    /// <summary>Couleur « #rrggbb » du concept, en valeur linéaire (le concept travaille en linéaire : hex^2,2).</summary>
    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var c);
        return c.linear;
    }

    /// <summary>
    /// Règle une Light2D ponctuelle comme une lumière du concept : light(x, y, couleur, puissance, rayon, hauteur).
    /// Rayon et hauteur en pixels d'art. Atténuation (1 − d/r)^1,7 ≈ falloffIntensity 0,68.
    /// La diffusion du concept (0,8 × N·L + 0,28) est plus douce que celle d'URP (N·L) : la lumière est placée 1,7 fois plus haut.
    /// Rayon et hauteur suivent la propagation (lightSpread) : sans monter la source, le sol lointain resterait sombre (lumière rasante).
    /// </summary>
    public static Light2D Setup(Light2D l, Color linearColor, float power, float radiusPx, float heightPx, bool walls = true)
    {
        float px = ArtPx;
        l.lightType = Light2D.LightType.Point;
        l.color = linearColor;
        l.intensity = power * Power;
        l.pointLightInnerRadius = 0f;
        l.pointLightOuterRadius = radiusPx * px * Spread;
        l.falloffIntensity = 0.68f;
        if (walls) BlockByWalls(l);
        else l.shadowsEnabled = false;
        SetNormals(l, heightPx * 1.7f * px * Spread);
        return l;
    }

    public static void SetNormals(Light2D l, float distance)
    {
        if (NormalQualityField != null) NormalQualityField.SetValue(l, Light2D.NormalMapQuality.Accurate);
        if (NormalDistanceField != null) NormalDistanceField.SetValue(l, distance);
    }

    /// <summary>Lumière ambiante du concept, variables globales du shader et carte d'occlusion de la carte.</summary>
    public static void Apply(Light2D global, Maze maze)
    {
        var amb = Hex("#b9ab98");
        global.color = amb;
        global.intensity = GameManager.I.settings.conceptAmbient;
        Shader.SetGlobalVector(AmbientId, (Vector4)(amb * global.intensity));
        Shader.SetGlobalFloat(ArtPixelId, ArtPx);
        Shader.SetGlobalFloat(ExposureId, GameManager.I.settings.conceptExposure);
        if (maze != null) BuildAO(maze);
        else Shader.SetGlobalVector(AOParamsId, Vector4.zero);
    }

    /// <summary>
    /// Occlusion ambiante du concept, un texel par pixel d'art : sol = 0,3 + 0,6 × min(d / 9, 1) (d = distance au mur la plus proche, en px),
    /// murs = 1,15. Valeurs stockées / 1,2 (le shader remultiplie).
    /// </summary>
    static void BuildAO(Maze m)
    {
        int w = m.W * 16, h = m.H * 16;
        if (aoTex == null || aoTex.width != w || aoTex.height != h)
        {
            if (aoTex != null) Object.Destroy(aoTex);
            aoTex = new Texture2D(w, h, TextureFormat.R8, false, true) { name = "ConceptAO", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        }
        aoPx = new byte[w * h];
        FillAO(m, 0, 0, m.W - 1, m.H - 1);
        Vector2 origin = m.TileCenter(0, 0) - Vector2.one * m.ts * 0.5f;
        Vector2 size = m.WorldSize;
        Shader.SetGlobalTexture(AOTexId, aoTex);
        Shader.SetGlobalVector(AOParamsId, new Vector4(origin.x, origin.y, 1f / size.x, 1f / size.y));
    }

    /// <summary>Des murs ont été détruits entre les tuiles a et b : l'occlusion est recalculée autour (sinon le sol libéré garde la clarté d'un mur).</summary>
    public static void RefreshAO(Maze m, Vector2Int a, Vector2Int b)
    {
        if (aoTex == null || aoPx == null || aoPx.Length != m.W * m.H * 256) return;
        FillAO(m, Mathf.Max(0, Mathf.Min(a.x, b.x) - 1), Mathf.Max(0, Mathf.Min(a.y, b.y) - 1),
                  Mathf.Min(m.W - 1, Mathf.Max(a.x, b.x) + 1), Mathf.Min(m.H - 1, Mathf.Max(a.y, b.y) + 1));
    }

    static void FillAO(Maze m, int x0, int y0, int x1, int y1)
    {
        int w = m.W * 16;
        for (int ty = y0; ty <= y1; ty++)
        for (int tx = x0; tx <= x1; tx++)
        {
            bool wall = m.solid[tx, ty];
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float ao;
                if (wall) ao = 1.15f;
                else
                {
                    // distance (px d'art) au mur le plus proche parmi les 8 tuiles voisines (9 px < 1 tuile)
                    float cx = x + 0.5f, cy = y + 0.5f, d = 99f;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = tx + dx, ny = ty + dy;
                        if (nx < 0 || ny < 0 || nx >= m.W || ny >= m.H || !m.solid[nx, ny]) continue;
                        float ex = Mathf.Max(dx * 16 - cx, 0f, cx - (dx * 16 + 16));
                        float ey = Mathf.Max(dy * 16 - cy, 0f, cy - (dy * 16 + 16));
                        d = Mathf.Min(d, Mathf.Sqrt(ex * ex + ey * ey));
                    }
                    ao = 0.3f + 0.6f * Mathf.Clamp01(d / 9f);
                }
                aoPx[(ty * 16 + y) * w + tx * 16 + x] = (byte)Mathf.RoundToInt(Mathf.Clamp01(ao / 1.2f) * 255f);
            }
        }
        aoTex.SetPixelData(aoPx, 0);
        aoTex.Apply(false);
    }
}
