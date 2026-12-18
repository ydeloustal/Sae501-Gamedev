using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD en jeu d'une place, maquette A2 en pixel art : rôle | 3 touches (Gauche, Milieu, Droite) | capacité G + D | bougie
/// intégrée au bord droit du cadre. Un onglet sur le bord haut donne la manche, le score et la zone.
/// Panneau de 346 × 56 pixels d'art (1038 × 168 px), orienté vers son joueur par la place (SeatHUD).
/// </summary>
public class GamePanelA2
{
    const int P = Pix.P;
    public const int W = 346, H = 56;
    // Bougie : la cire occupe les lignes [BodyBottom - h, BodyBottom[ de la fente
    const int BodyBottom = 43, MaxBody = 37, CandleX = 330, CandleW = 9, CandleCenter = 334;

    readonly GameManager gm;
    readonly PlayerSlot slot;
    readonly Team team;
    readonly Pix.Pal pal;
    readonly bool mover;
    public readonly RectTransform root;

    class KeyCard
    {
        public Image card, icon, track, fill;
        public readonly Image[] pips = new Image[3];
        public Text label, sub;
        public string iconName;
        public bool iconActive;
    }

    // Rôle
    readonly Image roleIcon;
    readonly Text roleTag, roleClass, roleWord, rolePhrase;
    int roleClassShown = -1;

    readonly KeyCard[] keys = new KeyCard[3];
    readonly Sprite cardIdle, cardLit, cardCharged, cardChargedBlink;

    // Capacité G + D
    readonly Image spCard, spIcon, spBadge, spTrack, spFill;
    readonly Image[] spPips = new Image[3];
    readonly Text spHead, spName, spDesc, spBadgeText, spCdBig, spCdSmall;
    readonly Sprite spReady, spIdle, spActive, spActiveBlink;
    string spIconName;

    // Bougie
    readonly Image slotFrame, halo, flame, wick, body, bodyHi, bodyShade, bodyTop, band;
    readonly Image[] smoke = new Image[3];
    readonly Text hpText;

    // Onglet du score et voile « étourdi / éteinte »
    readonly Text tabText;
    readonly GameObject overlay;
    readonly Text overBig, overSmall;

    CombatSettings S => gm.settings;

