using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Téléporteur mural (labyrinthe uniquement) : un portail sur la face d'un mur généré (intérieur ou extérieur).
/// Le toucher envoie la bougie devant le portail jumelé (côté opposé de la carte), orientée vers la sortie. Chaque portail est relié à son symétrique dans l'autre camp.
/// </summary>
public class Teleporter : MonoBehaviour
{
    static readonly Dictionary<Candle, float> nextUse = new();
    public static readonly Color[] PairColors = { new Color(0.35f, 0.95f, 0.85f), new Color(0.8f, 0.5f, 1f), new Color(1f, 0.85f, 0.3f), new Color(0.4f, 0.7f, 1f) };

    public Teleporter partner;
    Vector2 normal;
    Color color;
    SpriteRenderer portal, swirl;
    float phase;

    static CombatSettings S => GameManager.I.settings;
    Vector2 Exit => (Vector2)transform.position + normal * 0.75f;

    public static void ResetCooldowns() => nextUse.Clear();

    public static void Link(Teleporter a, Teleporter b) { a.partner = b; b.partner = a; }

    public void Init(Vector2 wallNormal, Color c)
    {
        normal = wallNormal.normalized;
        color = c;
        phase = Random.value * 10f;
        float ang = Mathf.Atan2(normal.y, normal.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, ang);   // +x local = vers l'intérieur de la pièce

        // Arche plaquée sur le mur : ellipse aplatie le long de la normale
        portal = Shapes.Sprite(transform, "Portal", Shapes.Circle, new Color(c.r, c.g, c.b, 0.85f), 4, false, new Vector2(0.05f, 0));
        portal.transform.localScale = new Vector3(0.35f, 1.6f, 1);
        swirl = Shapes.Sprite(transform, "Swirl", Shapes.DashRing, Color.white, 5, false, new Vector2(0.08f, 0));
        swirl.transform.localScale = new Vector3(0.3f, 1.3f, 1);
        // Texture V2 du portail (couleur de la paire)
        int idx = System.Array.IndexOf(PairColors, c);
        var art = MapArt.Get("Labyrinthe/" + (idx == 1 ? "portail_violet" : idx == 2 ? "portail_jaune" : "portail_turquoise"));
        if (art != null)
        {
            portal.sprite = art;
            portal.color = new Color(1f, 1f, 1f, 0.95f);
            portal.transform.localScale = Vector3.one * 1.9f / (32f * MapArt.Px);
            portal.transform.localPosition = new Vector2(0.1f, 0f);
            swirl.color = new Color(1f, 1f, 1f, 0.35f);
        }
        // Lueur colorée qui respire : large halo sur le sol devant le portail + cœur vif sur l'arche
        float g = GameManager.I.settings.glowStrength;
        var wide = Shapes.GlowSprite(transform, "Halo", new Color(c.r, c.g, c.b, 0.45f * g), 3, new Vector2(0.5f, 0), 3.2f);
        WallGlow.Clip(transform, new Vector2(0.3f, 0f), wide);   // la lueur ne déborde pas derrière le mur
        var core = Shapes.GlowSprite(transform, "HaloCore", new Color(Mathf.Lerp(c.r, 1f, 0.4f), Mathf.Lerp(c.g, 1f, 0.4f), Mathf.Lerp(c.b, 1f, 0.4f), 0.6f * g), 6, new Vector2(0.1f, 0), 1.3f);
        core.transform.localScale = new Vector3(0.9f, 1.8f, 1f);

        var col = gameObject.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.offset = new Vector2(0.25f, 0);
        col.size = new Vector2(0.5f, 1.4f);

        // lumière du portail (concept) : sa couleur, puissance 1,25, rayon 56 px, hauteur 15 px, posée 8 px devant l'arche
        var lgo = new GameObject("Light");
        lgo.transform.SetParent(transform, false);
        lgo.transform.localPosition = new Vector2(8f * ConceptLighting.ArtPx, 0f);
        var l = ConceptLighting.Setup(lgo.AddComponent<Light2D>(), c.linear, 1.25f, 56f, 15f);
        BakedWalls.Add(l);
        LightFlicker.Add(gameObject, l, 0.22f, 1f, true, wide, core);
        // étincelles qui montent du portail
        sparks = new SpriteRenderer[6];
        for (int i = 0; i < sparks.Length; i++)
            sparks[i] = Shapes.GlowSprite(transform, "Spark", c, 7, default, 0.16f);
        // poussière de lumière aspirée en spirale par le portail
        motes = new SpriteRenderer[MoteCount];
        for (int i = 0; i < MoteCount; i++)
            motes[i] = Shapes.GlowSprite(transform, "Mote", c, 7, default, 0.2f);
    }

