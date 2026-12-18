using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Découpe un halo additif fixe (torche, portail, zone) selon les murs du labyrinthe. Un halo est un simple sprite : sans cela,
/// il déborde dans le couloir voisin alors que la Light2D, elle, est arrêtée par les ombres.
/// Le masque est calculé une fois, puis refait si un mur proche est détruit.
/// </summary>
public class WallGlow : MonoBehaviour
{
    const int Px = 64;
    static readonly List<WallGlow> all = new();

    SpriteRenderer sr;
    Transform source;
    Vector2 sourceLocal;
    Texture2D tex;
    Sprite sprite;

    /// <param name="source">Objet qui porte la source de lumière.</param>
    /// <param name="sourceLocal">Position de la source (hors des murs), dans le repère de cet objet.</param>
    public static void Clip(Transform source, Vector2 sourceLocal, params SpriteRenderer[] halos)
    {
        var gm = GameManager.I;
        if (gm.maze == null || gm.mapKind != MapKind.Maze) return;
        foreach (var h in halos)
        {
            var w = h.gameObject.AddComponent<WallGlow>();
            w.sr = h;
            w.source = source;
            w.sourceLocal = sourceLocal;
            w.Bake();
            all.Add(w);
        }
    }

    /// <summary>Un mur vient d'être détruit : les halos voisins s'étendent dans l'ouverture.</summary>
    public static void RefreshNear(Vector2 p, float radius)
    {
        foreach (var w in all)
            if (w != null && ((Vector2)w.source.position - p).magnitude < radius) w.Bake();
    }

    void Bake()
    {
        var maze = GameManager.I.maze;
        if (tex == null)
        {
            tex = new Texture2D(Px, Px, TextureFormat.RGBA32, false) { name = "WallGlow", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            sprite = Sprite.Create(tex, new Rect(0, 0, Px, Px), new Vector2(0.5f, 0.5f), Px, 0, SpriteMeshType.FullRect);
        }
        Vector2 from = source.TransformPoint(sourceLocal);
        var cols = new Color32[Px * Px];
        for (int y = 0; y < Px; y++)
        for (int x = 0; x < Px; x++)
        {
            var q = new Vector2((x + 0.5f) / Px - 0.5f, (y + 0.5f) / Px - 0.5f);
            float a = Shapes.HaloAlpha(q.magnitude * 2f);
            if (a > 0.003f)
            {
                // épaisseur de mur traversée : la face éclairée du mur brille encore, l'autre côté reste noir
                Vector2 to = transform.TransformPoint(q);
                float len = (to - from).magnitude;
                int steps = Mathf.Max(1, Mathf.CeilToInt(len / 0.15f));
                float wall = 0f;
                for (int i = 1; i <= steps; i++)
                    if (maze.SolidAt(Vector2.Lerp(from, to, i / (float)steps))) wall += len / steps;
                a *= 1f - Mathf.SmoothStep(0f, 1f, wall / (maze.ts * 0.75f));
            }
            cols[y * Px + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
        }
        tex.SetPixels32(cols);
        tex.Apply(false);
        sr.sprite = sprite;
    }

    void OnDestroy()
    {
        all.Remove(this);
        if (sprite != null) Destroy(sprite);
        if (tex != null) Destroy(tex);
    }
}
