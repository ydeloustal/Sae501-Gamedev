using UnityEngine;
using UnityEngine.Rendering.Universal;

public enum AttackKind { Hit, Push, Mark, Fireball, Bolt, Spin, Leap }

/// <summary>
/// Bougie d'une équipe : vie qui fond, lumière, étourdissement, recul, capacités spéciales de la classe de
/// déplacement (Tank / Magicien / Bandit), marque de l'Assassin, mort/réapparition.
/// </summary>
public class Candle : MonoBehaviour
{
    public enum Mobility { None, TankDash, MagCharge, BanditWindup, BanditDash }

    public Team team;
    public CandleCombat combat;
    public CandleMovement movement;
    public Rigidbody2D rb;
    public CircleCollider2D col;
    Light2D lamp;

    public float hp;
    public float facing;               // degrés, 0 = +x
    public bool dead;
    /// <summary>Sous une zone de pluie (forêt) : fonte accélérée qui ignore le seuil de PV.</summary>
    public bool inRain;
    public float respawnTimer;
    public float specialCd;            // recharge de la capacité de déplacement
    public Mobility mobility;
    public float mobilityTimer;
    public float markTimer;
    public Candle markedBy;
    float stunTimer, knockTimer, knockDur = 0.22f, flashTimer;
    Vector2 knockVel, dashVel, leapVel;
    float leapTimer;
    /// <summary>Projeté par le dash du Tank : percuter un mur pendant ce temps = gros étourdissement + dégâts.</summary>
    float rammedTimer;
    Vector2 rammedDir;
    Candle dashIgnore;
    bool dashRammed;
    static readonly System.Collections.Generic.List<Collider2D> overlaps = new();
    MagicZone zone;
    float noiseSeed;

    Transform visual;
    SpriteRenderer body, flame, flameCore, stunRing, shieldBubble, chargeRing, markIcon, hpBack, hpFill;
    // Lueurs additives (dans le visuel : cachées à la mort) : halo au sol teinté par l'équipe + cœur de flamme
    SpriteRenderer haloWide, haloCore;
    Color haloColor;
    Color bodyColor;

    static CombatSettings S => GameManager.I.settings;

    public MoverClass MoverClass => team.moverClass;
    public Vector2 Pos => rb.position;
    public Vector2 Dir => new Vector2(Mathf.Cos(facing * Mathf.Deg2Rad), Mathf.Sin(facing * Mathf.Deg2Rad));
    public bool Stunned => stunTimer > 0f;
    public float StunTimer => stunTimer;
    public float MaxHp => MoverClass switch { MoverClass.Tank => S.tankHp, MoverClass.Bandit => S.banditHp, _ => S.magHp };
    public float MinHp => MoverClass switch { MoverClass.Tank => S.tankMinHp, MoverClass.Bandit => S.banditMinHp, _ => S.magMinHp };
    public float HpFrac => Mathf.Clamp01(hp / MaxHp);
    public bool IsFull => hp >= MaxHp - 0.01f;
    public bool Immune => mobility == Mobility.TankDash;
    public bool Busy => mobility != Mobility.None;
    /// <summary>Le joueur Attaque peut agir (le Magicien peut attaquer pendant sa charge, pas pendant un dash).</summary>
    public bool CanAct => GameManager.I.Playing && !dead && !Stunned && mobility != Mobility.TankDash && mobility != Mobility.BanditDash;
    /// <summary>Le joueur Déplacement peut piloter.</summary>
    public bool CanMove => GameManager.I.Playing && !dead && !Stunned && !Busy;
    public bool Targetable => !dead;
    public Vector2 KnockVelocity => knockTimer > 0f ? knockVel * (knockTimer / knockDur) : Vector2.zero;
    /// <summary>Bond de l'attaque chargée de l'Assassin (vitesse constante).</summary>
    public Vector2 LeapVelocity => leapTimer > 0f ? leapVel : Vector2.zero;
    public bool Leaping => leapTimer > 0f;
    public Vector2 DashVelocity => mobility == Mobility.TankDash || mobility == Mobility.BanditDash ? dashVel : Vector2.zero;
    public float SpeedMult => (MoverClass switch { MoverClass.Tank => S.tankSpeedMult, MoverClass.Bandit => S.banditSpeedMult, _ => 1f })
                              * (combat.Boosted ? S.warBoostSpeed : 1f);
    public float TurnMult => (MoverClass == MoverClass.Tank ? S.tankTurnMult : 1f)
                             * (team.fighterClass == FighterClass.Assassin ? S.assTurnMult : 1f)
                             * (combat.BoltCharging ? S.boltTurnMult : 1f);

