using System;
using UnityEngine;

[Serializable]
public class AttackDef
{
    public string name;
    public float damage;
    public float windup;
    public float active;
    public float recovery;
    [Tooltip("Largeur (perpendiculaire) × profondeur (devant la bougie)")]
    public Vector2 size;
    [Tooltip("Distance centre bougie → centre hitbox")]
    public float offset;
    [Tooltip("Vitesse initiale du recul infligé")]
    public float knockback;

    public AttackDef(string name, float damage, float windup, float active, float recovery, Vector2 size, float offset, float knockback)
    {
        this.name = name; this.damage = damage; this.windup = windup; this.active = active; this.recovery = recovery;
        this.size = size; this.offset = offset; this.knockback = knockback;
    }

    public float Total => windup + active + recovery;
}

/// <summary>Toutes les valeurs de réglage du jeu.</summary>
[Serializable]
public class CombatSettings
{
    [Header("Bougie")]
    public float meltPerSecond = 1.2f;
    public float radius = 0.38f;
    public float lightBaseRadius = 4.5f;
    [Tooltip("Fraction du rayon/intensité de la lumière à 0 PV (la bougie ne rétrécit plus, sa lumière baisse)")]
    [Range(0, 1)] public float lightMinFrac = 0.35f;
    public float candleLightIntensity = 1.3f;
    public float lightFlicker = 0.06f;
    [Tooltip("Ombres 2D des bougies/grande bougie (désactiver si l'iGPU peine). F6 en éditeur.")]
    public bool shadows = true;

    [Header("Déplacement (tank)")]
    public float turnSpeed = 220f;
    public float moveSpeed = 4.2f;
    [Tooltip("Vitesse quand le joueur Attaque bloque (bouclier) ou contre")]
    public float blockSpeedMult = 0.45f;
    [Tooltip("Gauche puis Droite (ou l'inverse) dans cet intervalle = capacité spéciale")]
    public float comboWindow = 0.25f;

    [Header("Combat commun")]
    public float chordWindow = 0.12f;
    public float blockArc = 180f;
    public float stunDuration = 1f;
    public float guardBreakKnockbackMult = 0.6f;
    public float blockedRecoilSpeed = 4f;
    public float knockbackDuration = 0.22f;
    [Tooltip("Recharge des poussées (coup de pied, rafale, coup bas)")]
    public float pushCooldown = 1.2f;
    [Tooltip("Un coup d'au moins ces dégâts fait tomber de la cire")]
    public float hitWaxMinDamage = 12f;
    public float hitWaxHealFrac = 0.6f;
    public float heavyWaxSize = 0.45f;
    public float heavyWaxSpread = 55f;
    public float waxPickupDelay = 0.35f;

    [Header("Déplacement : Tank")]
    public float tankHp = 150f;
    public float tankMinHp = 75f;
    public float tankSpeedMult = 0.85f;
    public float tankTurnMult = 0.85f;
    public float tankDashSpeed = 15f;
    public float tankDashTime = 0.3f;
    public float tankCooldown = 7f;
    public float tankPushedStun = 1f;
    [Tooltip("Ennemi percuté par le dash : projeté (vitesse initiale) puis étourdi")]
    public float tankRamSpeed = 18f;
    public float tankRamKnockTime = 0.4f;
    public float tankRamStun = 2f;
    [Tooltip("Ennemi projeté qui percute un mur : étourdissement et dégâts")]
    public float tankRamWallStun = 4f;
    public float tankRamWallDamage = 15f;

    [Header("Déplacement : Magicien")]
    public float magHp = 100f;
    public float magMinHp = 50f;
    public float magZoneRadius = 1.1f;
    public float magZoneStun = 3f;
    public float magChargeTime = 3f;
    public float magCooldown = 14f;
    public float magPushedStun = 1f;
    public float magMinDistance = 8f;

    [Header("Déplacement : Bandit")]
    public float banditHp = 75f;
    public float banditMinHp = 30f;
    public float banditSpeedMult = 1.3f;
    public float banditDashMin = 2f;
    public float banditDashMax = 9f;
    public float banditDashSpeed = 30f;
    [Tooltip("Préparation avant le dash dans le dos (s)")]
    public float banditDashDelay = 1f;
    public float banditCooldown = 10f;
    public float banditPushedStun = 2f;

    [Header("Attaque : Guerrier")]
    public AttackDef axe = new AttackDef("Coup de hache", 13, 0.35f, 0.12f, 0.83f, new Vector2(1.2f, 1.0f), 0.85f, 5);
    public AttackDef kick = new AttackDef("Coup de pied", 0, 0.06f, 0.10f, 0.35f, new Vector2(1.2f, 0.8f), 0.75f, 12);
    public float warBoostTime = 5f;
    public float warBoostSpeed = 1.25f;
    public float warBoostDamage = 18f;
    [Tooltip("Durée d'un coup de hache pendant la rage (s)")]
    public float warBoostCycle = 1f;
    public float warCooldown = 15f;

    [Header("Attaque : Mage")]
    public float fireballDamage = 9f;
    public float fireballSpeed = 9f;
    [Tooltip("Durée d'un lancer de boule de feu (s)")]
    public float fireballCycle = 0.9f;
    public float fireballRadius = 0.32f;
    public float fireballRange = 14f;
    public float gustSpeed = 14f;
    public float gustTime = 0.25f;
    public float gustCooldown = 3f;
    public AttackDef wind = new AttackDef("Rafale de vent", 0, 0.10f, 0.12f, 0.40f, new Vector2(1.3f, 2.2f), 1.35f, 13);
    public float boltRange = 14f;
    public float boltStun = 3f;
    public float boltWindup = 0.25f;
    public float boltCooldown = 9f;

