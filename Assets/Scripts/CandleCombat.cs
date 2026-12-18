using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Joueur Attaque. Les 3 boutons dépendent de la classe (Guerrier / Mage / Assassin) :
/// Gauche = poussée, Milieu = défense / utilitaire, Droite = attaque principale
/// (maintenir = charger, relâcher une fois chargé = attaque chargée), Gauche + Droite (fenêtre d'accord) = capacité spéciale.
/// Les coups partent dans la direction de la bougie.
/// </summary>
public class CandleCombat : MonoBehaviour
{
    public bool blocking;
    public float pushCd, utilCd, specialCd;
    public float boostTimer, parryTimer;
    public float hitMult = 1f;

    Candle c;
    int pending = -1;
    float pendingTime;

    AttackDef atk;
    AttackKind atkKind;
    int phase;              // 0 windup, 1 active, 2 recovery
    float phaseTime, atkElapsed, timeScale = 1f, atkDamage, atkMult = 1f;
    bool hitDone, obstacleDone, leapStarted;
    float atkRadius;        // rayon de la boule de feu lancée par l'attaque en cours
    bool leapPending;       // bond lancé, pas encore de contact
    float leapDamage, leapKnock;

    // Attaque chargée : maintenir Droite
    float chargeTime;
    bool chargeHeld;

    SpriteRenderer hitbox, shield, parryRing, boltGlow, boltAim, chargeFx, spinFx;
    static readonly List<Collider2D> overlaps = new();

    static CombatSettings S => GameManager.I.settings;

    public FighterClass Class => c.team.fighterClass;
    public bool Attacking => atk != null;
    public AttackKind CurrentAttack => atkKind;
    public bool Boosted => boostTimer > 0f;
    public bool Parrying => parryTimer > 0f;
    public bool Guarding => blocking || Parrying;
    /// <summary>Fraction restante de l'attaque en cours (1 → 0).</summary>
    public float AttackRemaining => atk == null ? 0f : 1f - Mathf.Clamp01(atkElapsed / (atk.Total * timeScale));
    public float SpecialMax => Classes.Cooldown(Class);
    public float UtilMax => Class == FighterClass.Mage ? S.gustCooldown : S.parryCooldown + S.parryWindow;
    public float PushMax => Class == FighterClass.Assassin ? S.lowBlowCooldown : S.pushCooldown;
    /// <summary>Temps de maintien nécessaire pour l'attaque chargée de la classe.</summary>
    public float ChargeMax => Class switch
    {
        FighterClass.Guerrier => S.warChargeTime,
        FighterClass.Mage => S.mageChargeTime,
        _ => S.assChargeTime,
    };
    /// <summary>Progression de la charge (0 → 1), 0 si on ne charge pas.</summary>
    public float ChargeFrac => chargeHeld ? Mathf.Clamp01(chargeTime / ChargeMax) : 0f;
    public bool Charged => chargeHeld && chargeTime >= ChargeMax;
    float chargedAt = -9f, chargeSparkTimer;
    bool wasCharged;
    /// <summary>Clignotement (0 → 1) du personnage quand l'attaque chargée est prête : éclat net au moment où elle le devient, puis 3 battements par seconde.</summary>
    public float ChargeBlink
    {
        get
        {
            if (!Charged || c.dead) return 0f;
            float t = Time.time - chargedAt;
            return 0.5f + 0.5f * Mathf.Cos(t * Mathf.PI * 2f * 3f);
        }
    }

    /// <summary>Attaque chargée du Guerrier en préparation ou en cours : ni bouclier, ni soin (la cire au sol n'est pas ramassée).</summary>
    public bool WarriorCharging => Class == FighterClass.Guerrier && (ChargeFrac > 0.08f || (atk != null && atkKind == AttackKind.Spin));

    /// <summary>Portée de la Foudre ; 0 dans les réglages = sans limite (plus long que la carte).</summary>
    static float BoltRange => S.boltRange > 0f ? S.boltRange : 200f;

    /// <summary>Charge de la Foudre en cours (visée affichée, rotation ralentie).</summary>
    public bool BoltCharging => atk != null && atkKind == AttackKind.Bolt && phase == 0;