    public void Init(Team t)
    {
        team = t;
        facing = t.spawnFacing;
        noiseSeed = Random.value * 100f;
        transform.position = t.spawn;

        rb = gameObject.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
        rb.linearDamping = 0f;
        col = gameObject.AddComponent<CircleCollider2D>();
        col.radius = S.radius;
        col.sharedMaterial = new PhysicsMaterial2D { friction = 0f, bounciness = 0f };
        hp = MaxHp;

        visual = new GameObject("Visual").transform;
        visual.SetParent(transform, false);
        bodyColor = Color.Lerp(t.color, Color.white, 0.45f);
        body = Shapes.Sprite(visual, "Body", Shapes.Circle, bodyColor, 10, true, default, S.radius * 2f);
        Shapes.Sprite(visual, "Ring", Shapes.Ring, t.color, 11, true, default, S.radius * 2.15f);
        Shapes.Sprite(visual, "Arrow", Shapes.Triangle, t.color, 11, true, new Vector2(0, S.radius * 1.45f), 0.3f);
        flame = Shapes.Sprite(visual, "Flame", Shapes.Circle, new Color(1f, 0.6f, 0.15f), 13, false, default, 0.32f);
        flameCore = Shapes.Sprite(visual, "FlameCore", Shapes.Circle, new Color(1f, 0.95f, 0.7f), 14, false, default, 0.16f);
        ClassLook.Build(visual, t.moverClass, t.fighterClass, t.color, S.radius);
        haloColor = Color.Lerp(new Color(1f, 0.7f, 0.4f), t.color, 0.55f);
        haloWide = Shapes.GlowSprite(visual, "Halo", haloColor, 3, default, S.radius * 7f);
        haloCore = Shapes.GlowSprite(visual, "HaloCore", new Color(1f, 0.8f, 0.5f, 0.7f), 15, default, 0.8f);

        stunRing = Shapes.Sprite(transform, "Stun", Shapes.DashRing, new Color(1f, 0.9f, 0.2f), 16, false, default, 1.1f);
        stunRing.enabled = false;
        shieldBubble = Shapes.Sprite(transform, "DashShield", Shapes.Ring, new Color(0.75f, 0.9f, 1f, 0.85f), 16, false, default, 1.25f);
        shieldBubble.enabled = false;
        chargeRing = Shapes.Sprite(transform, "Charge", Shapes.ThinRing, new Color(0.8f, 0.6f, 1f), 16, false, default, 1f);
        chargeRing.enabled = false;
        markIcon = Shapes.Sprite(transform, "Mark", Shapes.Icon("mark"), new Color(0.65f, 1f, 0.5f), 17, false, new Vector2(0, 1.1f), 0.45f);
        // Barre de vie au-dessus de la bougie (ne tourne pas avec elle)
        hpBack = Shapes.Sprite(transform, "HpBack", Shapes.Square, new Color(0f, 0f, 0f, 0.75f), 18, false, new Vector2(0, HpBarY), 1f);
        hpBack.transform.localScale = new Vector3(HpBarW + 0.08f, 0.24f, 1f);
        hpFill = Shapes.Sprite(transform, "HpFill", Shapes.Square, t.color, 19, false, new Vector2(0, HpBarY), 1f);
        markIcon.enabled = false;

        // Lumière du personnage (concept) : flamme froide #62bcff côté bleu, chaude #ffb060 côté rouge ; puissance 1,7, rayon 80 px, hauteur 20 px
        lamp = gameObject.AddComponent<Light2D>();
        ConceptLighting.Setup(lamp, ConceptLighting.Hex(t.index == 0 ? "#62bcff" : "#ffb060"), S.candleLightIntensity, S.lightBaseRadius / ConceptLighting.ArtPx, 20f);
        // Forêt : halo crème autour du personnage (concept : #fff3dc, 0,9, rayon 46 px, hauteur 22 px)
        if (GameManager.I.mapKind == MapKind.Forest)
        {
            var aura = new GameObject("Aura").AddComponent<Light2D>();
            aura.transform.SetParent(visual, false);
            ConceptLighting.Setup(aura, ConceptLighting.Hex("#fff3dc"), 0.9f, 46f, 22f);
        }

        movement = gameObject.AddComponent<CandleMovement>();
        movement.Init(this);
        combat = gameObject.AddComponent<CandleCombat>();
        combat.Init(this);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        stunTimer = Mathf.Max(0, stunTimer - dt);
        knockTimer = Mathf.Max(0, knockTimer - dt);
        flashTimer = Mathf.Max(0, flashTimer - dt);
        popupTimer -= dt;
        if (popupTimer <= 0f && (dmgAccum >= 1f || healAccum >= 1f)) FlushPopups();

        if (GameManager.I.Playing)
        {
            specialCd = Mathf.Max(0, specialCd - dt);
            markTimer = Mathf.Max(0, markTimer - dt);
            if (dead)
            {
                respawnTimer -= dt;
                if (respawnTimer <= 0f) { Respawn(GameManager.I.RespawnPoint(team)); GameAudio.Play("rallume"); }
            }
            else
            {
                UpdateMobility(dt);
                Melt(dt);
                if (hp <= 0f) Die();
            }
        }
        UpdateTrail(dt);
        UpdateVisuals();
    }

