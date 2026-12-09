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
        Shapes.Sprite(transform, "Glow", Shapes.Glow, new Color(c.r, c.g, c.b, 0.5f), -12, false, new Vector2(0.45f, 0), 1.6f);

        var col = gameObject.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.offset = new Vector2(0.25f, 0);
        col.size = new Vector2(0.5f, 1.4f);

        var l = gameObject.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = c;
        l.intensity = 0.9f;
        l.pointLightInnerRadius = 0.2f;
        l.pointLightOuterRadius = 2.2f;
        l.shadowsEnabled = false;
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
        c.TeleportTo(partner.Exit);
        c.facing = Mathf.Atan2(partner.normal.y, partner.normal.x) * Mathf.Rad2Deg;
        c.Flash();
        GameManager.I.Popup(c.Pos, "TÉLÉPORTÉ", color, 0.9f);
    }

    void Update()
    {
        float t = Time.time + phase;
        swirl.transform.localScale = new Vector3(0.3f, 1.3f * (0.85f + 0.15f * Mathf.Sin(t * 3f)), 1);
        var c = portal.color;
        c.a = 0.65f + 0.25f * Mathf.Sin(t * 2.3f);
        portal.color = c;
    }
}
