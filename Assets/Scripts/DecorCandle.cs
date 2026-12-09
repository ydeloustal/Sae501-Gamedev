using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>Bougie de décor (non interactive) : petite source de lumière chaude qui vacille.</summary>
public class DecorCandle : MonoBehaviour
{
    Light2D lamp;
    SpriteRenderer flame;
    float noise, baseRadius;

    public void Init(float size = 1f)
    {
        noise = Random.value * 100f;
        baseRadius = 2.8f * size;
        Shapes.Sprite(transform, "Glow", Shapes.Glow, new Color(1f, 0.8f, 0.45f, 0.35f), -11, false, default, 1.4f * size);
        Shapes.Sprite(transform, "Body", Shapes.Circle, new Color(0.96f, 0.92f, 0.82f), 2, true, default, 0.26f * size);
        flame = Shapes.Sprite(transform, "Flame", Shapes.Circle, new Color(1f, 0.75f, 0.3f), 3, false, default, 0.13f * size);
        lamp = gameObject.AddComponent<Light2D>();
        lamp.lightType = Light2D.LightType.Point;
        lamp.color = new Color(1f, 0.78f, 0.45f);
        lamp.intensity = 0.95f;
        lamp.pointLightInnerRadius = 0.2f;
        lamp.pointLightOuterRadius = baseRadius;
        lamp.falloffIntensity = 0.55f;
        lamp.shadowsEnabled = false;
    }

    void Update()
    {
        float n = Mathf.PerlinNoise(Time.time * 4f, noise);
        lamp.pointLightOuterRadius = baseRadius * (0.92f + 0.16f * n);
        lamp.intensity = 0.85f + 0.2f * n;
        flame.transform.localScale = Vector3.one * 0.13f * (0.85f + 0.3f * n);
    }
}