    float trailTimer;

    /// <summary>Fumée discrète derrière la bougie quand elle avance ; traînée d'étincelles pendant un dash ou un bond.</summary>
    void UpdateTrail(float dt)
    {
        if (dead || !GameManager.I.Playing) return;
        Vector2 v = rb.linearVelocity;
        float speed = v.magnitude;
        if (speed < 0.8f) { trailTimer = 0f; return; }
        trailTimer -= dt;
        if (trailTimer > 0f) return;
        Vector2 back = -v / speed, side = new Vector2(-back.y, back.x);
        bool fast = Leaping || mobility == Mobility.TankDash || mobility == Mobility.BanditDash;
        trailTimer = fast ? 0.02f : 0.075f;
        if (S.moveSmoke > 0f)
            Fx.Smoke(Pos + back * (S.radius * 0.9f) + side * Random.Range(-0.14f, 0.14f), back * 0.35f + side * Random.Range(-0.15f, 0.15f),
                     Random.Range(0.6f, 0.95f), 0.35f, Random.Range(0.8f, 1.1f), new Color(0.95f, 0.92f, 0.88f, S.moveSmoke));
        if (fast)
            Fx.Spark(Pos + back * S.radius + side * Random.Range(-0.3f, 0.3f), back * Random.Range(0.5f, 2f), 0.3f, 0.35f,
                     Color.Lerp(team.color, Color.white, 0.3f), 8);
    }

    /// <summary>Bond de l'Assassin, contacts du dash du Tank et de la projection : testés à chaque pas physique (fiable même à bas FPS).</summary>
    void FixedUpdate()
    {
        if (!GameManager.I.Playing || dead) { leapTimer = 0f; return; }
        if (leapTimer > 0f)
        {
            leapTimer -= Time.fixedDeltaTime;
            combat.LeapContact();
        }
        if (rammedTimer > 0f) UpdateRammed(Time.fixedDeltaTime);
        if (mobility == Mobility.TankDash) TankDashContacts();
    }

    /// <summary>
    /// Fonte passive : ne descend jamais sous le minimum de la classe. Sous la pluie elle est très accélérée et ignore ce seuil ;
    /// une fois sorti de la pluie sous le seuil, la fonte passive s'arrête.
    /// </summary>
    void Melt(float dt)
    {
        inRain = GameManager.I.InRain(Pos);
        if (inRain)
        {
            if (hp > S.rainMinHp && !Immune) hp = Mathf.Max(S.rainMinHp, hp - S.meltPerSecond * S.rainMeltMult * dt);
        }
        else if (hp > MinHp)
            hp = Mathf.Max(MinHp, hp - S.meltPerSecond * dt);
    }

    // ---------- Capacités de déplacement (G + D) ----------