    public void Init(Candle candle)
    {
        c = candle;
        hitbox = Shapes.Sprite(transform, "Hitbox", Shapes.Square, c.team.color, 12, false);
        hitbox.enabled = false;
        shield = Shapes.Sprite(transform, "Shield", Shapes.Arc, new Color(0.75f, 0.9f, 1f, 0.9f), 15, false, default, 1.25f);
        shield.enabled = false;
        parryRing = Shapes.Sprite(transform, "Parry", Shapes.Ring, new Color(0.65f, 1f, 0.5f, 0.9f), 15, false, default, 1.3f);
        parryRing.enabled = false;
        boltGlow = Shapes.Sprite(transform, "BoltGlow", Shapes.Glow, new Color(1f, 0.95f, 0.4f, 0.8f), 15, false, default, 1.4f);
        boltGlow.enabled = false;
        boltAim = Shapes.Sprite(transform, "BoltAim", Shapes.Square, new Color(1f, 0.95f, 0.4f, 0.5f), 12, false);
        boltAim.enabled = false;
        chargeFx = Shapes.Sprite(transform, "ChargeFx", Shapes.ThinRing, Color.white, 15, false, default, 1f);
        chargeFx.enabled = false;
        spinFx = Shapes.Sprite(transform, "SpinFx", Shapes.Ring, new Color(1f, 0.6f, 0.3f, 0.85f), 15, false, default, 1f);
        spinFx.enabled = false;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (GameManager.I.Playing)
        {
            pushCd = Mathf.Max(0, pushCd - dt);
            utilCd = Mathf.Max(0, utilCd - dt);
            specialCd = Mathf.Max(0, specialCd - dt);
            boostTimer = Mathf.Max(0, boostTimer - dt);
            parryTimer = Mathf.Max(0, parryTimer - dt);
        }

        if (!c.CanAct)
        {
            if (Attacking || blocking || pending >= 0) Interrupt();
            UpdateVisuals();
            return;
        }

        var s = c.team.AttackInput;
        UpdateAttack(dt);

        // Accord Gauche + Droite (fenêtre chordWindow) = capacité spéciale
        bool l = s.Down(0), r = s.Down(2);
        if (l && r) Special(s);
        else if (l || r)
        {
            int b = l ? 0 : 2;
            if (pending >= 0 && pending != b) Special(s);
            else if (pending < 0) { pending = b; pendingTime = 0f; }
        }
        if (pending >= 0)
        {
            pendingTime += dt;
            if (pendingTime >= S.chordWindow)
            {
                int b = pending;
                pending = -1;
                if (b == 0) Push();
                // Droite : rien au moment de l'appui ; l'attaque part au relâchement (normale, ou chargée si la charge est pleine)
                else if (!s.Held(2)) StartMain();
            }
        }

        // Maintenir Droite = charger ; relâcher une fois chargé = attaque chargée
        bool holdRight = s.Held(2) && !s.Held(0);
        if (holdRight)
        {
            if (!chargeHeld) { chargeHeld = true; chargeTime = 0f; }
            chargeTime += dt;
        }
        else if (chargeHeld)
        {
            bool ready = chargeTime >= ChargeMax && !s.Held(0);
            chargeHeld = false;
            chargeTime = 0f;
            if (ready) StartCharged();
            // Relâché avant la fin de la charge : attaque de base (si l'accord est encore en attente, il s'en charge)
            else if (pending != 2 && !s.Held(0)) StartMain();
        }

        // Bouton du milieu
        switch (Class)
        {
            case FighterClass.Guerrier:
                blocking = s.Held(1) && !Attacking && !chargeHeld;   // pas de bouclier pendant la charge
                break;
            case FighterClass.Mage:
                blocking = false;
                if (s.Down(1)) Gust();
                break;
            default:
                blocking = false;
                if (s.Down(1)) Parry();
                break;
        }
        UpdateVisuals();
    }