    public GamePanelA2(Transform seatRoot, GameManager manager, PlayerSlot s)
    {
        Pix.Init();
        gm = manager;
        slot = s;
        team = s.team;
        pal = Pix.For(team);
        mover = gm.IsMover(s);

        // Bas du panneau à 2 px du bord de l'écran (la place est à 6 px)
        root = UI.Rect(seatRoot, "GameA2", new Vector2(0, -4), new Vector2(W * P, H * P), new Vector2(0.5f, 0f));
        var t = root.transform;

        // Ombre portée d'un pixel, puis cadre aux couleurs de l'équipe
        var shadow = new Color(0f, 0f, 0f, 0.55f);
        Pix.Sliced(t, "Shadow", 1, 1, W, H, Pix.Frame(shadow, shadow, 2));
        Pix.Sliced(t, "Frame", 0, 0, W, H, Pix.Frame(pal.main, Pix.PanelBg, 2));

        // ----- Rôle -----
        var role = Pix.Sliced(t, "Role", 4, 4, 62, 48, Pix.Frame(pal.line, pal.bg, 1)).transform;
        roleIcon = Pix.Pic(role, "Icon", 3, 3, Pix.Icon(mover ? "move" : "sword", pal, false));
        roleTag = Pix.Label(role, 19, 4, 41, 6, 15, pal.main);
        roleClass = Pix.Fit(Pix.Label(role, 19, 10, 41, 8, 20, Pix.Ink), 14);
        roleWord = Pix.Fit(Pix.Label(role, 4, 20, 56, 10, 28, Pix.Ink, true), 16);
        rolePhrase = Pix.Fit(Pix.Label(role, 4, 31, 55, 15, 16, Pix.Dim, false, TextAnchor.UpperLeft, true), 12);

        // ----- 3 touches -----
        cardIdle = Pix.Frame(Pix.CardLine, Pix.CardBg, 1);
        cardLit = Pix.Frame(pal.main, pal.bg, 1);
        cardCharged = Pix.Frame(Pix.Gold, pal.bg, 1);
        cardChargedBlink = Pix.Frame(Pix.GoldLight, pal.bg, 1);
        for (int i = 0; i < 3; i++)
        {
            var k = new KeyCard();
            k.card = Pix.Sliced(t, "Key" + i, 69 + 63 * i, 4, 60, 48, cardIdle);
            var kt = k.card.transform;
            k.icon = Pix.Pic(kt, "Icon", 3, 3, Pix.White);
            // 3 petits carrés : celui qui est allumé donne la position du bouton
            for (int p = 0; p < 3; p++) k.pips[p] = Pix.Solid(kt, "Pip", 45 + 4 * p, 4, 3, 3, p == i ? pal.main : Pix.PipOff);
            k.label = Pix.Fit(Pix.Label(kt, 4, 20, 54, 9, 24, Pix.Ink), 16);
            k.sub = Pix.Fit(Pix.Label(kt, 4, 29, 53, 12, 16, Pix.Dim, false, TextAnchor.UpperLeft, true), 12);
            k.track = Pix.Solid(kt, "Track", 4, 43, 52, 2, Pix.Track);
            k.fill = Pix.Solid(k.track.transform, "Fill", 0, 0, 52, 2, Pix.Gold);
            keys[i] = k;
        }

        // ----- Capacité (Gauche + Droite) -----
        spReady = Pix.Frame(Pix.Gold, Pix.GoldBg, 1);
        spIdle = Pix.Frame(Pix.CardLine, Pix.CardBg, 1);
        spActive = Pix.Frame(Pix.GoldLight, Pix.GoldBg, 1);
        spActiveBlink = Pix.Frame(Pix.Gold, Pix.GoldBg, 1);
        spCard = Pix.Sliced(t, "Special", 258, 4, 62, 48, spReady);
        var st = spCard.transform;
        for (int p = 0; p < 3; p++) spPips[p] = Pix.Solid(st, "Pip", 4 + 4 * p, 4, 3, 3, p == 1 ? Pix.PipOff : Pix.Gold);
        spHead = Pix.Label(st, 17, 3, 44, 6, 13, Pix.Gold);
        spHead.text = "GAUCHE + DROITE";
        spIcon = Pix.Pic(st, "Icon", 3, 11, Pix.White);
        spName = Pix.Fit(Pix.Label(st, 19, 12, 41, 14, 20, Pix.Gold, false, TextAnchor.UpperLeft, true), 14);
        spDesc = Pix.Fit(Pix.Label(st, 4, 27, 55, 12, 14, Pix.Dim, false, TextAnchor.UpperLeft, true), 11);
        spBadge = Pix.Solid(st, "Badge", 4, 40, 19, 6, Pix.Gold);
        spBadgeText = Pix.Label(spBadge.transform, 0, 0, 19, 6, 15, Pix.PanelBg, true, TextAnchor.MiddleCenter);
        spCdBig = Pix.Label(st, 4, 29, 24, 12, 32, Pix.Ink, true);
        spCdSmall = Pix.Label(st, 22, 34, 38, 6, 14, Pix.Dim);
        spCdSmall.text = "RECHARGE";
        spTrack = Pix.Solid(st, "Track", 4, 43, 54, 2, Pix.Track);
        spFill = Pix.Solid(spTrack.transform, "Fill", 0, 0, 54, 2, Pix.CdFill);

        // ----- Bougie intégrée au bord droit : fente graduée que la cire remplit selon les PV -----
        Pix.Solid(t, "Divider", 322, 1, 1, 54, pal.main);
        slotFrame = Pix.Sliced(t, "Slot", 326, 3, 17, 44, Pix.Frame(Color.white, Pix.Hex("07090b"), 0));
        foreach (float f in new[] { 0.25f, 0.5f, 0.75f })
        {
            int y = BodyBottom - Mathf.RoundToInt(f * MaxBody);
            Pix.Solid(t, "Tick", 327, y, 2, 1, Pix.Tick);
            Pix.Solid(t, "Tick", 340, y, 2, 1, Pix.Tick);
        }
        Pix.Solid(t, "Holder", CandleCenter - 5, BodyBottom, 11, 2, Pix.Holder);
        Pix.Solid(t, "HolderTop", CandleCenter - 5, BodyBottom, 11, 1, Pix.HolderTop);
        body = Pix.Solid(t, "Wax", CandleX, BodyBottom, CandleW, 0, Pix.Wax);
        bodyHi = Pix.Solid(t, "WaxLight", CandleX + 1, BodyBottom, 2, 0, Pix.WaxLight);
        bodyShade = Pix.Solid(t, "WaxShade", CandleX + CandleW - 2, BodyBottom, 2, 0, Pix.WaxShade);
        bodyTop = Pix.Solid(t, "WaxTop", CandleX, BodyBottom, CandleW, 1, Pix.WaxTop);
        band = Pix.Solid(t, "Band", CandleX, BodyBottom - 3, CandleW, 1, pal.main);
        wick = Pix.Solid(t, "Wick", CandleCenter, BodyBottom, 1, 2, Pix.Wick);
        halo = Pix.Pic(t, "Halo", CandleCenter - 13, 0, Pix.Halo(pal));
        flame = Pix.Pic(t, "Flame", CandleCenter - 3, 0, Pix.Flame(pal, 0, false));
        for (int k = 0; k < 3; k++) smoke[k] = Pix.Solid(t, "Smoke", CandleCenter, 0, 1, 1, Pix.Smoke);
        Pix.Sliced(t, "Plaque", CandleCenter - 9, 47, 19, 7, Pix.Frame(Pix.PlaqueLine, Pix.Plaque, 0));
        Pix.Solid(t, "PlaqueLight", CandleCenter - 8, 48, 17, 1, Pix.PlaqueLight);
        hpText = Pix.Label(t, CandleCenter - 9, 47, 19, 7, 20, Pix.Ink, true, TextAnchor.MiddleCenter);

        // ----- Onglet posé sur le bord haut : manche, score, zone -----
        var tab = Pix.Sliced(t, "Tab", 83, -4, 180, 8, Pix.Frame(pal.main, Pix.PanelBg, 1));
        tabText = Pix.Label(tab.transform, 0, 0, 180, 8, 16, Pix.Ink, false, TextAnchor.MiddleCenter);

        // ----- Voile sur les touches : étourdi (touches bloquées) ou bougie éteinte -----
        var ov = Pix.Solid(t, "Blocked", 67, 2, 255, 52, new Color(0.03f, 0.035f, 0.045f, 0.82f));
        overlay = ov.gameObject;
        overBig = Pix.Label(ov.transform, 0, 13, 255, 13, 34, Pix.Crit, true, TextAnchor.MiddleCenter);
        overSmall = Pix.Label(ov.transform, 0, 28, 255, 8, 18, Pix.Dim, false, TextAnchor.MiddleCenter);
        overlay.SetActive(false);
    }

