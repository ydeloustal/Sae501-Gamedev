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

    SpriteRenderer zone, floorFill, wave, body, wick, flame, flameCore;
    // Textures V2 : cercle de la zone (neutre / équipe), grande bougie, autel éteint avant l'ouverture
    SpriteRenderer circleArt, candleArt, altarArt;
    // Lueurs additives : grand halo de la zone (couleur de l'équipe qui la tient) + cœur de la grande flamme
    SpriteRenderer haloWide, haloCore;
    bool textured;
    string folder, circleTex;
    float openedAt = -99f;
    SpriteRenderer[] dots;
    Light2D lamp, redGlow;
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
        wick = Shapes.Sprite(transform, "Wick", Shapes.Circle, new Color(0.2f, 0.15f, 0.1f), 9, true, default, 0.18f);
        folder = MapArt.Folder(GameManager.I.mapKind);
        textured = MapArt.Get(folder + "zone_cercle_neutre") != null;
        if (textured)
        {
            float k = S.hillRadius / 38f;   // le cercle d'art (rayon ~38 px) épouse le rayon de capture
            circleTex = folder + "zone_cercle_neutre";
            circleArt = MapArt.Place(transform, "ZoneArt", circleTex, -7, default, 128f * k);
            candleArt = MapArt.Place(transform, "BigCandleArt", folder + "zone_grande_bougie", 7, default, 64f * k);
            altarArt = MapArt.Place(transform, "Altar", folder + (GameManager.I.mapKind == MapKind.Maze ? "decor_autel_eteint" : "zone_autel_eteint"), -7, default, 64f * k * 0.85f);
            body.enabled = wick.enabled = false;
        }
        flame = Shapes.Sprite(transform, "Flame", Shapes.Circle, NeutralFlame, 13, false, default, 0.5f);
        flameCore = Shapes.Sprite(transform, "FlameCore", Shapes.Circle, Color.white, 14, false, default, 0.22f);

        var col = gameObject.AddComponent<CircleCollider2D>();
        col.radius = 0.55f;

        haloWide = Shapes.GlowSprite(transform, "Halo", Color.clear, -6, default, S.hillRadius * 3.2f);
        haloCore = Shapes.GlowSprite(transform, "HaloCore", Color.clear, 15, default, 1.6f);

        // Lumières de la zone (concept) : grande flamme #ff9a3a (2,9, rayon 160 px, hauteur 19 px) + lueur rouge (#ff3a2e, 0,5, 64 px, 12 px)
        lamp = ConceptLighting.Setup(gameObject.AddComponent<Light2D>(), ConceptLighting.Hex("#ff9a3a"), 2.9f, 160f, 19f, S.shadows);
        var rgo = new GameObject("RedGlow");
        rgo.transform.SetParent(transform, false);
        redGlow = ConceptLighting.Setup(rgo.AddComponent<Light2D>(), ConceptLighting.Hex("#ff3a2e"), 0.5f, 64f, 12f);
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
            // zone fermée : autel éteint, à peine une braise
            lamp.color = ConceptLighting.Hex("#ff9a3a");
            lamp.pointLightOuterRadius = 30f * ConceptLighting.ArtPx;
            lamp.intensity = 0.2f;
            redGlow.enabled = false;
            haloWide.color = haloCore.color = Color.clear;
            for (int i = 0; i < DotCount; i++) dots[i].color = Color.clear;
            zone.color = Color.clear;
            floorFill.color = Color.clear;
            body.color = new Color(0.45f, 0.43f, 0.4f);
            if (textured) { altarArt.gameObject.SetActive(true); circleArt.gameObject.SetActive(false); candleArt.gameObject.SetActive(false); }
            return;
        }
        if (textured)
        {
            altarArt.gameObject.SetActive(false);
            circleArt.gameObject.SetActive(true);
            candleArt.gameObject.SetActive(true);
            string want = folder + (owner == null ? "zone_cercle_neutre" : owner.index == 0 ? "zone_cercle_equipe_bleue" : "zone_cercle_equipe_rouge");
            if (want != circleTex) { circleTex = want; MapArt.SetSprite(circleArt, MapArt.Get(want)); }   // runes et flammes émissives à jour
        }
        float a = Mathf.Abs(progress);
        Color fc = FlameColor(gm);
        float size = 0.45f + 0.35f * a + 0.08f * n;
        flame.transform.localScale = Vector3.one * size;
        flame.color = fc;
        flameCore.transform.localScale = Vector3.one * size * 0.45f;
        // ouverte : la lumière du concept, teintée par l'équipe qui tient la zone, grandit avec la capture et crépite
        float fn = LightFlicker.FlameNoise(Time.time, 3.7f);
        lamp.color = Color.Lerp(ConceptLighting.Hex("#ff9a3a"), fc.linear, 0.35f);
        lamp.pointLightOuterRadius = 160f * ConceptLighting.ArtPx * (0.8f + 0.2f * a) * (1f + (n - 0.5f) * 0.06f);
        lamp.intensity = 2.9f * (0.8f + 0.2f * a) * (0.9f + 0.2f * fn);
        redGlow.enabled = true;
        redGlow.intensity = 0.5f * (0.85f + 0.3f * fn);

        // Lueur : la zone rayonne à la couleur de l'équipe qui la tient (orangé si personne), la flamme crépite
        float g = S.glowStrength;
        Color hc = owner != null ? Color.Lerp(owner.color, fc, 0.25f) : capturer != null ? Color.Lerp(capturer.color, fc, 0.5f) : new Color(1f, 0.55f, 0.2f);
        float open = since < 1.5f ? 1f + (1.5f - since) : 1f;   // éclat à l'ouverture
        hc.a = (0.1f + 0.15f * a) * g * (0.85f + 0.3f * fn) * open;   // voile léger : la lumière et l'émission du disque font l'essentiel
        haloWide.color = hc;
        haloWide.transform.localScale = Vector3.one * S.hillRadius * (3f + 0.25f * fn);
        haloCore.color = new Color(1f, 0.85f, 0.55f, 0.8f * g * (0.8f + 0.4f * fn));
        haloCore.transform.localScale = Vector3.one * (1.2f + 0.8f * a) * (0.9f + 0.2f * fn);

        int lit = Mathf.RoundToInt(a * DotCount);
        for (int i = 0; i < DotCount; i++)
            dots[i].color = i < lit ? fc : new Color(1, 1, 1, 0.15f);

        Color zc;
        if (contested) zc = Color.Lerp(new Color(1f, 0.5f, 0.1f, 0.4f), new Color(1f, 0.5f, 0.1f, 0.9f), Mathf.PingPong(Time.time * 4f, 1f));
        else if (capturer != null) zc = new Color(capturer.color.r, capturer.color.g, capturer.color.b, 0.75f);
        else if (owner != null) zc = new Color(owner.color.r, owner.color.g, owner.color.b, 0.45f);
        else zc = new Color(1, 1, 1, textured ? 0.12f : 0.35f);   // zone libre : le liseré d'or de la texture suffit
        zone.color = zc;
        // Sol de la zone : bien visible, teinté par l'équipe qui la tient, pulse quand elle s'ouvre
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f);
        Color floor = owner != null ? owner.color : capturer != null ? capturer.color : NeutralFlame;
        floorFill.color = new Color(floor.r, floor.g, floor.b, ((owner != null ? 0.22f : 0.12f) + 0.06f * pulse + (since < 3f ? 0.15f : 0f)) * (textured ? 0.3f : 1f));   // texture : voile léger, le cercle d'art reste lisible
        body.color = owner != null ? Color.Lerp(new Color(0.95f, 0.9f, 0.8f), owner.color, 0.25f) : new Color(0.95f, 0.9f, 0.8f);
    }
}
