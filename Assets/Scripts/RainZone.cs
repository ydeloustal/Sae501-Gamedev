using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Zone de pluie (forêt) : forme aléatoire fermée tracée en courbes de Bézier cubiques,
/// qui entre par un bord de l'écran et traverse la carte en ligne droite avant d'en ressortir.
/// Sous la pluie, la perte passive de PV est fortement accélérée et ignore le minimum de 50 PV.
/// </summary>
public class RainZone : MonoBehaviour
{
    public static readonly List<RainZone> All = new();

    Vector2 velocity;
    float life;
    readonly List<Vector2> outline = new();   // contour local (polygone issu des Bézier)
    float boundRadius;
    Transform streaks;
    SpriteRenderer[] drops;
    Vector2[] dropBase;

    public static void Spawn(CombatSettings s, Vector2 worldHalf)
    {
        float R = Random.Range(s.rainRadiusMin, s.rainRadiusMax);
        // Départ juste hors de l'écran, sur un bord, vers un point de la carte
        int edge = Random.Range(0, 4);
        Vector2 start = edge switch
        {
            0 => new Vector2(-worldHalf.x - R, Random.Range(-worldHalf.y, worldHalf.y)),
            1 => new Vector2(worldHalf.x + R, Random.Range(-worldHalf.y, worldHalf.y)),
            2 => new Vector2(Random.Range(-worldHalf.x, worldHalf.x), -worldHalf.y - R),
            _ => new Vector2(Random.Range(-worldHalf.x, worldHalf.x), worldHalf.y + R),
        };
        Vector2 target = new Vector2(Random.Range(-worldHalf.x, worldHalf.x) * 0.5f, Random.Range(-worldHalf.y, worldHalf.y) * 0.5f);
        Vector2 dir = (target - start).normalized;
        float travel = (worldHalf.magnitude + R) * 2f + 2f;

        var go = new GameObject("RainZone");
        go.transform.position = start;
        var z = go.AddComponent<RainZone>();
        z.velocity = dir * s.rainSpeed;
        z.life = travel / s.rainSpeed;
        z.Build(R);
    }

    void Build(float R)
    {
        // 1) Points d'ancrage autour du centre, rayon et angle bruités
        int n = Random.Range(5, 8);
        var anchors = new Vector2[n];
        float a0 = Random.Range(0f, Mathf.PI * 2f);
        for (int i = 0; i < n; i++)
        {
            float a = a0 + (i + Random.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / n;
            float r = R * Random.Range(0.55f, 1f);
            anchors[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }
        // 2) Courbes de Bézier cubiques entre ancres successives (tangentes Catmull-Rom → contour lisse, fermé)
        const int seg = 10;
        outline.Clear();
        for (int i = 0; i < n; i++)
        {
            Vector2 p0 = anchors[(i - 1 + n) % n], p1 = anchors[i], p2 = anchors[(i + 1) % n], p3 = anchors[(i + 2) % n];
            float tension = Random.Range(0.12f, 0.3f);
            Vector2 c1 = p1 + (p2 - p0) * tension;
            Vector2 c2 = p2 - (p3 - p1) * tension;
            for (int k = 0; k < seg; k++)
            {
                float t = k / (float)seg, u = 1f - t;
                outline.Add(u * u * u * p1 + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * p2);
            }
        }
        boundRadius = 0f;
        foreach (var p in outline) boundRadius = Mathf.Max(boundRadius, p.magnitude);

        // 3) Remplissage : texture générée à partir du contour (bord adouci), affichée par un SpriteRenderer
        const int px = 128;
        var tex = new Texture2D(px, px, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var pixels = new Color32[px * px];
        float extent = boundRadius + 0.2f;
        for (int y = 0; y < px; y++)
        for (int x = 0; x < px; x++)
        {
            var p = new Vector2((x + 0.5f) / px * 2f - 1f, (y + 0.5f) / px * 2f - 1f) * extent;
            byte alpha = 0;
            if (ContainsLocal(p))
            {
                float edge = Mathf.Clamp01(DistanceToOutline(p) / 0.35f);
                alpha = (byte)(255 * Mathf.Lerp(0.55f, 0.32f, edge));   // bord plus marqué
            }
            pixels[y * px + x] = new Color32(110, 160, 255, alpha);
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        var sprite = Sprite.Create(tex, new Rect(0, 0, px, px), new Vector2(0.5f, 0.5f), px / (2f * extent));
        var fill = Shapes.Sprite(transform, "Fill", sprite, Color.white, 30, false);
        fill.transform.localScale = Vector3.one;

        // 4) Gouttes : petits traits qui tombent en diagonale à l'intérieur de la forme
        streaks = new GameObject("Streaks").transform;
        streaks.SetParent(transform, false);
        int count = Mathf.RoundToInt(R * R * 2.2f);
        drops = new SpriteRenderer[count];
        dropBase = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            Vector2 p;
            int guard = 0;
            do p = Random.insideUnitCircle * boundRadius; while (!ContainsLocal(p) && ++guard < 20);
            dropBase[i] = p;
            var d = Shapes.Sprite(streaks, "Drop", Shapes.Square, new Color(0.75f, 0.88f, 1f, 0.75f), 31, false, p);
            d.transform.localScale = new Vector3(0.04f, 0.32f, 1);
            d.transform.localRotation = Quaternion.Euler(0, 0, 18f);
            drops[i] = d;
        }
        All.Add(this);
    }

    float DistanceToOutline(Vector2 p)
    {
        float best = float.MaxValue;
        for (int i = 0, j = outline.Count - 1; i < outline.Count; j = i++)
        {
            Vector2 a = outline[j], ab = outline[i] - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            best = Mathf.Min(best, (a + ab * t - p).sqrMagnitude);
        }
        return Mathf.Sqrt(best);
    }

    void OnDestroy()
    {
        All.Remove(this);
        var f = transform.Find("Fill");
        if (f != null) { var sr = f.GetComponent<SpriteRenderer>(); if (sr && sr.sprite) { Destroy(sr.sprite.texture); Destroy(sr.sprite); } }
    }

    bool ContainsLocal(Vector2 p)
    {
        if (p.sqrMagnitude > boundRadius * boundRadius) return false;
        bool inside = false;
        for (int i = 0, j = outline.Count - 1; i < outline.Count; j = i++)
        {
            Vector2 a = outline[i], b = outline[j];
            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
        }
        return inside;
    }

    public bool Contains(Vector2 world) => ContainsLocal(world - (Vector2)transform.position);

    public static bool Any(Vector2 world)
    {
        foreach (var z in All) if (z.Contains(world)) return true;
        return false;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (GameManager.I.Playing) transform.position += (Vector3)(velocity * dt);
        else return;
        life -= dt;
        // Chute des gouttes (boucle de 0,5 s, décalée par goutte)
        float t = Time.time;
        Vector2 fall = new Vector2(0.25f, -0.8f);
        for (int i = 0; i < drops.Length; i++)
        {
            float ph = Mathf.Repeat(t * 2f + i * 0.37f, 1f);
            drops[i].transform.localPosition = dropBase[i] + fall * (ph - 0.5f);
            var c = drops[i].color; c.a = 0.75f * Mathf.Sin(ph * Mathf.PI); drops[i].color = c;
        }
        if (life <= 0f) Destroy(gameObject);
    }
}
