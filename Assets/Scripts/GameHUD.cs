using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD en uGUI, un panneau par place à la table, placé de son côté et orienté vers le joueur
/// (J1 bas 0°, J2 haut 180°, J3 gauche -90°, J4 droite +90°).
/// Sélection : classe puis vote de carte. En jeu : gauche = classe, centre = les 3 boutons + capacité G+D, droite = PV.
/// </summary>
public class GameHUD : MonoBehaviour
{
    public const float RefWidth = 1920f, RefHeight = 1080f;
    /// <summary>Épaisseur (px) réservée au HUD sur chaque bord de l'écran.</summary>
    public const float BandPx = 170f;

    public static Font font, fontBold;
    GameManager gm;
    readonly SeatHUD[] seatHuds = new SeatHUD[4];
    // Centre de l'écran pendant la sélection : arène estompée, titre, joueurs prêts
    GameObject center;
    Text centerSub, centerCount;
    readonly Image[] pips = new Image[4];
    RectTransform popupLayer;
    readonly List<PopupItem> popups = new();

    class PopupItem { public Text text; public Vector2 world; public float t; public Color color; }

    public void Build(GameManager manager)
    {
        gm = manager;
        // Police de la DA : Pixelify Sans (licence OFL, Assets/Resources/Fonts) ; repli sur Rubik, puis sur la police intégrée
        font = Resources.Load<Font>("Fonts/PixelifySans-Regular");
        fontBold = Resources.Load<Font>("Fonts/PixelifySans-Bold");
        if (fontBold == null) fontBold = Resources.Load<Font>("Fonts/PixelifySans-SemiBold");
        if (font == null)
        {
            font = Resources.Load<Font>("Fonts/Rubik-Regular");
            fontBold = Resources.Load<Font>("Fonts/Rubik-Bold");
        }
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (fontBold == null) fontBold = font;
        Pix.Init();

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
        scaler.matchWidthOrHeight = 0.5f;

        popupLayer = UI.Rect(transform, "Popups", Vector2.zero, Vector2.zero);
        popupLayer.anchorMin = Vector2.zero;
        popupLayer.anchorMax = Vector2.one;
        popupLayer.sizeDelta = Vector2.zero;

        BuildCenter();
        for (int i = 0; i < 4; i++) seatHuds[i] = new SeatHUD(transform, gm, gm.seats[i]);
    }

    void BuildCenter()
    {
        var box = UI.RoundMask(UI.Img(transform, "SelectCenter", Shapes.Square, new Color(0.06f, 0.06f, 0.1f, 1f), Vector2.zero, new Vector2(1240, 400)), 18);
        center = box.gameObject;
        var art = Resources.Load<Texture2D>("UI/arena-bg");
        if (art != null)
        {
            var raw = UI.Rect(box.transform, "Arena", Vector2.zero, new Vector2(1240, 400)).gameObject.AddComponent<RawImage>();
            raw.texture = art;
            raw.color = new Color(1, 1, 1, 0.22f);
            raw.raycastTarget = false;
            // recadrage « cover » : l'image garde ses proportions
            float aspect = (float)art.width / art.height, want = 1240f / 400f;
            raw.uvRect = aspect > want ? new Rect((1f - want / aspect) / 2f, 0f, want / aspect, 1f)
                                       : new Rect(0f, (1f - aspect / want) / 2f, 1f, aspect / want);
        }
        UI.Label(box.transform, "MELTOUT", new Vector2(0, 52), new Vector2(1000, 80), 64, new Color(1f, 0.82f, 0.35f), TextAnchor.MiddleCenter, true);
        centerSub = UI.Label(box.transform, "CHOIX DES CLASSES", new Vector2(0, -8), new Vector2(1000, 30), 22, Color.white, TextAnchor.MiddleCenter, true);
        for (int i = 0; i < 4; i++)
            pips[i] = UI.Img(box.transform, "Pip", Shapes.Circle, Color.gray, new Vector2(-80 + 28 * i, -56), new Vector2(18, 18));
        centerCount = UI.Label(box.transform, "", new Vector2(112, -56), new Vector2(160, 24), 18, new Color(0.79f, 0.79f, 0.84f), TextAnchor.MiddleLeft);
        center.SetActive(false);
    }

    void UpdateCenter()
    {
        var phase = gm.phase;
        bool roulette = phase == GameManager.Phase.MapRoulette;
        bool on = phase == GameManager.Phase.ModeSelect || phase == GameManager.Phase.Briefing || phase == GameManager.Phase.ClassSelect || phase == GameManager.Phase.MapSelect || roulette;
        center.SetActive(on);
        if (!on) return;
        if (roulette)
        {
            // Machine à sous : le nom défile, puis s'arrête sur la carte tirée
            string name = GameManager.MapNames[gm.rouletteIndex];
            centerSub.text = gm.RouletteStopped ? $"<color=#F0B545>{name} !</color>" : $"ÉGALITÉ : TIRAGE AU SORT…  <color=#F0B545>{name}</color>";
            for (int i = 0; i < 4; i++) pips[i].color = gm.seats[i].team.color;
            centerCount.text = "";
            return;
        }
        if (phase == GameManager.Phase.ModeSelect)
        {
            centerSub.text = gm.aiAsk >= 0 ? "2 JOUEURS CONTRE L'IA" : "COMBIEN DE JOUEURS ?";
            for (int i = 0; i < 4; i++)
                pips[i].color = gm.modeChoice == 0 || (gm.aiAsk >= 0 && gm.seats[i].team.index == gm.aiAsk) ? gm.seats[i].team.color : new Color(0.23f, 0.23f, 0.28f);
            centerCount.text = "";
            return;
        }
        bool brief = phase == GameManager.Phase.Briefing;
        bool[] done = phase == GameManager.Phase.ClassSelect ? gm.classDone : gm.mapDone;
        centerSub.text = brief ? "COMMENT JOUER" : phase == GameManager.Phase.ClassSelect ? "CHOIX DES CLASSES" : "VOTE DE LA CARTE";
        int n = 0;
        for (int i = 0; i < 4; i++)
        {
            bool ok = !gm.seats[i].ai && (brief ? gm.briefPage[i] >= 3 : done[i]);
            if (ok) n++;
            pips[i].enabled = !gm.seats[i].ai;
            pips[i].color = ok ? gm.seats[i].team.color : new Color(0.23f, 0.23f, 0.28f);
        }
        centerCount.text = $"{n} / {gm.HumanCount} prêts" + (gm.VsAI ? "  (+ IA)" : "");
    }

