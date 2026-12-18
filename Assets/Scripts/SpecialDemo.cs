using UnityEngine;
using UnityEngine.UI;

/// <summary>Petite scène animée en boucle (320 × 78) qui montre une capacité spéciale : votre bougie, l'ennemi, l'effet.</summary>
public class SpecialDemo
{
    public readonly RectTransform root;
    readonly Image me, foe, meFlame, foeFlame, meTip, foeTip, ring, beam, wall, mark, slash;
    readonly Image meHp, foeHp, meHpBack, foeHpBack;
    readonly Text note;
    readonly Color team, enemy;
    static readonly Color Gold = new Color(1f, 0.82f, 0.35f);

    public SpecialDemo(Transform parent, Vector2 pos, Color teamColor, Color enemyColor)
    {
        team = teamColor;
        enemy = enemyColor;
        root = UI.Rect(parent, "Demo", pos, new Vector2(320, 78));
        UI.RoundMask(UI.Img(root, "Floor", Shapes.Square, new Color(0.13f, 0.115f, 0.1f), Vector2.zero, new Vector2(320, 78)), 8);
        wall = UI.Img(root, "Wall", Shapes.Square, new Color(0.42f, 0.38f, 0.34f), new Vector2(150, 0), new Vector2(14, 62));
        ring = UI.Img(root, "Ring", Shapes.ThinRing, Color.white, Vector2.zero, new Vector2(60, 60));
        beam = UI.Img(root, "Beam", Shapes.Square, Gold, Vector2.zero, new Vector2(100, 3));
        (foe, foeFlame, foeTip) = Candle(enemy);
        (me, meFlame, meTip) = Candle(team);
        slash = UI.Img(root, "Slash", Shapes.Arc, Color.white, Vector2.zero, new Vector2(40, 40));
        mark = UI.Img(root, "Mark", Shapes.Icon("mark"), new Color(0.65f, 1f, 0.5f), Vector2.zero, new Vector2(18, 18));
        (meHpBack, meHp) = Bar(team);
        (foeHpBack, foeHp) = Bar(enemy);
        note = UI.Label(root, "", new Vector2(0, -29), new Vector2(310, 18), 13, Gold, TextAnchor.MiddleCenter, true);
        note.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
    }

    (Image, Image, Image) Candle(Color c)
    {
        var body = UI.Img(root, "Candle", Shapes.Circle, Color.Lerp(c, Color.white, 0.25f), Vector2.zero, new Vector2(28, 28));
        var tip = UI.Img(root, "Tip", Shapes.Triangle, c, Vector2.zero, new Vector2(12, 12));
        var flame = UI.Img(root, "Flame", Shapes.Circle, new Color(1f, 0.85f, 0.45f), Vector2.zero, new Vector2(11, 11));
        return (body, flame, tip);
    }

    (Image, Image) Bar(Color c)
    {
        var back = UI.Img(root, "HpBack", Shapes.Square, new Color(0, 0, 0, 0.8f), Vector2.zero, new Vector2(36, 6));
        var fill = UI.Img(root, "Hp", Shapes.Square, c, Vector2.zero, new Vector2(34, 4), new Vector2(0f, 0.5f));
        return (back, fill);
    }

