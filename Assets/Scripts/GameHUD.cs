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

    public static Font font;
    GameManager gm;
    readonly SeatHUD[] seatHuds = new SeatHUD[4];
    RectTransform popupLayer;
    readonly List<PopupItem> popups = new();

    class PopupItem { public Text text; public Vector2 world; public float t; public Color color; }

    public void Build(GameManager manager)
    {
        gm = manager;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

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

        for (int i = 0; i < 4; i++) seatHuds[i] = new SeatHUD(transform, gm, gm.seats[i]);
    }

    /// <summary>Annonce brève affichée devant chaque joueur (orientée vers lui).</summary>
    public void Announce(string text, Color color)
    {
        foreach (var s in seatHuds) s.Announce(text, color);
    }

    public void Popup(Vector2 world, string text, Color color, float scale)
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
        t.font = GameHUD.font;
        t.text = text;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = anchor;
        t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }
}


/// <summary>Tout ce qu'affiche une place : titre, sélection de classe, vote de carte, HUD de jeu, compte à rebours, fin.</summary>
public class SeatHUD
{
    public readonly PlayerSlot slot;
    readonly GameManager gm;
    readonly RectTransform root;

    // HUD de jeu
    readonly RectTransform game;
    readonly Image gameBg, roleIcon, hpFill;
    readonly Text roleText, playerText, statusText, hpText, ourScore, theirScore, clock;
    readonly Slot[] slots = new Slot[4];

    // Sélection (classe / carte)
    readonly RectTransform select;
    readonly Text selHeader, selProfile, selStats, selSpecial, selConstraint, selFooter;
    readonly Text[] selLines = new Text[3];
    readonly Card[] cards = new Card[3];

    // Textes centraux (titre / décompte / résultat) et avis d'inactivité
    readonly Text big, sub, notice;

    float announceTimer;
    string announceText;
    Color announceColor;

    class Slot { public Image bg, fill, icon; public Text label; }
    class Card { public RectTransform rt; public Image bg, frame, icon; public Text name, tag; }

    static readonly Color PanelColor = new Color(0.03f, 0.03f, 0.06f, 0.9f);
    static readonly Color Dim = new Color(0.22f, 0.22f, 0.26f);
    static readonly Color Active = new Color(1f, 0.85f, 0.3f);
    static readonly Color Gold = new Color(1f, 0.82f, 0.35f);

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

        // ----- HUD de jeu (840 × 158, repère du joueur : +y vers le centre de l'écran) -----
        game = UI.Rect(root, "Game", Vector2.zero, new Vector2(840, 158), new Vector2(0.5f, 0f));
        gameBg = UI.Img(game, "Bg", Shapes.Square, PanelColor, Vector2.zero, new Vector2(840, 158));
        UI.Img(game, "Accent", Shapes.Square, tc, new Vector2(0, 77), new Vector2(840, 4));

        ourScore = UI.Label(game, "", new Vector2(-250, 56), new Vector2(300, 28), 20, tc, TextAnchor.MiddleLeft, true);
        clock = UI.Label(game, "", new Vector2(0, 56), new Vector2(200, 28), 20, Color.white, TextAnchor.MiddleCenter, true);
        theirScore = UI.Label(game, "", new Vector2(250, 56), new Vector2(300, 28), 20, Color.white, TextAnchor.MiddleRight, true);

        // Gauche : classe
        roleIcon = UI.Img(game, "RoleIcon", Shapes.Icon("move"), tc, new Vector2(-372, -8), new Vector2(58, 58));
        roleText = UI.Label(game, "", new Vector2(-262, 12), new Vector2(150, 26), 20, Color.white, TextAnchor.MiddleLeft, true);
        playerText = UI.Label(game, "", new Vector2(-262, -12), new Vector2(150, 22), 14, tc, TextAnchor.MiddleLeft);
        statusText = UI.Label(game, "", new Vector2(-300, -50), new Vector2(230, 24), 16, Active, TextAnchor.MiddleCenter, true);