    [Header("Attaque : Assassin")]
    public AttackDef dagger = new AttackDef("Coup de dague", 5, 0.05f, 0.07f, 0.18f, new Vector2(0.72f, 0.64f), 0.56f, 1.5f);
    public float backstabMult = 1.5f;
    [Tooltip("Recharge du coup bas (remplace pushCooldown pour l'Assassin)")]
    public float lowBlowCooldown = 3f;
    [Tooltip("Coup bas dans le dos : étourdissement")]
    public float lowBlowBackStun = 1f;
    public AttackDef lowBlow = new AttackDef("Coup bas", 0, 0.05f, 0.10f, 0.35f, new Vector2(1.1f, 0.8f), 0.7f, 12);
    public float parryWindow = 0.1f;
    public float parryCooldown = 1.5f;
    public float parryBoost = 2f;
    public AttackDef markStrike = new AttackDef("Marque", 4, 0.12f, 0.10f, 0.40f, new Vector2(0.9f, 0.8f), 0.65f, 2);
    public float markDuration = 5f;
    public float markDamageMult = 1.5f;
    public float markLifesteal = 0.5f;
    public float assCooldown = 12f;

    [Header("Attaque chargée (maintenir l'attaque principale)")]
    public float warChargeTime = 1.5f;
    public float warSpinDamage = 15f;
    public float warSpinRadius = 1.5f;
    public float warSpinKnockback = 7f;
    public float assChargeTime = 1.5f;
    public float assLeapDistance = 4f;
    public float assLeapSpeed = 16f;
    public float assLeapDamage = 10f;
    public float mageChargeTime = 1f;
    public float bigFireballDamage = 15f;
    public float bigFireballRadius = 0.6f;

    [Header("Pluie de cire")]
    public float skyWaxMinInterval = 6f;
    public float skyWaxMaxInterval = 11f;
    public int skyWaxMax = 4;
    public float skyWaxWarning = 1.2f;
    public float skyWaxHeal = 20f;
    public float skyWaxSize = 0.8f;

    [Header("Carte")]
    public int cols = 12;
    public int rows = 7;
    public float tileSize = 1.2f;
    [Tooltip("0 = aléatoire")]
    public int seed = 0;
    [Tooltip("Lumière ambiante (la table cocktail est en pleine lumière : ne pas descendre trop bas)")]
    [Range(0, 1)] public float ambientLight = 0.45f;
    public Color ambientColor = new Color(0.8f, 0.82f, 1f);
    [Tooltip("Bougies de décor (sources de lumière) par camp")]
    public int decorCandlesPerSide = 4;

    [Header("Labyrinthe")]
    [Range(0, 1)] public float extraPassages = 0.3f;
    [Range(0, 1)] public float crossPassageChance = 0.35f;
    [Tooltip("Part des murs intérieurs fissurés (destructibles)")]
    [Range(0, 1)] public float breakableWallChance = 0.2f;
    [Tooltip("Coups pour casser un mur fissuré (hache = 2, autres = 1)")]
    public int breakableWallHp = 3;
    public int trapsPerSide = 3;
    public float trapDamage = 12f;
    [Tooltip("Vitesse de la scie qui va d'un mur à l'autre")]
    public float trapSpeed = 2.2f;
    public float trapHitCooldown = 1f;
    public int teleporterPairs = 3;
    public float teleportCooldown = 1f;

    [Header("Forêt")]
    public int treesPerSide = 9;
    public float treeRadiusMin = 0.55f;
    public float treeRadiusMax = 0.85f;
    [Tooltip("Durée de combustion d'un arbre enflammé (boule de feu ou foudre du Mage) avant qu'il disparaisse")]
    public float treeBurnTime = 3.5f;
    public float fireDamagePerSecond = 8f;
    public float rainMinInterval = 10f;
    public float rainMaxInterval = 18f;
    public int rainMaxZones = 2;
    public float rainSpeed = 2f;
    public float rainRadiusMin = 3f;
    public float rainRadiusMax = 5f;
    [Tooltip("Multiplicateur de la fonte passive sous la pluie (ignore le seuil passiveMinHp)")]
    public float rainMeltMult = 6f;
    [Tooltip("PV minimum sous la pluie (1 = la pluie seule ne tue pas)")]
    public float rainMinHp = 1f;

    [Header("King of the Hill")]
    public float hillRadius = 2.4f;
    [Tooltip("Le point actif change à chaque fois que le total des points marqués franchit un multiple de cette valeur")]
    public float hillSwitchEvery = 100f;
    [Tooltip("Secondes pour passer du neutre à sa couleur (seul dans la zone)")]
    public float captureTime = 4f;
    public float pointsPerSecond = 2f;
    public float scoreToWin = 250f;
    [Tooltip("Durée max d'une partie (s)")]
    public float matchDuration = 360f;
    public float respawnDelay = 4f;

    [Header("Partie")]
    public float countdown = 3f;
    public float gameOverLock = 3f;
}

public enum MapKind { Maze, Forest }