    static float K(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));

    static void Put(Image body, Image flame, Image tip, Image hpBack, Image hp, float x, float y, float dir, float life, bool visible)
    {
        body.enabled = flame.enabled = tip.enabled = hpBack.enabled = hp.enabled = visible;
        var p = new Vector2(x, y);
        body.rectTransform.anchoredPosition = flame.rectTransform.anchoredPosition = p;
        tip.rectTransform.anchoredPosition = p + new Vector2(19f * dir, 0);
        tip.rectTransform.localRotation = Quaternion.Euler(0, 0, -90f * dir);
        hpBack.rectTransform.anchoredPosition = p + new Vector2(0, 23);
        hp.rectTransform.anchoredPosition = p + new Vector2(-17, 23);
        hp.rectTransform.sizeDelta = new Vector2(34f * Mathf.Clamp01(life), 4);
    }

    void Ring(bool on, float x, float y, float size, Color c)
    {
        ring.enabled = on;
        ring.rectTransform.anchoredPosition = new Vector2(x, y);
        ring.rectTransform.sizeDelta = Vector2.one * size;
        ring.color = c;
    }

    void Beam(bool on, float x0, float x1, float y, float thick, Color c)
    {
        beam.enabled = on;
        beam.rectTransform.anchoredPosition = new Vector2((x0 + x1) / 2f, y);
        beam.rectTransform.sizeDelta = new Vector2(Mathf.Abs(x1 - x0), thick);
        beam.color = c;
    }

    void Slash(bool on, float x, float y)
    {
        slash.enabled = on;
        slash.rectTransform.anchoredPosition = new Vector2(x, y);
        slash.rectTransform.localRotation = Quaternion.Euler(0, 0, -90f);
    }

    public void Update(bool mover, int cls)
    {
        const float y = 4f;
        float t = Mathf.Repeat(Time.time, 3f);
        float mx = -90f, fx = 60f, fdir = -1f, mLife = 0.6f, fLife = 1f;
        float shake = Mathf.Sin(Time.time * 45f) * 2f;
        bool seen = true;
        string txt = "";
        me.color = Color.Lerp(team, Color.white, 0.25f);
        wall.enabled = mark.enabled = false;
        Ring(false, 0, 0, 0, Color.clear);
        Beam(false, 0, 0, 0, 0, Color.clear);
        Slash(false, 0, 0);

        if (mover)
            switch ((MoverClass)cls)
            {
                case MoverClass.Tank:
                    wall.enabled = true;
                    mx = Mathf.Lerp(-90f, 26f, K(t, 0.6f, 0.95f));
                    fx = Mathf.Lerp(56f, 127f, K(t, 0.95f, 1.2f));
                    Ring(t > 0.5f && t < 1.05f, mx, y, 44, new Color(0.75f, 0.9f, 1f));
                    if (t > 1.2f) { fx += shake * (1f - K(t, 1.2f, 2.6f)); fLife = 0.75f; txt = "CONTRE LE MUR : ÉTOURDI"; }
                    else if (t > 0.6f) txt = "AUCUN DÉGÂT REÇU";
                    break;
                case MoverClass.Magicien:
                    fx = Mathf.Lerp(120f, 52f, K(t, 0.5f, 1.1f));
                    mx = 20f;
                    if (t < 2f) Ring(t > 0.3f, mx, y, 62 + Mathf.Sin(Time.time * 12f) * 2f, new Color(0.8f, 0.65f, 1f));
                    else { mx = -125f; Ring(t < 2.3f, mx, y, Mathf.Lerp(20f, 70f, K(t, 2f, 2.3f)), new Color(0.8f, 0.65f, 1f)); }
                    seen = t < 1.95f || t > 2.05f;
                    if (t > 1.1f) fx += shake * 0.8f;
                    txt = t > 2f ? "TÉLÉPORTÉ LOIN DE LUI" : t > 1.1f ? "IL ENTRE DANS LE CERCLE : ÉTOURDI" : t > 0.3f ? "VOUS ATTENDEZ…" : "";
                    break;
                default:
                    fx = 20f;
                    if (t < 1.2f) { mx += t > 0.3f ? shake * 0.5f : 0f; txt = t > 0.3f ? "PRÉPARATION…" : ""; }
                    else { mx = Mathf.Lerp(-90f, 62f, K(t, 1.2f, 1.32f)); txt = "DERRIÈRE LUI !"; }
                    Beam(t > 1.2f && t < 1.5f, -90f, mx, y, 8, new Color(team.r, team.g, team.b, 0.5f));
                    // l'ennemi regarde vers la gauche ; une fois derrière lui, la bougie regarde son dos
                    if (t > 1.32f)
                    {
                        bool hit = t > 1.8f && t < 1.95f || t > 2.2f && t < 2.35f;
                        Slash(hit, 40f, y);
                        slash.rectTransform.localRotation = Quaternion.Euler(0, 0, 90f);
                        fLife = t > 2.2f ? 0.5f : t > 1.8f ? 0.75f : 1f;
                        Put(me, meFlame, meTip, meHpBack, meHp, mx, y, -1f, mLife, true);
                        Put(foe, foeFlame, foeTip, foeHpBack, foeHp, fx, y, -1f, fLife, true);
                        note.text = txt;
                        return;
                    }
                    break;
            }
        else
            switch ((FighterClass)cls)
            {
                case FighterClass.Guerrier:
                {
                    mx = -20f; fx = 28f;
                    bool on = t > 0.4f;
                    if (on) { me.color = Color.Lerp(team, new Color(1f, 0.4f, 0.15f), 0.6f + 0.3f * Mathf.Sin(Time.time * 14f)); Ring(true, mx, y, 42 + Mathf.Sin(Time.time * 14f) * 3f, new Color(1f, 0.5f, 0.2f)); txt = "PLUS RAPIDE ET PLUS FORT"; }
                    float h = t - 0.8f;
                    Slash(h > 0f && h < 1.8f && Mathf.Repeat(h, 0.6f) < 0.14f, 8f, y);
                    fLife = 1f - 0.27f * Mathf.Clamp(Mathf.Ceil(h / 0.6f), 0, 3);
                    break;
                }
                case FighterClass.Mage:
                    mx = -125f; fx = 120f;
                    if (t > 0.4f && t < 1.1f) { Beam(true, mx + 20f, fx - 16f, y, 3, new Color(Gold.r, Gold.g, Gold.b, 0.6f)); txt = "VISÉE…"; }
                    else if (t >= 1.1f)
                    {
                        Beam(t < 1.4f, mx + 20f, fx - 16f, y + shake, 9, new Color(1f, 0.97f, 0.65f));
                        fx += shake * 0.8f;
                        txt = "ÉTOURDI, MÊME À L'AUTRE BOUT";
                    }
                    break;
                default:
                {
                    mx = -18f; fx = 22f; mLife = 0.35f;
                    Slash(t > 0.4f && t < 0.55f || t > 1.2f && t < 1.32f || t > 1.6f && t < 1.72f || t > 2f && t < 2.12f, 4f, y);
                    if (t > 0.45f) { mark.enabled = true; mark.rectTransform.anchoredPosition = new Vector2(fx + 28f, y + 14f); txt = "ENNEMI MARQUÉ"; }
                    int n = t > 2f ? 3 : t > 1.6f ? 2 : t > 1.2f ? 1 : 0;
                    fLife = 0.95f - 0.24f * n;
                    mLife += 0.17f * n;
                    if (n > 0) txt = "VOS COUPS VOUS SOIGNENT";
                    break;
                }
            }
        Put(me, meFlame, meTip, meHpBack, meHp, mx, y, 1f, mLife, seen);
        Put(foe, foeFlame, foeTip, foeHpBack, foeHp, fx, y, fdir, fLife, true);
        note.text = txt;
    }
}
