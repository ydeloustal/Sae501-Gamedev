using UnityEngine;

/// <summary>Pluie de cire : une ombre (anneau qui rétrécit et s'opacifie) annonce la chute d'un gros blob.</summary>
public class SkyWaxDrop : MonoBehaviour
{
    public static int Pending;

    float t;
    SpriteRenderer shadow, dot;
    Color baseColor;

    static CombatSettings S => GameManager.I.settings;

    public void Init()
    {
        Pending++;
        baseColor = WaxBlob.Cream;
        shadow = Shapes.Sprite(transform, "Shadow", Shapes.Ring, baseColor, 1, false);
        dot = Shapes.Sprite(transform, "Dot", Shapes.Circle, baseColor, 1, false, default, 0.15f);
        Update();
    }

    void OnDestroy() => Pending--;

    void Update()
    {
        t += Time.deltaTime;
        float f = Mathf.Clamp01(t / S.skyWaxWarning);
        shadow.transform.localScale = Vector3.one * Mathf.Lerp(S.skyWaxSize * 3f, S.skyWaxSize, f);
        var c = baseColor; c.a = Mathf.Lerp(0.15f, 0.85f, f);
        shadow.color = c;
        dot.color = c;
        if (f >= 1f)
        {
            GameManager.I.SpawnBlob(transform.position, S.skyWaxHeal, S.skyWaxSize, WaxKind.Sky, null, 0f);
            Destroy(gameObject);
        }
    }
}