    /// <summary>Action impossible : le joueur Attaque voit pourquoi sur son panneau.</summary>
    void Refused(float seconds) => GameManager.I.Tell(c.team.fighterSlot, $"RECHARGE : ENCORE {Mathf.CeilToInt(seconds)} s");

    // ---------- Actions ----------

    void StartMain()
    {
        if (Attacking) return;
        switch (Class)
        {
            case FighterClass.Guerrier:
                StartAttack(S.axe, AttackKind.Hit, Boosted ? S.warBoostDamage : S.axe.damage, Boosted ? S.warBoostCycle / S.axe.Total : 1f);
                break;
            case FighterClass.Mage:
                var cast = new AttackDef("Boule de feu", S.fireballDamage, 0.15f, 0.01f, Mathf.Max(0.05f, S.fireballCycle - 0.16f), Vector2.zero, 0.5f, 0);
                StartAttack(cast, AttackKind.Fireball, S.fireballDamage, 1f);
                break;
            default:
                StartAttack(S.dagger, AttackKind.Hit, S.dagger.damage, 1f);
                break;
        }
    }

    /// <summary>Attaque chargée : Guerrier = attaque circulaire, Assassin = bond en avant, Mage = grosse boule de feu.</summary>
    void StartCharged()
    {
        InterruptAttack();
        var gm = GameManager.I;
        switch (Class)
        {
            case FighterClass.Guerrier:
                StartAttack(new AttackDef("Attaque circulaire", S.warSpinDamage, 0.08f, 0.14f, 0.45f, Vector2.zero, 0f, S.warSpinKnockback),
                            AttackKind.Spin, S.warSpinDamage, 1f);
                gm.Popup(c.Pos, "TOURBILLON !", new Color(1f, 0.6f, 0.3f), 1.1f);
                break;
            case FighterClass.Mage:
                var cast = new AttackDef("Grosse boule de feu", S.bigFireballDamage, 0.2f, 0.01f, 0.5f, Vector2.zero, 0.5f, 0);
                StartAttack(cast, AttackKind.Fireball, S.bigFireballDamage, 1f);
                atkRadius = S.bigFireballRadius;
                break;
            default:
                float leapTime = S.assLeapDistance / Mathf.Max(0.1f, S.assLeapSpeed);
                StartAttack(new AttackDef("Bond", S.assLeapDamage, 0.05f, leapTime, 0.2f, Vector2.zero, 0f, 4f),
                            AttackKind.Leap, S.assLeapDamage, 1f);
                gm.Popup(c.Pos, "BOND !", new Color(0.65f, 0.9f, 0.55f), 1f);
                break;
        }
    }

    void Push()
    {
        if (Attacking) return;
        if (pushCd > 0f) { Refused(pushCd); return; }
        pushCd = PushMax;
        var def = Class switch { FighterClass.Guerrier => S.kick, FighterClass.Mage => S.wind, _ => S.lowBlow };
        StartAttack(def, AttackKind.Push, 0f, 1f);
    }

    void Gust()
    {
        if (utilCd > 0f) { Refused(utilCd); return; }
        utilCd = S.gustCooldown;
        GameAudio.Play("vent");
        InterruptAttack();
        c.SelfKnock(-c.Dir * S.gustSpeed, S.gustTime);
        for (int i = 0; i < 8; i++)
            Fx.Smoke(c.Pos + c.Dir * 0.3f, (Vector2)(Quaternion.Euler(0, 0, Random.Range(-40f, 40f)) * c.Dir) * Random.Range(2f, 5f), 0.5f, 0.3f, 0.9f, new Color(0.85f, 0.92f, 1f, 0.35f));
        GameManager.I.Popup(c.Pos, "BOURRASQUE", new Color(0.8f, 0.9f, 1f), 0.8f);
    }

    void Parry()
    {
        if (utilCd > 0f) { Refused(utilCd); return; }
        utilCd = S.parryCooldown + S.parryWindow;
        GameAudio.Play("dague", 0.6f, 0.05f, 0.7f);
        InterruptAttack();
        parryTimer = S.parryWindow;
    }

