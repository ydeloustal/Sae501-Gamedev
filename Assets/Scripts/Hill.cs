using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// King of the Hill : grande bougie au centre. Rester SEUL dans la zone pousse la flamme vers sa couleur
/// (zone contestée = rien ne bouge). Flamme à notre couleur → on marque des points tant qu'on la garde ;
/// l'adversaire doit d'abord la ramener au neutre, puis à sa couleur.
/// </summary>
public class Hill : MonoBehaviour
{
    public static readonly Color NeutralFlame = new Color(1f, 0.85f, 0.55f);
    const int DotCount = 28;

    /// <summary>-1 = flamme bleue, +1 = flamme rouge (Team.index 0 = bleu → -1).</summary>
    public float progress;
    public Team owner;
    public bool contested;
    public Team capturer;
    /// <summary>Un seul point est actif à la fois (ils alternent tous les hillSwitchEvery points).</summary>
    public bool active = true;

    SpriteRenderer zone, floorFill, wave, body, flame, flameCore;
    float openedAt = -99f;
    SpriteRenderer[] dots;
    Light2D lamp;
    float noise;

    static CombatSettings S => GameManager.I.settings;
    static float Sign(Team t) => t.index == 0 ? -1f : 1f;

    public void Init()
    {
        noise = Random.value * 50f;
        zone = Shapes.Sprite(transform, "Zone", Shapes.ThinRing, new Color(1, 1, 1, 0.35f), -5, false, default, S.hillRadius * 2f);
        floorFill = Shapes.Sprite(transform, "ZoneFloor", Shapes.Circle, new Color(1f, 0.9f, 0.7f, 0.06f), -6, false, default, S.hillRadius * 2f);
        // Onde qui s'élargit quand la zone s'ouvre
        wave = Shapes.Sprite(transform, "Wave", Shapes.Ring, NeutralFlame, -3, false, default, 1f);
        wave.enabled = false;
        dots = new SpriteRenderer[DotCount];
        for (int i = 0; i < DotCount; i++)
        {
            float a = Mathf.PI / 2f - i * Mathf.PI * 2f / DotCount;   // dans le sens horaire depuis le haut
            var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (S.hillRadius + 0.22f);
            dots[i] = Shapes.Sprite(transform, "Dot", Shapes.Circle, new Color(1, 1, 1, 0.15f), -4, false, p, 0.16f);
        }
        body = Shapes.Sprite(transform, "BigCandle", Shapes.Circle, new Color(0.95f, 0.9f, 0.8f), 8, true, default, 1.2f);
        Shapes.Sprite(transform, "Wick", Shapes.Circle, new Color(0.2f, 0.15f, 0.1f), 9, true, default, 0.18f);
        flame = Shapes.Sprite(transform, "Flame", Shapes.Circle, NeutralFlame, 13, false, default, 0.5f);
        flameCore = Shapes.Sprite(transform, "FlameCore", Shapes.Circle, Color.white, 14, false, default, 0.22f);

        var col = gameObject.AddComponent<CircleCollider2D>();
        col.radius = 0.55f;

        lamp = gameObject.AddComponent<Light2D>();
        lamp.lightType = Light2D.LightType.Point;
        lamp.pointLightInnerRadius = 0.4f;
        lamp.pointLightOuterRadius = 3.2f;
        lamp.intensity = 0.8f;
        lamp.falloffIntensity = 0.6f;
        lamp.shadowsEnabled = S.shadows;
        lamp.shadowIntensity = 0.85f;
    }

    public void SetShadows(bool on) => lamp.shadowsEnabled = on;

    public void SetActive(bool on)
    {
        if (on && !active) openedAt = Time.time;
        active = on;
        progress = 0f;
        owner = null;
        contested = false;
        capturer = null;
    }

    public bool InZone(Candle c) => c.Targetable && (c.Pos - (Vector2)transform.position).magnitude <= S.hillRadius;

