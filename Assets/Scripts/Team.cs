using UnityEngine;

/// <summary>Un joueur physique (une place à la table, 3 boutons).</summary>
public class PlayerSlot
{
    public readonly int seat;        // 0 = J1 bas, 1 = J2 haut, 2 = J3 gauche, 3 = J4 droite
    public readonly int[] buttons;   // [gauche, milieu, droite]
    public Team team;
    bool locked, sidesLocked;

    public PlayerSlot(int seat, int left, int middle, int right)
    {
        this.seat = seat;
        buttons = new[] { left, middle, right };
    }

    /// <summary>Rotation (°) du HUD pour qu'il soit lisible depuis cette place.</summary>
    public float SeatRotation => seat switch { 0 => 0f, 1 => 180f, 2 => -90f, _ => 90f };
    public string Name => "J" + (seat + 1);
#if WEB_DEMO
    public string Label(int i) => "touche " + ArcadeInput.KeyName(buttons[i]);
    /// <summary>Touche clavier du bouton i (version web), vide sur la borne.</summary>
    public string Key(int i) => ArcadeInput.KeyName(buttons[i]);
#else
    public string Key(int i) => "";
    public string Label(int i) => "K" + (buttons[i] + 1);
#endif

    bool RawAny => ArcadeInput.Held(buttons[0]) || ArcadeInput.Held(buttons[1]) || ArcadeInput.Held(buttons[2]);
    bool Locked { get { if (locked && !RawAny) locked = false; return locked; } }
    bool SidesLocked { get { if (sidesLocked && !ArcadeInput.Held(buttons[0]) && !ArcadeInput.Held(buttons[2])) sidesLocked = false; return sidesLocked; } }
    bool Blocked(int i) => Locked || (i != 1 && SidesLocked);

    public bool Held(int i) => !Blocked(i) && ArcadeInput.Held(buttons[i]);
    public bool Down(int i) => !Blocked(i) && ArcadeInput.Down(buttons[i]);
    public bool Up(int i) => !Blocked(i) && ArcadeInput.Up(buttons[i]);
    public bool AnyDown => Down(0) || Down(1) || Down(2);

    /// <summary>Ignore les entrées de ce joueur jusqu'à ce que ses 3 boutons soient relâchés.</summary>
    public void Lock() => locked = true;

    /// <summary>Ignore Gauche et Droite jusqu'à ce qu'ils soient relâchés ; Milieu (avancer) reste actif.</summary>
    public void LockSides() => sidesLocked = true;
}

public class Team
{
    public readonly int index;
    public readonly string name;
    public readonly Color color;
    public readonly PlayerSlot moverSlot, fighterSlot;
    public Candle candle;
    public Vector2 spawn;
    public float spawnFacing;
    public float score;
    public int roundsWon;
    public int kills;
    public MoverClass moverClass;
    public FighterClass fighterClass;

    public Team(int index, string name, Color color, PlayerSlot mover, PlayerSlot fighter)
    {
        this.index = index; this.name = name; this.color = color;
        moverSlot = mover; fighterSlot = fighter;
        mover.team = this; fighter.team = this;
    }

    public PlayerSlot MoveInput => moverSlot;
    public PlayerSlot AttackInput => fighterSlot;
}