    public void UseMoverSpecial()
    {
        var gm = GameManager.I;
        if (!CanMove) return;
        if (specialCd > 0f) { gm.Tell(team.moverSlot, $"RECHARGE : ENCORE {Mathf.CeilToInt(specialCd)} s"); return; }
        var enemy = gm.OtherTeam(team).candle;
        switch (MoverClass)
        {
            case MoverClass.Tank:
                mobility = Mobility.TankDash;
                mobilityTimer = S.tankDashTime;
                dashVel = Dir * S.tankDashSpeed;
                GameAudio.Play("dash");
                gm.Popup(Pos, "DASH DÉFENSIF", new Color(0.75f, 0.9f, 1f), 0.9f);
                break;

            case MoverClass.Magicien:
                mobility = Mobility.MagCharge;
                mobilityTimer = S.magChargeTime;
                zone = new GameObject("MagicZone").AddComponent<MagicZone>();
                zone.transform.position = Pos;
                zone.Init(this, S.magZoneRadius, S.magChargeTime);
                BoltFx.Spawn(Pos + new Vector2(0.4f, 6f), Pos, new Color(0.85f, 0.75f, 1f));
                GameAudio.Play("teleport_charge", 1f, 0f);
                gm.Popup(Pos, "TÉLÉPORTATION…", new Color(0.8f, 0.6f, 1f), 0.9f);
                break;

            default:
                Vector2 to = enemy.Pos - Pos;
                float d = to.magnitude;
                if (!enemy.Targetable || d < S.banditDashMin || d > S.banditDashMax || !GameManager.ClearPath(Pos, enemy.Pos, 0.15f, this, enemy))
                {
                    gm.Tell(team.moverSlot, !enemy.Targetable ? "ENNEMI ÉTEINT" : d < S.banditDashMin ? "ENNEMI TROP PRÈS"
                        : d > S.banditDashMax ? "ENNEMI TROP LOIN" : "UN MUR VOUS SÉPARE");
                    return;
                }
                Vector2 behind = enemy.Pos - enemy.Dir * (S.radius * 2f + 0.3f);
                if (GameManager.WallAt(behind, S.radius) || !GameManager.ClearPath(Pos, behind, 0.15f, this, enemy))
                {
                    gm.Tell(team.moverSlot, "PAS DE PLACE DERRIÈRE LUI");
                    return;
                }
                // Préparation : le dash part après banditDashDelay (cible recalculée à ce moment-là)
                mobility = Mobility.BanditWindup;
                mobilityTimer = S.banditDashDelay;
                GameAudio.Play("preparation");
                gm.Popup(Pos, "PRÉPARE SON DASH…", new Color(0.95f, 0.45f, 0.35f), 0.9f);
                break;
        }
        specialCd = Classes.Cooldown(MoverClass);
        combat.InterruptAttack();
    }

    void UpdateMobility(float dt)
    {
        if (mobility == Mobility.None) return;
        mobilityTimer -= dt;
        if (mobilityTimer > 0f) return;
        var m = mobility;
        EndMobility();
        var gm = GameManager.I;
        if (m == Mobility.BanditWindup) StartBanditDash();
        else if (m == Mobility.MagCharge)
        {
            var enemy = gm.OtherTeam(team).candle;
            Vector2 p = gm.TeleportPoint(this);
            BoltFx.Spawn(Pos, p, new Color(0.85f, 0.75f, 1f));
            TeleportTo(p);
            GameAudio.Play("teleport");
            Vector2 look = enemy.Pos - p;
            if (look.sqrMagnitude > 0.01f) facing = Mathf.Atan2(look.y, look.x) * Mathf.Rad2Deg;
            gm.Popup(Pos, "TÉLÉPORTÉ", new Color(0.8f, 0.6f, 1f));
        }
        else if (m == Mobility.BanditDash)
        {
            var enemy = gm.OtherTeam(team).candle;
            facing = enemy.facing;   // regarde dans la direction du dos de l'ennemi
            gm.Popup(Pos, "DANS LE DOS !", new Color(0.95f, 0.45f, 0.35f));
        }
    }