    // ---------- Mise à jour ----------

    /// <param name="tell">Message bref pour ce joueur (action refusée…), prioritaire sur la phrase du rôle.</param>
    public void Update(string tell = null)
    {
        var c = team.candle;
        if (c == null) return;
        var cb = c.combat;
        UpdateTab();
        UpdateRole(c, cb, tell);
        if (mover) UpdateMover(c);
        else UpdateFighter(c, cb);
        UpdateCandle(c);

        bool blink = Mathf.Repeat(Time.time, 0.8f) < 0.55f;
        if (c.dead)
        {
            overlay.SetActive(true);
            overBig.text = "BOUGIE ÉTEINTE";
            overBig.color = pal.main;
            overSmall.text = $"Rallumage au fond du camp dans {Mathf.CeilToInt(Mathf.Max(0f, c.respawnTimer))} s";
        }
        else if (c.Stunned)
        {
            overlay.SetActive(true);
            overBig.text = $"ÉTOURDI  {Secs(c.StunTimer)}";
            overBig.color = blink ? Pix.Crit : Pix.GoldShade;
            overSmall.text = "Touches bloquées";
        }
        else overlay.SetActive(false);
    }

    void UpdateTab()
    {
        Team enemy = gm.OtherTeam(team);
        var hill = gm.hill;
        string zone;
        Color zc = Pix.Ink;
        if (!gm.HillOpen) zone = $"ZONE DANS {Clock(gm.HillOpensIn)}";
        else if (hill.contested) { zone = "ZONE DISPUTÉE"; zc = Pix.Hex("ff9a33"); }
        else if (hill.capturer != null) { zone = $"{hill.capturer.name} PREND LA ZONE {Mathf.RoundToInt(Mathf.Abs(hill.progress) * 100)} %"; zc = Pix.For(hill.capturer).main; }
        else if (hill.owner != null) { zone = $"ZONE {hill.owner.name} +{S.pointsPerSecond:0}/S"; zc = Pix.For(hill.owner).main; }
        else { zone = "ZONE OUVERTE !"; zc = Hill.NeutralFlame; }
        tabText.text =
            // manche en cours et manches gagnées (premier à roundsToWin)
            $"<color=#8f98a4>MANCHE {gm.round}</color> <color={pal.hex}>{team.roundsWon}</color><color=#8f98a4>-</color><color={Pix.For(enemy).hex}>{enemy.roundsWon}</color>   " +
            $"<color={pal.hex}>{team.name} {Mathf.FloorToInt(team.score)}</color><color=#8f98a4> – </color>" +
            $"<color={Pix.For(enemy).hex}>{Mathf.FloorToInt(enemy.score)} {enemy.name}</color><color=#8f98a4> (en {S.scoreToWin:0})</color>   " +
            $"<color=#{ColorUtility.ToHtmlStringRGB(zc)}>{zone}</color>";
    }

