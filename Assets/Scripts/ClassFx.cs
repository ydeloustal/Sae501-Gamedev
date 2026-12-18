using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>Apparence de la bougie selon ses classes (déplacement + attaque). Le tout tourne avec la bougie (+y local = avant).</summary>
public class ClassLook : MonoBehaviour
{
    readonly List<Transform> orbit = new();
    float t0;

    public static void Build(Transform visual, MoverClass mover, FighterClass fighter, Color team, float r)
    {
        var look = visual.gameObject.AddComponent<ClassLook>();
        look.t0 = Random.value * 10f;

        // ----- Classe de déplacement : la « base » de la bougie -----
        switch (mover)
        {
            case MoverClass.Tank:
                // armure épaisse en acier + rivets
                Shapes.Sprite(visual, "Armor", Shapes.Ring, new Color(0.55f, 0.58f, 0.62f), 9, true, default, r * 2.75f);
                for (int i = 0; i < 4; i++)
                {
                    float a = Mathf.PI / 4f + i * Mathf.PI / 2f;
                    Shapes.Sprite(visual, "Rivet", Shapes.Square, new Color(0.85f, 0.86f, 0.9f), 12, true,
                        new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 1.22f, 0.09f);
                }
                break;
            case MoverClass.Magicien:
                // cape violette derrière + étoiles en orbite
                var cape = Shapes.Sprite(visual, "Cape", Shapes.Arc, new Color(0.5f, 0.25f, 0.8f), 9, true, new Vector2(0, -0.05f), r * 2.9f);
                cape.transform.localRotation = Quaternion.Euler(0, 0, 180f);
                for (int i = 0; i < 3; i++)
                {
                    var st = Shapes.Sprite(visual, "Star", Shapes.Icon("star"), new Color(1f, 0.9f, 0.5f), 15, false, default, 0.2f);
                    look.orbit.Add(st.transform);
                }
                break;
            default:
                // bandana sombre + deux rubans qui flottent derrière
                var band = Shapes.Sprite(visual, "Bandana", Shapes.Square, new Color(0.15f, 0.12f, 0.14f), 12, true, new Vector2(0, 0.08f));
                band.transform.localScale = new Vector3(r * 2.05f, 0.14f, 1);
                for (int i = -1; i <= 1; i += 2)
                {
                    var rib = Shapes.Sprite(visual, "Ribbon", Shapes.Triangle, new Color(0.7f, 0.15f, 0.15f), 9, true, new Vector2(0.1f * i, -r - 0.14f), 0.22f);
                    rib.transform.localRotation = Quaternion.Euler(0, 0, 180f + 18f * i);
                }
                break;
        }

        // ----- Classe d'attaque : coiffe + arme tenue à droite -----
        switch (fighter)
        {
            case FighterClass.Guerrier:
                for (int i = -1; i <= 1; i += 2)
                {
                    var horn = Shapes.Sprite(visual, "Horn", Shapes.Triangle, new Color(0.95f, 0.92f, 0.8f), 12, true, new Vector2(r * 0.95f * i, 0.12f), 0.24f);
                    horn.transform.localRotation = Quaternion.Euler(0, 0, -60f * i);
                }
                var axe = Shapes.Sprite(visual, "Axe", Shapes.Icon("axe"), new Color(0.75f, 0.75f, 0.8f), 12, true, new Vector2(r + 0.2f, 0.12f), 0.5f);
                axe.transform.localRotation = Quaternion.Euler(0, 0, -15f);
                break;
            case FighterClass.Mage:
                // chapeau pointu de magicien (sous la flamme) + bâton
                Shapes.Sprite(visual, "Hat", Shapes.Icon("hat"), new Color(0.25f, 0.3f, 0.75f), 12, true, new Vector2(0, -0.12f), 0.8f);
                Shapes.Sprite(visual, "HatStar", Shapes.Icon("star"), new Color(1f, 0.9f, 0.4f), 12, false, new Vector2(0.12f, -0.02f), 0.14f);
                var staff = Shapes.Sprite(visual, "Staff", Shapes.Square, new Color(0.55f, 0.38f, 0.22f), 12, true, new Vector2(r + 0.17f, 0.05f));
                staff.transform.localScale = new Vector3(0.07f, 0.62f, 1);
                Shapes.Sprite(visual, "Orb", Shapes.Circle, new Color(0.5f, 0.8f, 1f), 13, false, new Vector2(r + 0.17f, 0.38f), 0.16f);
                break;
            default:
                // capuche sombre + dague
                var hood = Shapes.Sprite(visual, "Hood", Shapes.Arc, new Color(0.18f, 0.2f, 0.16f), 12, true, new Vector2(0, -0.02f), r * 2.35f);
                hood.transform.localRotation = Quaternion.Euler(0, 0, 180f);
                var dg = Shapes.Sprite(visual, "Dagger", Shapes.Icon("dagger"), new Color(0.85f, 0.9f, 0.85f), 12, true, new Vector2(r + 0.14f, 0.15f), 0.36f);
                dg.transform.localRotation = Quaternion.Euler(0, 0, -10f);
                break;
        }
    }

