using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Explications avant la première partie, une copie par place (1040 × 320) :
/// page 1 = qui déplace et qui attaque (on essaie ses 3 boutons), page 2 = la capacité spéciale (Gauche + Droite), page 3 = comment gagner.
/// </summary>
public class BriefingPanel
{
    public readonly RectTransform root;
    readonly GameManager gm;
    readonly PlayerSlot slot;
    readonly Text title, footer;
    readonly GameObject[] pages = new GameObject[4];
    readonly Image[] dots = new Image[3];

    // Page 1 : une bougie, deux joueurs
    class Box { public Image frame; public Image[] keys = new Image[3], icons = new Image[3], ticks = new Image[3]; }
    readonly Box mine, theirs;
    readonly RectTransform candle;
    readonly Image candleFlame, slash;
    float angle = 90f, forward, strike;

    // Page 2 : Gauche + Droite
    readonly Image[] chord = new Image[2];
    readonly Image star;
    readonly Text chordText;

    // Page 3 : but du jeu
    readonly Image zoneFill, zoneRing, zoneMe, killFlame, killSmoke;
    readonly Text zonePlus, killPlus, waitText;

    static readonly Color Panel = new Color(0.043f, 0.043f, 0.078f, 1f), CardBg = new Color(0.086f, 0.086f, 0.12f), KeyBg = new Color(0.2f, 0.2f, 0.27f);
    static readonly Color Gold = new Color(1f, 0.82f, 0.35f), Dim = new Color(0.72f, 0.72f, 0.78f), Ink = new Color(0.043f, 0.043f, 0.078f), Green = new Color(0.45f, 0.9f, 0.5f);

    public BriefingPanel(Transform parent, GameManager manager, PlayerSlot s)
    {
        gm = manager;
        slot = s;
        Color tc = s.team.color;
        root = UI.Rect(parent, "Briefing", Vector2.zero, new Vector2(1040, 320), new Vector2(0.5f, 0f));
        UI.Round(UI.Img(root, "Accent", Shapes.Square, tc, Vector2.zero, new Vector2(1040, 320)), 14);
        UI.Round(UI.Img(root, "Bg", Shapes.Square, Panel, new Vector2(0, -2.5f), new Vector2(1040, 315)), 14);
        title = UI.Label(root, "", new Vector2(0, 128), new Vector2(980, 34), 27, Color.white, TextAnchor.MiddleCenter, true);
        footer = UI.Label(root, "", new Vector2(0, -136), new Vector2(980, 26), 19, Gold, TextAnchor.MiddleCenter, true);
        for (int i = 0; i < 3; i++) dots[i] = UI.Img(root, "Dot", Shapes.Circle, Dim, new Vector2(466 + i * 17, 140), new Vector2(10, 10));
        for (int i = 0; i < 4; i++) pages[i] = UI.Rect(root, "Page" + i, Vector2.zero, Vector2.zero).gameObject;

        // ----- Page 1 -----
        var p = pages[0].transform;
        bool mover = gm.IsMover(s);
        mine = MakeBox(p, -335, s, true);
        theirs = MakeBox(p, 335, s.Partner, false);
        candle = UI.Rect(p, "Candle", new Vector2(0, 6), Vector2.zero);
        UI.Img(candle, "Glow", Shapes.Glow, new Color(tc.r, tc.g, tc.b, 0.5f), Vector2.zero, new Vector2(230, 230));
        UI.Img(candle, "Body", Shapes.Circle, Color.Lerp(tc, Color.white, 0.4f), Vector2.zero, new Vector2(84, 84));
        UI.Img(candle, "Ring", Shapes.Ring, tc, Vector2.zero, new Vector2(92, 92));
        UI.Img(candle, "Tip", Shapes.Triangle, tc, new Vector2(0, 60), new Vector2(30, 30));
        slash = UI.Img(candle, "Slash", Shapes.Arc, Color.white, new Vector2(0, 34), new Vector2(130, 130));
        candleFlame = UI.Img(candle, "Flame", Shapes.Circle, new Color(1f, 0.82f, 0.4f), Vector2.zero, new Vector2(32, 32));
        UI.Label(p, mover ? "Votre coéquipier frappe là où\npointe la flèche : tournez-la bien !" : "Vous frappez là où pointe la flèche :\ndites à votre coéquipier où tourner !",
                 new Vector2(0, -92), new Vector2(300, 44), 16, Dim, TextAnchor.MiddleCenter);

        // ----- Page 2 -----
        p = pages[1].transform;
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -150 : 150;
            chord[i] = UI.Round(UI.Img(p, "Key", Shapes.Square, KeyBg, new Vector2(x, 34), new Vector2(150, 92)), 18);
            UI.Img(chord[i].transform, "Arrow", Shapes.Icon(i == 0 ? "left" : "right"), Color.white, new Vector2(0, 12), new Vector2(44, 44));
            UI.Label(chord[i].transform, i == 0 ? "GAUCHE" : "DROITE", new Vector2(0, -30), new Vector2(150, 22), 18, Color.white, TextAnchor.MiddleCenter, true);
        }
        UI.Label(p, "+", new Vector2(0, 34), new Vector2(100, 80), 64, Gold, TextAnchor.MiddleCenter, true);
        star = UI.Img(p, "Star", Shapes.Icon("star"), Gold, new Vector2(0, 34), new Vector2(10, 10));
        chordText = UI.Label(p, "", new Vector2(0, -40), new Vector2(960, 28), 22, Color.white, TextAnchor.MiddleCenter, true);
        UI.Label(p, "C'est votre coup le plus puissant. Il change selon la classe que vous allez choisir,\npuis il met une dizaine de secondes à se recharger.",
                 new Vector2(0, -86), new Vector2(960, 50), 18, Dim, TextAnchor.MiddleCenter);