    /// <summary>Fin de la préparation du Bandit : dash éclair dans le dos de l'ennemi (s'il est toujours atteignable).</summary>
    void StartBanditDash()
    {
        var gm = GameManager.I;
        var enemy = gm.OtherTeam(team).candle;
        Vector2 behind = enemy.Pos - enemy.Dir * (S.radius * 2f + 0.3f);
        if (!enemy.Targetable || !GameManager.ClearPath(Pos, enemy.Pos, 0.15f, this, enemy)
            || GameManager.WallAt(behind, S.radius) || !GameManager.ClearPath(Pos, behind, 0.15f, this, enemy))
        {
            gm.Tell(team.moverSlot, "DASH RATÉ : ENNEMI PERDU DE VUE");
            return;
        }
        float dist = (behind - Pos).magnitude;
        GameAudio.Play("dash", 1f, 0.05f, 1.2f);
        mobility = Mobility.BanditDash;
        mobilityTimer = Mathf.Max(0.05f, dist / S.banditDashSpeed);
        dashVel = (behind - Pos) / mobilityTimer;
        dashIgnore = enemy;
        Physics2D.IgnoreCollision(col, enemy.col, true);
    }

    /// <summary>
    /// Dash du Tank : un mur fissuré touché est démoli d'un coup (et la capacité est rechargée) ;
    /// l'ennemi percuté est projeté et étourdi (le dash s'arrête).
    /// </summary>
    void TankDashContacts()
    {
        var gm = GameManager.I;
        overlaps.Clear();
        Physics2D.OverlapCircle(Pos + Dir * 0.08f, S.radius + 0.08f, ContactFilter2D.noFilter, overlaps);
        foreach (var o in overlaps)
        {
            var wall = o.GetComponent<BreakableWall>();
            if (wall == null || !wall.Demolish()) continue;
            specialCd = 0f;
            gm.Popup(Pos + Vector2.up * 0.5f, "DASH RECHARGÉ", new Color(0.75f, 0.9f, 1f), 1f);
        }

        var enemy = gm.OtherTeam(team).candle;
        if (dashRammed || !enemy.Targetable || enemy.Immune) return;
        if ((enemy.Pos - Pos).sqrMagnitude > Sq(S.radius * 2f + 0.12f)) return;
        dashRammed = true;
        Vector2 dir = enemy.Pos - Pos;
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Dir;
        enemy.Rammed(dir);
        GameAudio.Play("percute");
        EndMobility();
    }

    static float Sq(float x) => x * x;

    /// <summary>Percuté par le dash du Tank : projeté en arrière et étourdi.</summary>
    public void Rammed(Vector2 dir)
    {
        // Projeté sans étourdissement : il n'est étourdi que s'il percute un mur (UpdateRammed)
        combat.InterruptAttack();
        Knock(dir * S.tankRamSpeed, S.tankRamKnockTime);
        rammedTimer = S.tankRamKnockTime;
        rammedDir = dir;
        flashTimer = 0.1f;
        GameManager.I.Popup(Pos, "PERCUTÉ !", new Color(0.75f, 0.9f, 1f), 1.2f);
    }

    /// <summary>Projeté : s'il percute un obstacle (mur, arbre…), gros étourdissement et dégâts.</summary>
    void UpdateRammed(float dt)
    {
        rammedTimer -= dt;
        overlaps.Clear();
        Physics2D.OverlapCircle(Pos + rammedDir * 0.1f, S.radius, ContactFilter2D.noFilter, overlaps);
        foreach (var o in overlaps)
        {
            if (o.isTrigger || o.attachedRigidbody != null) continue;   // ignore bougies, zones, déclencheurs
            rammedTimer = 0f;
            knockTimer = 0f;
            Stun(S.tankRamWallStun);
            GameAudio.Play("percute", 1f, 0.05f, 0.8f);
            Damage(S.tankRamWallDamage);
            flashTimer = 0.12f;
            GameManager.I.Popup(Pos, "-" + Mathf.RoundToInt(S.tankRamWallDamage) + " CONTRE LE MUR !", new Color(1f, 0.45f, 0.35f), 1.3f);
            return;
        }
    }

    void EndMobility()
    {
        if (mobility == Mobility.BanditDash && dashIgnore != null) Physics2D.IgnoreCollision(col, dashIgnore.col, false);
        dashIgnore = null;
        if (zone != null) Destroy(zone.gameObject);
        zone = null;
        mobility = Mobility.None;
        mobilityTimer = 0f;
        dashVel = Vector2.zero;
        dashRammed = false;
    }