    void Update()
    {
        float t = Time.time + t0;
        for (int i = 0; i < orbit.Count; i++)
        {
            float a = t * 2.2f + i * Mathf.PI * 2f / orbit.Count;
            orbit[i].localPosition = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.62f;
        }
    }
}

/// <summary>Zone électrique du Magicien : l'ennemi qui la touche est étourdi (une fois).</summary>
public class MagicZone : MonoBehaviour
{
    Candle owner;
    float radius, life, maxLife;
    bool hit;
    SpriteRenderer ring, fill;

    public void Init(Candle c, float r, float duration)
    {
        owner = c;
        radius = r;
        life = maxLife = duration;
        fill = Shapes.Sprite(transform, "Fill", Shapes.Circle, new Color(0.7f, 0.55f, 1f, 0.22f), -3, false, default, r * 2f);
        ring = Shapes.Sprite(transform, "Ring", Shapes.DashRing, new Color(0.85f, 0.75f, 1f, 0.9f), -2, false, default, r * 2.1f);
        var l = gameObject.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = new Color(0.75f, 0.6f, 1f);
        l.intensity = 0.9f;
        l.pointLightOuterRadius = r * 2.2f;
        ConceptLighting.BlockByWalls(l);
    }

    void Update()
    {
        life -= Time.deltaTime;
        ring.transform.localRotation = Quaternion.Euler(0, 0, -Time.time * 200f);
        var gm = GameManager.I;
        if (!hit && gm.Playing)
        {
            var enemy = gm.OtherTeam(owner.team).candle;
            if (enemy.Targetable && (enemy.Pos - (Vector2)transform.position).magnitude < radius + gm.settings.radius)
            {
                hit = true;
                enemy.Stun(gm.settings.magZoneStun);
                BoltFx.Spawn(transform.position, enemy.Pos, new Color(0.85f, 0.75f, 1f));
                gm.Popup(enemy.Pos, "ÉLECTROCUTÉ", new Color(0.85f, 0.7f, 1f), 1.2f);
            }
        }
        if (hit) { var c = fill.color; c.a = 0.08f; fill.color = c; }
        if (life <= 0f) Destroy(gameObject);
    }
}

/// <summary>Éclair (visuel) : segment en zigzag qui s'estompe.</summary>
public class BoltFx : MonoBehaviour
{
    float t;
    readonly List<SpriteRenderer> segs = new();
    Color color;

    public static void Spawn(Vector2 a, Vector2 b, Color c)
    {
        var fx = new GameObject("BoltFx").AddComponent<BoltFx>();
        fx.Build(a, b, c);
    }

    void Build(Vector2 a, Vector2 b, Color c)
    {
        color = c;
        Vector2 d = b - a;
        float len = d.magnitude;
        int n = Mathf.Max(2, Mathf.CeilToInt(len / 0.7f));
        Vector2 perp = len > 0.001f ? new Vector2(-d.y, d.x) / len : Vector2.right;
        Vector2 prev = a;
        for (int i = 1; i <= n; i++)
        {
            Vector2 p = a + d * (i / (float)n) + (i < n ? perp * Random.Range(-0.25f, 0.25f) : Vector2.zero);
            Vector2 seg = p - prev;
            var sr = Shapes.Sprite(transform, "Seg", Shapes.Square, c, 40, false, (prev + p) * 0.5f);
            sr.transform.localScale = new Vector3(0.09f, seg.magnitude + 0.04f, 1);
            sr.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(seg.y, seg.x) * Mathf.Rad2Deg - 90f);
            segs.Add(sr);
            prev = p;
        }
        var lg = new GameObject("L").transform;   // lumière au point d'impact
        lg.SetParent(transform, false);
        lg.position = b;
        var l2 = lg.gameObject.AddComponent<Light2D>();
        l2.lightType = Light2D.LightType.Point;
        l2.color = c;
        l2.intensity = 1.2f;
        l2.pointLightOuterRadius = 2.5f;
        ConceptLighting.BlockByWalls(l2);
    }

    void Update()
    {
        t += Time.deltaTime;
        float a = 1f - t / 0.3f;
        foreach (var s in segs) { var c = color; c.a = Mathf.Clamp01(a) * (Random.value < 0.8f ? 1f : 0.4f); s.color = c; }
        if (t >= 0.3f) Destroy(gameObject);
    }
}

/// <summary>Boule de feu du Mage : file tout droit, brûle l'ennemi, enflamme les arbres, abîme les murs fissurés.</summary>
public class Fireball : MonoBehaviour
{
    Candle owner;
    Vector2 vel;
    float range, damage, travelled, radius;
    SpriteRenderer core;
    float emberTimer, smokeTimer;
    static readonly List<Collider2D> hits = new();

    static CombatSettings S => GameManager.I.settings;

