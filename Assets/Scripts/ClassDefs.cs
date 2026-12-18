using UnityEngine;

public enum MoverClass { Tank, Magicien, Bandit }
public enum FighterClass { Guerrier, Mage, Assassin }

/// <summary>Fiche affichée à la sélection : résumé, jauges, boutons (G / M / D) et capacité spéciale (G + D).</summary>
public class ClassInfo
{
    public string name, icon;
    /// <summary>Deux ou trois mots, sur la carte de la classe.</summary>
    public string pitch;
    /// <summary>Une phrase : comment on joue cette classe.</summary>
    public string profile;
    /// <summary>Trois jauges sur 5.</summary>
    public string[] barNames;
    public int[] bars;
    /// <summary>Gauche, milieu, droite : « action : effet » ou « action · effet si on maintient ».</summary>
    public string[] controls;
    /// <summary>Capacité : nom, effet, quand l'utiliser, risque, rappel très court sous le bouton en jeu.</summary>
    public string special, specialDesc, specialWhen, constraint, specialHint;
    public Color accent;
}

public static class Classes
{
    static CombatSettings S => GameManager.I.settings;

    static readonly string[] MoverBars = { "VIE", "VITESSE", "ROTATION" };
    static readonly string[] FighterBars = { "DÉGÂTS", "CADENCE", "PORTÉE" };
    static readonly string[] MoverControls = { "Tourner à gauche", "Avancer : maintenir, la bougie va vers sa flèche", "Tourner à droite" };

    public static ClassInfo Mover(MoverClass c)
    {
        switch (c)
        {
            case MoverClass.Tank:
                return new ClassInfo
                {
                    name = "TANK", icon = "tank", accent = new Color(0.7f, 0.75f, 0.8f),
                    pitch = "Solide, mais lent", profile = "Encaisse les coups et fonce dans l'ennemi.",
                    barNames = MoverBars, bars = new[] { 5, 2, 2 }, controls = MoverControls,
                    special = "DASH DÉFENSIF", specialHint = "Fonce et projette",
                    specialDesc = $"Vous foncez tout droit, sans prendre de dégâts. L'ennemi touché est projeté ; s'il tape un mur, il perd {S.tankRamWallDamage:0} PV et reste étourdi {S.tankRamWallStun:0} s.",
                    specialWhen = "l'ennemi est juste devant vous, ou un mur de cire vous bloque (il casse d'un coup).",
                    constraint = $"si on vous pousse pendant le dash, vous êtes étourdi {S.tankPushedStun:0} s.",
                };
            case MoverClass.Magicien:
                return new ClassInfo
                {
                    name = "MAGICIEN", icon = "star", accent = new Color(0.75f, 0.55f, 1f),
                    pitch = "Fragile, se téléporte", profile = "Piège l'ennemi qui s'approche, puis disparaît.",
                    barNames = MoverBars, bars = new[] { 2, 3, 3 }, controls = MoverControls,
                    special = "TÉLÉPORTATION", specialHint = "Piège, puis s'enfuit",
                    specialDesc = $"Un cercle électrique se pose sur vous : l'ennemi qui y entre est étourdi {S.magZoneStun:0} s. Après {S.magChargeTime:0} s sans bouger, vous êtes téléporté loin de lui.",
                    specialWhen = "l'ennemi vous colle, ou il vous reste peu de vie.",
                    constraint = $"si on vous pousse pendant l'attente, c'est raté et vous êtes étourdi {S.magPushedStun:0} s.",
                };
            default:
                return new ClassInfo
                {
                    name = "BANDIT", icon = "mask", accent = new Color(0.95f, 0.45f, 0.35f),
                    pitch = "Très rapide, fragile", profile = "Tourne autour de l'ennemi et passe dans son dos.",
                    barNames = MoverBars, bars = new[] { 2, 5, 3 }, controls = MoverControls,
                    special = "DASH DANS LE DOS", specialHint = "Passe derrière lui",
                    specialDesc = $"Après {S.banditDashDelay:0} s de préparation, vous filez d'un coup derrière l'ennemi, tourné vers son dos : votre coéquipier n'a plus qu'à frapper.",
                    specialWhen = "l'ennemi est à moyenne distance, sans mur entre vous.",
                    constraint = $"si on vous pousse pendant la préparation, vous êtes étourdi {S.banditPushedStun:0} s.",
                };
        }
    }