    /// <summary>Contre réussi : prochaine attaque boostée.</summary>
    public void OnParried()
    {
        parryTimer = 0f;
        hitMult = S.parryBoost;
        utilCd = Mathf.Min(utilCd, 0.3f);
    }

    public float ConsumeHitMult()
    {
        float m = hitMult;
        hitMult = 1f;
        return m;
    }

    void Special(PlayerSlot s)
    {
        pending = -1;
        chargeHeld = false;
        chargeTime = 0f;
        s.Lock();
        if (specialCd > 0f) { Refused(specialCd); return; }
        InterruptAttack();
        var gm = GameManager.I;
        switch (Class)
        {
            case FighterClass.Guerrier:
                boostTimer = S.warBoostTime;
                GameAudio.Play("rage");
                gm.Popup(c.Pos, "RAGE !", new Color(1f, 0.45f, 0.2f), 1.3f);
                break;
            case FighterClass.Mage:
                StartAttack(new AttackDef("Foudre", 0, S.boltWindup, 0.01f, 0.3f, Vector2.zero, 0, 0), AttackKind.Bolt, 0f, 1f);
                break;
            default:
                StartAttack(S.markStrike, AttackKind.Mark, S.markStrike.damage, 1f);
                break;
        }
        specialCd = SpecialMax;
    }

    // ---------- Déroulé d'une attaque ----------

    void StartAttack(AttackDef def, AttackKind kind, float damage, float scale)
    {
        if (Attacking) return;
        atk = def;
        atkKind = kind;
        atkDamage = damage;
        timeScale = scale;
        atkMult = kind == AttackKind.Hit || kind == AttackKind.Mark || kind == AttackKind.Leap ? ConsumeHitMult() : 1f;
        atkRadius = S.fireballRadius;
        phase = 0;
        phaseTime = 0f;
        atkElapsed = 0f;
        hitDone = false;
        obstacleDone = false;
        leapStarted = false;
        blocking = false;
        switch (kind)
        {
            case AttackKind.Hit: GameAudio.Play(Class == FighterClass.Assassin ? "dague" : "hache", 0.8f); break;
            case AttackKind.Push: GameAudio.Play(Class == FighterClass.Mage ? "vent" : "poussee", 0.8f); break;
            case AttackKind.Spin: GameAudio.Play("tourbillon"); break;
            case AttackKind.Leap: GameAudio.Play("bond"); break;
            case AttackKind.Bolt: GameAudio.Play("foudre_visee"); break;
            case AttackKind.Mark: GameAudio.Play("dague", 1f, 0.05f, 0.8f); break;
        }
    }

    void UpdateAttack(float dt)
    {
        if (atk == null) return;
        phaseTime += dt;
        atkElapsed += dt;
        while (atk != null)
        {
            float dur = (phase == 0 ? atk.windup : phase == 1 ? atk.active : atk.recovery) * timeScale;
            if (phaseTime < dur) break;
            if (phase == 1) ActiveFrame();   // garantit au moins un test de la phase active
            phaseTime -= dur;
            phase++;
            if (phase > 2) atk = null;
        }
        if (atk != null && phase == 1) ActiveFrame();
    }

    void ActiveFrame()
    {
        if (hitDone) return;
        switch (atkKind)
        {
            case AttackKind.Fireball:
                hitDone = true;
                Vector2 muzzle = c.Pos + c.Dir * (S.radius + atkRadius);
                Fireball.Spawn(c, muzzle, c.Dir, atkDamage, atkRadius);
                GameAudio.Play(atkRadius > S.fireballRadius ? "grosse_boule_feu" : "boule_feu");
                // départ de flamme
                Fx.Burst(muzzle, new Color(1f, 0.6f, 0.2f), atkRadius > S.fireballRadius ? 14 : 7, 5f, 0.3f, 0.3f, c.Dir);
                return;
            case AttackKind.Bolt:
                hitDone = true;
                CastBolt();
                return;
            case AttackKind.Spin:
                CheckSpin();
                return;
            case AttackKind.Leap:
                if (!leapStarted)
                {
                    leapStarted = true;
                    hitDone = true;   // la suite (contact) est gérée pas à pas par LeapContact
                    leapPending = true;
                    leapDamage = atkDamage * atkMult;
                    leapKnock = atk.knockback;
                    c.StartLeap(c.Dir * S.assLeapSpeed, S.assLeapDistance / Mathf.Max(0.1f, S.assLeapSpeed));
                    LeapContact();
                }
                return;
        }
        CheckHit();
        if (atkKind != AttackKind.Push && !obstacleDone) HitObstacles();
    }