    public static void Spawn(Candle owner, Vector2 pos, Vector2 dir, float damage, float radius = -1f)
    {
        var f = new GameObject("Fireball").AddComponent<Fireball>();
        f.radius = radius > 0f ? radius : S.fireballRadius;
        f.transform.position = pos;
        f.owner = owner;
        f.vel = dir.normalized * S.fireballSpeed;
        f.range = S.fireballRange;
        f.damage = damage;
        Shapes.GlowSprite(f.transform, "Glow", new Color(1f, 0.45f, 0.12f, 0.85f), 18, default, f.radius * 7f);
        f.core = Shapes.GlowSprite(f.transform, "Core", new Color(1f, 0.7f, 0.28f), 19, default, f.radius * 4f);
        Shapes.Sprite(f.transform, "Heart", Shapes.Circle, new Color(1f, 0.95f, 0.78f), 19, false, default, f.radius * 0.95f);
        var l = f.gameObject.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = new Color(1f, 0.55f, 0.2f);
        l.intensity = 1.4f;
        l.pointLightOuterRadius = 3f + f.radius * 3f;
        ConceptLighting.BlockByWalls(l);
    }

    void Update()
    {
        var gm = GameManager.I;
        if (!gm.Playing) { Destroy(gameObject); return; }
        float dt = Time.deltaTime;
        Vector2 p = (Vector2)transform.position + vel * dt;
        travelled += vel.magnitude * dt;
        transform.position = p;
        core.transform.localScale = Vector3.one * radius * 4f * (0.8f + 0.4f * Mathf.PerlinNoise(Time.time * 14f, 0f));
        Trail(dt, p);

        var enemy = gm.OtherTeam(owner.team).candle;
        if (enemy.Targetable && (enemy.Pos - p).magnitude < S.radius + radius)
        {
            enemy.ReceiveAttack(owner, AttackKind.Fireball, damage * owner.combat.ConsumeHitMult(), 3f, p - vel.normalized, false);
            Explode();
            return;
        }

        hits.Clear();
        Physics2D.OverlapCircle(p, radius, ContactFilter2D.noFilter, hits);
        foreach (var c in hits)
        {
            if (c.isTrigger || c.attachedRigidbody != null) continue;
            c.GetComponent<BreakableWall>()?.Hit(1);
            c.GetComponentInParent<ForestTree>()?.Ignite();
            Explode();
            return;
        }
        if (travelled >= range) Explode();
    }

    /// <summary>Sillage : braises qui retombent derrière la boule, puis un peu de fumée. Plus dense pour la grosse boule de feu.</summary>
    void Trail(float dt, Vector2 p)
    {
        Vector2 back = -vel.normalized, side = new Vector2(-back.y, back.x);
        emberTimer -= dt;
        smokeTimer -= dt;
        if (emberTimer <= 0f)
        {
            // réparties sur la distance parcourue : le sillage reste continu même à bas FPS
            float step = radius > S.fireballRadius ? 0.008f : 0.014f;
            int n = Mathf.Clamp(Mathf.CeilToInt(-emberTimer / step), 1, 6);
            emberTimer = step;
            for (int i = 0; i < n; i++)
                Fx.Spark(p + back * (radius * 0.5f + vel.magnitude * dt * i / n) + side * Random.Range(-radius, radius) * 0.8f, back * Random.Range(0.5f, 2.5f) + side * Random.Range(-0.9f, 0.9f),
                         Random.Range(0.25f, 0.55f), radius * Random.Range(0.7f, 1.5f), Color.Lerp(new Color(1f, 0.28f, 0.06f), new Color(1f, 0.8f, 0.35f), Random.value), 17);
        }
        if (smokeTimer <= 0f)
        {
            smokeTimer = 0.05f;
            Fx.Smoke(p + back * radius, back * 0.5f, 0.6f, radius * 1.2f, radius * 3.5f, new Color(0.5f, 0.45f, 0.42f, 0.35f));
        }
    }

    void Explode()
    {
        Vector2 p = transform.position;
        bool big = radius > S.fireballRadius;
        GameAudio.Play("explosion", big ? 1f : 0.65f, 0.08f, big ? 0.85f : 1.1f);
        float k = big ? 1.5f : 1f;
        Fx.Burst(p, new Color(1f, 0.55f, 0.18f), big ? 26 : 16, 6f * k, 0.34f * k, 0.5f);
        Fx.Burst(p, new Color(1f, 0.88f, 0.55f), big ? 10 : 6, 3f * k, 0.45f * k, 0.25f);
        Fx.Ring(p, radius * 2f, radius * 2f + 1.8f * k, 0.28f, new Color(1f, 0.6f, 0.25f, 0.8f));
        for (int i = 0; i < (big ? 6 : 4); i++)
            Fx.Smoke(p + Random.insideUnitCircle * 0.25f, Random.insideUnitCircle * 1.2f, Random.Range(0.6f, 1f), 0.5f * k, 1.3f * k, new Color(0.45f, 0.4f, 0.38f, 0.45f));
        Fx.Flash(p, new Color(1f, 0.5f, 0.2f), 2.2f * k, 4.5f * k, 0.28f);
        Destroy(gameObject);
    }
}