        // Centre : 3 boutons + capacité G+D
        for (int i = 0; i < 4; i++)
        {
            bool sp = i == 3;
            float x = sp ? 152f : -130f + i * 90f;
            float size = sp ? 74f : 64f;
            var sl = new Slot();
            if (sp) UI.Img(game, "SpecialFrame", Shapes.Square, Gold, new Vector2(x, -10), new Vector2(size + 6, size + 6));
            sl.bg = UI.Img(game, "SlotBg", Shapes.Square, Dim, new Vector2(x, -10), new Vector2(size, size));
            sl.icon = UI.Img(game, "SlotIcon", Shapes.Square, Color.white, new Vector2(x, -10), new Vector2(size * 0.7f, size * 0.7f));
            sl.fill = UI.Img(game, "SlotFill", Shapes.Square, new Color(0, 0, 0, 0.7f), new Vector2(x, -10), new Vector2(size, size));
            sl.fill.type = Image.Type.Filled;
            sl.fill.fillMethod = Image.FillMethod.Radial360;
            sl.fill.fillOrigin = (int)Image.Origin360.Top;
            sl.fill.fillClockwise = false;
            sl.label = UI.Label(game, "", new Vector2(x, -62), new Vector2(110, 20), 13, sp ? Gold : Color.white, TextAnchor.MiddleCenter, true);
            slots[i] = sl;
        }
        UI.Label(game, "G + D", new Vector2(152, 38), new Vector2(80, 18), 13, Gold, TextAnchor.MiddleCenter, true);

        // Droite : PV
        UI.Img(game, "Flame", Shapes.Icon("flame"), new Color(1f, 0.7f, 0.25f), new Vector2(240, -10), new Vector2(36, 36));
        UI.Img(game, "HpBack", Shapes.Square, new Color(0.15f, 0.15f, 0.18f), new Vector2(335, -10), new Vector2(140, 26));
        hpFill = UI.Img(game, "HpFill", Shapes.Square, tc, new Vector2(335, -10), new Vector2(140, 26));
        hpFill.type = Image.Type.Filled;
        hpFill.fillMethod = Image.FillMethod.Horizontal;
        hpText = UI.Label(game, "", new Vector2(335, -45), new Vector2(160, 24), 18, Color.white, TextAnchor.MiddleCenter, true);

        // ----- Sélection (1000 × 400) -----
        select = UI.Rect(root, "Select", Vector2.zero, new Vector2(1000, 400), new Vector2(0.5f, 0f));
        UI.Img(select, "Bg", Shapes.Square, PanelColor, Vector2.zero, new Vector2(1000, 400));
        UI.Img(select, "Accent", Shapes.Square, tc, new Vector2(0, 198), new Vector2(1000, 5));
        selHeader = UI.Label(select, "", new Vector2(0, 176), new Vector2(980, 30), 22, tc, TextAnchor.MiddleCenter, true);
        for (int i = 0; i < 3; i++)
        {
            var c = new Card { rt = UI.Rect(select, "Card", new Vector2((i - 1) * 320f, 122), new Vector2(290, 70)) };
            c.frame = UI.Img(c.rt, "Frame", Shapes.Square, Gold, Vector2.zero, new Vector2(296, 76));
            c.bg = UI.Img(c.rt, "Bg", Shapes.Square, Dim, Vector2.zero, new Vector2(290, 70));
            c.icon = UI.Img(c.rt, "Icon", Shapes.Square, Color.white, new Vector2(-105, 0), new Vector2(50, 50));
            c.name = UI.Label(c.rt, "", new Vector2(20, 8), new Vector2(200, 28), 22, Color.white, TextAnchor.MiddleLeft, true);
            c.tag = UI.Label(c.rt, "", new Vector2(20, -18), new Vector2(200, 20), 13, new Color(0.8f, 0.8f, 0.85f), TextAnchor.MiddleLeft);
            cards[i] = c;
        }
        selProfile = UI.Label(select, "", new Vector2(0, 68), new Vector2(980, 24), 18, Color.white, TextAnchor.MiddleCenter, true);
        selStats = UI.Label(select, "", new Vector2(0, 42), new Vector2(980, 22), 15, new Color(0.85f, 0.85f, 0.9f));
        for (int i = 0; i < 3; i++)
            selLines[i] = UI.Label(select, "", new Vector2(0, 14 - i * 23), new Vector2(980, 22), 15, Color.white);
        selSpecial = UI.Label(select, "", new Vector2(0, -78), new Vector2(960, 46), 15, Gold, TextAnchor.MiddleCenter, true);
        selSpecial.horizontalOverflow = HorizontalWrapMode.Wrap;
        selConstraint = UI.Label(select, "", new Vector2(0, -112), new Vector2(960, 20), 14, new Color(1f, 0.6f, 0.4f));
        selFooter = UI.Label(select, "", new Vector2(0, -160), new Vector2(980, 34), 22, Color.white, TextAnchor.MiddleCenter, true);