    /// <summary>Coups contre les murs fissurés du labyrinthe (la hache en enlève 2).</summary>
    void HitObstacles()
    {
        Vector2 dir = c.Dir;
        Vector2 center = c.Pos + dir * atk.offset;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        overlaps.Clear();
        Physics2D.OverlapBox(center, atk.size, angle, ContactFilter2D.noFilter, overlaps);
        foreach (var col in overlaps)
        {
            var wall = col.GetComponent<BreakableWall>();
            if (wall == null) continue;
            obstacleDone = true;
            wall.Hit(Class == FighterClass.Guerrier ? 2 : 1);
        }
    }

    /// <summary>Attaque circulaire du Guerrier : touche tout autour de lui (ennemi + murs fissurés).</summary>
    void CheckSpin()
    {
        if (!obstacleDone)
        {
            obstacleDone = true;
            overlaps.Clear();
            Physics2D.OverlapCircle(c.Pos, S.warSpinRadius, ContactFilter2D.noFilter, overlaps);
            foreach (var col in overlaps) col.GetComponent<BreakableWall>()?.Hit(2);
        }
        var enemy = GameManager.I.OtherTeam(c.team).candle;
        if (!enemy.Targetable) return;
        if ((enemy.Pos - c.Pos).magnitude > S.warSpinRadius + S.radius) return;
        hitDone = true;
        enemy.ReceiveAttack(c, AttackKind.Spin, atkDamage * atkMult, atk.knockback, c.Pos, true);
    }

    /// <summary>Bond de l'Assassin (appelé à chaque pas physique) : le premier contact avec l'ennemi lui retire des PV et arrête le bond.</summary>
    public void LeapContact()
    {
        if (!leapPending) return;
        var enemy = GameManager.I.OtherTeam(c.team).candle;
        if (!enemy.Targetable) return;
        if ((enemy.Pos - c.Pos).magnitude > S.radius * 2f + 0.15f) return;
        leapPending = false;
        c.StopLeap();
        enemy.ReceiveAttack(c, AttackKind.Hit, leapDamage, leapKnock, c.Pos, true);
    }

    void CheckHit()
    {
        var enemy = GameManager.I.OtherTeam(c.team).candle;
        if (!enemy.Targetable) return;
        Vector2 dir = c.Dir;
        Vector2 right = new Vector2(dir.y, -dir.x);
        Vector2 center = c.Pos + dir * atk.offset;
        Vector2 d = enemy.Pos - center;
        float lx = Mathf.Clamp(Vector2.Dot(d, right), -atk.size.x * 0.5f, atk.size.x * 0.5f);
        float ly = Mathf.Clamp(Vector2.Dot(d, dir), -atk.size.y * 0.5f, atk.size.y * 0.5f);
        Vector2 closest = center + right * lx + dir * ly;
        if ((enemy.Pos - closest).sqrMagnitude > S.radius * S.radius) return;
        hitDone = true;   // une seule cible par attaque

        float dmg = atkDamage * atkMult;
        bool back = false;
        if (Class == FighterClass.Assassin)
        {
            back = Vector2.Dot(enemy.Dir, c.Pos - enemy.Pos) < 0f;   // on est derrière lui
            if (back && atkKind != AttackKind.Push) dmg *= S.backstabMult;
        }
        bool landed = enemy.ReceiveAttack(c, atkKind, dmg, atk.knockback, c.Pos, true);
        if (!landed) return;
        if (back && atkKind == AttackKind.Push)
        {
            // Coup bas dans le dos : étourdit
            enemy.Stun(S.lowBlowBackStun);
            GameManager.I.Popup(enemy.Pos + Vector2.up * 0.5f, "COUP BAS DANS LE DOS !", new Color(0.65f, 1f, 0.5f), 1f);
        }
        else if (back) GameManager.I.Popup(enemy.Pos + Vector2.up * 0.5f, "DANS LE DOS", new Color(0.65f, 1f, 0.5f), 0.8f);
        if (atkKind == AttackKind.Mark)
        {
            enemy.ApplyMark(c);
            GameAudio.Play("marque");
            GameManager.I.Popup(enemy.Pos + Vector2.up * 0.5f, "MARQUÉ !", new Color(0.65f, 1f, 0.5f), 1.3f);
        }
    }