    /// <summary>Annonce brève affichée devant chaque joueur (orientée vers lui).</summary>
    public void Announce(string text, Color color)
    {
        foreach (var s in seatHuds) s.Announce(text, color);
    }

    /// <summary>Message court pour un seul joueur (action refusée…).</summary>
    public void Tell(PlayerSlot s, string text) => seatHuds[s.seat].Tell(text);

    /// <summary>Textes flottants désactivés (trop de bruit à l'écran) : les infos importantes passent par Announce et le HUD.</summary>
    public static bool PopupsEnabled = false;

    public void Popup(Vector2 world, string text, Color color, float scale)
    {
        if (!PopupsEnabled) return;
        Number(world, text, color, scale);
    }

    /// <summary>Chiffre flottant (dégâts, soin) : toujours affiché.</summary>
    public void Number(Vector2 world, string text, Color color, float scale)
    {
        var t = UI.Label(popupLayer, text, Vector2.zero, new Vector2(400, 60), Mathf.RoundToInt(28 * scale), color, TextAnchor.MiddleCenter, true);
        UI.Drop(t, new Color(0, 0, 0, 0.8f));
        popups.Add(new PopupItem { text = t, world = world, color = color });
    }

    void Update()
    {
        var cam = Camera.main;
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            var p = popups[i];
            p.t += Time.deltaTime;
            if (p.t >= 1f) { Destroy(p.text.gameObject); popups.RemoveAt(i); continue; }
            p.text.transform.position = cam.WorldToScreenPoint(p.world + Vector2.up * (0.5f + p.t * 0.9f));
            var c = p.color; c.a = 1f - p.t * p.t; p.text.color = c;
        }
        UpdateCenter();
        foreach (var s in seatHuds) s.Update();
    }
}

