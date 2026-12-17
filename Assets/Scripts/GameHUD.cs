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
        centerCount = UI.Label(box.transform, "", new Vector2(70, -56), new Vector2(160, 24), 18, new Color(0.79f, 0.79f, 0.84f), TextAnchor.MiddleLeft);
        center.SetActive(false);
    }

    void UpdateCenter()
    {
        var phase = gm.phase;
        bool roulette = phase == GameManager.Phase.MapRoulette;
        bool on = phase == GameManager.Phase.ClassSelect || phase == GameManager.Phase.MapSelect || roulette;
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
        bool[] done = phase == GameManager.Phase.ClassSelect ? gm.classDone : gm.mapDone;
        centerSub.text = phase == GameManager.Phase.ClassSelect ? "CHOIX DES CLASSES" : "VOTE DE LA CARTE";
        int n = 0;
        for (int i = 0; i < 4; i++)
        {
            if (done[i]) n++;
            pips[i].color = done[i] ? gm.seats[i].team.color : new Color(0.23f, 0.23f, 0.28f);
        }
        centerCount.text = $"{n} / 4 prêts";
    }

    /// <summary>Annonce brève affichée devant chaque joueur (orientée vers lui).</summary>
    public void Announce(string text, Color color)
    {
        foreach (var s in seatHuds) s.Announce(text, color);
    }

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
    readonly Text selHeader, selHint, selName, selProfile, selStats, selConstraint, readyText;
    readonly Image readyBadge;
    readonly GameObject readyPanel;
    readonly Image[] chips = new Image[6];
    readonly Text[] chipTexts = new Text[6];
    float rowShift;
    readonly Text readyBig, readyWait, readyRules, readyFooter;
    readonly Card[] cards = new Card[3];
    readonly KeyRow[] rows = new KeyRow[3];
    readonly Image spFrame, spBg, spIcon;
    readonly Text spHeader, spName, spDesc;
    readonly GameObject spKeys;

    // Textes centraux (titre / décompte / résultat) et avis d'inactivité
    readonly Text big, sub, notice;

    float announceTimer;
    string announceText;
    Color announceColor;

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
        roleText = Fit(L(game, -434, 8, 170, 26, 21, Color.white, true), 14);
        playerText = L(game, -434, -16, 170, 20, 13, tc, true);

        // Centre : 3 touches + capacité G+D, largeur fixe par touche (libellés sans chevauchement)
        for (int i = 0; i < 4; i++)
        {
            bool sp = i == 3;
            float x = -199f + 142f * i;
            var sl = new Slot();
            sl.tagBg = UI.Round(UI.Img(game, "TagBg", Shapes.Square, Gold, new Vector2(x, 44), new Vector2(46, 15)), 4);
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
            sl.sub = Fit(UI.Label(game, "", new Vector2(x, -60), new Vector2(132, 15), 12, TextMute, TextAnchor.MiddleCenter), 9);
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
        selHeader = L(select, -498, 128, 620, 24, 16, tc, true);
        selHint = L(select, 38, 128, 460, 24, 14, TextDim, false, TextAnchor.MiddleRight);
        readyBadge = UI.Round(UI.Img(select, "Ready", Shapes.Square, Gold, new Vector2(448, 128), new Vector2(100, 24)), 12);
        readyText = UI.Label(readyBadge.transform, "", Vector2.zero, new Vector2(100, 24), 13, Ink, TextAnchor.MiddleCenter, true);

        // Cartes de classe, empilées à gauche
        for (int i = 0; i < 3; i++)
        {
            var c = new Card { rt = UI.Rect(select, "Card", new Vector2(-373, 67 - 84 * i), new Vector2(250, 76)) };
            c.frame = UI.Round(UI.Img(c.rt, "Frame", Shapes.Square, Gold, Vector2.zero, new Vector2(250, 76)), 12);
            c.bg = UI.Round(UI.Img(c.rt, "Bg", Shapes.Square, CardBg, Vector2.zero, new Vector2(246, 72)), 10);
            UI.Round(UI.Img(c.rt, "IconBg", Shapes.Square, Ink, new Vector2(-93, 0), new Vector2(42, 42)), 10);
            c.icon = UI.Img(c.rt, "Icon", Shapes.Square, Color.white, new Vector2(-93, 0), new Vector2(28, 28));
            c.name = L(c.rt, -61, 11, 180, 22, 18, Color.white, true);
            c.tag = Fit(L(c.rt, -61, -12, 180, 18, 12, Gold, true), 9);
            cards[i] = c;
        }

        // Fiche : nom, profil, stats, une ligne par touche
        selName = L(select, -230, 88, 320, 34, 27, Color.white, true);
        selProfile = L(select, -230, 86, 360, 22, 15, new Color(0.79f, 0.79f, 0.84f), false);
        selStats = Fit(L(select, -230, 54, 538, 20, 13, new Color(0.89f, 0.89f, 0.92f), false), 10);
        // Statistiques en pastilles (comme la maquette)
        for (int i = 0; i < chips.Length; i++)
        {
            chips[i] = UI.Round(UI.Img(select, "Chip", Shapes.Square, new Color(0.11f, 0.11f, 0.15f), Vector2.zero, new Vector2(10, 22)), 11);
            chipTexts[i] = UI.Label(chips[i].transform, "", Vector2.zero, new Vector2(10, 22), 13, new Color(0.89f, 0.89f, 0.92f), TextAnchor.MiddleCenter);
        }
        for (int i = 0; i < 3; i++)
        {
            float y = 16 - 42 * i;
            var r = new KeyRow();
            var cap = UI.Round(UI.Img(select, "Key", Shapes.Square, KeyEdge, new Vector2(-212, y), new Vector2(36, 36)), 9);
            UI.Round(UI.Img(cap.transform, "Face", Shapes.Square, CardOn, new Vector2(0, 1.5f), new Vector2(36, 33)), 9);
            r.glyph = UI.Img(cap.transform, "Glyph", Shapes.Square, Color.white, new Vector2(0, 2), new Vector2(18, 18));
            r.letter = UI.Label(cap.transform, "", new Vector2(11, -11), new Vector2(14, 12), 10, TextDim, TextAnchor.MiddleCenter, true);
            r.cap = cap.gameObject;
            r.action = L(select, -184, y + 9, 490, 20, 15, Color.white, true);
            r.sub = Fit(L(select, -184, y - 10, 490, 18, 13, TextDim, false), 10);
            rows[i] = r;
        }
        selConstraint = Fit(L(select, -230, -114, 538, 20, 13, Warn, false), 10);

        // Carte de capacité (G + D), à droite
        spFrame = UI.Round(UI.Img(select, "SpFrame", Shapes.Square, new Color(1f, 0.82f, 0.35f, 0.55f), new Vector2(412, 106), new Vector2(174, 100), new Vector2(0.5f, 1f)), 11);
        spBg = UI.Round(UI.Img(select, "SpBg", Shapes.Square, SpecialBg, new Vector2(412, 105), new Vector2(172, 98), new Vector2(0.5f, 1f)), 10);
        spHeader = L(select, 338, 88, 100, 16, 11, Gold, true);
        var keys = UI.Rect(select, "SpKeys", new Vector2(464, 88), new Vector2(48, 17));
        spKeys = keys.gameObject;
        for (int k = 0; k < 2; k++)
        {
            var key = UI.Round(UI.Img(keys, "Key", Shapes.Square, Gold, new Vector2(k == 0 ? -15.5f : 15.5f, 0), new Vector2(17, 17)), 4);
            UI.Label(key.transform, k == 0 ? "G" : "D", Vector2.zero, new Vector2(17, 17), 11, Ink, TextAnchor.MiddleCenter, true);
        }
        UI.Label(keys, "+", Vector2.zero, new Vector2(14, 17), 11, Gold, TextAnchor.MiddleCenter, true);
        UI.Round(UI.Img(select, "SpIconBg", Shapes.Square, Gold, new Vector2(349, 62), new Vector2(24, 24)), 6);
        spIcon = UI.Img(select, "SpIcon", Shapes.Square, Ink, new Vector2(349, 62), new Vector2(16, 16));
        spName = UI.Label(select, "", new Vector2(427, 62), new Vector2(118, 34), 14, Gold, TextAnchor.MiddleLeft, true);
        spName.horizontalOverflow = HorizontalWrapMode.Wrap;
        spName.resizeTextForBestFit = true;
        spName.resizeTextMaxSize = 14;
        spName.resizeTextMinSize = 10;
        spDesc = UI.Label(select, "", new Vector2(412, 44), new Vector2(148, 20), 12, new Color(0.82f, 0.8f, 0.74f));
        spDesc.alignment = TextAnchor.UpperLeft;
        spDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
        spDesc.rectTransform.pivot = new Vector2(0.5f, 1f);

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
        bool selecting = phase == GameManager.Phase.ClassSelect || phase == GameManager.Phase.MapSelect || phase == GameManager.Phase.MapRoulette;
        game.gameObject.SetActive(phase == GameManager.Phase.Countdown || phase == GameManager.Phase.Playing || phase == GameManager.Phase.RoundOver || phase == GameManager.Phase.GameOver);
        select.gameObject.SetActive(selecting);
        big.text = sub.text = "";
        Team team = slot.team;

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
            case GameManager.Phase.ClassSelect:
                UpdateClassSelect();
                break;
            case GameManager.Phase.MapSelect:
            case GameManager.Phase.MapRoulette:
                UpdateMapSelect();
                break;
            case GameManager.Phase.Countdown:
                big.rectTransform.anchoredPosition = new Vector2(0, 250);
                sub.rectTransform.anchoredPosition = new Vector2(0, 200);
                int n = Mathf.CeilToInt(gm.settings.countdown - gm.phaseTime);
                big.text = n > 0 ? n.ToString() : "ALLUMEZ !";
                big.color = Color.white;
                sub.text = $"MANCHE {gm.round} / {gm.settings.roundsTotal}" +
                           (gm.round == 1 ? "  ·  CARTE : " + GameManager.MapNames[gm.mapKind == MapKind.Maze ? 0 : 1] : "  ·  " + RoundScore());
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
        if (phase == GameManager.Phase.Playing && announceTimer > 0f)
        {
            announceTimer -= Time.deltaTime;
            sub.rectTransform.anchoredPosition = new Vector2(0, 205);
            sub.text = Mathf.Repeat(announceTimer, 0.5f) < 0.38f ? announceText : "";
            sub.color = announceColor;
        }

        float idle = ArcadeMenu.IdleRemaining;
        notice.rectTransform.anchoredPosition = new Vector2(0, selecting ? 338 : 174);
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
        readyBadge.gameObject.SetActive(false);
        readyPanel.SetActive(me);
        if (me)
        {
            var S = gm.settings;
            readyBig.color = slot.team.color;
            readyWait.text = count >= 4 ? "Tout le monde est prêt !" : $"En attente des autres joueurs…  ({count}/4 prêts)";
            readyRules.text =
                $"Éteignez la bougie ennemie : <b><color=#FFD159>+{S.killPoints:0} point</color></b> (elle se rallume dans son camp)\n" +
                $"À {Clock(S.hillAppearAt)}, une <b>zone</b> s'ouvre : restez-y <b>seuls</b> pour la prendre, puis <b><color=#FFD159>+{S.pointsPerSecond:0} point / s</color></b>\n" +
                $"<b>{S.scoreToWin:0} points</b> = manche gagnée  ·  <b>{S.roundsToWin} manches sur {S.roundsTotal}</b> pour gagner la partie";
        }
        selHint.text = me ? "" : $"Gauche / Droite : choisir  ·  <b><color=#F2F2F5>Milieu : valider</color></b>  ({count}/4 prêts)";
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

    void SetSpecial(string header, bool keys, string icon, string name, string desc)
    {
        spHeader.text = header;
        spKeys.SetActive(keys);
        spIcon.sprite = Shapes.Icon(icon);
        spName.text = name;
        spDesc.text = desc;
        float nameH = Mathf.Max(24f, spName.preferredHeight);
        float top = 62f - nameH / 2f - 7f;
        spDesc.rectTransform.anchoredPosition = new Vector2(412, top);
        float descH = spDesc.preferredHeight;
        spDesc.rectTransform.sizeDelta = new Vector2(148, descH);
        float h = 105f - (top - descH - 10f);
        spBg.rectTransform.sizeDelta = new Vector2(172, h);
        spFrame.rectTransform.sizeDelta = new Vector2(174, h + 2f);
    }

    void SetName(string name, Color color, string profile)
    {
        selName.text = name;
        selName.color = color;
        selProfile.text = profile;
        float w = selName.preferredWidth;
        selProfile.rectTransform.anchoredPosition = new Vector2(-230 + w + 14 + 180, 86);
    }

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

    /// <summary>Pastilles de stats, de gauche à droite, sur une ou deux lignes. Renvoie le nombre de lignes.</summary>
    int SetChips(string stats)
    {
        var parts = string.IsNullOrEmpty(stats) ? new string[0] : stats.Split('·');
        float x = -230f, y = 54f, right = 308f;
        int lines = parts.Length > 0 ? 1 : 0, n = 0;
        foreach (var raw in parts)
        {
            string t = raw.Trim();
            if (t.Length == 0 || n >= chips.Length) continue;
            t = char.ToUpper(t[0]) + t.Substring(1);
            var txt = chipTexts[n];
            txt.text = t;
            float w = txt.preferredWidth + 20f;
            if (x + w > right && x > -230f) { x = -230f; y -= 26f; lines++; }
            chips[n].gameObject.SetActive(true);
            chips[n].rectTransform.anchoredPosition = new Vector2(x + w / 2f, y);
            chips[n].rectTransform.sizeDelta = new Vector2(w, 22);
            txt.rectTransform.sizeDelta = new Vector2(w, 22);
            x += w + 6f;
            n++;
        }
        for (int i = n; i < chips.Length; i++) chips[i].gameObject.SetActive(false);
        return lines;
    }

    void SetRow(int i, bool cap, string action, string detail, Color detailColor)
    {
        var r = rows[i];
        r.cap.SetActive(cap);
        r.glyph.sprite = i == 0 ? Shapes.Icon("left") : i == 2 ? Shapes.Icon("right") : Shapes.Circle;
        r.glyph.rectTransform.sizeDelta = i == 1 ? new Vector2(12, 12) : new Vector2(18, 18);
        r.letter.text = slot.Key(i);
        float y = 16 - 42 * i + rowShift;
        ((RectTransform)r.cap.transform).anchoredPosition = new Vector2(-212, y);
        r.sub.rectTransform.anchoredPosition = new Vector2(-184 + 245, y - 10);
        float left = cap ? -184f : -230f;
        float w = cap ? 490f : 536f;
        r.action.rectTransform.anchoredPosition = new Vector2(left + w / 2f, string.IsNullOrEmpty(detail) ? y : y + 9);
        r.action.rectTransform.sizeDelta = new Vector2(w, cap ? 20 : 38);
        r.action.horizontalOverflow = cap ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
        UI.SetBold(r.action, cap);
        r.action.fontSize = cap ? 15 : 14;
        r.action.text = cap ? $"<size=11><color=#8A8A9A>{Side[i]}</color></size>   {action}" : action;
        r.sub.text = detail;
        r.sub.color = detailColor;
    }

    void UpdateClassSelect()
    {
        Team team = slot.team;
        bool mover = gm.IsMover(slot);
        int choice = gm.classChoice[slot.seat];
        bool done = gm.classDone[slot.seat];
        selHeader.text = $"{slot.Name} · ÉQUIPE {team.name}<color=#A8A8B8> · CLASSE {(mover ? "DE DÉPLACEMENT" : "D'ATTAQUE")}</color>";
        for (int i = 0; i < 3; i++)
        {
            var info = mover ? Classes.Mover((MoverClass)i) : Classes.Fighter((FighterClass)i);
            SetCard(i, true, info.icon, info.name, "G + D · " + info.special, info.accent, i == choice, done);
        }
        var sel = mover ? Classes.Mover((MoverClass)choice) : Classes.Fighter((FighterClass)choice);
        SetName(sel.name, sel.accent, sel.profile);
        selStats.text = "";
        rowShift = SetChips(sel.stats) > 1 ? -20f : 0f;
        selConstraint.rectTransform.anchoredPosition = new Vector2(-230 + 269, -114 + rowShift);
        for (int i = 0; i < 3; i++)
        {
            SplitControl(sel.controls[i], out string action, out string detail, out bool charged);
            SetRow(i, true, action, detail, charged ? Gold : TextDim);
        }
        SetSpecial("CAPACITÉ", true, SpecialIcon(mover, choice), sel.special, sel.specialDesc);
        selConstraint.text = string.IsNullOrEmpty(sel.constraint) ? "" : "Contrainte : " + sel.constraint;
        SetHint(gm.classDone);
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
        for (int i = 0; i < 4; i++) if (gm.mapDone[i]) votes[gm.mapChoice[i]]++;
        selHeader.text = roulette
            ? $"{slot.Name} · ÉQUIPE {slot.team.name}<color=#FFD159> · ÉGALITÉ : TIRAGE AU SORT</color>"
            : $"{slot.Name} · ÉQUIPE {slot.team.name}<color=#A8A8B8> · VOTE DE LA CARTE</color>";
        string[] icons = { "maze", "tree" };
        Color[] accents = { new Color(0.75f, 0.7f, 0.65f), new Color(0.45f, 0.85f, 0.4f) };
        for (int i = 0; i < 2; i++)
            SetCard(i, true, icons[i], GameManager.MapNames[i], $"{votes[i]} vote{(votes[i] > 1 ? "s" : "")}", accents[i], i == choice, done);
        SetCard(2, false, "", "", "", Color.white, false, false);
        SetName(GameManager.MapNames[choice], accents[choice], "");
        SetChips("");
        rowShift = 0f;
        selStats.text = $"Kill = +{gm.settings.killPoints:0} pt  ·  zone ouverte à {Clock(gm.settings.hillAppearAt)} : +{gm.settings.pointsPerSecond:0} pt/s  ·  {gm.settings.scoreToWin:0} pts par manche";
        for (int i = 0; i < 3; i++) SetRow(i, false, MapInfo[choice][i], "", TextDim);
        SetSpecial("RÈGLE", false, icons[choice], "VOTE", "La carte la plus votée est jouée (égalité : tirage au sort).");
        selConstraint.text = "";
        if (roulette)
        {
            readyPanel.SetActive(false);
            readyBadge.gameObject.SetActive(false);
            selHint.text = gm.RouletteStopped ? $"<b><color=#FFD159>Carte tirée : {GameManager.MapNames[gm.roulettePick]}</color></b>" : "2 votes partout : la roulette décide…";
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

        ourScore.text = $"{team.name}  {Mathf.FloorToInt(team.score)}/{S.scoreToWin:0}  <size=13><color=#A8A8B8>MANCHES</color> {team.roundsWon}</size>";
        theirScore.text = $"<size=13>{enemy.roundsWon} <color=#A8A8B8>MANCHES</color></size>  {Mathf.FloorToInt(enemy.score)}/{S.scoreToWin:0}  {enemy.name}";
        theirScore.color = enemy.color;
        // Centre : manche et état de la zone
        var hill = gm.hill;
        string zone;
        Color zc = Color.white;
        if (!gm.HillOpen) zone = $"ZONE DANS {Clock(gm.HillOpensIn)}";
        else if (hill.contested) { zone = "ZONE DISPUTÉE"; zc = new Color(1f, 0.6f, 0.2f); }
        else if (hill.capturer != null) { zone = $"{hill.capturer.name} PREND LA ZONE {Mathf.RoundToInt(Mathf.Abs(hill.progress) * 100)} %"; zc = hill.capturer.color; }
        else if (hill.owner != null) { zone = $"ZONE {hill.owner.name} : +{S.pointsPerSecond:0} PT/S"; zc = hill.owner.color; }
        else { zone = "ZONE OUVERTE : ALLEZ-Y !"; zc = Hill.NeutralFlame; }
        clock.text = $"<color=#A8A8B8>MANCHE {gm.round}/{S.roundsTotal}</color>   {zone}";
        clock.color = zc;

        var info = mover ? Classes.Mover(team.moverClass) : Classes.Fighter(team.fighterClass);
        roleIcon.sprite = Shapes.Icon(info.icon);
        roleIcon.color = info.accent;
        roleText.text = info.name;
        playerText.text = $"{slot.Name}  ·  {(mover ? "DÉPLACEMENT" : "ATTAQUE")}";

        // Statut
        string status = "";
        if (c.dead) status = $"ÉTEINTE  {Mathf.CeilToInt(c.respawnTimer)} s";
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
        else if (gm.HillOpen && hill.capturer == team) status = $"PRISE DE LA ZONE  {Mathf.RoundToInt(Mathf.Abs(hill.progress) * 100)} %";
        else if (gm.HillOpen && hill.contested) status = "ZONE DISPUTÉE : CHASSEZ-LE !";
        else if (gm.HillOpen && hill.owner == team) status = "ZONE À VOUS : TENEZ-LA !";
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
            SetSlot(3, sp, info.special, "Capacité", st, c.specialCd / Classes.Cooldown(team.moverClass), c.specialCd, can || c.Busy);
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
                    SetSlot(1, "block", "BOUCLIER", "Maintenir", cb.blocking ? SlotState.Active : SlotState.Ready, busy, 0f, can);
                    SetSlot(2, "axe", cb.Charged ? "RELÂCHER !" : cb.Boosted ? "HACHE (RAGE)" : "HACHE", "Charger : tourbillon", mainSt, mainFill, 0f, can);
                    SetSlot(3, "boost", "RAGE", "Capacité", cb.Boosted ? SlotState.Active : spSt, spFill, cb.specialCd, can);
                    break;
                case FighterClass.Mage:
                    SetSlot(0, "wind", "RAFALE", "Pousse", pushSt, pushFill, cb.pushCd, can);
                    SetSlot(1, "gust", "BOURRASQUE", "Bond arrière", cb.utilCd > 0 ? SlotState.Cooldown : SlotState.Ready, cb.utilCd / cb.UtilMax, cb.utilCd, can);
                    SetSlot(2, "fireball", cb.Charged ? "RELÂCHER !" : "BOULE DE FEU", "Charger : grosse boule", mainSt, mainFill, 0f, can);
                    SetSlot(3, "bolt", "FOUDRE", "Capacité", spSt, spFill, cb.specialCd, can);
                    break;
                default:
                    SetSlot(0, "kick", "COUP BAS", "Dos : étourdit", pushSt, pushFill, cb.pushCd, can);
                    SetSlot(1, "parry", "CONTRE", "Coup suivant x2", cb.Parrying ? SlotState.Active : cb.utilCd > 0 ? SlotState.Cooldown : SlotState.Ready, cb.utilCd / cb.UtilMax, cb.utilCd, can);
                    SetSlot(2, "dagger", cb.Charged ? "RELÂCHER !" : cb.hitMult > 1f ? "DAGUE x2" : "DAGUE", "Charger : bond", mainSt, mainFill, 0f, can);
                    SetSlot(3, "mark", "MARQUE", "Capacité", spSt, spFill, cb.specialCd, can);
                    break;
            }
        }

        hpFill.fillAmount = c.HpFrac;
        hpFill.color = c.inRain && !c.dead ? Color.Lerp(team.color, new Color(0.4f, 0.65f, 1f), Mathf.PingPong(Time.time * 2f, 1f))
            : c.HpFrac < 0.25f ? Color.Lerp(team.color, Color.white, Mathf.PingPong(Time.time * 3f, 1f)) : team.color;
        hpText.text = c.dead ? "—" : $"{Mathf.CeilToInt(c.hp)} / {c.MaxHp:0} PV";
        gameBg.color = PanelColor;
    }

    void SetSlot(int i, string icon, string label, string detail, SlotState st, float fill, float seconds, bool enabled)
    {
        var s = slots[i];
        string key = slot.Key(Mathf.Min(i, 2));
        s.tag.text = i == 3 ? "G + D" : string.IsNullOrEmpty(key) ? Side[i] : $"{Side[i]} · {key}";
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
        s.sub.color = i == 2 && !gm.IsMover(slot) ? Gold : TextMute;
    }
}
