using UnityEngine;

/// <summary>Mur fissuré du labyrinthe (segment de 2 tuiles) : cède après quelques coups (une frappe lourde suffit).</summary>
public class BreakableWall : MonoBehaviour
{
    Maze maze;
    Vector2Int a, b;
    int hp, maxHp;
    SpriteRenderer body;
    SpriteRenderer[] cracks;
    float shake;
    Vector3 basePos;

    public static readonly Color CrackedColor = new Color(0.78f, 0.62f, 0.46f);
    bool textured;

    static string Tex(float f) => "Labyrinthe/mur_cire_destructible_" + (f >= 0.99f ? "1_intact" : f > 0.34f ? "2_abime" : "3_presque_detruit");

    public void Init(Maze m, Vector2Int tileA, Vector2Int tileB, int hits)
    {
        maze = m;
        a = tileA;
        b = tileB;
        maxHp = hp = Mathf.Max(1, hits);
        Vector2 pa = m.TileCenter(a.x, a.y), pb = m.TileCenter(b.x, b.y);
        transform.localPosition = (pa + pb) * 0.5f;
        basePos = transform.localPosition;
        bool horizontal = a.y == b.y;
        Vector2 size = horizontal ? new Vector2(2 * m.ts, m.ts) : new Vector2(m.ts, 2 * m.ts);

        // Sol abîmé sous le mur et autour de son pied (cire coulée, gravats, dalles brisées) : annonce qu'il est fragile, et reste visible une fois détruit
        int variant = 1 + Mathf.Abs((Mathf.Min(a.x, m.W - 1 - a.x) * 7 + a.y * 13) % 3);   // même variante pour le mur symétrique
        var ground = MapArt.Get("Labyrinthe/sol_cire_gravats_" + variant);
        if (ground != null)
        {
            var g = MapArt.Banded(Shapes.Sprite(m.transform, "BreakableGround", ground, Color.white, -18, true, transform.localPosition));
            if (!horizontal) g.transform.localRotation = Quaternion.Euler(0, 0, 90f);
        }

        // Texture de cire (32 × 32 px d'art) aplatie sur le segment de 2 × 1 tuiles, couchée le long du mur
        body = Shapes.Sprite(transform, "Body", Shapes.Square, Color.white, 0, true);
        textured = MapArt.Get(Tex(1f)) != null;
        if (textured)
        {
            body.sprite = MapArt.Get(Tex(1f));
            MapArt.Banded(body);
            MapArt.AddGlow(body, 0.55f);   // fissures de cire incandescentes (concept : glow 0,55)
            float full = 32f * MapArt.Px;
            body.transform.localScale = new Vector3(2f * m.ts / full, m.ts / full, 1);
            if (!horizontal) body.transform.localRotation = Quaternion.Euler(0, 0, 90f);
        }
        else { body.color = CrackedColor; body.transform.localScale = new Vector3(size.x, size.y, 1); }
        // fissures : petits traits sombres en diagonale
        cracks = new SpriteRenderer[3];
        for (int i = 0; i < cracks.Length; i++)
        {
            float t = (i - 1) * 0.3f;
            Vector2 p = horizontal ? new Vector2(t * m.ts * 2f, (i % 2 == 0 ? 0.1f : -0.1f) * m.ts) : new Vector2((i % 2 == 0 ? 0.1f : -0.1f) * m.ts, t * m.ts * 2f);
            var c = Shapes.Sprite(transform, "Crack", Shapes.Square, new Color(0.25f, 0.18f, 0.12f), 1, true, p);
            c.transform.localScale = new Vector3(0.07f, m.ts * 0.55f, 1);
            c.transform.localRotation = Quaternion.Euler(0, 0, (i % 2 == 0 ? 35f : -30f) + (horizontal ? 0f : 90f));
            cracks[i] = c;
            c.enabled = !textured;
        }

        var col = gameObject.AddComponent<BoxCollider2D>();
        col.size = size;
        // ombre portée par l'axe du mur, raccordée aux murs voisins (voir Maze.BuildWallCores)
        float core = Maze.CoreHalf * 2f * m.ts;
        var coreSize = horizontal ? new Vector2(size.x, core) : new Vector2(core, size.y);
        Maze.AddCore(transform, default, coreSize);
        m.RegisterBreakableCore(a, basePos, coreSize);
        Refresh();
    }

