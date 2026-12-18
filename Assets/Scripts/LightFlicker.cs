using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Fait vivre une source de lumière de décor : la Light2D et ses halos additifs vacillent ensemble.
/// - flamme : bruit à deux fréquences (ondulation lente + crépitement) avec de rares baisses brèves ;
/// - pulsation (portails) : respiration sinusoïdale douce.
/// </summary>
public class LightFlicker : MonoBehaviour
{
    Light2D lamp;
    SpriteRenderer[] halos;
    Color[] haloColor;
    Vector3[] haloScale;
    float baseIntensity, baseRadius, amount, speed, seed;
    bool pulse;

    /// <summary>Valeur courante du vacillement, autour de 1 (pour caler d'autres effets dessus).</summary>
    public float Value { get; private set; } = 1f;

    public static LightFlicker Add(GameObject go, Light2D lamp, float amount, float speed = 1f, bool pulse = false, params SpriteRenderer[] halos)
    {
        var f = go.AddComponent<LightFlicker>();
        f.lamp = lamp;
        f.amount = amount;
        f.speed = speed;
        f.pulse = pulse;
        f.seed = Random.value * 100f;
        f.SetHalos(halos);
        if (lamp != null) f.SetBase(lamp.intensity, lamp.pointLightOuterRadius);
        return f;
    }

    public void SetBase(float intensity, float radius)
    {
        baseIntensity = intensity;
        baseRadius = radius;
    }

    public void SetHalos(SpriteRenderer[] h)
    {
        halos = h ?? new SpriteRenderer[0];
        haloColor = new Color[halos.Length];
        haloScale = new Vector3[halos.Length];
        for (int i = 0; i < halos.Length; i++)
        {
            haloColor[i] = halos[i].color;
            haloScale[i] = halos[i].transform.localScale;
        }
    }

    /// <summary>Bruit de flamme dans [0, 1] (centré sur ~0,5).</summary>
    public static float FlameNoise(float t, float seed)
    {
        float n = Mathf.PerlinNoise(t * 3.2f, seed) * 0.6f + Mathf.PerlinNoise(t * 11f, seed + 13.7f) * 0.4f;
        // baisse brève et rare (la flamme « hoquette »)
        float dip = Mathf.PerlinNoise(t * 0.7f, seed + 41f);
        if (dip > 0.78f) n -= (dip - 0.78f) * 1.6f;
        return Mathf.Clamp01(n);
    }

    void Update()
    {
        float t = Time.time * speed;
        float n = pulse ? 0.5f + 0.5f * Mathf.Sin(t * 2.1f + seed) : FlameNoise(t, seed);
        Value = 1f + (n - 0.5f) * 2f * amount;
        if (lamp != null)
        {
            lamp.intensity = baseIntensity * Value;
            // avec un masque de murs (BakedWalls), le rayon reste fixe : sinon les ombres bougeraient avec la flamme
            if (lamp.lightCookieSprite == null) lamp.pointLightOuterRadius = baseRadius * (1f + (Value - 1f) * 0.45f);
        }
        float s = 1f + (Value - 1f) * 0.35f;
        for (int i = 0; i < halos.Length; i++)
        {
            if (halos[i] == null) continue;
            var c = haloColor[i];
            c.a *= Mathf.Clamp01(Value);
            halos[i].color = c;
            halos[i].transform.localScale = haloScale[i] * s;
        }
    }
}