    float PushedStun => MoverClass switch { MoverClass.Tank => S.tankPushedStun, MoverClass.Bandit => S.banditPushedStun, _ => S.magPushedStun };

    // ---------- Combat ----------

    /// <summary>Réception d'un coup (corps à corps, projectile ou foudre). Retourne vrai si l'attaque a porté.</summary>
    public bool ReceiveAttack(Candle attacker, AttackKind kind, float damage, float knockback, Vector2 fromPos, bool melee)
    {
        if (!Targetable) return false;
        var gm = GameManager.I;
        Vector2 toAtt = fromPos - Pos;
        Vector2 away = toAtt.sqrMagnitude > 0.0001f ? -toAtt.normalized : -Dir;
        bool inFront = Vector2.Angle(Dir, toAtt) <= S.blockArc * 0.5f;

        // Contre de l'Assassin : toute attaque est annulée
        if (combat.Parrying)
        {
            combat.OnParried();
            GameAudio.Play("contre");
            Fx.Ring(Pos, 0.8f, 2.2f, 0.3f, new Color(0.65f, 1f, 0.5f, 0.9f));
            Fx.Burst(Pos - away * S.radius, new Color(0.65f, 1f, 0.5f), 10, 5f, 0.25f, 0.35f, -away);
            if (melee) attacker.combat.InterruptAttack();
            gm.Popup(Pos, "CONTRÉ !", new Color(0.65f, 1f, 0.5f), 1.2f);
            return false;
        }

        // Bouclier du Guerrier (devant)
        if (combat.blocking && inFront)
        {
            if (kind == AttackKind.Push)
            {
                Stun(S.stunDuration);
                GameAudio.Play("garde_brisee");
                Knock(away * knockback * S.guardBreakKnockbackMult);
                gm.Popup(Pos, "GARDE BRISÉE", new Color(1f, 0.8f, 0.3f), 1.1f);
                return true;
            }
            if (melee)
            {
                attacker.Stun(S.stunDuration);
                attacker.Knock(-away * S.blockedRecoilSpeed);
            }
            GameAudio.Play("bouclier");
            Fx.Burst(Pos - away * 0.55f, new Color(0.75f, 0.9f, 1f), 10, 5f, 0.22f, 0.3f, -away);
            gm.Popup(Pos, "BLOQUÉ", new Color(0.7f, 0.85f, 1f), 1.1f);
            return false;
        }

        if (kind == AttackKind.Push)
        {
            Knock(away * knockback);
            GameAudio.Play("percute", 0.5f, 0.05f, 1.4f);
            if (Busy)
            {
                Stun(PushedStun);
                gm.Popup(Pos, "INTERROMPU !", new Color(1f, 0.8f, 0.3f), 1.1f);
            }
            else gm.Popup(Pos, "POUSSÉ", new Color(0.9f, 0.9f, 0.9f));
            return true;
        }

        if (kind == AttackKind.Bolt)
        {
            Stun(S.boltStun);
            gm.Popup(Pos, "FOUDROYÉ", new Color(1f, 0.95f, 0.4f), 1.1f);
            return true;
        }

        if (Immune)
        {
            gm.Popup(Pos, "IMMUNISÉ", new Color(0.75f, 0.9f, 1f), 1f);
            return false;
        }

        // Marque de l'Assassin : +50 % de dégâts et vol de vie pour celui qui a marqué
        bool marked = markTimer > 0f && markedBy == attacker;
        if (marked) damage *= S.markDamageMult;
        Knock(away * knockback);
        GameAudio.Play("touche", Mathf.Lerp(0.6f, 1f, damage / 18f), 0.08f, Mathf.Lerp(1.25f, 0.8f, damage / 18f));
        Damage(damage);
        if (marked) attacker.Heal(damage * S.markLifesteal);
        combat.InterruptAttack();
        flashTimer = 0.08f;
        // éclats de cire chaude projetés dans le sens du coup, plus nombreux si le coup est fort
        Fx.Burst(Pos, new Color(1f, 0.72f, 0.35f), Mathf.Clamp(Mathf.RoundToInt(damage * 0.6f), 5, 18), 4f + damage * 0.12f, 0.26f, 0.4f, away);
        gm.Popup(Pos, "-" + Mathf.RoundToInt(damage) + (marked ? " MARQUÉ" : ""), new Color(1f, 0.45f, 0.35f), damage >= S.hitWaxMinDamage ? 1.3f : 1f);
        // le tourbillon ne fait pas tomber de cire : le Guerrier se soignait aussitôt avec
        if (!dead && damage >= S.hitWaxMinDamage && kind != AttackKind.Spin) gm.DropWaxFrom(this, toAtt, damage * S.hitWaxHealFrac);
        return true;
    }

