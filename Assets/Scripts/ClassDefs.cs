using UnityEngine;

public enum MoverClass { Tank, Magicien, Bandit }
public enum FighterClass { Guerrier, Mage, Assassin }

/// <summary>Fiche affichée à la sélection : caractéristiques, attaques (G / M / D) et capacité spéciale (G + D).</summary>
public class ClassInfo
{
    public string name, icon, profile, stats, special, specialDesc, constraint;
    public string[] controls;   // gauche, milieu, droite
    public Color accent;
}

public static class Classes
{
    static CombatSettings S => GameManager.I.settings;

    public static ClassInfo Mover(MoverClass c)
    {
        switch (c)
        {
            case MoverClass.Tank:
                return new ClassInfo
                {
                    name = "TANK", icon = "tank", accent = new Color(0.7f, 0.75f, 0.8f),
                    profile = "Résistant, mais moins mobile.",
                    stats = $"PV max {S.tankHp:0}  ·  ne fond pas sous {S.tankMinHp:0} PV  ·  vitesse -15 %  ·  rotation -15 %",
                    controls = new[] { "Tourner à gauche", "Avancer", "Tourner à droite" },
                    special = "DASH DÉFENSIF",
                    specialDesc = "Dash immunisé vers l'avant. Mur fissuré : démoli d'un coup, dash rechargé. " +
                                  $"Ennemi percuté : projeté ; s'il s'écrase contre un mur, étourdi {S.tankRamWallStun:0} s et -{S.tankRamWallDamage:0} PV.",
                    constraint = $"Poussé pendant le dash : étourdi {S.tankPushedStun:0} s.",
                };
            case MoverClass.Magicien:
                return new ClassInfo
                {
                    name = "MAGICIEN", icon = "star", accent = new Color(0.75f, 0.55f, 1f),
                    profile = "Contrôle et mobilité imprévisible.",
                    stats = $"PV max {S.magHp:0}  ·  ne fond pas sous {S.magMinHp:0} PV",
                    controls = new[] { "Tourner à gauche", "Avancer", "Tourner à droite" },
                    special = "TÉLÉPORTATION",
                    specialDesc = $"Un éclair tombe sur vous : l'ennemi qui touche la petite zone est étourdi {S.magZoneStun:0} s. " +
                                  $"Après {S.magChargeTime:0} s de charge, téléportation loin de l'ennemi, en le gardant en vue.",
                    constraint = $"Poussé pendant la charge : étourdi {S.magPushedStun:0} s.",
                };
            default:
                return new ClassInfo
                {
                    name = "BANDIT", icon = "mask", accent = new Color(0.95f, 0.45f, 0.35f),
                    profile = "Très rapide, mais fragile.",
                    stats = $"PV max {S.banditHp:0}  ·  ne fond pas sous {S.banditMinHp:0} PV  ·  vitesse +30 %",
                    controls = new[] { "Tourner à gauche", "Avancer", "Tourner à droite" },
                    special = "DASH D'ASSASSINAT",
                    specialDesc = $"Ennemi à moyenne distance et aucun mur entre vous : après {S.banditDashDelay:0} s de préparation, dash éclair dans son dos, tourné vers son dos.",
                    constraint = $"Poussé pendant la préparation ou le dash : étourdi {S.banditPushedStun:0} s.",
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
                    profile = "Attaque lente, gros dégâts.",
                    stats = $"1 coup / {S.axe.Total:0.0} s  ·  {S.axe.damage:0} dégâts  ·  portée moyenne",
                    controls = new[] { "Coup de pied : pousse l'ennemi", "Bouclier (maintenir) : protège l'avant",
                                       $"Coup de hache · maintenir {S.warChargeTime:0.#} s : tourbillon {S.warSpinDamage:0} dégâts autour de soi" },
                    special = "RAGE",
                    specialDesc = $"{S.warBoostTime:0} s : vitesse +25 %, {S.warBoostDamage:0} dégâts, 1 coup / {S.warBoostCycle:0.0} s.",
                    constraint = "",
                };
            case FighterClass.Mage:
                return new ClassInfo
                {
                    name = "MAGE", icon = "hat", accent = new Color(0.45f, 0.6f, 1f),
                    profile = "Attaque à distance.",
                    stats = $"Boule de feu : {S.fireballDamage:0} dégâts, 1 / {S.fireballCycle:0.0} s (enflamme les arbres)",
                    controls = new[] { "Rafale de vent : pousse l'ennemi", "Bourrasque : bond en arrière",
                                       $"Boule de feu · maintenir {S.mageChargeTime:0.#} s : grosse boule de feu {S.bigFireballDamage:0} dégâts" },
                    special = "FOUDRE",
                    specialDesc = $"Visée de {S.boltWindup:0.#} s (un trait montre la trajectoire, la rotation ralentit), puis rayon droit devant : l'ennemi touché est étourdi {S.boltStun:0} s.",
                    constraint = "",
                };
            default:
                return new ClassInfo
                {
                    name = "ASSASSIN", icon = "dagger", accent = new Color(0.65f, 0.9f, 0.55f),
                    profile = "Attaque rapide à courte distance.",
                    stats = $"1 coup / {S.dagger.Total:0.0} s  ·  {S.dagger.damage:0} dégâts  ·  portée -20 %  ·  dans le dos +50 %  ·  rotation +10 %",
                    controls = new[] { $"Coup bas : pousse l'ennemi (dans le dos : étourdi {S.lowBlowBackStun:0} s)",  $"Contre ({S.parryWindow:0.#} s) : annule une attaque, prochain coup x2",
                                       $"Coup de dague · maintenir {S.assChargeTime:0.#} s : bond en avant, {S.assLeapDamage:0} dégâts" },
                    special = "MARQUE",
                    specialDesc = $"Coup devant vous. S'il touche, pendant {S.markDuration:0} s l'ennemi prend +50 % de vos dégâts " +
                                  "et vous vous soignez de 50 % des dégâts infligés.",
                    constraint = "",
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