/// <summary>Petits utilitaires de construction uGUI.</summary>
public static class UI
{
    public static RectTransform Rect(Transform parent, string name, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static Image Img(Transform parent, string name, Sprite sprite, Color color, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        var rt = Rect(parent, name, pos, size, pivot);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = Pix.Pixelate(sprite, size);   // formes et icônes lisses → pixel art à leur taille d'affichage
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>Change le sprite d'une image en gardant le rendu pixel art (à la taille actuelle de l'image).</summary>
    public static void SetSprite(Image img, Sprite sprite) => img.sprite = Pix.Pixelate(sprite, img.rectTransform.sizeDelta);

    /// <summary>Ombre portée d'un pixel d'art (P px vers le bas à droite) : remplace les contours lisses des textes.</summary>
    public static void Drop(Graphic g, Color color)
    {
        var sh = g.gameObject.AddComponent<Shadow>();
        sh.effectColor = color;
        sh.effectDistance = new Vector2(Pix.P, -Pix.P);
    }

    /// <summary>Panneau de la DA : cadre d'un pixel d'art aux coins coupés, fond plein, découpé en 9.</summary>
    public static Image Frame(Transform parent, string name, Color line, Color fill, Vector2 pos, Vector2 size, Vector2? pivot = null, int chamfer = 2)
    {
        var img = Img(parent, name, Pix.Frame(line, fill, chamfer), Color.white, pos, size, pivot);
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f / Pix.P;
        return img;
    }

    public static Text Label(Transform parent, string text, Vector2 pos, Vector2 size, int fontSize, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, bool bold = false)
    {
        var rt = Rect(parent, "Text", pos, size);
        var t = rt.gameObject.AddComponent<Text>();
        t.text = text;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = anchor;
        SetBold(t, bold);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    /// <summary>Gras : vraie graisse Rubik Bold (gras synthétique seulement sans police dédiée).</summary>
    public static void SetBold(Text t, bool bold)
    {
        bool dedicated = GameHUD.fontBold != GameHUD.font;
        t.font = bold ? GameHUD.fontBold : GameHUD.font;
        t.fontStyle = bold && !dedicated ? FontStyle.Bold : FontStyle.Normal;
    }

    /// <summary>Coins « arrondis » de la DA pixel art : coins coupés en escalier (1 ou 2 pixels d'art selon le rayon demandé).</summary>
    public static Image Round(Image img, float radius)
    {
        img.sprite = Pix.Rounded(radius);
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f / Pix.P;
        return img;
    }

    /// <summary>Masque arrondi : les enfants (remplissages radiaux, barres) épousent la forme de l'image.</summary>
    public static Image RoundMask(Image img, float radius)
    {
        Round(img, radius);
        img.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        return img;
    }
}


/// <summary>Tout ce qu'affiche une place : titre, sélection de classe, vote de carte, HUD de jeu, compte à rebours, fin.</summary>
public class SeatHUD
{
    public readonly PlayerSlot slot;
    readonly GameManager gm;
    readonly RectTransform root;

    // HUD de jeu : panneau A2 en pixel art (rôle | 3 touches | capacité G + D | bougie intégrée)
    readonly GamePanelA2 game;

    // Sélection (1040 × 320) : cartes | fiche (stats, touches) | carte de capacité
    readonly RectTransform select;
    readonly Text selHeader, selHint, selName, selProfile, readyText;
    readonly Image readyBadge;
    readonly GameObject readyPanel;
    readonly Text readyBig, readyWait, readyRules, readyFooter;
    readonly Card[] cards = new Card[3];
    readonly KeyRow[] rows = new KeyRow[3];
    readonly Text[] barNames = new Text[3];
    readonly Image[] barPips = new Image[15];
    readonly Image spIcon;
    readonly Text spHeader, spCooldown, spName, spDesc;
    readonly GameObject spKeys, spIconBg;
    readonly Image[] spKeyCaps = new Image[2];
    readonly SpecialDemo demo;
    readonly BriefingPanel briefing;

    // Bandeau au-dessus du panneau de jeu : ce qu'il faut faire maintenant (rôle, zone)
    readonly RectTransform goal;
    readonly Image goalAccent, goalBar;
    readonly Text goalText;

    // Place tenue par l'ordinateur
    readonly Text aiLabel;
    readonly GameObject aiPanel;

    // Textes centraux (titre / décompte / résultat) et avis d'inactivité
    readonly Text big, sub, notice;

    float announceTimer;
    string announceText;
    Color announceColor;
    string tellText;
    float tellUntil;

    public void Tell(string text) { tellText = text; tellUntil = Time.time + 1.6f; }

    class Card { public RectTransform rt; public Image bg, frame, icon; public Text name, tag; }
    class KeyRow { public GameObject cap; public Image glyph; public Text letter, action, sub; }

    // Palette de la DA pixel art (voir Pix)
    static readonly Color PanelColor = Pix.PanelBg;
    static readonly Color CardBg = Pix.CardBg;
    static readonly Color CardOn = Pix.Hex("242b35");
    static readonly Color KeyEdge = Pix.Outline;
    static readonly Color Ink = Pix.PanelBg;
    static readonly Color TextDim = Pix.Dim;
    static readonly Color TextMute = Pix.Mute;
    static readonly Color Gold = Pix.Gold;
    static readonly Color SpecialBg = Pix.GoldBg;
    static readonly Color Warn = Pix.Hex("ff9a5c");

    /// <summary>Texte aligné à gauche dont le bord gauche est en <paramref name="left"/>.</summary>
    static Text L(Transform p, float left, float y, float w, float h, int size, Color c, bool bold, TextAnchor a = TextAnchor.MiddleLeft)
        => UI.Label(p, "", new Vector2(left + w / 2f, y), new Vector2(w, h), size, c, a, bold);

    static Text Fit(Text t, int min)
    {
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true;
        t.resizeTextMaxSize = t.fontSize;
        t.resizeTextMinSize = min;
        return t;
    }

    public SeatHUD(Transform canvas, GameManager manager, PlayerSlot s)
    {
        gm = manager;
        slot = s;
        root = UI.Rect(canvas, "Seat " + s.Name, Vector2.zero, Vector2.zero);
        Vector2 anchor; Vector2 pos;
        switch (s.seat)
        {
            case 0: anchor = new Vector2(0.5f, 0f); pos = new Vector2(0, 6); break;
            case 1: anchor = new Vector2(0.5f, 1f); pos = new Vector2(0, -6); break;
            case 2: anchor = new Vector2(0f, 0.5f); pos = new Vector2(6, 0); break;
            default: anchor = new Vector2(1f, 0.5f); pos = new Vector2(-6, 0); break;
        }
        root.anchorMin = root.anchorMax = anchor;
        root.anchoredPosition = pos;
        root.localRotation = Quaternion.Euler(0, 0, s.SeatRotation);
        Color tc = s.team.color;

        // ----- HUD de jeu (repère du joueur : +y vers le centre de l'écran) -----
        game = new GamePanelA2(root, gm, s);

        // ----- Sélection -----
        select = UI.Rect(root, "Select", Vector2.zero, new Vector2(1040, 320), new Vector2(0.5f, 0f));
        UI.Frame(select, "Frame", tc, PanelColor, Vector2.zero, new Vector2(1040, 320));
        selHeader = L(select, -498, 131, 700, 26, 19, tc, true);
        selHint = L(select, 160, 131, 340, 24, 15, TextDim, false, TextAnchor.MiddleRight);
        readyBadge = UI.Round(UI.Img(select, "Ready", Shapes.Square, Gold, new Vector2(448, 131), new Vector2(100, 24)), 12);
        readyText = UI.Label(readyBadge.transform, "", Vector2.zero, new Vector2(100, 24), 13, Ink, TextAnchor.MiddleCenter, true);

        // Cartes, empilées à gauche
        for (int i = 0; i < 3; i++)
        {
            var c = new Card { rt = UI.Rect(select, "Card", new Vector2(-393, 68 - 86 * i), new Vector2(216, 78)) };
            c.frame = UI.Round(UI.Img(c.rt, "Frame", Shapes.Square, Gold, Vector2.zero, new Vector2(216, 78)), 12);
            c.bg = UI.Round(UI.Img(c.rt, "Bg", Shapes.Square, CardBg, Vector2.zero, new Vector2(212, 74)), 10);
            UI.Round(UI.Img(c.rt, "IconBg", Shapes.Square, Ink, new Vector2(-77, 0), new Vector2(42, 42)), 10);
            c.icon = UI.Img(c.rt, "Icon", Shapes.Square, Color.white, new Vector2(-77, 0), new Vector2(28, 28));
            c.name = Fit(L(c.rt, -48, 11, 150, 24, 19, Color.white, true), 12);
            c.tag = Fit(L(c.rt, -48, -13, 150, 20, 14, Gold, false), 9);
            cards[i] = c;
        }

        // Fiche : nom, phrase, jauges, une ligne par bouton
        selName = Fit(L(select, -268, 94, 418, 34, 27, Color.white, true), 14);
        selProfile = Fit(L(select, -268, 67, 418, 22, 16, new Color(0.85f, 0.85f, 0.9f), false), 11);
        for (int i = 0; i < 3; i++)
        {
            float x = -268 + 142 * i;
            barNames[i] = L(select, x, 44, 130, 16, 12, TextDim, true);
            for (int k = 0; k < 5; k++) barPips[i * 5 + k] = UI.Round(UI.Img(select, "Pip", Shapes.Square, Gold, new Vector2(x + 11 + 25 * k, 30), new Vector2(22, 8)), 4);
        }
        for (int i = 0; i < 3; i++)
        {
            float y = -4 - 48 * i;
            var r = new KeyRow();
            var cap = UI.Round(UI.Img(select, "Key", Shapes.Square, KeyEdge, new Vector2(-248, y), new Vector2(40, 40)), 9);
            UI.Round(UI.Img(cap.transform, "Face", Shapes.Square, CardOn, new Vector2(0, 1.5f), new Vector2(40, 37)), 9);
            r.glyph = UI.Img(cap.transform, "Glyph", Shapes.Square, Color.white, new Vector2(0, 2), new Vector2(20, 20));
            r.letter = UI.Label(cap.transform, "", new Vector2(13, -13), new Vector2(14, 12), 10, TextDim, TextAnchor.MiddleCenter, true);
            r.cap = cap.gameObject;
            r.action = L(select, -218, y + 10, 372, 20, 16, Color.white, true);
            r.sub = Fit(L(select, -218, y - 10, 372, 20, 14, TextDim, false), 10);
            rows[i] = r;
        }

        // Capacité spéciale : grande carte à droite, avec une démonstration animée
        UI.Round(UI.Img(select, "SpFrame", Shapes.Square, new Color(1f, 0.82f, 0.35f, 0.55f), new Vector2(338, -19), new Vector2(348, 270)), 12);
        UI.Round(UI.Img(select, "SpBg", Shapes.Square, SpecialBg, new Vector2(338, -19), new Vector2(345, 267)), 11);
        spHeader = L(select, 178, 99, 200, 18, 13, Gold, true);
        spCooldown = L(select, 378, 99, 120, 18, 12, TextDim, false, TextAnchor.MiddleRight);
        var ib = UI.Round(UI.Img(select, "SpIconBg", Shapes.Square, Gold, new Vector2(194, 70), new Vector2(32, 32)), 8);
        spIconBg = ib.gameObject;
        spIcon = UI.Img(ib.transform, "SpIcon", Shapes.Square, Ink, Vector2.zero, new Vector2(22, 22));
        spName = Fit(L(select, 218, 70, 172, 26, 20, Gold, true), 12);
        var keys = UI.Rect(select, "SpKeys", new Vector2(450, 70), new Vector2(100, 34));
        spKeys = keys.gameObject;
        for (int k = 0; k < 2; k++)
        {
            spKeyCaps[k] = UI.Round(UI.Img(keys, "Key", Shapes.Square, Gold, new Vector2(k == 0 ? -27 : 27, 5), new Vector2(30, 26)), 6);
            UI.Img(spKeyCaps[k].transform, "Glyph", Shapes.Icon(k == 0 ? "left" : "right"), Ink, Vector2.zero, new Vector2(18, 18));
        }
        UI.Label(keys, "+", new Vector2(0, 5), new Vector2(20, 26), 19, Gold, TextAnchor.MiddleCenter, true);
        UI.Label(keys, "EN MÊME TEMPS", new Vector2(0, -15), new Vector2(110, 14), 11, Gold, TextAnchor.MiddleCenter, true);
        demo = new SpecialDemo(select, new Vector2(338, 10), tc, gm.OtherTeam(s.team).color);
        spDesc = Fit(UI.Label(select, "", new Vector2(338, -91), new Vector2(324, 116), 15, new Color(0.9f, 0.88f, 0.82f), TextAnchor.UpperLeft), 10);

        // Écran « PRÊT » : remplace tout le panneau une fois le choix validé, avec les règles en attendant les autres
        var rp = UI.Frame(select, "ReadyPanel", tc, PanelColor, Vector2.zero, new Vector2(1040, 320));
        readyPanel = rp.gameObject;
        readyBig = UI.Label(rp.transform, "PRÊT !", new Vector2(0, 100), new Vector2(1000, 100), 88, tc, TextAnchor.MiddleCenter, true);
        readyWait = UI.Label(rp.transform, "", new Vector2(0, 38), new Vector2(1000, 26), 20, Color.white, TextAnchor.MiddleCenter, true);
        UI.Label(rp.transform, "COMMENT GAGNER", new Vector2(0, 2), new Vector2(1000, 20), 15, Gold, TextAnchor.MiddleCenter, true);
        readyRules = UI.Label(rp.transform, "", new Vector2(0, -60), new Vector2(980, 96), 18, new Color(0.9f, 0.9f, 0.94f), TextAnchor.MiddleCenter);
        readyRules.lineSpacing = 1.15f;
        readyFooter = UI.Label(rp.transform, "Gauche / Droite : changer d'avis", new Vector2(0, -136), new Vector2(1000, 20), 14, TextMute, TextAnchor.MiddleCenter);
        readyPanel.SetActive(false);
        briefing = new BriefingPanel(root, gm, s);

        // ----- Bandeau d'objectif -----
        // au-dessus de l'onglet du score posé sur le bord haut du panneau A2
        goal = UI.Rect(root, "Goal", new Vector2(0, 208), new Vector2(760, 40));
        goalAccent = UI.RoundMask(UI.Img(goal, "Accent", Shapes.Square, tc, Vector2.zero, new Vector2(760, 40)), 12);
        UI.Round(UI.Img(goalAccent.transform, "Bg", Shapes.Square, PanelColor, Vector2.zero, new Vector2(754, 34)), 10);
        goalBar = UI.Img(goalAccent.transform, "Bar", Shapes.Square, tc, new Vector2(-377, 0), new Vector2(0, 34), new Vector2(0f, 0.5f));
        goalText = Fit(UI.Label(goal, "", Vector2.zero, new Vector2(740, 32), 20, Color.white, TextAnchor.MiddleCenter, true), 12);
        UI.Drop(goalText, new Color(0, 0, 0, 0.9f));

        // ----- Place de l'ordinateur -----
        var ap = UI.Round(UI.Img(root, "AI", Shapes.Square, new Color(tc.r, tc.g, tc.b, 0.8f), new Vector2(0, 35), new Vector2(420, 60)), 14);
        UI.Round(UI.Img(ap.transform, "Bg", Shapes.Square, PanelColor, Vector2.zero, new Vector2(416, 56)), 13);
        aiLabel = UI.Label(ap.transform, "", Vector2.zero, new Vector2(400, 56), 20, tc, TextAnchor.MiddleCenter, true);
        aiPanel = ap.gameObject;
        aiPanel.SetActive(false);

        // ----- Textes « grands » (titre, décompte, résultat) -----
        big = UI.Label(root, "", new Vector2(0, 260), new Vector2(900, 80), 60, Color.white, TextAnchor.MiddleCenter, true);
        UI.Drop(big, Color.black);
        sub = UI.Label(root, "", new Vector2(0, 205), new Vector2(900, 40), 26, Color.white, TextAnchor.MiddleCenter, true);
        UI.Drop(sub, Color.black);
        notice = UI.Label(root, "", new Vector2(0, 175), new Vector2(900, 26), 18, Warn, TextAnchor.MiddleCenter, true);
        UI.Drop(notice, Color.black);
    }

    public void Announce(string text, Color color)
    {
        announceText = text;
        announceColor = color;
        announceTimer = 2.5f;
    }

    public void Update()
    {
        var phase = gm.phase;
        bool ai = slot.ai;
        bool brief = phase == GameManager.Phase.Briefing;
        briefing.root.gameObject.SetActive(brief && !ai);
        bool selecting = phase == GameManager.Phase.ModeSelect || phase == GameManager.Phase.ClassSelect || phase == GameManager.Phase.MapSelect || phase == GameManager.Phase.MapRoulette;
        game.root.gameObject.SetActive(!ai && (phase == GameManager.Phase.Countdown || phase == GameManager.Phase.Playing || phase == GameManager.Phase.RoundOver || phase == GameManager.Phase.GameOver));
        select.gameObject.SetActive(selecting && !ai);
        goal.gameObject.SetActive(false);
        aiPanel.SetActive(ai);
        big.text = sub.text = "";
        Team team = slot.team;
        if (ai)
        {
            // place vide : juste un rappel de ce que joue l'ordinateur
            notice.text = "";
            bool mover = gm.IsMover(slot);
            bool chosen = phase != GameManager.Phase.Briefing && phase != GameManager.Phase.ClassSelect;
            aiLabel.text = $"ORDINATEUR · ÉQUIPE {team.name}" + (chosen ? $"\n<size=15>{(mover ? Classes.Mover(team.moverClass).name : Classes.Fighter(team.fighterClass).name)}</size>" : "");
            return;
        }

        switch (phase)
        {
            case GameManager.Phase.Title:
                big.text = "MELTOUT";
                big.color = new Color(1f, 0.85f, 0.55f);
                big.rectTransform.anchoredPosition = new Vector2(0, 150);
                sub.rectTransform.anchoredPosition = new Vector2(0, 90);
                sub.text = Mathf.Repeat(Time.time, 1.2f) < 0.8f ? "Appuyez sur un bouton" : "";
                sub.color = Color.white;
                break;
            case GameManager.Phase.ModeSelect:
                UpdateModeSelect();
                break;
            case GameManager.Phase.Briefing:
                briefing.Update();
                break;
            case GameManager.Phase.ClassSelect:
                UpdateClassSelect();
                break;
            case GameManager.Phase.MapSelect:
            case GameManager.Phase.MapRoulette:
                UpdateMapSelect();
                break;
            case GameManager.Phase.Countdown:
                big.rectTransform.anchoredPosition = new Vector2(0, 306);
                sub.rectTransform.anchoredPosition = new Vector2(0, 254);
                int n = Mathf.CeilToInt(gm.CountdownTime - gm.phaseTime);
                SetGoal($"{(gm.IsMover(slot) ? "VOUS DÉPLACEZ" : "VOUS ATTAQUEZ AVEC")} LA BOUGIE {TeamAdj(team)}  ·  {slot.Partner.Name}, EN FACE, {(gm.IsMover(slot) ? "ATTAQUE" : "LA DÉPLACE")}", team.color, 0f, team.color);
                big.text = n > 0 ? n.ToString() : "ALLUMEZ !";
                big.color = Color.white;
                sub.text = $"MANCHE {gm.round}" +
                           (gm.round == 1 ? "  ·  PREMIER À " + gm.settings.roundsToWin + " MANCHES" : "  ·  " + RoundScore());
                sub.color = Gold;
                break;
            case GameManager.Phase.RoundOver:
                big.rectTransform.anchoredPosition = new Vector2(0, 250);
                sub.rectTransform.anchoredPosition = new Vector2(0, 195);
                bool won = gm.roundWinner == team;
                big.text = won ? "MANCHE GAGNÉE !" : "MANCHE PERDUE";
                big.color = gm.roundWinner != null ? gm.roundWinner.color : Color.white;
                sub.text = RoundScore() + "  ·  manche suivante…";
                sub.color = Color.white;
                break;
            case GameManager.Phase.GameOver:
                big.rectTransform.anchoredPosition = new Vector2(0, 250);
                sub.rectTransform.anchoredPosition = new Vector2(0, 195);
                if (gm.winner == null) { big.text = "ÉGALITÉ"; big.color = Color.white; }
                else if (gm.winner == team) { big.text = "VICTOIRE !"; big.color = team.color; }
                else { big.text = "DÉFAITE"; big.color = gm.winner.color; }
                sub.color = Color.white;
                sub.text = gm.phaseTime > gm.settings.gameOverLock
                    ? (Mathf.Repeat(Time.time, 1.2f) < 0.8f ? "Appuyez pour rejouer" : "")
                    : RoundScore();
                break;
        }
        if (game.root.gameObject.activeSelf) game.Update(Time.time < tellUntil ? tellText : null);
        if (phase == GameManager.Phase.Playing) UpdateGoal();
        if (phase == GameManager.Phase.Playing && announceTimer > 0f)
        {
            announceTimer -= Time.deltaTime;
            sub.rectTransform.anchoredPosition = new Vector2(0, 252);
            sub.text = Mathf.Repeat(announceTimer, 0.5f) < 0.38f ? announceText : "";
            sub.color = announceColor;
        }

        float idle = ArcadeMenu.IdleRemaining;
        notice.rectTransform.anchoredPosition = new Vector2(0, selecting || brief ? 338 : 286);
#if WEB_DEMO
        const string idleTarget = "à l'écran titre";
#else
        const string idleTarget = "au menu";
#endif
        notice.text = idle <= 10f ? $"Aucun appui : retour {idleTarget} dans {Mathf.CeilToInt(Mathf.Max(0, idle))} s" : "";
    }

    // ---------- Sélection ----------

    static readonly string[] Side = { "GAUCHE", "MILIEU", "DROITE" };

    void SetCard(int i, bool visible, string icon, string name, string tag, Color accent, bool selected, bool locked)
    {
        var c = cards[i];
        c.rt.gameObject.SetActive(visible);
        if (!visible) return;
        bool faded = locked && !selected;
        UI.SetSprite(c.icon, Shapes.Icon(icon));
        c.icon.color = faded ? new Color(accent.r, accent.g, accent.b, 0.4f) : accent;
        c.name.text = name;
        c.tag.text = tag;
        c.frame.enabled = selected;
        float pulse = selected && !locked ? 0.5f + 0.5f * Mathf.Sin(Time.time * 6f) : 1f;
        c.frame.color = locked ? slot.team.color : Color.Lerp(new Color(Gold.r, Gold.g, Gold.b, 0.45f), Gold, pulse);
        c.bg.color = selected ? CardOn : CardBg;
        c.name.color = faded ? new Color(0.5f, 0.5f, 0.55f) : selected ? Color.white : new Color(0.85f, 0.85f, 0.9f);
        c.tag.color = faded ? new Color(Gold.r, Gold.g, Gold.b, 0.4f) : Gold;
    }

    void SetHint(bool[] done)
    {
        int count = 0;
        foreach (bool d in done) if (d) count++;
        bool me = done[slot.seat];
        foreach (var st in gm.seats) if (st.ai) count--;
        int total = gm.HumanCount;
        readyBadge.gameObject.SetActive(false);
        readyPanel.SetActive(me);
        if (me)
        {
            var S = gm.settings;
            readyBig.color = slot.team.color;
            readyWait.text = count >= total ? "Tout le monde est prêt !" : $"En attente des autres joueurs…  ({count}/{total} prêts)";
            readyRules.text =
                $"Éteignez la bougie ennemie : <color=#F0B545>+{S.killPoints:0} point</color> (elle se rallume dans son camp)\n" +
                $"À {Clock(S.hillAppearAt)}, la zone s'ouvre au centre : restez-y {S.captureTime:0} s sans l'ennemi pour la prendre, puis <color=#F0B545>+{S.pointsPerSecond:0} point par seconde</color>\n" +
                $"{S.scoreToWin:0} points = manche gagnée  ·  {S.roundsToWin} manches gagnées = victoire";
        }
        selHint.text = me ? "" : $"Gauche / Droite : choisir  ·  <color=#F2F2F5>Milieu : valider</color>";
    }

    static string Clock(float seconds)
    {
        int t = Mathf.CeilToInt(Mathf.Max(0f, seconds));
        return $"{t / 60}:{t % 60:00}";
    }

    string RoundScore()
    {
        Team b = gm.teams[0], r = gm.teams[1];
        return $"<color=#3D9BFF>{b.name} {b.roundsWon}</color>  –  <color=#FF5A36>{r.roundsWon} {r.name}</color>";
    }

    /// <summary>Carte de droite : capacité (icône, touches, démonstration) ou simple règle (modes et cartes).</summary>
    void SetSpecial(string header, string icon, string name, string desc, bool ability)
    {
        spHeader.text = header;
        spKeys.SetActive(ability);
        demo.root.gameObject.SetActive(ability);
        UI.SetSprite(spIcon, Shapes.Icon(icon));
        spName.text = name;
        spName.rectTransform.sizeDelta = new Vector2(ability ? 172 : 280, 26);
        spName.rectTransform.anchoredPosition = new Vector2(218 + (ability ? 86 : 140), 70);
        spDesc.text = desc;
        spDesc.rectTransform.anchoredPosition = new Vector2(338, ability ? -91 : -48);
        spDesc.rectTransform.sizeDelta = new Vector2(324, ability ? 116 : 200);
        spDesc.resizeTextMaxSize = ability ? 15 : 17;
        if (!ability) spCooldown.text = "";
    }

    void SetName(string name, Color color, string profile)
    {
        selName.text = name;
        selName.color = color;
        selProfile.text = profile;
    }

    void SetBars(string[] names, int[] values, Color accent)
    {
        for (int i = 0; i < 3; i++)
        {
            barNames[i].text = names != null ? names[i] : "";
            for (int k = 0; k < 5; k++)
            {
                barPips[i * 5 + k].enabled = names != null;
                if (names != null) barPips[i * 5 + k].color = k < values[i] ? accent : new Color(0.2f, 0.2f, 0.26f);
            }
        }
    }

    static string TeamAdj(Team t) => t.index == 0 ? "BLEUE" : "ROUGE";

    /// <summary>« Coup de hache · maintenir… » → action + attaque chargée ; « Coup de pied : pousse… » → action + détail.</summary>
    static void SplitControl(string s, out string action, out string detail, out bool charged)
    {
        int i = s.IndexOf(" · ");
        charged = i >= 0;
        if (i < 0) i = s.IndexOf(" : ");
        if (i < 0) { action = s; detail = ""; return; }
        action = s.Substring(0, i);
        detail = s.Substring(i + 3);
        if (detail.Length > 0) detail = char.ToUpper(detail[0]) + detail.Substring(1);
    }

    void SetRow(int i, bool cap, string action, string detail, Color detailColor)
    {
        var r = rows[i];
        r.cap.SetActive(cap);
        r.glyph.rectTransform.sizeDelta = i == 1 ? new Vector2(12, 12) : new Vector2(18, 18);
        UI.SetSprite(r.glyph, i == 0 ? Shapes.Icon("left") : i == 2 ? Shapes.Icon("right") : Shapes.Circle);
        r.letter.text = slot.Key(i);
        float y = -4 - 48 * i;
        // sans touche (modes, cartes) : le texte prend toute la largeur
        float left = cap ? -218f : -268f;
        float w = cap ? 372f : 418f;
        r.action.rectTransform.anchoredPosition = new Vector2(left + w / 2f, string.IsNullOrEmpty(detail) ? y : y + 10);
        r.action.rectTransform.sizeDelta = new Vector2(w, cap ? 20 : 42);
        r.action.horizontalOverflow = cap ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
        UI.SetBold(r.action, cap);
        r.action.text = cap ? $"<size=12><color=#5D6570>{Side[i]}</color></size>  {action}" : action;
        r.sub.text = detail;
        r.sub.color = detailColor;
    }

    void UpdateClassSelect()
    {
        Team team = slot.team;
        bool mover = gm.IsMover(slot);
        int choice = gm.classChoice[slot.seat];
        bool done = gm.classDone[slot.seat];
        selHeader.text = $"{slot.Name} · {(mover ? "VOUS DÉPLACEZ" : "VOUS ATTAQUEZ AVEC")} LA BOUGIE {TeamAdj(team)}<color=#8F98A4> · {slot.Partner.Name}, en face, {(mover ? "attaque" : "la déplace")}</color>";
        for (int i = 0; i < 3; i++)
        {
            var info = mover ? Classes.Mover((MoverClass)i) : Classes.Fighter((FighterClass)i);
            SetCard(i, true, info.icon, info.name, info.pitch, info.accent, i == choice, done);
        }
        var sel = mover ? Classes.Mover((MoverClass)choice) : Classes.Fighter((FighterClass)choice);
        SetName(sel.name, sel.accent, sel.profile);
        SetBars(sel.barNames, sel.bars, sel.accent);
        for (int i = 0; i < 3; i++)
        {
            SplitControl(sel.controls[i], out string action, out string detail, out bool charged);
            SetRow(i, true, action, detail, charged ? Gold : TextDim);
        }
        SetSpecial("CAPACITÉ SPÉCIALE", SpecialIcon(mover, choice), sel.special,
            sel.specialDesc + $"\n<color=#F0B545>Le bon moment : quand {sel.specialWhen}</color>" +
            (string.IsNullOrEmpty(sel.constraint) ? "" : $"\n<color=#FF9A66>Attention : {sel.constraint}</color>"), true);
        spCooldown.text = $"recharge : {(mover ? Classes.Cooldown((MoverClass)choice) : Classes.Cooldown((FighterClass)choice)):0} s";
        demo.Update(mover, choice);
        // les deux touches s'enfoncent en même temps
        bool press = Mathf.Repeat(Time.time, 1.5f) > 1.1f;
        foreach (var k in spKeyCaps) { k.rectTransform.localScale = Vector3.one * (press ? 0.88f : 1f); k.color = press ? Color.white : Gold; }
        SetHint(gm.classDone);
    }

    void UpdateModeSelect()
    {
        int choice = gm.modeChoice;
        bool ask = gm.aiAsk >= 0, mine = ask && gm.aiAsk == slot.team.index;
        selHeader.text = $"{slot.Name} · ÉQUIPE {slot.team.name}<color=#8F98A4> · COMBIEN DE JOUEURS ?</color>";
        SetCard(0, true, "boost", "4 JOUEURS", "2 contre 2", new Color(0.95f, 0.75f, 0.4f), choice == 0, ask);
        SetCard(1, true, "star", "2 JOUEURS", "Contre l'ordinateur", new Color(0.6f, 0.8f, 1f), choice == 1, ask);
        SetCard(2, false, "", "", "", Color.white, false, false);
        SetBars(null, null, Color.white);
        readyPanel.SetActive(false);
        readyBadge.gameObject.SetActive(false);
        if (choice == 0)
        {
            SetName("4 JOUEURS", new Color(0.95f, 0.75f, 0.4f), "Deux équipes de deux, une place de chaque côté de la table.");
            SetRow(0, false, "Équipe ROUGE : J1 (en bas) et J2 (en haut).", "", TextDim);
            SetRow(1, false, "Équipe BLEUE : J3 (à gauche) et J4 (à droite).", "", TextDim);
            SetRow(2, false, "Votre coéquipier est toujours assis en face de vous.", "", TextDim);
        }
        else
        {
            SetName("2 JOUEURS CONTRE L'ORDINATEUR", new Color(0.6f, 0.8f, 1f), "Vous jouez ensemble, l'ordinateur joue l'autre bougie.");
            SetRow(0, false, $"Asseyez-vous face à face : {slot.Name} et {slot.Partner.Name}, équipe {slot.team.name}.", "", TextDim);
            SetRow(1, false, $"Vous {(gm.IsMover(slot) ? "déplacez la bougie" : "attaquez")}, {slot.Partner.Name} {(gm.IsMover(slot) ? "attaque" : "la déplace")}.", "", TextDim);
            SetRow(2, false, "Les règles sont les mêmes qu'à quatre.", "", TextDim);
        }
        int left = Mathf.CeilToInt(gm.aiAskTimer);
        if (ask && !mine)
            SetSpecial("DERNIÈRE CHANCE", "boost", "VOUS JOUEZ AUSSI ?", $"Appuyez sur n'importe quel bouton pour rejoindre la partie : ce sera 2 contre 2.\n\n<size=40><color=#F0B545>{left}</color></size>", false);
        else if (ask)
            SetSpecial("CONTRE L'ORDINATEUR", "star", "LA PARTIE COMMENCE…", $"Les autres joueurs peuvent encore rejoindre la partie.\nMilieu : commencer tout de suite. Gauche ou Droite : annuler.\n\n<size=40><color=#F0B545>{left}</color></size>", false);
        else
            SetSpecial("LE PRINCIPE", "mark", "1 BOUGIE = 2 JOUEURS", "L'un déplace la bougie, l'autre attaque avec. Parlez-vous !\n\nÉteignez la bougie ennemie et prenez la zone au centre pour marquer des points.", false);
        selHint.text = ask ? "" : "Gauche / Droite : choisir  ·  <color=#F2F2F5>Milieu : valider</color>";
    }

    static string SpecialIcon(bool mover, int c) => mover
        ? ((MoverClass)c switch { MoverClass.Tank => "tank", MoverClass.Magicien => "teleport", _ => "dash" })
        : ((FighterClass)c switch { FighterClass.Guerrier => "boost", FighterClass.Mage => "bolt", _ => "mark" });

    static readonly string[][] MapInfo =
    {
        new[] { "Couloirs sans impasse éclairés aux torches : murs fissurés à casser…",
                "Portails sur les murs : chacun mène à son symétrique, dans l'autre camp.",
                "Scies qui font l'aller-retour d'un mur à l'autre." },
        new[] { "Arène ouverte parsemée d'arbres.",
                "Boule de feu ou foudre : l'arbre prend feu et brûle ceux qui s'en approchent.",
                "Averses venues du bord : la cire fond très vite, même sous le minimum de PV." },
    };

    void UpdateMapSelect()
    {
        bool roulette = gm.phase == GameManager.Phase.MapRoulette;
        int choice = roulette ? gm.rouletteIndex : gm.mapChoice[slot.seat];
        bool done = roulette ? gm.RouletteStopped : gm.mapDone[slot.seat];
        var votes = new int[2];
        for (int i = 0; i < 4; i++) if (gm.mapDone[i] && !gm.seats[i].ai) votes[gm.mapChoice[i]]++;
        selHeader.text = roulette
            ? $"{slot.Name} · ÉQUIPE {slot.team.name}<color=#F0B545> · ÉGALITÉ : TIRAGE AU SORT</color>"
            : $"{slot.Name} · ÉQUIPE {slot.team.name}<color=#8F98A4> · VOTE DE LA CARTE</color>";
        string[] icons = { "maze", "tree" };
        Color[] accents = { new Color(0.75f, 0.7f, 0.65f), new Color(0.45f, 0.85f, 0.4f) };
        for (int i = 0; i < 2; i++)
            SetCard(i, true, icons[i], GameManager.MapNames[i], $"{votes[i]} vote{(votes[i] > 1 ? "s" : "")}", accents[i], i == choice, done);
        SetCard(2, false, "", "", "", Color.white, false, false);
        SetName(GameManager.MapNames[choice], accents[choice], "");
        SetBars(null, null, Color.white);
        for (int i = 0; i < 3; i++) SetRow(i, false, MapInfo[choice][i], "", TextDim);
        SetSpecial("RAPPEL", icons[choice], "COMMENT GAGNER",
            $"Ennemi éteint : +{gm.settings.killPoints:0} point.\nZone au centre, ouverte à {Clock(gm.settings.hillAppearAt)} : +{gm.settings.pointsPerSecond:0} point par seconde une fois prise.\n{gm.settings.scoreToWin:0} points = 1 manche, {gm.settings.roundsToWin} manches = victoire.\n\n<color=#8F98A4>La carte la plus votée est jouée (égalité : tirage au sort).</color>", false);
        if (roulette)
        {
            readyPanel.SetActive(false);
            readyBadge.gameObject.SetActive(false);
            selHint.text = gm.RouletteStopped ? $"<color=#F0B545>Carte tirée : {GameManager.MapNames[gm.roulettePick]}</color>" : "Égalité : la roulette décide…";
        }
        else SetHint(gm.mapDone);
    }

    // ---------- Bandeau d'objectif ----------

    void SetGoal(string text, Color accent, float fill, Color fillColor)
    {
        goal.gameObject.SetActive(true);
        goalText.text = text;
        goalAccent.color = accent;
        goalBar.color = new Color(fillColor.r, fillColor.g, fillColor.b, 0.55f);
        goalBar.rectTransform.sizeDelta = new Vector2(754f * Mathf.Clamp01(fill), 34);
    }

    /// <summary>Dit à chaque équipe quoi faire avec la zone ; la jauge montre la capture en cours.</summary>
    void UpdateGoal()
    {
        var S = gm.settings;
        Team team = slot.team, enemy = gm.OtherTeam(team);
        bool blink = Mathf.Repeat(Time.time, 0.7f) < 0.45f;
        if (!gm.HillOpen)
        {
            if (gm.roundTime < 8f) SetGoal($"ÉTEIGNEZ LA BOUGIE {TeamAdj(enemy)} : +{S.killPoints:0} POINT", team.color, 0f, team.color);
            else if (gm.HillOpensIn <= 10f) SetGoal($"LA ZONE S'OUVRE AU CENTRE DANS {Mathf.CeilToInt(gm.HillOpensIn)} s : APPROCHEZ-VOUS !", Gold, 1f - gm.HillOpensIn / 10f, Gold);
            return;
        }
        var hill = gm.hill;
        bool inside = hill.InZone(team.candle);
        float p = Mathf.Abs(hill.progress);
        Team side = hill.progress < 0f ? gm.teams[0] : gm.teams[1];   // équipe dont la jauge est entamée
        int pct = Mathf.RoundToInt(p * 100f);
        if (hill.contested) SetGoal("VOUS ÊTES DEUX DANS LA ZONE : CHASSEZ L'ENNEMI !", blink ? Warn : PanelColor, p, side.color);
        else if (hill.capturer == team)
            SetGoal(side == team || p <= 0.001f ? $"RESTEZ DANS LE CERCLE : ZONE PRISE À {pct} %" : "RESTEZ DANS LE CERCLE : VOUS LEUR REPRENEZ LA ZONE", team.color, p, side.color);
        else if (hill.capturer == enemy) SetGoal("L'ENNEMI PREND LA ZONE : ENTREZ DANS LE CERCLE !", blink ? enemy.color : PanelColor, p, side.color);
        else if (hill.owner == team) SetGoal($"ZONE À VOUS : +{S.pointsPerSecond:0} POINT PAR SECONDE. DÉFENDEZ-LA !", team.color, p, team.color);
        else if (hill.owner == enemy) SetGoal($"L'ENNEMI GAGNE {S.pointsPerSecond:0} POINT PAR SECONDE : REPRENEZ LA ZONE !", blink ? enemy.color : PanelColor, p, enemy.color);
        else if (!inside) SetGoal($"ALLEZ AU CENTRE ET RESTEZ {S.captureTime:0} s DANS LE CERCLE POUR PRENDRE LA ZONE", Gold, p, side.color);
        else SetGoal("RESTEZ DANS LE CERCLE", team.color, p, side.color);
    }
}