        // ----- Page 3 -----
        p = pages[2].transform;
        var S = gm.settings;
        var foe = gm.OtherTeam(s.team).color;
        var a = Card(p, -340, "1", "ÉTEIGNEZ L'ENNEMI", $"Sa bougie s'éteint à 0 PV :\n<color=#FFD159>+{S.killPoints:0} point</color>. Elle se rallume ensuite.");
        UI.Img(a, "Foe", Shapes.Circle, Color.Lerp(foe, Color.white, 0.25f), new Vector2(0, 34), new Vector2(46, 46));
        killFlame = UI.Img(a, "Flame", Shapes.Circle, new Color(1f, 0.82f, 0.4f), new Vector2(0, 34), new Vector2(19, 19));
        killSmoke = UI.Img(a, "Smoke", Shapes.Glow, new Color(0.8f, 0.8f, 0.85f), new Vector2(0, 50), new Vector2(40, 40));
        killPlus = UI.Label(a, $"+{S.killPoints:0}", new Vector2(70, 40), new Vector2(80, 40), 32, tc, TextAnchor.MiddleCenter, true);

        var b = Card(p, 0, "2", $"PRENEZ LA ZONE, À {Clock(S.hillAppearAt)}", $"Au centre de la carte. Restez dedans\n<color=#FFD159>{S.captureTime:0} s, sans l'ennemi</color> : elle est à vous.");
        zoneFill = UI.Img(b, "ZoneFill", Shapes.Circle, Color.clear, new Vector2(0, 34), new Vector2(96, 96));
        zoneRing = UI.Img(b, "ZoneRing", Shapes.Ring, Color.white, new Vector2(0, 34), new Vector2(100, 100));
        zoneRing.type = Image.Type.Filled;
        zoneRing.fillMethod = Image.FillMethod.Radial360;
        zoneRing.fillOrigin = (int)Image.Origin360.Top;
        UI.Img(b, "BigCandle", Shapes.Circle, new Color(1f, 0.9f, 0.7f), new Vector2(0, 34), new Vector2(20, 20));
        zoneMe = UI.Img(b, "Me", Shapes.Circle, Color.Lerp(tc, Color.white, 0.25f), Vector2.zero, new Vector2(26, 26));

        var c = Card(p, 340, "3", "GARDEZ-LA", $"<color=#FFD159>+{S.pointsPerSecond:0} point par seconde</color>, même si vous\nen sortez, tant que l'ennemi ne la reprend pas.");
        UI.Img(c, "Zone", Shapes.Circle, new Color(tc.r, tc.g, tc.b, 0.4f), new Vector2(0, 34), new Vector2(96, 96));
        UI.Img(c, "ZoneRing", Shapes.Ring, tc, new Vector2(0, 34), new Vector2(100, 100));
        zonePlus = UI.Label(c, "+1", new Vector2(0, 34), new Vector2(120, 50), 36, Color.white, TextAnchor.MiddleCenter, true);
        zonePlus.gameObject.AddComponent<Outline>().effectColor = Color.black;
        UI.Label(p, $"{S.scoreToWin:0} points = 1 manche  ·  {S.roundsToWin} manches = victoire  ·  votre bougie fond : ramassez la cire blanche pour vous soigner",
                 new Vector2(0, -108), new Vector2(1000, 24), 17, Color.white, TextAnchor.MiddleCenter);