    /// <summary>Point d'arrivée de la Foudre dans la direction actuelle (premier obstacle ou ennemi).</summary>
    Vector2 BoltEnd(Vector2 origin, Vector2 dir)
    {
        foreach (var h in Physics2D.RaycastAll(origin, dir, BoltRange))
        {
            if (h.collider.isTrigger || h.collider == c.col) continue;
            var cand = h.collider.GetComponent<Candle>();
            if (cand != null && cand.team == c.team) continue;
            return h.point;
        }
        return origin + dir * BoltRange;
    }

    /// <summary>Remet tout à zéro pour une nouvelle manche.</summary>
    public void ResetForRound()
    {
        Interrupt();
        pushCd = utilCd = specialCd = boostTimer = 0f;
        hitMult = 1f;
    }

    void CastBolt()
    {
        Vector2 dir = c.Dir;
        Vector2 origin = c.Pos + dir * (S.radius + 0.05f);
        Vector2 end = origin + dir * BoltRange;
        var enemy = GameManager.I.OtherTeam(c.team).candle;
        foreach (var h in Physics2D.RaycastAll(origin, dir, BoltRange))
        {
            if (h.collider.isTrigger || h.collider == c.col) continue;
            end = h.point;
            var cand = h.collider.GetComponent<Candle>();
            if (cand == enemy) { enemy.ReceiveAttack(c, AttackKind.Bolt, 0f, 0f, c.Pos, false); break; }
            if (cand != null) continue;
            h.collider.GetComponentInParent<ForestTree>()?.Ignite();
            h.collider.GetComponent<BreakableWall>()?.Hit(1);
            break;
        }
        BoltFx.Spawn(origin, end, new Color(1f, 0.95f, 0.45f));
        GameAudio.Play("foudre");
    }

    /// <summary>Annule tout (étourdi, mort…).</summary>
    public void Interrupt()
    {
        atk = null;
        blocking = false;
        pending = -1;
        parryTimer = 0f;
        chargeHeld = false;
        chargeTime = 0f;
        leapPending = false;
        c.StopLeap();
    }

    /// <summary>Annule seulement l'attaque en cours (coup reçu, contré, capacité lancée).</summary>
    public void InterruptAttack()
    {
        atk = null;
        leapPending = false;
        c.StopLeap();
    }

    // ---------- Visuels ----------