    void Update()
    {
        var gm = GameManager.I;
        contested = false;
        capturer = null;
        if (gm.Playing && active)
        {
            bool blue = InZone(gm.teams[0].candle), red = InZone(gm.teams[1].candle);
            contested = blue && red;
            if (blue ^ red)
            {
                Team t = blue ? gm.teams[0] : gm.teams[1];
                float target = Sign(t);
                if (!Mathf.Approximately(progress, target)) capturer = t;
                progress = Mathf.MoveTowards(progress, target, Time.deltaTime / S.captureTime);
            }

            Team before = owner;
            if (progress >= 1f) owner = gm.teams[1];
            else if (progress <= -1f) owner = gm.teams[0];
            else if (owner != null && progress * Sign(owner) <= 0f) owner = null;   // ramenée au neutre

            if (owner != before)
            {
                if (owner != null) gm.hud.Announce("ZONE PRISE PAR " + owner.name + " !", owner.color);
                else gm.hud.Announce("ZONE NEUTRE", NeutralFlame);
            }
            if (owner != null) owner.score = Mathf.Min(S.scoreToWin, owner.score + S.pointsPerSecond * Time.deltaTime);
        }
        UpdateVisuals(gm);
    }

    public Color FlameColor(GameManager gm)
    {
        float a = Mathf.Abs(progress);
        Color team = progress < 0 ? gm.teams[0].color : gm.teams[1].color;
        return Color.Lerp(NeutralFlame, team, a);
    }

    void UpdateVisuals(GameManager gm)
    {
        float n = Mathf.PerlinNoise(Time.time * 5f, noise);
        float since = Time.time - openedAt;
        wave.enabled = active && since < 1.6f;
        if (wave.enabled)
        {
            float k = since / 1.6f;
            wave.transform.localScale = Vector3.one * Mathf.Lerp(1.2f, S.hillRadius * 3.2f, k);
            wave.color = new Color(NeutralFlame.r, NeutralFlame.g, NeutralFlame.b, 1f - k);
        }
        if (!active)
        {
            // Zone fermée : bougie éteinte, aucun cercle (rien à capturer)
            flame.transform.localScale = Vector3.zero;
            flameCore.transform.localScale = Vector3.zero;
            lamp.color = new Color(1f, 0.5f, 0.2f);
            lamp.pointLightOuterRadius = 1.2f;
            lamp.intensity = 0.2f;
            for (int i = 0; i < DotCount; i++) dots[i].color = Color.clear;
            zone.color = Color.clear;
            floorFill.color = Color.clear;
            body.color = new Color(0.45f, 0.43f, 0.4f);
            return;
        }
        float a = Mathf.Abs(progress);
        Color fc = FlameColor(gm);
        float size = 0.45f + 0.35f * a + 0.08f * n;
        flame.transform.localScale = Vector3.one * size;
        flame.color = fc;
        flameCore.transform.localScale = Vector3.one * size * 0.45f;
        lamp.color = fc;
        lamp.pointLightOuterRadius = (3.2f + 2.8f * a) * (1f + (n - 0.5f) * 0.08f);
        lamp.intensity = 0.8f + 0.4f * a;

        int lit = Mathf.RoundToInt(a * DotCount);
        for (int i = 0; i < DotCount; i++)
            dots[i].color = i < lit ? fc : new Color(1, 1, 1, 0.15f);

        Color zc;
        if (contested) zc = Color.Lerp(new Color(1f, 0.5f, 0.1f, 0.4f), new Color(1f, 0.5f, 0.1f, 0.9f), Mathf.PingPong(Time.time * 4f, 1f));
        else if (capturer != null) zc = new Color(capturer.color.r, capturer.color.g, capturer.color.b, 0.75f);
        else if (owner != null) zc = new Color(owner.color.r, owner.color.g, owner.color.b, 0.45f);
        else zc = new Color(1, 1, 1, 0.35f);
        zone.color = zc;
        // Sol de la zone : bien visible, teinté par l'équipe qui la tient, pulse quand elle s'ouvre
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f);
        Color floor = owner != null ? owner.color : capturer != null ? capturer.color : NeutralFlame;
        floorFill.color = new Color(floor.r, floor.g, floor.b, (owner != null ? 0.22f : 0.12f) + 0.06f * pulse + (since < 3f ? 0.15f : 0f));
        body.color = owner != null ? Color.Lerp(new Color(0.95f, 0.9f, 0.8f), owner.color, 0.25f) : new Color(0.95f, 0.9f, 0.8f);
    }
}
