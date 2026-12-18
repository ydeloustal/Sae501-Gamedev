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
        // Police de la maquette (Rubik, licence OFL, Assets/Resources/Fonts) ; repli sur la police intégrée
        font = Resources.Load<Font>("Fonts/Rubik-Regular");
        fontBold = Resources.Load<Font>("Fonts/Rubik-Bold");
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (fontBold == null) fontBold = font;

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
            centerSub.text = gm.RouletteStopped ? $"<color=#FFD159>{name} !</color>" : $"ÉGALITÉ : TIRAGE AU SORT…  <color=#FFD159>{name}</color>";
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
        t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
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
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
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

    /// <summary>Coins arrondis (rayon en px UI).</summary>
    public static Image Round(Image img, float radius)
    {
        img.sprite = Shapes.Rounded;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = Shapes.RoundedRadius / Mathf.Max(1f, radius);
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

    // HUD de jeu (1040 × 160) : classe | 3 touches + capacité G+D | statut et PV
    readonly RectTransform game;
    readonly Image gameBg, roleIcon, hpFill;
    readonly Text roleText, playerText, statusText, hpText, ourScore, theirScore, clock;
    readonly Slot[] slots = new Slot[4];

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

    class Slot { public Image glow, ring, bg, fill, icon, tagBg; public Text tag, label, sub, cd; }
    class Card { public RectTransform rt; public Image bg, frame, icon; public Text name, tag; }
    class KeyRow { public GameObject cap; public Image glyph; public Text letter, action, sub; }
    enum SlotState { Ready, Active, Cooldown, Charging, Charged }

    static readonly Color PanelColor = new Color(0.043f, 0.043f, 0.078f, 1f);
    static readonly Color CardBg = new Color(0.086f, 0.086f, 0.12f);
    static readonly Color CardOn = new Color(0.15f, 0.15f, 0.2f);
    static readonly Color KeyEdge = new Color(0.02f, 0.02f, 0.035f);
    static readonly Color CdBg = new Color(0.165f, 0.165f, 0.21f);
    static readonly Color Ink = new Color(0.043f, 0.043f, 0.078f);
    static readonly Color TextDim = new Color(0.66f, 0.66f, 0.72f);
    static readonly Color TextMute = new Color(0.54f, 0.54f, 0.6f);
    static readonly Color Gold = new Color(1f, 0.82f, 0.35f);
    static readonly Color SpecialBg = new Color(0.078f, 0.07f, 0.047f);
    static readonly Color Warn = new Color(1f, 0.6f, 0.4f);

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
        game = UI.Rect(root, "Game", Vector2.zero, new Vector2(1040, 160), new Vector2(0.5f, 0f));
        UI.Round(UI.Img(game, "Accent", Shapes.Square, tc, Vector2.zero, new Vector2(1040, 160)), 14);
        gameBg = UI.Round(UI.Img(game, "Bg", Shapes.Square, PanelColor, new Vector2(0, -2.5f), new Vector2(1040, 155)), 14);

        ourScore = L(game, -500, 62, 290, 22, 17, tc, true);
        clock = UI.Label(game, "", new Vector2(0, 62), new Vector2(420, 22), 17, Color.white, TextAnchor.MiddleCenter, true);
        theirScore = L(game, 210, 62, 290, 22, 17, Color.white, true, TextAnchor.MiddleRight);

        // Gauche : classe
        UI.Round(UI.Img(game, "RoleBg", Shapes.Square, CardBg, new Vector2(-472, -4), new Vector2(56, 56)), 14);
        roleIcon = UI.Img(game, "RoleIcon", Shapes.Icon("move"), tc, new Vector2(-472, -4), new Vector2(36, 36));
        roleText = Fit(L(game, -434, 8, 170, 26, 20, Color.white, true), 12);
        playerText = Fit(L(game, -434, -16, 170, 20, 14, tc, true), 10);

        // Centre : 3 touches + capacité G+D, largeur fixe par touche (libellés sans chevauchement)
        for (int i = 0; i < 4; i++)
        {
            bool sp = i == 3;
            float x = -199f + 142f * i;
            var sl = new Slot();
            sl.tagBg = UI.Round(UI.Img(game, "TagBg", Shapes.Square, Gold, new Vector2(x, 44), new Vector2(112, 15)), 4);
            sl.tagBg.enabled = sp;
            sl.tag = UI.Label(game, "", new Vector2(x, 44), new Vector2(130, 15), 11, sp ? Ink : TextMute, TextAnchor.MiddleCenter, true);
            sl.glow = UI.Round(UI.Img(game, "Glow", Shapes.Square, Gold, new Vector2(x, 0), new Vector2(78, 78)), 20);
            sl.ring = UI.Round(UI.Img(game, "Ring", Shapes.Square, Gold, new Vector2(x, 0), new Vector2(72, 72)), 18);
            sl.ring.enabled = sp;
            sl.bg = UI.RoundMask(UI.Img(game, "SlotBg", Shapes.Square, tc, new Vector2(x, 0), new Vector2(64, 64)), 14);
            sl.icon = UI.Img(sl.bg.transform, "SlotIcon", Shapes.Square, Ink, Vector2.zero, new Vector2(40, 40));
            sl.fill = UI.Img(sl.bg.transform, "SlotFill", Shapes.Square, new Color(0, 0, 0, 0.7f), Vector2.zero, new Vector2(64, 64));
            sl.fill.type = Image.Type.Filled;
            sl.fill.fillMethod = Image.FillMethod.Radial360;
            sl.fill.fillOrigin = (int)Image.Origin360.Top;
            sl.fill.fillClockwise = false;
            sl.cd = UI.Label(game, "", new Vector2(x, 0), new Vector2(64, 30), 18, Color.white, TextAnchor.MiddleCenter, true);
            sl.cd.gameObject.AddComponent<Outline>().effectColor = Color.black;
            sl.label = Fit(UI.Label(game, "", new Vector2(x, -43), new Vector2(132, 17), 14, Color.white, TextAnchor.MiddleCenter, true), 10);
            sl.sub = Fit(UI.Label(game, "", new Vector2(x, -60), new Vector2(136, 16), 13, TextDim, TextAnchor.MiddleCenter), 9);
            slots[i] = sl;
        }

        // Droite : statut et PV
        statusText = Fit(L(game, 308, 40, 204, 20, 14, Gold, true), 10);
        UI.Label(game, "VIE", new Vector2(410, -30), new Vector2(204, 16), 12, TextMute, TextAnchor.MiddleCenter, true);
        var hpBack = UI.RoundMask(UI.Img(game, "HpBack", Shapes.Square, CdBg, new Vector2(410, 4), new Vector2(204, 34)), 10);
        hpFill = UI.Img(hpBack.transform, "HpFill", Shapes.Square, tc, Vector2.zero, new Vector2(204, 34));
        hpFill.type = Image.Type.Filled;
        hpFill.fillMethod = Image.FillMethod.Horizontal;
        hpText = UI.Label(game, "", new Vector2(410, 4), new Vector2(204, 34), 20, Color.white, TextAnchor.MiddleCenter, true);
        hpText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);

        // ----- Sélection -----
        select = UI.Rect(root, "Select", Vector2.zero, new Vector2(1040, 320), new Vector2(0.5f, 0f));
        UI.Round(UI.Img(select, "Accent", Shapes.Square, tc, Vector2.zero, new Vector2(1040, 320)), 14);
        UI.Round(UI.Img(select, "Bg", Shapes.Square, PanelColor, new Vector2(0, -2.5f), new Vector2(1040, 315)), 14);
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
        var rp = UI.Round(UI.Img(select, "ReadyPanel", Shapes.Square, tc, Vector2.zero, new Vector2(1040, 320)), 14);
        readyPanel = rp.gameObject;
        UI.Round(UI.Img(rp.transform, "Bg", Shapes.Square, new Color(0.043f, 0.043f, 0.078f, 1f), new Vector2(0, -2.5f), new Vector2(1040, 315)), 14);
        readyBig = UI.Label(rp.transform, "PRÊT !", new Vector2(0, 100), new Vector2(1000, 100), 88, tc, TextAnchor.MiddleCenter, true);
        readyWait = UI.Label(rp.transform, "", new Vector2(0, 38), new Vector2(1000, 26), 20, Color.white, TextAnchor.MiddleCenter, true);
        UI.Label(rp.transform, "COMMENT GAGNER", new Vector2(0, 2), new Vector2(1000, 20), 15, Gold, TextAnchor.MiddleCenter, true);
        readyRules = UI.Label(rp.transform, "", new Vector2(0, -60), new Vector2(980, 96), 18, new Color(0.9f, 0.9f, 0.94f), TextAnchor.MiddleCenter);
        readyRules.lineSpacing = 1.15f;
        readyFooter = UI.Label(rp.transform, "Gauche / Droite : changer d'avis", new Vector2(0, -136), new Vector2(1000, 20), 14, TextMute, TextAnchor.MiddleCenter);
        readyPanel.SetActive(false);
        briefing = new BriefingPanel(root, gm, s);

        // ----- Bandeau d'objectif -----
        goal = UI.Rect(root, "Goal", new Vector2(0, 186), new Vector2(760, 40));
        goalAccent = UI.RoundMask(UI.Img(goal, "Accent", Shapes.Square, tc, Vector2.zero, new Vector2(760, 40)), 12);
        UI.Round(UI.Img(goalAccent.transform, "Bg", Shapes.Square, PanelColor, Vector2.zero, new Vector2(754, 34)), 10);
        goalBar = UI.Img(goalAccent.transform, "Bar", Shapes.Square, tc, new Vector2(-377, 0), new Vector2(0, 34), new Vector2(0f, 0.5f));
        goalText = Fit(UI.Label(goal, "", Vector2.zero, new Vector2(740, 32), 20, Color.white, TextAnchor.MiddleCenter, true), 12);
        goalText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);

        // ----- Place de l'ordinateur -----
        var ap = UI.Round(UI.Img(root, "AI", Shapes.Square, new Color(tc.r, tc.g, tc.b, 0.8f), new Vector2(0, 35), new Vector2(420, 60)), 14);
        UI.Round(UI.Img(ap.transform, "Bg", Shapes.Square, PanelColor, Vector2.zero, new Vector2(416, 56)), 13);
        aiLabel = UI.Label(ap.transform, "", Vector2.zero, new Vector2(400, 56), 20, tc, TextAnchor.MiddleCenter, true);
        aiPanel = ap.gameObject;
        aiPanel.SetActive(false);

        // ----- Textes « grands » (titre, décompte, résultat) -----
        big = UI.Label(root, "", new Vector2(0, 260), new Vector2(900, 80), 60, Color.white, TextAnchor.MiddleCenter, true);
        big.gameObject.AddComponent<Outline>().effectColor = Color.black;
        sub = UI.Label(root, "", new Vector2(0, 205), new Vector2(900, 40), 26, Color.white, TextAnchor.MiddleCenter, true);
        sub.gameObject.AddComponent<Outline>().effectColor = Color.black;
        notice = UI.Label(root, "", new Vector2(0, 175), new Vector2(900, 26), 18, Warn, TextAnchor.MiddleCenter, true);
        notice.gameObject.AddComponent<Outline>().effectColor = Color.black;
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
        game.gameObject.SetActive(!ai && (phase == GameManager.Phase.Countdown || phase == GameManager.Phase.Playing || phase == GameManager.Phase.RoundOver || phase == GameManager.Phase.GameOver));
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
                big.rectTransform.anchoredPosition = new Vector2(0, 290);
                sub.rectTransform.anchoredPosition = new Vector2(0, 236);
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
        if (game.gameObject.activeSelf) UpdateGame();
        if (phase == GameManager.Phase.Playing) UpdateGoal();
        if (phase == GameManager.Phase.Playing && announceTimer > 0f)
        {
            announceTimer -= Time.deltaTime;
            sub.rectTransform.anchoredPosition = new Vector2(0, 232);
            sub.text = Mathf.Repeat(announceTimer, 0.5f) < 0.38f ? announceText : "";
            sub.color = announceColor;
        }

        float idle = ArcadeMenu.IdleRemaining;
        notice.rectTransform.anchoredPosition = new Vector2(0, selecting || brief ? 338 : 264);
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
        c.icon.sprite = Shapes.Icon(icon);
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
                $"Éteignez la bougie ennemie : <color=#FFD159>+{S.killPoints:0} point</color> (elle se rallume dans son camp)\n" +
                $"À {Clock(S.hillAppearAt)}, la zone s'ouvre au centre : restez-y {S.captureTime:0} s sans l'ennemi pour la prendre, puis <color=#FFD159>+{S.pointsPerSecond:0} point par seconde</color>\n" +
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
        return $"<color=#4D99FF>{b.name} {b.roundsWon}</color>  –  <color=#FF5A4D>{r.roundsWon} {r.name}</color>";
    }

    /// <summary>Carte de droite : capacité (icône, touches, démonstration) ou simple règle (modes et cartes).</summary>
    void SetSpecial(string header, string icon, string name, string desc, bool ability)
    {
        spHeader.text = header;
        spKeys.SetActive(ability);
        demo.root.gameObject.SetActive(ability);
        spIcon.sprite = Shapes.Icon(icon);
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
        r.glyph.sprite = i == 0 ? Shapes.Icon("left") : i == 2 ? Shapes.Icon("right") : Shapes.Circle;
        r.glyph.rectTransform.sizeDelta = i == 1 ? new Vector2(12, 12) : new Vector2(18, 18);
        r.letter.text = slot.Key(i);
        float y = -4 - 48 * i;
        // sans touche (modes, cartes) : le texte prend toute la largeur
        float left = cap ? -218f : -268f;
        float w = cap ? 372f : 418f;
        r.action.rectTransform.anchoredPosition = new Vector2(left + w / 2f, string.IsNullOrEmpty(detail) ? y : y + 10);
        r.action.rectTransform.sizeDelta = new Vector2(w, cap ? 20 : 42);
        r.action.horizontalOverflow = cap ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
        UI.SetBold(r.action, cap);
        r.action.text = cap ? $"<size=12><color=#8A8A9A>{Side[i]}</color></size>  {action}" : action;
        r.sub.text = detail;
        r.sub.color = detailColor;
    }

    void UpdateClassSelect()
    {
        Team team = slot.team;
        bool mover = gm.IsMover(slot);
        int choice = gm.classChoice[slot.seat];
        bool done = gm.classDone[slot.seat];
        selHeader.text = $"{slot.Name} · {(mover ? "VOUS DÉPLACEZ" : "VOUS ATTAQUEZ AVEC")} LA BOUGIE {TeamAdj(team)}<color=#A8A8B8> · {slot.Partner.Name}, en face, {(mover ? "attaque" : "la déplace")}</color>";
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
            sel.specialDesc + $"\n<color=#FFD159>Le bon moment : quand {sel.specialWhen}</color>" +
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
        selHeader.text = $"{slot.Name} · ÉQUIPE {slot.team.name}<color=#A8A8B8> · COMBIEN DE JOUEURS ?</color>";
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
            SetSpecial("DERNIÈRE CHANCE", "boost", "VOUS JOUEZ AUSSI ?", $"Appuyez sur n'importe quel bouton pour rejoindre la partie : ce sera 2 contre 2.\n\n<size=40><color=#FFD159>{left}</color></size>", false);
        else if (ask)
            SetSpecial("CONTRE L'ORDINATEUR", "star", "LA PARTIE COMMENCE…", $"Les autres joueurs peuvent encore rejoindre la partie.\nMilieu : commencer tout de suite. Gauche ou Droite : annuler.\n\n<size=40><color=#FFD159>{left}</color></size>", false);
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
            ? $"{slot.Name} · ÉQUIPE {slot.team.name}<color=#FFD159> · ÉGALITÉ : TIRAGE AU SORT</color>"
            : $"{slot.Name} · ÉQUIPE {slot.team.name}<color=#A8A8B8> · VOTE DE LA CARTE</color>";
        string[] icons = { "maze", "tree" };
        Color[] accents = { new Color(0.75f, 0.7f, 0.65f), new Color(0.45f, 0.85f, 0.4f) };
        for (int i = 0; i < 2; i++)
            SetCard(i, true, icons[i], GameManager.MapNames[i], $"{votes[i]} vote{(votes[i] > 1 ? "s" : "")}", accents[i], i == choice, done);
        SetCard(2, false, "", "", "", Color.white, false, false);
        SetName(GameManager.MapNames[choice], accents[choice], "");
        SetBars(null, null, Color.white);
        for (int i = 0; i < 3; i++) SetRow(i, false, MapInfo[choice][i], "", TextDim);
        SetSpecial("RAPPEL", icons[choice], "COMMENT GAGNER",
            $"Ennemi éteint : +{gm.settings.killPoints:0} point.\nZone au centre, ouverte à {Clock(gm.settings.hillAppearAt)} : +{gm.settings.pointsPerSecond:0} point par seconde une fois prise.\n{gm.settings.scoreToWin:0} points = 1 manche, {gm.settings.roundsToWin} manches = victoire.\n\n<color=#A8A8B8>La carte la plus votée est jouée (égalité : tirage au sort).</color>", false);
        if (roulette)
        {
            readyPanel.SetActive(false);
            readyBadge.gameObject.SetActive(false);
            selHint.text = gm.RouletteStopped ? $"<color=#FFD159>Carte tirée : {GameManager.MapNames[gm.roulettePick]}</color>" : "Égalité : la roulette décide…";
        }
        else SetHint(gm.mapDone);
    }

    // ---------- HUD de jeu ----------

    void UpdateGame()
    {
        Team team = slot.team;
        Team enemy = gm.OtherTeam(team);
        Candle c = team.candle;
        var cb = c.combat;
        var S = gm.settings;
        bool mover = gm.IsMover(slot);

        ourScore.text = $"{team.name}  {Mathf.FloorToInt(team.score)}/{S.scoreToWin:0}  <size=13><color=#A8A8B8>MANCHES</color> {team.roundsWon}/{S.roundsToWin}</size>";
        theirScore.text = $"<size=13>{enemy.roundsWon}/{S.roundsToWin} <color=#A8A8B8>MANCHES</color></size>  {Mathf.FloorToInt(enemy.score)}/{S.scoreToWin:0}  {enemy.name}";
        theirScore.color = enemy.color;
        // Centre : manche et état de la zone
        var hill = gm.hill;
        string zone;
        Color zc = Color.white;
        if (!gm.HillOpen) zone = $"LA ZONE S'OUVRE DANS {Clock(gm.HillOpensIn)}";
        else if (hill.contested) { zone = "ZONE DISPUTÉE"; zc = new Color(1f, 0.6f, 0.2f); }
        else if (hill.capturer != null) { zone = $"{hill.capturer.name} PREND LA ZONE {Mathf.RoundToInt(Mathf.Abs(hill.progress) * 100)} %"; zc = hill.capturer.color; }
        else if (hill.owner != null) { zone = $"ZONE {hill.owner.name} : +{S.pointsPerSecond:0} PT/S"; zc = hill.owner.color; }
        else { zone = "ZONE À PRENDRE"; zc = Hill.NeutralFlame; }
        clock.text = $"<color=#A8A8B8>MANCHE {gm.round}</color>   {zone}";
        clock.color = zc;

        var info = mover ? Classes.Mover(team.moverClass) : Classes.Fighter(team.fighterClass);
        roleIcon.sprite = Shapes.Icon(info.icon);
        roleIcon.color = info.accent;
        roleText.text = mover ? "VOUS DÉPLACEZ" : "VOUS ATTAQUEZ";
        playerText.text = $"{slot.Name} · {info.name}";

        // Statut
        string status = "";
        if (Time.time < tellUntil) status = tellText;
        else if (c.dead) status = $"ÉTEINTE  {Mathf.CeilToInt(c.respawnTimer)} s";
        else if (c.Stunned) status = "ÉTOURDI";
        else if (c.mobility == Candle.Mobility.MagCharge) status = $"TÉLÉPORTATION  {Mathf.CeilToInt(c.mobilityTimer)} s";
        else if (c.mobility == Candle.Mobility.TankDash) status = "DASH : IMMUNISÉ";
        else if (c.mobility == Candle.Mobility.BanditWindup) status = "DASH DANS LE DOS…";
        else if (!mover && cb.Charged) status = "ATTAQUE CHARGÉE : RELÂCHER";
        else if (!mover && cb.ChargeFrac > 0f) status = $"CHARGE…  {Mathf.RoundToInt(cb.ChargeFrac * 100)} %";
        else if (cb.Boosted) status = $"RAGE  {Mathf.CeilToInt(cb.boostTimer)} s";
        else if (cb.hitMult > 1f) status = "PROCHAIN COUP x2";
        else if (enemy.candle.markTimer > 0f && enemy.candle.markedBy == c) status = $"ENNEMI MARQUÉ  {Mathf.CeilToInt(enemy.candle.markTimer)} s";
        else if (c.markTimer > 0f) status = "VOUS ÊTES MARQUÉ";
        else if (c.inRain) status = "SOUS LA PLUIE !";
        statusText.text = status;

        if (mover)
        {
            bool can = c.CanMove;
            var mv = c.movement;
            SetSlot(0, "left", "TOURNER", "Gauche", mv.turnInput > 0 ? SlotState.Active : SlotState.Ready, 0f, 0f, can);
            SetSlot(1, "up", "AVANCER", "Maintenir", mv.forward ? SlotState.Active : SlotState.Ready, 0f, 0f, can);
            SetSlot(2, "right", "TOURNER", "Droite", mv.turnInput < 0 ? SlotState.Active : SlotState.Ready, 0f, 0f, can);
            string sp = SpecialIcon(true, (int)team.moverClass);
            var st = c.Busy ? SlotState.Active : c.specialCd > 0 ? SlotState.Cooldown : SlotState.Ready;
            SetSlot(3, sp, info.special, info.specialHint, st, c.specialCd / Classes.Cooldown(team.moverClass), c.specialCd, can || c.Busy);
        }
        else
        {
            bool can = c.CanAct;
            float busy = cb.Attacking ? cb.AttackRemaining : 0f;
            bool pushing = cb.Attacking && cb.CurrentAttack == AttackKind.Push;
            bool striking = cb.Attacking && cb.CurrentAttack != AttackKind.Push;
            float pushFill = Mathf.Max(busy, cb.pushCd / cb.PushMax);
            var pushSt = pushing ? SlotState.Active : cb.pushCd > 0 ? SlotState.Cooldown : SlotState.Ready;
            // Attaque principale : le cadran se vide à mesure que la charge monte
            float cf = cb.ChargeFrac;
            float mainFill = cf > 0f && !cb.Charged ? 1f - cf : busy;
            var mainSt = cb.Charged ? SlotState.Charged : cf > 0f ? SlotState.Charging : striking ? SlotState.Active : SlotState.Ready;
            var spSt = cb.specialCd > 0 ? SlotState.Cooldown : SlotState.Ready;
            float spFill = cb.specialCd / cb.SpecialMax;
            switch (team.fighterClass)
            {
                case FighterClass.Guerrier:
                    SetSlot(0, "kick", "COUP DE PIED", "Pousse", pushSt, pushFill, cb.pushCd, can);
                    SetSlot(1, "block", "BOUCLIER", cb.WarriorCharging ? "Pas en chargeant" : "Maintenir", cb.blocking ? SlotState.Active : SlotState.Ready, busy, 0f, can && !cb.WarriorCharging);
                    SetSlot(2, "axe", cb.Charged ? "RELÂCHER !" : cb.Boosted ? "HACHE (RAGE)" : "HACHE", "Charger : tourbillon", mainSt, mainFill, 0f, can);
                    SetSlot(3, "boost", "RAGE", info.specialHint, cb.Boosted ? SlotState.Active : spSt, spFill, cb.specialCd, can);
                    break;
                case FighterClass.Mage:
                    SetSlot(0, "wind", "RAFALE", "Pousse", pushSt, pushFill, cb.pushCd, can);
                    SetSlot(1, "gust", "BOURRASQUE", "Bond arrière", cb.utilCd > 0 ? SlotState.Cooldown : SlotState.Ready, cb.utilCd / cb.UtilMax, cb.utilCd, can);
                    SetSlot(2, "fireball", cb.Charged ? "RELÂCHER !" : "BOULE DE FEU", "Charger : grosse boule", mainSt, mainFill, 0f, can);
                    SetSlot(3, "bolt", "FOUDRE", info.specialHint, spSt, spFill, cb.specialCd, can);
                    break;
                default:
                    SetSlot(0, "kick", "COUP BAS", "Dos : étourdit", pushSt, pushFill, cb.pushCd, can);
                    SetSlot(1, "parry", "CONTRE", "Coup suivant x2", cb.Parrying ? SlotState.Active : cb.utilCd > 0 ? SlotState.Cooldown : SlotState.Ready, cb.utilCd / cb.UtilMax, cb.utilCd, can);
                    SetSlot(2, "dagger", cb.Charged ? "RELÂCHER !" : cb.hitMult > 1f ? "DAGUE x2" : "DAGUE", "Charger : bond", mainSt, mainFill, 0f, can);
                    SetSlot(3, "mark", "MARQUE", info.specialHint, spSt, spFill, cb.specialCd, can);
                    break;
            }
        }

        hpFill.fillAmount = c.HpFrac;
        hpFill.color = c.inRain && !c.dead ? Color.Lerp(team.color, new Color(0.4f, 0.65f, 1f), Mathf.PingPong(Time.time * 2f, 1f))
            : c.HpFrac < 0.25f ? Color.Lerp(team.color, Color.white, Mathf.PingPong(Time.time * 3f, 1f)) : team.color;
        hpText.text = c.dead ? "—" : $"{Mathf.CeilToInt(c.hp)} / {c.MaxHp:0} PV";
        gameBg.color = PanelColor;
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

    void SetSlot(int i, string icon, string label, string detail, SlotState st, float fill, float seconds, bool enabled)
    {
        var s = slots[i];
        string key = slot.Key(Mathf.Min(i, 2));
        s.tag.text = i == 3 ? "GAUCHE + DROITE" : string.IsNullOrEmpty(key) ? Side[i] : $"{Side[i]} · {key}";
        s.icon.sprite = Shapes.Icon(icon);
        s.label.text = label;
        s.sub.text = detail;

        Color bg = slot.team.color, fg = Ink;
        switch (st)
        {
            case SlotState.Active: case SlotState.Charged: bg = Gold; break;
            case SlotState.Charging: bg = Color.Lerp(slot.team.color, Gold, 0.5f); break;
            case SlotState.Cooldown: bg = CdBg; fg = TextMute; break;
        }
        if (!enabled) { bg = Color.Lerp(bg, Color.black, 0.6f); fg = new Color(fg.r, fg.g, fg.b, 0.45f); }
        s.bg.color = bg;
        s.icon.color = fg;
        s.fill.fillAmount = Mathf.Clamp01(fill);
        s.cd.text = st == SlotState.Cooldown && seconds > 0.05f ? seconds.ToString("0.0").Replace('.', ',') : "";
        s.glow.enabled = st == SlotState.Charged;
        if (st == SlotState.Charged) s.glow.color = new Color(Gold.r, Gold.g, Gold.b, 0.3f + 0.25f * Mathf.Sin(Time.time * 10f));
        s.label.color = st == SlotState.Charged ? Gold : Color.white;
        s.sub.color = i == 3 || i == 2 && !gm.IsMover(slot) ? Gold : TextDim;
    }
}