    public void ApplyMark(Candle by)
    {
        markTimer = S.markDuration;
        markedBy = by;
    }

    public void Damage(float d)
    {
        if (Immune || dead) return;
        hp -= d;
        dmgAccum += d;
        if (dmgAccum >= 3f || hp <= 0f) FlushPopups();   // gros coup : affiché tout de suite
        if (hp <= 0f) Die();
    }

    public void Heal(float amount)
    {
        float gained = Mathf.Min(MaxHp, hp + amount) - hp;
        if (gained <= 0f) return;
        hp += gained;
        healAccum += gained;
        if (healAccum >= 3f) FlushPopups();
    }

    // Popups de dégâts et de soin : les petites valeurs (feu, brûlure…) sont cumulées
    float dmgAccum, healAccum, popupTimer;

    void FlushPopups()
    {
        var hud = GameManager.I.hud;
        if (dmgAccum >= 0.5f) hud.Number(Pos + new Vector2(-0.95f, 0.1f), "-" + Mathf.RoundToInt(dmgAccum), new Color(1f, 0.42f, 0.32f), dmgAccum >= 10f ? 1.35f : 1.1f);
        if (healAccum >= 0.5f) hud.Number(Pos + new Vector2(0.95f, 0.1f), "+" + Mathf.RoundToInt(healAccum), new Color(0.5f, 1f, 0.55f), 1.1f);
        if (dmgAccum >= 0.5f || healAccum >= 0.5f) popupTimer = 0.35f;
        dmgAccum = healAccum = 0f;
    }

    public void Stun(float d)
    {
        if (d >= 0.5f && stunTimer <= 0f) GameAudio.Play("etourdi", 0.6f);
        stunTimer = Mathf.Max(stunTimer, d);
        if (Busy) EndMobility();
        combat.Interrupt();
    }

    public void Knock(Vector2 v) => Knock(v, S.knockbackDuration);

    /// <summary>Recul qui décroît linéairement jusqu'à zéro en <paramref name="duration"/> secondes.</summary>
    public void Knock(Vector2 v, float duration)
    {
        knockVel = v;
        knockTimer = knockDur = Mathf.Max(0.01f, duration);
    }

    /// <summary>Recul volontaire (Bourrasque du Mage).</summary>
    public void SelfKnock(Vector2 v, float duration)
    {
        knockVel = v;
        knockTimer = duration;
        knockDur = S.knockbackDuration;
    }

    /// <summary>Bond en avant à vitesse constante (attaque chargée de l'Assassin).</summary>
    public void StartLeap(Vector2 v, float duration)
    {
        leapVel = v;
        leapTimer = duration;
    }

    public void StopLeap() => leapTimer = 0f;

    public void Flash() => flashTimer = 0.1f;

    public void TeleportTo(Vector2 p)
    {
        rb.position = p;
        transform.position = p;
    }

    // ---------- Mort / réapparition ----------

    void Die()
    {
        hp = 0f;
        dead = true;
        respawnTimer = S.respawnDelay;
        stunTimer = 0f;
        markTimer = 0f;
        leapTimer = 0f;
        rammedTimer = 0f;
        EndMobility();
        combat.Interrupt();
        col.enabled = false;
        visual.gameObject.SetActive(false);
        lamp.enabled = false;
        rb.linearVelocity = Vector2.zero;
        GameAudio.Play("mort");
        GameManager.I.OnCandleKilled(this);
    }

