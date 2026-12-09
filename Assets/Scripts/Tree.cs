using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Arbre de la forêt : obstacle. Une frappe lourde (ou n'importe quelle frappe sous Light) l'enflamme :
/// il brûle quelques secondes (brûle les bougies trop proches), puis il ne reste qu'une souche franchissable.
/// </summary>
public class Tree : MonoBehaviour
{
    float radius, burnTimer, noise;
    bool burning, burnt;
    SpriteRenderer canopy, canopyHi, trunk;
    SpriteRenderer[] flames;
    Light2D fireLight;
    CircleCollider2D col;

    static CombatSettings S => GameManager.I.settings;
    static readonly Color Leaves = new Color(0.22f, 0.55f, 0.24f);
    static readonly Color LeavesHi = new Color(0.36f, 0.70f, 0.32f);

    public bool Burning => burning;

    public void Init(float r)
    {
        radius = r;
        noise = Random.value * 100f;
        Shapes.Sprite(transform, "Shade", Shapes.Circle, new Color(0f, 0f, 0f, 0.35f), -9, false, new Vector2(0.08f, -0.1f), r * 2.15f);
        trunk = Shapes.Sprite(transform, "Trunk", Shapes.Circle, new Color(0.42f, 0.29f, 0.18f), 1, true, default, r * 0.7f);
        canopy = Shapes.Sprite(transform, "Canopy", Shapes.Circle, Leaves, 20, true, default, r * 2f);
        canopyHi = Shapes.Sprite(transform, "CanopyHi", Shapes.Circle, LeavesHi, 21, true, new Vector2(-r * 0.25f, r * 0.25f), r * 1.1f);
        col = gameObject.AddComponent<CircleCollider2D>();
        col.radius = r * 0.85f;
    }

    public void Ignite()
    {
        if (burning || burnt) return;
        burning = true;
        burnTimer = S.treeBurnTime;
        flames = new SpriteRenderer[5];
        for (int i = 0; i < flames.Length; i++)
        {
            float a = i * Mathf.PI * 2f / flames.Length;
            var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * (i == 0 ? 0f : 0.55f);
            flames[i] = Shapes.Sprite(transform, "Fire", Shapes.Circle, new Color(1f, 0.55f, 0.1f), 22, false, p, radius * 0.6f);
        }
        fireLight = gameObject.AddComponent<Light2D>();
        fireLight.lightType = Light2D.LightType.Point;
        fireLight.color = new Color(1f, 0.55f, 0.2f);
        fireLight.intensity = 1.4f;
        fireLight.pointLightInnerRadius = 0.3f;
        fireLight.pointLightOuterRadius = 3.2f;
        fireLight.shadowsEnabled = false;
        GameManager.I.Popup(transform.position, "EN FEU !", new Color(1f, 0.6f, 0.2f), 1.1f);
    }

    void Update()
    {
        if (!burning) return;
        float dt = Time.deltaTime;
        burnTimer -= dt;
        float k = Mathf.Clamp01(burnTimer / S.treeBurnTime);   // 1 → 0
        float t = Time.time;

        canopy.color = Color.Lerp(new Color(0.15f, 0.1f, 0.08f), Leaves, k * k);
        canopyHi.color = Color.Lerp(new Color(0.25f, 0.12f, 0.05f), LeavesHi, k * k);
        canopy.transform.localScale = Vector3.one * radius * 2f * Mathf.Lerp(0.6f, 1f, k);
        canopyHi.transform.localScale = Vector3.one * radius * 1.1f * Mathf.Lerp(0.5f, 1f, k);
        for (int i = 0; i < flames.Length; i++)
        {
            float n = Mathf.PerlinNoise(t * 6f + i * 3.1f, noise);
            flames[i].transform.localScale = Vector3.one * radius * (0.45f + 0.5f * n) * (0.5f + 0.5f * Mathf.Sin(Mathf.PI * (1f - k) + 0.3f));
            flames[i].color = Color.Lerp(new Color(1f, 0.3f, 0.05f), new Color(1f, 0.85f, 0.3f), n);
        }
        fireLight.pointLightOuterRadius = (2.6f + 1.2f * Mathf.PerlinNoise(t * 4f, noise)) * Mathf.Lerp(0.4f, 1f, k);

        // Le feu brûle les bougies au contact
        var gm = GameManager.I;
        if (gm.Playing)
            foreach (var team in gm.teams)
            {
                var c = team.candle;
                if (c.Targetable && (c.Pos - (Vector2)transform.position).magnitude < radius + S.radius + 0.45f)
                    c.Damage(S.fireDamagePerSecond * dt);
            }

        if (burnTimer <= 0f) Extinguish();
    }

    void Extinguish()
    {
        burning = false;
        burnt = true;
        Destroy(col);
        Destroy(fireLight);
        foreach (var f in flames) Destroy(f.gameObject);
        Destroy(canopy.gameObject);
        Destroy(canopyHi.gameObject);
        trunk.color = new Color(0.16f, 0.13f, 0.12f);
        trunk.sortingOrder = -8;
        Shapes.Sprite(transform, "Ash", Shapes.Circle, new Color(0.12f, 0.11f, 0.11f, 0.7f), -9, true, default, radius * 1.7f);
    }
}
