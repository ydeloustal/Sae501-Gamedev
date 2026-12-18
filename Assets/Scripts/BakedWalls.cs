using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Lumière fixe du labyrinthe (torche, portail, zone) arrêtée par les murs sans ombre 2D : ce que les murs cachent est calculé
/// une fois, dans un masque (cookie) posé sur la Light2D. Le rendu est celui d'une ombre, pour le prix d'une simple texture
/// (une passe d'ombre par lumière et par image divisait presque par deux le nombre d'images par seconde sur un petit iGPU).
/// Le masque est refait quand un mur proche est détruit. Il suit le rayon de la lumière : ce rayon doit rester fixe.
/// </summary>
public class BakedWalls : MonoBehaviour
{
    const int Px = 192, Rays = 1024;
    static readonly List<BakedWalls> all = new();
    static readonly float[] reach = new float[Rays];
    static readonly Color32[] cols = new Color32[Px * Px];

    Light2D lamp;
    Texture2D tex;
    Sprite sprite;
    bool dirty;

    /// <summary>Sans effet hors du labyrinthe (la lumière garde alors ses ombres 2D). Retourne vrai si le masque est posé.</summary>
    public static bool Add(Light2D l)
    {
        var gm = GameManager.I;
        if (gm.maze == null || gm.mapKind != MapKind.Maze) return false;
        var b = l.gameObject.AddComponent<BakedWalls>();
        b.lamp = l;
        ConceptLighting.Unblock(l);
        b.Bake();
        all.Add(b);
        return true;
    }

    /// <summary>Un mur vient d'être détruit : les lumières qui l'atteignent sont recalculées, une par image.</summary>
    public static void RefreshNear(Vector2 p)
    {
        foreach (var b in all)
            if (b != null && ((Vector2)b.transform.position - p).magnitude < b.lamp.pointLightOuterRadius + 2f) b.dirty = true;
    }

    static int lastFrame;

    void Update()
    {
        if (!dirty || Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        dirty = false;
        Bake();
    }

    void Bake()
    {
        if (tex == null)
        {
            tex = new Texture2D(Px, Px, TextureFormat.RGBA32, false, true) { name = "BakedWalls", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            sprite = Sprite.Create(tex, new Rect(0, 0, Px, Px), new Vector2(0.5f, 0.5f), Px, 0, SpriteMeshType.FullRect);
        }
        float radius = lamp.pointLightOuterRadius;
        Vector2 from = transform.position;
        // 1) distance au premier mur dans chaque direction (repère de la lumière : le masque tourne avec elle)
        float rot = transform.eulerAngles.z * Mathf.Deg2Rad;
        var cores = GameManager.I.maze.WallCores;
        for (int i = 0; i < Rays; i++)
        {
            float a = rot + (i / (float)Rays) * Mathf.PI * 2f - Mathf.PI;
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float best = radius;
            foreach (var r in cores) best = Mathf.Min(best, Hit(from, d, r));
            reach[i] = best;
        }
        // 2) visibilité de chaque pixel : moyenne sur quelques rayons voisins = pénombre qui s'élargit avec la distance
        float texel = radius * 2f / Px;
        for (int y = 0; y < Px; y++)
        for (int x = 0; x < Px; x++)
        {
            float lx = (x + 0.5f - Px * 0.5f) * texel, ly = (y + 0.5f - Px * 0.5f) * texel;
            float dist = Mathf.Sqrt(lx * lx + ly * ly);
            float v = 0f;
            if (dist <= radius)
            {
                int c = Mathf.RoundToInt((Mathf.Atan2(ly, lx) + Mathf.PI) / (Mathf.PI * 2f) * Rays);
                for (int k = -2; k <= 2; k++)
                    v += Mathf.Clamp01((reach[(c + k + Rays) % Rays] - dist) / texel + 1f);
                v *= 0.2f;
            }
            byte b = (byte)(v * 255f);
            cols[y * Px + x] = new Color32(b, b, b, 255);
        }
        tex.SetPixels32(cols);
        tex.Apply(false);
        lamp.lightCookieSprite = sprite;
    }

    /// <summary>Distance d'entrée du rayon dans le rectangle (infinie s'il le manque).</summary>
    static float Hit(Vector2 o, Vector2 d, Rect r)
    {
        float ix = 1f / (Mathf.Abs(d.x) < 1e-6f ? 1e-6f : d.x), iy = 1f / (Mathf.Abs(d.y) < 1e-6f ? 1e-6f : d.y);
        float x0 = (r.xMin - o.x) * ix, x1 = (r.xMax - o.x) * ix, y0 = (r.yMin - o.y) * iy, y1 = (r.yMax - o.y) * iy;
        float near = Mathf.Max(Mathf.Min(x0, x1), Mathf.Min(y0, y1)), far = Mathf.Min(Mathf.Max(x0, x1), Mathf.Max(y0, y1));
        return far < 0f || near > far ? float.MaxValue : Mathf.Max(0f, near);
    }

    void OnDestroy()
    {
        all.Remove(this);
        if (sprite != null) Destroy(sprite);
        if (tex != null) Destroy(tex);
    }
}