        // ----- Terminé -----
        UI.Label(pages[3].transform, "PRÊT !", new Vector2(0, 30), new Vector2(900, 100), 80, tc, TextAnchor.MiddleCenter, true);
        waitText = UI.Label(pages[3].transform, "", new Vector2(0, -50), new Vector2(900, 30), 21, Color.white, TextAnchor.MiddleCenter, true);
    }

    static string Clock(float s) => $"{(int)s / 60}:{(int)s % 60:00}";

    Box MakeBox(Transform p, float x, PlayerSlot who, bool me)
    {
        var b = new Box();
        Color tc = who.team.color;
        b.frame = UI.Round(UI.Img(p, "Frame", Shapes.Square, me ? Gold : new Color(0.25f, 0.25f, 0.32f), new Vector2(x, 6), new Vector2(340, 200)), 14);
        UI.Round(UI.Img(p, "Box", Shapes.Square, CardBg, new Vector2(x, 6), new Vector2(334, 194)), 12);
        bool mover = gm.IsMover(who);
        UI.Label(p, me ? $"VOUS ({who.Name})" : $"EN FACE DE VOUS ({who.Name})", new Vector2(x, 86), new Vector2(320, 22), 16, me ? Gold : Dim, TextAnchor.MiddleCenter, true);
        UI.Label(p, mover ? (me ? "VOUS DÉPLACEZ" : $"{who.Name} DÉPLACE") : (me ? "VOUS ATTAQUEZ" : $"{who.Name} ATTAQUE"), new Vector2(x, 54), new Vector2(320, 36), 30, Color.white, TextAnchor.MiddleCenter, true);
        string[] icons = mover ? new[] { "left", "up", "right" } : new[] { "kick", "block", "axe" };
        string[] labels = mover ? new[] { "Tourner", "Avancer", "Tourner" } : new[] { "Pousser", "Se défendre", "Frapper" };
        for (int i = 0; i < 3; i++)
        {
            float kx = x - 106 + 106 * i;
            b.keys[i] = UI.Round(UI.Img(p, "Key", Shapes.Square, KeyBg, new Vector2(kx, -6), new Vector2(68, 60)), 13);
            b.icons[i] = UI.Img(b.keys[i].transform, "Icon", Shapes.Icon(icons[i]), Color.white, Vector2.zero, new Vector2(36, 36));
            b.ticks[i] = UI.Img(b.keys[i].transform, "Tick", Shapes.Circle, Green, new Vector2(30, 26), new Vector2(17, 17));
            b.ticks[i].enabled = false;
            UI.Label(p, labels[i], new Vector2(kx, -50), new Vector2(104, 20), 15, Color.white, TextAnchor.MiddleCenter, true);
            string key = who.Key(i);
            UI.Label(p, i == 0 ? "gauche" : i == 1 ? "milieu" : "droite", new Vector2(kx, -69), new Vector2(104, 18), 13, Dim, TextAnchor.MiddleCenter);
            if (key != "") UI.Label(b.keys[i].transform, key, new Vector2(-24, -20), new Vector2(18, 14), 12, Dim, TextAnchor.MiddleCenter, true);
        }
        return b;
    }

    Transform Card(Transform p, float x, string num, string head, string text)
    {
        var r = UI.Rect(p, "Card", new Vector2(x, 6), new Vector2(326, 200));
        UI.Round(UI.Img(r, "Bg", Shapes.Square, CardBg, Vector2.zero, new Vector2(326, 200)), 12);
        UI.Img(r, "NumBg", Shapes.Circle, Gold, new Vector2(-143, 80), new Vector2(26, 26));
        UI.Label(r, num, new Vector2(-143, 80), new Vector2(26, 26), 17, Ink, TextAnchor.MiddleCenter, true);
        UI.Label(r, head, new Vector2(0, -33), new Vector2(316, 24), 18, Color.white, TextAnchor.MiddleCenter, true);
        UI.Label(r, text, new Vector2(0, -70), new Vector2(316, 44), 15, Dim, TextAnchor.MiddleCenter);
        return r;
    }

    public void Update()
    {
        int page = Mathf.Clamp(gm.briefPage[slot.seat], 0, 3);
        for (int i = 0; i < 4; i++) pages[i].SetActive(i == page);
        for (int i = 0; i < 3; i++) dots[i].color = i <= page ? Gold : new Color(0.3f, 0.3f, 0.36f);
        bool passed = gm.briefNext[slot.seat] > 0f;
        bool blink = Mathf.Repeat(Time.time, 1.2f) < 0.85f;
        footer.color = passed ? Green : Gold;
        switch (page)
        {
            case 0:
                title.text = "VOUS ÊTES <color=#FFD159>2</color> DANS LA MÊME BOUGIE";
                footer.text = passed ? "BRAVO !" : blink ? "ESSAYEZ VOS 3 BOUTONS" : "";
                Page1();
                break;
            case 1:
                title.text = "VOTRE CAPACITÉ SPÉCIALE";
                footer.text = passed ? "BRAVO !" : blink ? "ESSAYEZ MAINTENANT" : "";
                for (int i = 0; i < 2; i++)
                {
                    bool held = slot.Held(i * 2);
                    // les deux touches s'enfoncent ensemble : montre le geste
                    bool demo = !held && Mathf.Repeat(Time.time, 1.4f) > 0.9f;
                    chord[i].color = passed ? Green : held ? Gold : demo ? new Color(0.5f, 0.43f, 0.24f) : KeyBg;
                    chord[i].rectTransform.localScale = Vector3.one * (held || demo ? 0.94f : 1f);
                }
                star.enabled = passed;
                if (passed) star.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(150f, 70f, gm.briefNext[slot.seat]);
                chordText.text = "Appuyez sur GAUCHE et DROITE <color=#FFD159>EN MÊME TEMPS</color>";
                break;
            case 2:
                title.text = "COMMENT GAGNER";
                footer.text = blink ? "MILIEU : J'AI COMPRIS" : "";
                Page3();
                break;
            default:
                title.text = "";
                footer.text = "";
                int n = 0;
                foreach (var st in gm.seats) if (!st.ai && gm.briefPage[st.seat] >= 3) n++;
                waitText.text = $"En attente des autres joueurs…  ({n}/{gm.HumanCount})";
                break;
        }
    }

    void Page1()
    {
        Keys(mine, slot, gm.briefTried[slot.seat]);
        Keys(theirs, slot.Partner, 0);
        // la bougie répond aux deux joueurs du duo : chacun voit ce que fait l'autre
        var mv = slot.team.moverSlot;
        var at = slot.team.fighterSlot;
        bool mvOn = gm.briefPage[mv.seat] == 0, atOn = gm.briefPage[at.seat] == 0;
        float dt = Time.deltaTime;
        if (mvOn) angle += ((mv.Held(0) ? 1f : 0f) - (mv.Held(2) ? 1f : 0f)) * 200f * dt;
        forward = Mathf.MoveTowards(forward, mvOn && mv.Held(1) ? 1f : 0f, dt * 5f);
        strike = Mathf.MoveTowards(strike, 0f, dt * 4f);
        if (atOn && (at.Down(0) || at.Down(1) || at.Down(2))) strike = 1f;
        candle.localRotation = Quaternion.Euler(0, 0, angle - 90f);
        candle.anchoredPosition = new Vector2(0, 6) + new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)) * forward * 16f;
        slash.color = new Color(1f, 1f, 1f, strike);
        slash.rectTransform.localScale = Vector3.one * (1.15f - 0.35f * strike);
        candleFlame.rectTransform.sizeDelta = Vector2.one * (32f + 5f * Mathf.PerlinNoise(Time.time * 6f, slot.seat));
    }

    void Keys(Box b, PlayerSlot who, int tried)
    {
        for (int i = 0; i < 3; i++)
        {
            bool held = gm.briefPage[who.seat] == 0 && who.Held(i);
            b.keys[i].color = held ? Gold : KeyBg;
            b.icons[i].color = held ? Ink : Color.white;
            b.ticks[i].enabled = (tried & 1 << i) != 0;
        }
    }

    void Page3()
    {
        float t = Mathf.Repeat(Time.time, 3.2f);
        Color tc = slot.team.color;
        bool dead = t > 1f;
        killFlame.enabled = !dead;
        killSmoke.color = new Color(0.8f, 0.8f, 0.85f, dead ? 0.5f * (1f - Mathf.Clamp01((t - 1f) / 1f)) : 0f);
        killSmoke.rectTransform.anchoredPosition = new Vector2(0, 40 + Mathf.Clamp01(t - 1f) * 30f);
        killPlus.color = new Color(tc.r, tc.g, tc.b, dead ? 1f - Mathf.Clamp01((t - 2.2f) / 0.8f) : 0f);
        killPlus.rectTransform.anchoredPosition = new Vector2(70, 34 + Mathf.Clamp01(t - 1f) * 18f);

        float enter = Mathf.Clamp01(t / 0.6f), k = Mathf.Clamp01((t - 0.7f) / 1.6f);
        zoneMe.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-115f, -30f, enter), 34);
        zoneRing.fillAmount = k <= 0f ? 1f : k;
        zoneRing.color = k <= 0f ? new Color(1f, 0.85f, 0.55f) : tc;
        zoneFill.color = new Color(tc.r, tc.g, tc.b, 0.4f * k);

        float s = Mathf.Repeat(Time.time, 1f);
        zonePlus.rectTransform.anchoredPosition = new Vector2(0, 24 + 26f * s);
        zonePlus.color = new Color(1f, 1f, 1f, 1f - s * s);
    }
}