    void UpdateRole(Candle c, CandleCombat cb, string tell)
    {
        int cls = mover ? (int)team.moverClass : (int)team.fighterClass;
        if (cls != roleClassShown)
        {
            roleClassShown = cls;
            var info = mover ? Classes.Mover(team.moverClass) : Classes.Fighter(team.fighterClass);
            roleClass.text = Title(info.name);
            roleTag.text = $"{slot.Name} · {team.name}";
            roleWord.text = mover ? "DÉPLACEMENT" : "ATTAQUE";
        }

        // Phrase du rôle, remplacée par l'état du moment quand il y en a un
        Team enemy = gm.OtherTeam(team);
        var hill = gm.hill;
        string status = "";
        if (!string.IsNullOrEmpty(tell)) status = Title(tell);
        else if (c.dead || c.Stunned) status = "";
        else if (c.mobility == Candle.Mobility.MagCharge) status = $"Téléportation dans {Mathf.CeilToInt(c.mobilityTimer)} s";
        else if (c.mobility == Candle.Mobility.TankDash) status = "Dash : immunisé !";
        else if (c.mobility == Candle.Mobility.BanditWindup) status = "Dash dans le dos…";
        else if (cb.hitMult > 1f) status = "Prochain coup ×2";
        else if (enemy.candle != null && enemy.candle.markTimer > 0f && enemy.candle.markedBy == c) status = $"Ennemi marqué {Mathf.CeilToInt(enemy.candle.markTimer)} s";
        else if (c.markTimer > 0f) status = "Tu es marqué !";
        else if (c.inRain) status = "Sous la pluie : ça fond !";
        else if (gm.HillOpen && hill.capturer == team) status = $"Prise de la zone {Mathf.RoundToInt(Mathf.Abs(hill.progress) * 100)} %";
        else if (gm.HillOpen && hill.contested) status = "Zone disputée : chasse-le !";
        else if (gm.HillOpen && hill.owner == team) status = "Zone à vous : tenez-la !";
        rolePhrase.text = status.Length > 0 ? status : mover ? "Tu diriges la bougie" : "Tu combats pour l'équipe";
        rolePhrase.color = status.Length > 0 ? Pix.Gold : Pix.Dim;
    }

    void UpdateMover(Candle c)
    {
        bool can = c.CanMove || !gm.Playing;
        var mv = c.movement;
        SetKey(0, "turnL", "Tourner", "vers la gauche", false, mv.turnInput > 0 || slot.Held(0), 0f, 0f, false, can);
        SetKey(1, "up", "Avancer", "tout droit", false, mv.forward || slot.Held(1), 0f, 0f, false, can);
        SetKey(2, "turnR", "Tourner", "vers la droite", false, mv.turnInput < 0 || slot.Held(2), 0f, 0f, false, can);

        float max = Classes.Cooldown(team.moverClass);
        var info = Classes.Mover(team.moverClass);
        string icon = team.moverClass switch { MoverClass.Tank => "dash", MoverClass.Magicien => "teleport", _ => "mask" };
        SetSpecial(icon, Title(info.special), info.specialHint, c.Busy,
            c.mobility == Candle.Mobility.MagCharge ? c.mobilityTimer : 0f, c.specialCd, max);
    }