        // ----- Textes « grands » (titre, décompte, résultat) -----
        big = UI.Label(root, "", new Vector2(0, 260), new Vector2(900, 80), 60, Color.white, TextAnchor.MiddleCenter, true);
        big.gameObject.AddComponent<Outline>().effectColor = Color.black;
        sub = UI.Label(root, "", new Vector2(0, 205), new Vector2(900, 40), 26, Color.white, TextAnchor.MiddleCenter, true);
        sub.gameObject.AddComponent<Outline>().effectColor = Color.black;
        notice = UI.Label(root, "", new Vector2(0, 175), new Vector2(900, 26), 18, new Color(1f, 0.6f, 0.4f), TextAnchor.MiddleCenter, true);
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
        bool selecting = phase == GameManager.Phase.ClassSelect || phase == GameManager.Phase.MapSelect;
        game.gameObject.SetActive(phase == GameManager.Phase.Countdown || phase == GameManager.Phase.Playing || phase == GameManager.Phase.GameOver);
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
                UpdateMapSelect();
                break;
            case GameManager.Phase.Countdown:
                big.rectTransform.anchoredPosition = new Vector2(0, 250);
                sub.rectTransform.anchoredPosition = new Vector2(0, 200);
                int n = Mathf.CeilToInt(gm.settings.countdown - gm.phaseTime);
                big.text = n > 0 ? n.ToString() : "ALLUMEZ !";
                big.color = Color.white;
                sub.text = "CARTE : " + GameManager.MapNames[gm.mapKind == MapKind.Maze ? 0 : 1];
                sub.color = Gold;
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
                    : $"Équipe {(gm.winner != null ? gm.winner.name : "—")}";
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
        notice.rectTransform.anchoredPosition = new Vector2(0, selecting ? 418 : 172);
#if WEB_DEMO
        const string idleTarget = "à l'écran titre";
#else
        const string idleTarget = "au menu";
#endif
        notice.text = idle <= 10f ? $"Aucun appui : retour {idleTarget} dans {Mathf.CeilToInt(Mathf.Max(0, idle))} s" : "";
    }

    // ---------- Sélection ----------

    static readonly string[] Side = { "Gauche", "Milieu", "Droite" };

    void SetCard(int i, bool visible, string icon, string name, string tag, Color accent, bool selected, bool locked, float x, float width)
    {
        var c = cards[i];
        c.rt.gameObject.SetActive(visible);
        if (!visible) return;
        c.rt.anchoredPosition = new Vector2(x, 122);
        c.rt.sizeDelta = new Vector2(width, 70);
        c.bg.rectTransform.sizeDelta = new Vector2(width, 70);
        c.frame.rectTransform.sizeDelta = new Vector2(width + 8, 78);
        c.icon.rectTransform.anchoredPosition = new Vector2(-width / 2f + 40f, 0);
        c.name.rectTransform.anchoredPosition = new Vector2(-width / 2f + 75f + 100f, 8);
        c.tag.rectTransform.anchoredPosition = new Vector2(-width / 2f + 75f + 100f, -18);
        c.icon.sprite = Shapes.Icon(icon);
        c.icon.color = accent;
        c.name.text = name;
        c.tag.text = tag;
        c.frame.enabled = selected;
        c.frame.color = locked ? new Color(0.5f, 1f, 0.5f) : Gold;
        float pulse = selected && !locked ? 0.5f + 0.5f * Mathf.Sin(Time.time * 6f) : 0f;
        c.bg.color = selected ? Color.Lerp(new Color(0.18f, 0.18f, 0.24f), new Color(accent.r * 0.4f, accent.g * 0.4f, accent.b * 0.4f), 0.6f + 0.4f * pulse) : Dim;
        c.name.color = selected ? Color.white : new Color(0.7f, 0.7f, 0.75f);
    }

    string Footer(bool[] done)
    {
        int count = 0;
        foreach (bool d in done) if (d) count++;
        if (done[slot.seat]) { selFooter.color = new Color(0.5f, 1f, 0.5f); return $"VALIDÉ !   En attente des autres… ({count}/4)"; }
        selFooter.color = Color.white;
        return Mathf.Repeat(Time.time, 1.2f) < 0.9f ? $"Gauche / Droite : choisir   ·   Milieu : valider   ({count}/4 prêts)" : "";
    }

    void UpdateClassSelect()
    {
        Team team = slot.team;
        bool mover = gm.IsMover(slot);
        int choice = gm.classChoice[slot.seat];
        bool done = gm.classDone[slot.seat];
        selHeader.text = $"{slot.Name}  ·  ÉQUIPE {team.name}  ·  CLASSE {(mover ? "DE DÉPLACEMENT" : "D'ATTAQUE")}";
        for (int i = 0; i < 3; i++)
        {
            var info = mover ? Classes.Mover((MoverClass)i) : Classes.Fighter((FighterClass)i);
            SetCard(i, true, info.icon, info.name, info.profile, info.accent, i == choice, done, (i - 1) * 320f, 290f);
        }
        var sel = mover ? Classes.Mover((MoverClass)choice) : Classes.Fighter((FighterClass)choice);
        selProfile.text = sel.name + " — " + sel.profile;
        selProfile.color = sel.accent;
        selStats.text = sel.stats;
        for (int i = 0; i < 3; i++) selLines[i].text = $"{Side[i]} ({slot.Label(i)}) : {sel.controls[i]}";
        selSpecial.text = $"CAPACITÉ (Gauche + Droite ensemble) — {sel.special} : {sel.specialDesc}";
        selConstraint.text = string.IsNullOrEmpty(sel.constraint) ? "" : "Contrainte : " + sel.constraint;
        selFooter.text = Footer(gm.classDone);
    }

    static readonly string[][] MapInfo =
    {
        new[] { "Couloirs sans impasse : murs fissurés à casser à la hache, aux boules de feu…",
                "Portails sur les murs : chacun mène à son symétrique, dans l'autre camp.",
                "Scies qui font l'aller-retour d'un mur à l'autre." },
        new[] { "Arène ouverte parsemée d'arbres.",
                "Boule de feu ou foudre : l'arbre prend feu et brûle ceux qui s'en approchent.",
                "Averses venues du bord : la cire fond très vite, même sous le minimum de PV." },
    };

    void UpdateMapSelect()
    {
        int choice = gm.mapChoice[slot.seat];
        bool done = gm.mapDone[slot.seat];
        var votes = new int[2];
        for (int i = 0; i < 4; i++) if (gm.mapDone[i]) votes[gm.mapChoice[i]]++;
        selHeader.text = $"{slot.Name}  ·  ÉQUIPE {slot.team.name}  ·  VOTE DE LA CARTE";
        string[] icons = { "maze", "tree" };
        Color[] accents = { new Color(0.75f, 0.7f, 0.65f), new Color(0.45f, 0.85f, 0.4f) };
        for (int i = 0; i < 2; i++)
            SetCard(i, true, icons[i], GameManager.MapNames[i], $"{votes[i]} vote{(votes[i] > 1 ? "s" : "")}", accents[i], i == choice, done, i == 0 ? -220f : 220f, 380f);
        SetCard(2, false, "", "", "", Color.white, false, false, 0, 0);
        selProfile.text = GameManager.MapNames[choice];
        selProfile.color = accents[choice];
        selStats.text = "Deux points à capturer : un seul actif, il change tous les " + gm.settings.hillSwitchEvery.ToString("0") +
                        " pts  ·  " + gm.settings.scoreToWin.ToString("0") + " pts pour gagner";
        for (int i = 0; i < 3; i++) selLines[i].text = MapInfo[choice][i];
        selSpecial.text = "La carte la plus votée est jouée (égalité : tirage au sort).";
        selConstraint.text = "";
        selFooter.text = Footer(gm.mapDone);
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

        ourScore.text = $"{team.name}  {Mathf.FloorToInt(team.score)}/{S.scoreToWin:0}";
        theirScore.text = $"{Mathf.FloorToInt(enemy.score)}  {enemy.name}";
        theirScore.color = enemy.color;
        int secs = Mathf.CeilToInt(Mathf.Max(0, gm.matchTimeLeft));
        clock.text = $"{secs / 60}:{secs % 60:00}";
        clock.color = gm.hill.owner != null ? gm.hill.owner.color : Color.white;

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
        else if (cb.Boosted) status = $"RAGE  {Mathf.CeilToInt(cb.boostTimer)} s";
        else if (cb.hitMult > 1f) status = "PROCHAIN COUP x2";
        else if (enemy.candle.markTimer > 0f && enemy.candle.markedBy == c) status = $"ENNEMI MARQUÉ  {Mathf.CeilToInt(enemy.candle.markTimer)} s";
        else if (c.markTimer > 0f) status = "VOUS ÊTES MARQUÉ";
        else if (c.inRain) status = "SOUS LA PLUIE !";
        statusText.text = status;

        Color ready = Color.Lerp(team.color, Color.black, 0.25f);
        if (mover)
        {
            bool can = c.CanMove;
            var mv = c.movement;
            SetSlot(0, "left", "TOURNER", mv.turnInput > 0 ? Active : ready, 0f, can);
            SetSlot(1, "up", "AVANCER", mv.forward ? Active : ready, 0f, can);
            SetSlot(2, "right", "TOURNER", mv.turnInput < 0 ? Active : ready, 0f, can);
            string sp = team.moverClass switch { MoverClass.Tank => "tank", MoverClass.Magicien => "teleport", _ => "dash" };
            SetSlot(3, sp, info.special, c.Busy ? Active : (c.specialCd > 0 ? Dim : ready), c.specialCd / Classes.Cooldown(team.moverClass), can || c.Busy);
        }
        else
        {
            bool can = c.CanAct;
            float busy = cb.Attacking ? cb.AttackRemaining : 0f;
            bool pushing = cb.Attacking && cb.CurrentAttack == AttackKind.Push;
            bool striking = cb.Attacking && cb.CurrentAttack != AttackKind.Push;
            float pushFill = Mathf.Max(busy, cb.pushCd / cb.PushMax);
            // Charge de l'attaque principale : le cadran se vide à mesure que la charge monte
            float cf = cb.ChargeFrac;
            float mainFill = cf > 0f ? 1f - cf : busy;
            Color mainBg = cb.Charged ? Gold : striking || cf > 0f ? Active : ready;
            switch (team.fighterClass)
            {
                case FighterClass.Guerrier:
                    SetSlot(0, "kick", "COUP DE PIED", pushing ? Active : ready, pushFill, can);
                    SetSlot(1, "block", "BOUCLIER", cb.blocking ? Active : ready, busy, can);
                    SetSlot(2, "axe", cb.Charged ? "TOURBILLON !" : cb.Boosted ? "HACHE (RAGE)" : "HACHE", mainBg, mainFill, can);
                    SetSlot(3, "boost", "RAGE", cb.Boosted ? Active : (cb.specialCd > 0 ? Dim : ready), cb.specialCd / cb.SpecialMax, can);
                    break;
                case FighterClass.Mage:
                    SetSlot(0, "wind", "RAFALE", pushing ? Active : ready, pushFill, can);
                    SetSlot(1, "gust", "BOURRASQUE", cb.utilCd > 0 ? Dim : ready, cb.utilCd / cb.UtilMax, can);
                    SetSlot(2, "fireball", cb.Charged ? "GROSSE BOULE !" : "BOULE DE FEU", mainBg, mainFill, can);
                    SetSlot(3, "bolt", "FOUDRE", cb.specialCd > 0 ? Dim : ready, cb.specialCd / cb.SpecialMax, can);
                    break;
                default:
                    SetSlot(0, "kick", "COUP BAS", pushing ? Active : ready, pushFill, can);
                    SetSlot(1, "parry", "CONTRE", cb.Parrying ? Active : (cb.utilCd > 0 ? Dim : ready), cb.utilCd / cb.UtilMax, can);
                    SetSlot(2, "dagger", cb.Charged ? "BOND !" : cb.hitMult > 1f ? "DAGUE x2" : "DAGUE", mainBg, mainFill, can);
                    SetSlot(3, "mark", "MARQUE", cb.specialCd > 0 ? Dim : ready, cb.specialCd / cb.SpecialMax, can);
                    break;
            }
        }

        hpFill.fillAmount = c.HpFrac;
        hpFill.color = c.inRain && !c.dead ? Color.Lerp(team.color, new Color(0.4f, 0.65f, 1f), Mathf.PingPong(Time.time * 2f, 1f))
            : c.HpFrac < 0.25f ? Color.Lerp(team.color, Color.white, Mathf.PingPong(Time.time * 3f, 1f)) : team.color;
        hpText.text = c.dead ? "—" : $"{Mathf.CeilToInt(c.hp)} / {c.MaxHp:0} PV";
        gameBg.color = PanelColor;
    }

    void SetSlot(int i, string icon, string label, Color bg, float fill, bool enabled)
    {
        var s = slots[i];
        s.icon.sprite = Shapes.Icon(icon);
        s.label.text = label;
        s.bg.color = enabled ? bg : Color.Lerp(bg, Color.black, 0.6f);
        s.icon.color = enabled ? Color.white : new Color(1, 1, 1, 0.4f);
        s.fill.fillAmount = Mathf.Clamp01(fill);
    }
}
