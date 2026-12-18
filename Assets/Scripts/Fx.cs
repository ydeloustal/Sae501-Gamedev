using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Petites particules d'effet (étincelles, braises, fumée, anneaux), purement visuelles. Réserve fixe de sprites réutilisés :
/// aucune allocation en jeu ; si la réserve est vide, la particule demandée est simplement ignorée.
/// </summary>
public class Fx : MonoBehaviour
{
    struct Particle
    {
        public SpriteRenderer sr;
        public Vector2 pos, vel;
        public float age, life, size0, size1, drag;
        public Color color;
        public bool smoke;
    }

    const int Max = 280;
    static Fx inst;

    readonly Particle[] parts = new Particle[Max];
    readonly int[] free = new int[Max];
    int freeCount;

    static Fx Get()
    {
        if (inst != null) return inst;
        inst = new GameObject("Fx").AddComponent<Fx>();
        return inst;
    }

    void Awake()
    {
        for (int i = 0; i < Max; i++)
        {
            parts[i].sr = Shapes.Sprite(transform, "P", Shapes.Halo, Color.clear, 0, false);
            parts[i].sr.enabled = false;
            free[freeCount++] = Max - 1 - i;
        }
    }

    void Emit(Sprite sprite, Material mat, Vector2 pos, Vector2 vel, float life, float size0, float size1, Color color, int order, float drag, bool smoke)
    {
        if (freeCount == 0) return;
        ref var p = ref parts[free[--freeCount]];
        p.pos = pos; p.vel = vel; p.age = 0f; p.life = Mathf.Max(0.02f, life);
        p.size0 = size0; p.size1 = size1; p.color = color; p.drag = drag; p.smoke = smoke;
        p.sr.sprite = sprite;
        p.sr.sharedMaterial = mat;
        p.sr.sortingOrder = order;
        p.sr.color = Color.clear;
        p.sr.transform.localPosition = pos;
        p.sr.transform.localScale = Vector3.one * size0;
        p.sr.enabled = true;
    }

    /// <summary>Étincelle lumineuse (additive) qui ralentit, rétrécit et s'éteint.</summary>
    public static void Spark(Vector2 pos, Vector2 vel, float life, float size, Color color, int order = 20, float drag = 3f)
        => Get().Emit(Shapes.Halo, Shapes.Additive, pos, vel, life, size, size * 0.25f, color, order, drag, false);

    /// <summary>Bouffée de fumée éclairée par les lumières de la carte : elle gonfle et se dissipe.</summary>
    public static void Smoke(Vector2 pos, Vector2 vel, float life, float size0, float size1, Color color, int order = 5)
        => Get().Emit(Shapes.Glow, Shapes.Lit, pos, vel, life, size0, size1, color, order, 1.5f, true);

    /// <summary>Anneau qui s'élargit (impact, attaque chargée).</summary>
    public static void Ring(Vector2 pos, float size0, float size1, float life, Color color, int order = 19)
        => Get().Emit(Shapes.ThinRing, Shapes.Additive, pos, Vector2.zero, life, size0, size1, color, order, 0f, false);

    /// <summary>Gerbe d'étincelles. <paramref name="dir"/> nul = dans toutes les directions, sinon dans un cône de ±50°.</summary>
    public static void Burst(Vector2 pos, Color color, int count, float speed, float size = 0.28f, float life = 0.4f, Vector2 dir = default)
    {
        float baseA = dir.sqrMagnitude > 0.001f ? Mathf.Atan2(dir.y, dir.x) : 0f;
        float half = dir.sqrMagnitude > 0.001f ? 50f * Mathf.Deg2Rad : Mathf.PI;
        for (int i = 0; i < count; i++)
        {
            float a = baseA + Random.Range(-half, half);
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Spark(pos + d * 0.1f, d * speed * Random.Range(0.35f, 1f), life * Random.Range(0.6f, 1.2f), size * Random.Range(0.6f, 1.2f), color);
        }
    }

    /// <summary>Éclair de lumière bref (explosion, lancer), arrêté par les murs.</summary>
    public static void Flash(Vector2 pos, Color color, float power, float radius, float life)
    {
        var go = new GameObject("FxFlash");
        go.transform.position = pos;
        var l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = color;
        l.intensity = power;
        l.pointLightInnerRadius = 0f;
        l.pointLightOuterRadius = radius;
        ConceptLighting.BlockByWalls(l);
        go.AddComponent<FxFlash>().Init(l, life);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < Max; i++)
        {
            ref var p = ref parts[i];
            if (!p.sr.enabled) continue;
            p.age += dt;
            float k = p.age / p.life;
            if (k >= 1f) { p.sr.enabled = false; free[freeCount++] = i; continue; }
            p.vel *= Mathf.Exp(-p.drag * dt);
            p.pos += p.vel * dt;
            var c = p.color;
            c.a *= p.smoke ? Mathf.Clamp01(k * 6f) * (1f - k) : 1f - k * k;
            p.sr.color = c;
            p.sr.transform.localPosition = p.pos;
            p.sr.transform.localScale = Vector3.one * Mathf.Lerp(p.size0, p.size1, p.smoke ? Mathf.Sqrt(k) : k);
        }
    }
}

/// <summary>Lumière brève qui s'éteint puis disparaît (voir Fx.Flash).</summary>
public class FxFlash : MonoBehaviour
{
    Light2D lamp;
    float power, life, age;

    public void Init(Light2D l, float duration)
    {
        lamp = l;
        power = l.intensity;
        life = Mathf.Max(0.02f, duration);
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }
        float k = 1f - age / life;
        lamp.intensity = power * k * k;
    }
}