    /// <summary>Début de manche : bougie rallumée à son point de départ, toutes les recharges remises à zéro.</summary>
    public void ResetForRound()
    {
        EndMobility();
        mobility = Mobility.None;
        mobilityTimer = 0f;
        specialCd = 0f;
        stunTimer = knockTimer = leapTimer = rammedTimer = markTimer = flashTimer = 0f;
        markedBy = null;
        combat.ResetForRound();
        Respawn(team.spawn);
    }

    void Respawn(Vector2 at)
    {
        dead = false;
        hp = MaxHp;
        facing = team.spawnFacing;
        knockTimer = 0f;
        TeleportTo(at);
        col.enabled = true;
        visual.gameObject.SetActive(true);
        lamp.enabled = true;
        combat.Interrupt();
    }

    // ---------- Visuels ----------

    const float HpBarW = 1.1f, HpBarY = 0.75f;

    void UpdateVisuals()
    {
        hpBack.enabled = hpFill.enabled = !dead;
        if (!dead)
        {
            float f = HpFrac;
            hpFill.transform.localScale = new Vector3(HpBarW * f, 0.16f, 1f);
            hpFill.transform.localPosition = new Vector3(-HpBarW * 0.5f * (1f - f), HpBarY, 0f);
            hpFill.color = f < 0.25f ? Color.Lerp(team.color, Color.white, Mathf.PingPong(Time.time * 3f, 1f)) : team.color;
        }

        visual.localRotation = Quaternion.Euler(0, 0, facing - 90f);

        float n = Mathf.PerlinNoise(Time.time * 6f, noiseSeed);
        flame.transform.localScale = Vector3.one * (0.28f + 0.1f * n);
        flameCore.transform.localScale = Vector3.one * (0.13f + 0.05f * n);
        var baseCol = combat.Boosted ? Color.Lerp(bodyColor, new Color(1f, 0.4f, 0.2f), 0.5f + 0.3f * n) : bodyColor;
        float blink = combat.ChargeBlink;   // attaque chargée prête : petit clignotement
        body.color = flashTimer > 0f ? Color.white : Color.Lerp(baseCol, Color.white, 0.85f * blink);

        stunRing.enabled = Stunned && !dead;
        if (stunRing.enabled) stunRing.transform.localRotation = Quaternion.Euler(0, 0, Time.time * 360f);

        shieldBubble.enabled = mobility == Mobility.TankDash;
        chargeRing.enabled = mobility == Mobility.MagCharge || mobility == Mobility.BanditWindup;
        if (chargeRing.enabled)
        {
            bool mag = mobility == Mobility.MagCharge;
            float k = 1f - mobilityTimer / (mag ? S.magChargeTime : S.banditDashDelay);
            chargeRing.transform.localScale = Vector3.one * Mathf.Lerp(1.6f, 0.8f, k);
            chargeRing.color = mag ? new Color(0.8f, 0.6f, 1f, 0.4f + 0.6f * k) : new Color(0.95f, 0.45f, 0.35f, 0.4f + 0.6f * k);
        }
        markIcon.enabled = markTimer > 0f && !dead;
        if (markIcon.enabled) markIcon.transform.localRotation = Quaternion.Euler(0, 0, Time.time * 90f);

        float fn = LightFlicker.FlameNoise(Time.time, noiseSeed + 7f);
        float flick = 1f + (fn - 0.5f) * 2f * S.lightFlicker;
        float hk = Mathf.Lerp(S.lightMinFrac, 1f, HpFrac);
        lamp.pointLightOuterRadius = S.lightBaseRadius * ConceptLighting.Spread * hk * flick;
        lamp.intensity = S.candleLightIntensity * ConceptLighting.Power * hk * (1f + (fn - 0.5f) * 0.25f);
        // la lueur faiblit avec la vie (la cire fond) et crépite avec la flamme
        float g = S.glowStrength;
        var hc = haloColor; hc.a = 0.42f * g * hk * (0.85f + 0.3f * fn);
        haloWide.color = hc;
        haloCore.color = new Color(1f, 0.8f, 0.5f, 0.75f * g * Mathf.Lerp(0.5f, 1f, HpFrac) * (0.8f + 0.4f * fn) + 0.25f * blink);
        haloCore.transform.localScale = Vector3.one * (0.7f + 0.25f * fn + 0.6f * blink);
        var fc = flame.color; fc.a = Mathf.Lerp(0.45f, 1f, HpFrac); flame.color = fc;
    }
}
