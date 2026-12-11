using UnityEngine;

/// <summary>
/// Contrôle tank du joueur Déplacement : Gauche/Droite maintenus = tourner, Milieu = avancer,
/// Gauche + Droite enfoncés ensemble = capacité spéciale de la classe (Tank / Magicien / Bandit).
/// </summary>
public class CandleMovement : MonoBehaviour
{
    Candle c;
    float speedCmd;
    float lastDownL = -9f, lastDownR = -9f;
    public int turnInput;     // pour le HUD : +1 gauche, -1 droite
    public bool forward;

    static CombatSettings S => GameManager.I.settings;

    public void Init(Candle candle) => c = candle;

    void Update()
    {
        turnInput = 0; forward = false;
        if (!c.CanMove) { speedCmd = 0f; return; }

        var s = c.team.MoveInput;
        float t = Time.time;
        bool dl = s.Down(0), dr = s.Down(2);
        if (dl) lastDownL = t;
        if (dr) lastDownR = t;
        // Combo Gauche + Droite (appuyés presque en même temps) = capacité spéciale
        if ((dl && s.Held(2) && t - lastDownR <= S.comboWindow) || (dr && s.Held(0) && t - lastDownL <= S.comboWindow))
        {
            s.LockSides();   // Milieu reste actif : maintenu pendant le dash, on avance dès qu'il se termine
            c.UseMoverSpecial();
            speedCmd = 0f;
            return;
        }

        bool l = s.Held(0), m = s.Held(1), r = s.Held(2);
        float mult = c.SpeedMult;
        if (c.combat.Guarding) mult *= S.blockSpeedMult;   // bloquer / contrer ralentit

        if (!(l && r)) turnInput = (l ? 1 : 0) - (r ? 1 : 0);
        c.facing = Mathf.Repeat(c.facing + turnInput * S.turnSpeed * c.TurnMult * Time.deltaTime, 360f);
        forward = m;
        speedCmd = m ? S.moveSpeed * mult : 0f;
    }

    void FixedUpdate()
    {
        if (c.dead) { c.rb.linearVelocity = Vector2.zero; return; }
        Vector2 v = c.KnockVelocity + c.DashVelocity + c.LeapVelocity;
        if (c.CanMove) v += c.Dir * speedCmd;
        c.rb.linearVelocity = v;
    }
}