    void OnTriggerEnter2D(Collider2D other) => TryUse(other);
    void OnTriggerStay2D(Collider2D other) => TryUse(other);

    void TryUse(Collider2D other)
    {
        if (partner == null || !GameManager.I.Playing) return;
        var c = other.GetComponent<Candle>();
        if (c == null || !c.Targetable || c.Busy) return;
        if (nextUse.TryGetValue(c, out float t) && Time.time < t) return;
        // il faut avancer vers le mur (pas juste le frôler en sortant)
        if (Vector2.Dot(c.Dir, -normal) < 0.2f && c.KnockVelocity.sqrMagnitude < 0.01f) return;
        nextUse[c] = Time.time + S.teleportCooldown;
        Whoosh();
        partner.Whoosh();
        GameAudio.Play("portail");
        c.TeleportTo(partner.Exit);
        c.facing = Mathf.Atan2(partner.normal.y, partner.normal.x) * Mathf.Rad2Deg;
        c.Flash();
        GameManager.I.Popup(c.Pos, "TÉLÉPORTÉ", color, 0.9f);
    }

    const int MoteCount = 16;
    SpriteRenderer[] sparks, motes;

    /// <summary>Passage d'une bougie : gerbe et anneau à la couleur du portail, à l'entrée comme à la sortie.</summary>
    void Whoosh()
    {
        Vector2 p = (Vector2)transform.position + normal * 0.25f;
        var bright = Color.Lerp(color, Color.white, 0.3f);
        Fx.Burst(p, bright, 18, 6f, 0.3f, 0.5f, normal);
        Fx.Ring(p, 0.6f, 2.6f, 0.35f, bright);
        Fx.Flash(p + normal * 0.3f, color.linear, 2f, 5f, 0.3f);
    }

    void Update()
    {
        float t = Time.time + phase;
        // étincelles : chacune s'élève depuis l'arche en s'éteignant, puis repart (cycle décalé)
        for (int i = 0; i < sparks.Length; i++)
        {
            float k = Mathf.Repeat(t * 0.45f + i / (float)sparks.Length, 1f);
            float side = Mathf.Sin(i * 12.9898f) * 0.55f;
            sparks[i].transform.localPosition = new Vector2(0.15f + k * 0.9f, side + Mathf.Sin(t * 3f + i) * 0.08f);
            var sc = color; sc.a = Mathf.Sin(k * Mathf.PI) * 0.8f;
            sparks[i].color = sc;
        }
        for (int i = 0; i < MoteCount; i++)
        {
            // k : 0 = apparaît devant le portail, 1 = avalée ; elle accélère et tourne en approchant
            float h = Mathf.Repeat(i * 0.618034f, 1f);
            float k = Mathf.Repeat(t * (0.35f + 0.2f * h) + h * 7f, 1f);
            float r = (1f - k * k) * (1.1f + 0.5f * h);
            float a = (h * 2f - 1f) * 1.25f + k * (i % 2 == 0 ? 1.1f : -1.1f);
            motes[i].transform.localPosition = new Vector2(0.12f + Mathf.Abs(Mathf.Cos(a)) * r, Mathf.Sin(a) * r * 0.85f);
            motes[i].transform.localScale = Vector3.one * Mathf.Lerp(0.26f, 0.12f, k);
            var mc = Color.Lerp(color, Color.white, 0.35f * k);
            mc.a = Mathf.Sin(Mathf.Clamp01(k * 1.02f) * Mathf.PI) * 0.9f;
            motes[i].color = mc;
        }
        swirl.transform.localScale = new Vector3(0.3f, 1.3f * (0.85f + 0.15f * Mathf.Sin(t * 3f)), 1);
        var c = portal.color;
        c.a = 0.65f + 0.25f * Mathf.Sin(t * 2.3f);
        portal.color = c;
    }
}