    public void Hit(int damage)
    {
        if (hp <= 0) return;
        hp -= damage;
        shake = 0.18f;
        Chips(8, 3f);
        if (hp <= 0) Break();
        else { Refresh(); GameAudio.Play("mur_touche"); }
    }

    /// <summary>Démolition instantanée (dash du Tank). Retourne vrai si le mur était encore debout.</summary>
    public bool Demolish()
    {
        if (hp <= 0) return false;
        hp = 0;
        Break();
        return true;
    }

    void Refresh()
    {
        float f = hp / (float)maxHp;   // 1 = intact
        if (textured) { var sp = MapArt.Get(Tex(f)); if (body.sprite != sp) MapArt.SetSprite(body, sp, 0.55f); return; }
        body.color = Color.Lerp(new Color(0.45f, 0.33f, 0.24f), CrackedColor, f);
        for (int i = 0; i < cracks.Length; i++)
        {
            cracks[i].enabled = i == 0 || f < 1f - i / (float)cracks.Length;
            var s = cracks[i].transform.localScale;
            s.y = maze.ts * (0.5f + (1f - f) * 0.6f);
            cracks[i].transform.localScale = s;
        }
    }

    void Break()
    {
        GetComponent<Collider2D>().enabled = false;   // libère le passage tout de suite (Destroy n'agit qu'en fin de frame)
        maze.OpenTiles(a, b);
        GameAudio.Play("mur_detruit");
        var gm = GameManager.I;
        gm.Popup(transform.position, "MUR DÉTRUIT", new Color(0.9f, 0.75f, 0.55f), 1.1f);
        Chips(26, 6f);
        for (int i = 0; i < 7; i++)
            Fx.Smoke(RandomPoint(), Random.insideUnitCircle * 1.1f, Random.Range(0.7f, 1.2f), 0.7f, 1.8f, new Color(0.7f, 0.6f, 0.5f, 0.5f), 15);
        // débris
        for (int i = 0; i < 6; i++)
        {
            var d = Shapes.Sprite(transform.parent, "Debris", Shapes.Square, new Color(0.5f, 0.4f, 0.3f), -10, true,
                (Vector2)transform.localPosition + Random.insideUnitCircle * maze.ts * 0.8f, Random.Range(0.12f, 0.22f));
            d.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 90f));
        }
        Destroy(gameObject);
    }

    Vector2 RandomPoint()
    {
        bool h = a.y == b.y;
        return (Vector2)basePos + new Vector2(Random.Range(-1f, 1f) * (h ? 1f : 0.5f), Random.Range(-1f, 1f) * (h ? 0.5f : 1f)) * maze.ts;
    }

    /// <summary>Éclats de cire chaude arrachés au mur.</summary>
    void Chips(int count, float speed)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 p = RandomPoint(), d = p - (Vector2)basePos;
            Fx.Spark(p, (d.normalized + Random.insideUnitCircle * 0.6f) * speed * Random.Range(0.4f, 1f), Random.Range(0.3f, 0.6f), Random.Range(0.15f, 0.34f), new Color(1f, 0.6f, 0.25f), 16, 4f);
        }
    }

    void Update()
    {
        if (shake <= 0f) return;
        shake -= Time.deltaTime;
        transform.localPosition = basePos + (Vector3)(Random.insideUnitCircle * 0.06f * Mathf.Clamp01(shake / 0.18f));
        if (shake <= 0f) transform.localPosition = basePos;
    }
}