    void UpdateFighter(Candle c, CandleCombat cb)
    {
        bool can = c.CanAct || !gm.Playing;
        bool pushing = cb.Attacking && cb.CurrentAttack == AttackKind.Push;
        bool striking = cb.Attacking && cb.CurrentAttack != AttackKind.Push && cb.CurrentAttack != AttackKind.Bolt && cb.CurrentAttack != AttackKind.Mark;
        float pushCd = cb.pushCd / cb.PushMax;
        float utilCd = cb.utilCd / cb.UtilMax;
        float charge = cb.Charged ? 1f : cb.ChargeFrac;
        bool charged = cb.Charged;
        float spCd = cb.specialCd, spMax = cb.SpecialMax;
        var info = Classes.Fighter(team.fighterClass);
        string spName = Title(info.special), spHint = info.specialHint;

        switch (team.fighterClass)
        {
            case FighterClass.Guerrier:
                SetKey(0, "kick", "Coup de pied", "repousse", false, pushing || slot.Held(0), pushCd, 0f, false, can);
                // pas de bouclier pendant la charge de la hache
                SetKey(1, "shield", "Bouclier", cb.WarriorCharging ? "pas en chargeant" : "bloque devant", false, cb.blocking, 0f, 0f, false, can && !cb.WarriorCharging);
                SetKey(2, "axe", charged ? "Relâche !" : cb.Boosted ? "Hache (rage)" : "Hache", "Maintenir : Tourbillon", true,
                    striking || slot.Held(2), 0f, charge, charged, can);
                SetSpecial("rage", spName, spHint, cb.Boosted, cb.boostTimer, spCd, spMax);
                break;
            case FighterClass.Mage:
                SetKey(0, "wind", "Rafale", "repousse loin", false, pushing || slot.Held(0), pushCd, 0f, false, can);
                SetKey(1, "gust", "Bourrasque", "bond en arrière", false, slot.Held(1), utilCd, 0f, false, can);
                SetKey(2, "fireball", charged ? "Relâche !" : "Boule de feu", "Maintenir : grosse boule", true,
                    striking || slot.Held(2), 0f, charge, charged, can);
                SetSpecial("bolt", spName, spHint, cb.BoltCharging, 0f, spCd, spMax);
                break;
            default:
                SetKey(0, "kick", "Coup bas", "dans le dos : étourdit", false, pushing || slot.Held(0), pushCd, 0f, false, can);
                SetKey(1, "parry", "Contre", "coup suivant ×2", false, cb.Parrying, cb.Parrying ? 0f : utilCd, 0f, false, can);
                SetKey(2, "dagger", charged ? "Relâche !" : cb.hitMult > 1f ? "Dague ×2" : "Dague", "Maintenir : bond", true,
                    striking || slot.Held(2), 0f, charge, charged, can);
                SetSpecial("mark", spName, spHint, false, 0f, spCd, spMax);
                break;
        }
    }

    /// <summary>Carte d'une touche : appuyée = cadre et fond aux couleurs de l'équipe ; jauge dorée = charge, grise = recharge.</summary>
    void SetKey(int i, string icon, string label, string sub, bool subGold, bool pressed, float cd, float charge, bool charged, bool enabled)
    {
        var k = keys[i];
        bool lit = pressed && enabled;
        bool blink = Mathf.Repeat(Time.time, 0.3f) < 0.15f;
        k.card.sprite = charged ? (blink ? cardChargedBlink : cardCharged) : lit || charge > 0f ? cardLit : cardIdle;
        if (k.iconName != icon || k.iconActive != lit)
        {
            k.iconName = icon;
            k.iconActive = lit;
            Pix.SetPic(k.icon, Pix.Icon(icon, pal, lit));
        }
        bool cooling = cd > 0.001f;
        k.icon.color = !enabled || cooling ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
        k.label.text = label;
        k.label.color = charged ? Pix.Gold : enabled && !cooling ? Pix.Ink : Pix.Mute;
        k.sub.text = sub;
        k.sub.color = subGold ? Pix.Gold : Pix.Dim;
        k.pips[i].color = lit ? pal.light : pal.main;

        // Jauge : la charge monte en or ; la recharge se vide en gris
        float f = charge > 0f ? charge : cooling ? cd : 0f;
        k.track.gameObject.SetActive(f > 0.001f);
        k.fill.color = charge > 0f ? (charged && blink ? Pix.GoldLight : Pix.Gold) : Pix.CdFill;
        k.fill.rectTransform.sizeDelta = new Vector2(Mathf.RoundToInt(Mathf.Clamp01(f) * 52) * P, 2 * P);
    }

