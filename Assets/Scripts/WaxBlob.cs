using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public enum WaxKind { Normal, Sky, Trail }

/// <summary>Blob de cire ramassable : soigne la bougie qui passe dessus (si pas pleine), puis disparaît.</summary>
public class WaxBlob : MonoBehaviour
{
    public static readonly List<WaxBlob> All = new();
    public static readonly Color Cream = new Color(1f, 0.94f, 0.78f);

    public float heal;
    public WaxKind kind;
    Candle owner;
    float pickupAt, ownerPickupAt;

    public static int SkyCount
    {
        get { int n = 0; foreach (var b in All) if (b.kind == WaxKind.Sky) n++; return n; }
    }

    public void Init(float healAmount, float size, WaxKind k, Candle ownerCandle, float pickupDelay)
    {
        heal = healAmount;
        kind = k;
        owner = ownerCandle;
        pickupAt = Time.time + pickupDelay;
        ownerPickupAt = pickupAt;
        transform.localScale = Vector3.one * size;

        bool trail = k == WaxKind.Trail;
        // La cire des traînées n'a pas de lumière propre (perf iGPU).
        Shapes.Sprite(transform, "Core", Shapes.Circle, trail ? new Color(0.85f, 0.78f, 0.6f) : Cream, 2, !trail);

        var col = gameObject.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.5f;

        if (!trail)
        {
            var l = gameObject.AddComponent<Light2D>();
            l.lightType = Light2D.LightType.Point;
            l.color = Cream;
            l.intensity = 0.6f;
            l.pointLightInnerRadius = 0f;
            l.pointLightOuterRadius = (0.6f + size * 1.4f) / size;   // le rayon d'une Light2D suit l'échelle du transform
            l.shadowsEnabled = false;
        }
        All.Add(this);
    }

    void OnDestroy() => All.Remove(this);

    void OnTriggerStay2D(Collider2D other)
    {
        if (Time.time < pickupAt || !GameManager.I.Playing) return;
        var c = other.GetComponent<Candle>();
        if (c == null || !c.Targetable) return;
        if (c == owner && Time.time < ownerPickupAt) return;
        if (c.IsFull || c.combat.WarriorCharging) return;
        GameManager.I.OnWaxPicked(this, c);
        Destroy(gameObject);
    }
}