    public static ClassInfo Fighter(FighterClass c)
    {
        switch (c)
        {
            case FighterClass.Guerrier:
                return new ClassInfo
                {
                    name = "GUERRIER", icon = "axe", accent = new Color(0.95f, 0.6f, 0.3f),
                    pitch = "Lent, frappe fort", profile = "Bloque avec son bouclier, puis donne de gros coups.",
                    barNames = FighterBars, bars = new[] { 5, 2, 3 },
                    controls = new[] { "Coup de pied : pousse l'ennemi et casse son bouclier", "Bouclier : maintenir, protège devant (pas pendant une charge)",
                                       $"Hache ({S.axe.damage:0} dégâts) · Maintenir {S.warChargeTime:0.#} s puis relâcher : tourbillon, {S.warSpinDamage:0} dégâts tout autour" },
                    special = "RAGE", specialHint = "Plus fort, plus vite",
                    specialDesc = $"Pendant {S.warBoostTime:0} s, la bougie va 25 % plus vite et vos coups de hache sont plus rapides et plus forts ({S.warBoostDamage:0} dégâts au lieu de {S.axe.damage:0}).",
                    specialWhen = "vous arrivez au contact, juste avant de frapper.",
                    constraint = "",
                };
            case FighterClass.Mage:
                return new ClassInfo
                {
                    name = "MAGE", icon = "hat", accent = new Color(0.45f, 0.6f, 1f),
                    pitch = "Attaque de loin", profile = "Tire de loin et repousse ceux qui approchent.",
                    barNames = FighterBars, bars = new[] { 3, 3, 5 },
                    controls = new[] { "Rafale de vent : pousse l'ennemi", "Bourrasque : bond en arrière pour s'éloigner",
                                       $"Boule de feu ({S.fireballDamage:0} dégâts) · Maintenir {S.mageChargeTime:0.#} s puis relâcher : grosse boule, {S.bigFireballDamage:0} dégâts" },
                    special = "FOUDRE", specialHint = $"Étourdit {S.boltStun:0} s",
                    specialDesc = $"Un trait jaune montre la visée pendant {S.boltWindup:0.#} s, puis un éclair traverse toute la carte, jusqu'au premier mur. L'ennemi touché est étourdi {S.boltStun:0} s.",
                    specialWhen = "l'ennemi est en face de vous, même très loin. Frappez-le pendant qu'il est étourdi.",
                    constraint = "l'éclair ne fait pas de dégâts et la bougie tourne moins vite en visant.",
                };
            default:
                return new ClassInfo
                {
                    name = "ASSASSIN", icon = "dagger", accent = new Color(0.65f, 0.9f, 0.55f),
                    pitch = "Coups très rapides", profile = "Enchaîne les petits coups ; dans le dos, ils font 50 % de plus.",
                    barNames = FighterBars, bars = new[] { 2, 5, 1 },
                    controls = new[] { $"Coup bas : pousse l'ennemi (dans le dos : étourdi {S.lowBlowBackStun:0} s)", "Contre : juste avant un coup, l'annule ; votre prochain coup fait x2",
                                       $"Dague ({S.dagger.damage:0} dégâts) · Maintenir {S.assChargeTime:0.#} s puis relâcher : bond en avant, {S.assLeapDamage:0} dégâts" },
                    special = "MARQUE", specialHint = "Vole la vie",
                    specialDesc = $"Un coup court devant vous. S'il touche, l'ennemi est marqué {S.markDuration:0} s : vos coups font 50 % de plus et vous rendent la moitié des dégâts en vie.",
                    specialWhen = "vous êtes collé à l'ennemi, puis enchaînez les coups de dague.",
                    constraint = "si le coup rate, la capacité est perdue.",
                };
        }
    }

    public static float Cooldown(MoverClass c) => c switch
    {
        MoverClass.Tank => S.tankCooldown,
        MoverClass.Magicien => S.magCooldown,
        _ => S.banditCooldown,
    };

    public static float Cooldown(FighterClass c) => c switch
    {
        FighterClass.Guerrier => S.warCooldown,
        FighterClass.Mage => S.boltCooldown,
        _ => S.assCooldown,
    };
}