    void UpdateVisuals()
    {
        Vector2 dir = c.Dir;
        float rot = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        bool melee = atk != null && (atkKind == AttackKind.Hit || atkKind == AttackKind.Push || atkKind == AttackKind.Mark);

        // Charge de l'attaque principale : anneau qui se resserre, puis pulse une fois chargé
        float cf = ChargeFrac;
        chargeFx.enabled = cf > 0.08f && !c.dead;
        if (chargeFx.enabled)
        {
            var accent = Classes.Fighter(Class).accent;
            bool full = cf >= 1f;
            float pulse = full ? 1f + 0.12f * Mathf.Sin(Time.time * 20f) : 1f;
            chargeFx.transform.localScale = Vector3.one * Mathf.Lerp(1.9f, 1.05f, cf) * pulse;
            chargeFx.color = full ? Color.Lerp(accent, Color.white, 0.3f + 0.6f * ChargeBlink) : new Color(accent.r, accent.g, accent.b, 0.25f + 0.6f * cf);
            // pendant la charge : étincelles aspirées vers le personnage
            chargeSparkTimer -= Time.deltaTime;
            if (!full && chargeSparkTimer <= 0f)
            {
                chargeSparkTimer = Mathf.Lerp(0.12f, 0.04f, cf);
                float a = Random.value * Mathf.PI * 2f;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Fx.Spark(c.Pos + d * 1.05f, -d * 2.6f + c.rb.linearVelocity, 0.32f, 0.22f, accent, 16, 0f);
            }
        }
        if (Charged && !wasCharged && !c.dead)
        {
            // charge pleine : éclat unique, puis clignotement (ChargeBlink)
            chargedAt = Time.time;
            GameAudio.Play("charge_prete");
            var accent = Color.Lerp(Classes.Fighter(Class).accent, Color.white, 0.35f);
            Fx.Ring(c.Pos, 0.7f, 2f, 0.3f, accent);
            Fx.Burst(c.Pos, accent, 10, 4f, 0.25f, 0.35f);
        }
        wasCharged = Charged;
        spinFx.enabled = atk != null && atkKind == AttackKind.Spin && phase < 2;
        if (spinFx.enabled)
        {
            spinFx.transform.localScale = Vector3.one * S.warSpinRadius * 2f * (phase == 0 ? 0.6f : 1f);
            spinFx.transform.localRotation = Quaternion.Euler(0, 0, -Time.time * 720f);
            var sc = spinFx.color; sc.a = phase == 0 ? 0.35f : 0.9f; spinFx.color = sc;
            if (phase == 1)
            {
                // braises arrachées par le tourbillon, dans le sens de la rotation
                float a = Random.value * Mathf.PI * 2f;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Fx.Spark(c.Pos + d * S.warSpinRadius * 0.85f, new Vector2(d.y, -d.x) * 5f + d * 1.5f, 0.35f, 0.3f, new Color(1f, 0.6f, 0.25f));
            }
        }

        hitbox.enabled = melee && phase < 2;
        if (hitbox.enabled)
        {
            hitbox.transform.localPosition = dir * atk.offset;
            hitbox.transform.localRotation = Quaternion.Euler(0, 0, rot);
            hitbox.transform.localScale = new Vector3(atk.size.x, atk.size.y, 1);
            var col = atkKind == AttackKind.Mark ? new Color(0.65f, 1f, 0.5f) : c.team.color;
            col.a = phase == 0 ? 0.22f : 0.75f;
            hitbox.color = col;
        }

        shield.enabled = blocking;
        if (blocking) shield.transform.localRotation = Quaternion.Euler(0, 0, rot);

        parryRing.enabled = Parrying;
        if (Parrying) parryRing.transform.localScale = Vector3.one * (1.1f + 0.4f * (1f - parryTimer / S.parryWindow));

        boltGlow.enabled = atk != null && (atkKind == AttackKind.Bolt || atkKind == AttackKind.Fireball) && phase == 0;
        if (boltGlow.enabled)
        {
            boltGlow.transform.localPosition = dir * (S.radius + atkRadius);
            boltGlow.color = atkKind == AttackKind.Bolt ? new Color(1f, 0.95f, 0.4f, 0.8f) : new Color(1f, 0.5f, 0.15f, 0.7f);
            boltGlow.transform.localScale = Vector3.one * (atkKind == AttackKind.Bolt ? 1.2f : atkRadius * 3f);
        }

        // Visée de la Foudre pendant sa charge : un trait du Mage jusqu'au premier obstacle
        boltAim.enabled = BoltCharging;
        if (boltAim.enabled)
        {
            Vector2 origin = c.Pos + dir * (S.radius + 0.05f);
            Vector2 end = BoltEnd(origin, dir);
            float len = (end - origin).magnitude;
            float k = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, atk.windup * timeScale));
            boltAim.transform.position = (Vector3)((origin + end) * 0.5f);
            boltAim.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            boltAim.transform.localScale = new Vector3(len, Mathf.Lerp(0.1f, 0.24f, k), 1f);
            boltAim.color = new Color(1f, 0.95f, 0.4f, 0.55f + 0.35f * k + 0.1f * Mathf.Sin(Time.time * 30f));
        }
    }
}