    /// <summary>Capacité G + D : « PRÊT » ; en cours (secondes restantes) ; en recharge (compte à rebours et barre).</summary>
    void SetSpecial(string icon, string name, string desc, bool active, float activeSecs, float cd, float max)
    {
        bool cooling = !active && cd > 0.05f;
        bool blink = Mathf.Repeat(Time.time, 0.3f) < 0.15f;
        spCard.sprite = active ? (blink ? spActiveBlink : spActive) : cooling ? spIdle : spReady;
        if (spIconName != icon)
        {
            spIconName = icon;
            Pix.SetPic(spIcon, Pix.Icon(icon, pal, false));
        }
        Color gold = cooling ? Pix.GoldShade : Pix.Gold;
        spIcon.color = cooling ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
        spHead.color = gold;
        spPips[0].color = spPips[2].color = gold;
        spName.text = name;
        spName.color = gold;

        spDesc.gameObject.SetActive(!cooling);
        spDesc.text = desc;
        spBadge.gameObject.SetActive(!cooling);
        spBadgeText.text = active ? (activeSecs > 0.05f ? $"{Mathf.CeilToInt(activeSecs)} s" : "ACTIF") : "PRÊT";

        spCdBig.gameObject.SetActive(cooling);
        spCdSmall.gameObject.SetActive(cooling);
        spTrack.gameObject.SetActive(cooling);
        if (cooling)
        {
            spCdBig.text = $"{Mathf.CeilToInt(cd)} s";
            int x = 4 + Mathf.CeilToInt(spCdBig.preferredWidth / P) + 2;
            Pix.Place(spCdSmall, x, 34, 60 - x, 6);
            float done = max > 0f ? 1f - Mathf.Clamp01(cd / max) : 1f;
            spFill.rectTransform.sizeDelta = new Vector2(Mathf.RoundToInt(done * 54) * P, 2 * P);
        }
    }

    void UpdateCandle(Candle c)
    {
        float frac = c.dead ? 0f : c.HpFrac;
        bool crit = !c.dead && frac < 0.25f;
        int h = c.dead ? 2 : Mathf.Max(3, Mathf.RoundToInt(frac * MaxBody));
        int top = BodyBottom - h;

        Pix.Place(body, CandleX, top, CandleW, h);
        Pix.Place(bodyHi, CandleX + 1, top + 1, 2, h - 1);
        Pix.Place(bodyShade, CandleX + CandleW - 2, top + 1, 2, h - 1);
        Pix.Place(bodyTop, CandleX, top, CandleW, 1);
        band.gameObject.SetActive(h > 5);
        Pix.Place(wick, CandleCenter, top - 2, 1, 2);

        flame.gameObject.SetActive(!c.dead);
        halo.gameObject.SetActive(!c.dead);
        if (!c.dead)
        {
            int frame = Mathf.FloorToInt(Time.time * 8f) % 3;
            var sprite = Pix.Flame(pal, frame, crit);
            int fw = Mathf.RoundToInt(sprite.rect.width), fh = Mathf.RoundToInt(sprite.rect.height);
            Pix.SetPic(flame, sprite);
            // le bas de la flamme recouvre le haut de la mèche ; à pleine vie elle sort du cadre
            int fy = top - 1 - fh;
            flame.rectTransform.anchoredPosition = new Vector2((CandleCenter - fw / 2) * P, -fy * P);
            int hy = fy + fh / 2 - 13;
            halo.rectTransform.anchoredPosition = new Vector2((CandleCenter - 13) * P, -hy * P);
            halo.color = new Color(1f, 1f, 1f, crit ? 0.55f : Mathf.Repeat(Time.time, 0.5f) < 0.25f ? 1f : 0.85f);
        }

        // Fumée de la bougie éteinte : 3 pixels qui montent
        for (int k = 0; k < 3; k++)
        {
            smoke[k].gameObject.SetActive(c.dead);
            if (!c.dead) continue;
            int step = Mathf.FloorToInt(Time.time * 6f) + k * 3;
            int rise = step % 9;
            int dx = (step / 3 + k) % 2 == 0 ? 0 : 1;
            Pix.Place(smoke[k], CandleCenter - 1 + dx + k % 2, top - 3 - rise, 1, 1);
        }

        slotFrame.color = crit ? Pix.Crit : pal.line;
        hpText.text = c.dead ? "0" : Mathf.CeilToInt(c.hp).ToString();
        hpText.color = crit ? Pix.Crit : Pix.Ink;
    }

    // ---------- Utilitaires ----------

    static string Secs(float s) => s.ToString("0.0").Replace('.', ',') + " s";

    static string Clock(float seconds)
    {
        int t = Mathf.CeilToInt(Mathf.Max(0f, seconds));
        return $"{t / 60}:{t % 60:00}";
    }

    /// <summary>« DASH DANS LE DOS » → « Dash dans le dos ».</summary>
    static string Title(string s) => string.IsNullOrEmpty(s) ? s : s.Substring(0, 1) + s.Substring(1).ToLowerInvariant();
}
