using System.Collections.Generic;
using UnityEngine;

/// <summary>Piège du labyrinthe : une scie qui fait l'aller-retour d'un mur à l'autre le long d'un rail ; la toucher fait perdre des PV.</summary>
public class Trap : MonoBehaviour
{
    Vector2 a, b;
    float t, len;
    Transform saw;
    SpriteRenderer teeth;
    readonly Dictionary<Candle, float> nextHit = new();
    const float SawRadius = 0.34f;

    static CombatSettings S => GameManager.I.settings;

    public void Init(Vector2 from, Vector2 to, float phase)
    {
        a = from;
        b = to;
        len = Mathf.Max(0.1f, (b - a).magnitude);
        t = phase;
        Vector2 d = b - a;
        // Rail d'un mur à l'autre
        bool art = MapArt.Get("Labyrinthe/piege_scie_lame") != null;
        if (art)
        {
            // Rail (texture V2 répétée le long du trajet)
            var rail = MapArt.Tiled(transform, "Rail", "Labyrinthe/piege_scie_rail_horizontal", -15, (a + b) * 0.5f, new Vector2(len + 0.6f, 32f * MapArt.Px));
            rail.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
        else
        {
            var rail = Shapes.Sprite(transform, "Rail", Shapes.Square, new Color(0.22f, 0.2f, 0.2f), -15, true, (a + b) * 0.5f);
            rail.transform.localScale = new Vector3(0.12f, len + 0.6f, 1);
            rail.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
            var slot = Shapes.Sprite(transform, "Slot", Shapes.Square, new Color(0.55f, 0.15f, 0.12f, 0.8f), -14, false, (a + b) * 0.5f);
            slot.transform.localScale = new Vector3(0.04f, len + 0.6f, 1);
            slot.transform.localRotation = rail.transform.localRotation;
        }

        saw = new GameObject("Saw").transform;
        saw.SetParent(transform, false);
        if (art)
            teeth = MapArt.Place(saw, "Blade", "Labyrinthe/piege_scie_lame", 6, default, SawRadius * 2.4f * 32f / 19f);   // lame ~19 px de diamètre sur 32
        else
        {
            teeth = Shapes.Sprite(saw, "Teeth", Shapes.DashRing, new Color(0.85f, 0.85f, 0.9f), 6, true, default, SawRadius * 2.3f);
            Shapes.Sprite(saw, "Disc", Shapes.Circle, new Color(0.6f, 0.62f, 0.66f), 5, true, default, SawRadius * 1.8f);
            Shapes.Sprite(saw, "Hub", Shapes.Circle, new Color(0.45f, 0.15f, 0.12f), 7, true, default, 0.14f);
        }
        Update();
    }

    void Update()
    {
        var gm = GameManager.I;
        if (gm.Playing) t += Time.deltaTime * S.trapSpeed / len;
        float k = Mathf.PingPong(t, 1f);
        k = k * k * (3f - 2f * k);   // ralentit contre les murs
        Vector2 p = Vector2.Lerp(a, b, k);
        saw.localPosition = p;
        teeth.transform.localRotation = Quaternion.Euler(0, 0, -Time.time * 720f);
        if (!gm.Playing) return;

        foreach (var team in gm.teams)
        {
            var c = team.candle;
            if (!c.Targetable || (c.Pos - p).magnitude > SawRadius + S.radius) continue;
            if (nextHit.TryGetValue(c, out float nt) && Time.time < nt) continue;
            nextHit[c] = Time.time + S.trapHitCooldown;
            if (c.Immune) continue;
            c.Damage(S.trapDamage);
            GameAudio.Play("scie");
            c.Flash();
            Vector2 away = c.Pos - p;
            c.Knock((away.sqrMagnitude > 0.001f ? away.normalized : Vector2.up) * 5f);
            gm.Popup(c.Pos, "SCIE ! -" + Mathf.RoundToInt(S.trapDamage), new Color(1f, 0.4f, 0.3f), 1.1f);
        }
    }
}
