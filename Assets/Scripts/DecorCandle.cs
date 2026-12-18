using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Source de lumière de décor (non interactive) qui vacille :
/// - bougie (forêt) : petite lumière chaude ;
/// - torche murale (labyrinthe) : lumière orangée plus tamisée, au vacillement plus marqué, calée dans un coin de mur.
/// </summary>
public class DecorCandle : MonoBehaviour
{
    Light2D lamp;
    SpriteRenderer flame;
    float noise, baseRadius, baseIntensity, flameSize, flicker;
    LightFlicker fl;

    public void Init(float size = 1f, bool torch = false)
    {
        var S = GameManager.I.settings;
        noise = Random.value * 100f;
        lamp = gameObject.AddComponent<Light2D>();
        lamp.lightType = Light2D.LightType.Point;
        lamp.shadowsEnabled = false;
        if (torch)
        {
            flicker = 0.3f;
            // Torche murale (texture V2) ; la flamme par-dessus vacille
            MapArt.Place(transform, "Torch", "Labyrinthe/torche_murale", 2, new Vector2(0f, -0.05f) * size, 0.75f * size);
            flameSize = 0.3f * size;
            flame = MapArt.Place(transform, "Flame", "Labyrinthe/flamme_torche", 3, new Vector2(0f, 0.02f) * size, flameSize, false);
            // lumière de torche du concept : #ff8a3a, puissance 1,45, rayon 78 px, hauteur 18 px ; ombres portées par les murs
            ConceptLighting.Setup(lamp, ConceptLighting.Hex("#ff8a3a"), 1.45f, 78f * size, 18f);
        }
        else
        {
            flicker = 0.2f;
            // Bougies de décor (texture V2) ; la flamme principale par-dessus vacille
            MapArt.Place(transform, "Body", MapArt.Folder(GameManager.I.mapKind) + (GameManager.I.mapKind == MapKind.Maze ? "bougies_decor_flamme_orange" : "bougies_decor"), 2, default, 0.9f * size);
            flameSize = 0.16f * size;
            flame = MapArt.Place(transform, "Flame", MapArt.Folder(GameManager.I.mapKind) + "flamme_orange", 3, new Vector2(0.01f, 0.02f) * size, flameSize, false);
            // bougies de la forêt (concept) : #ff9a4a, puissance 1,45, rayon 78 px, hauteur 18 px
            ConceptLighting.Setup(lamp, ConceptLighting.Hex("#ff9a4a"), 1.45f, 78f * size, 18f);
        }
        BakedWalls.Add(lamp);
        baseIntensity = lamp.intensity;
        baseRadius = lamp.pointLightOuterRadius;
        flameSize = flame.transform.localScale.x;   // échelle de base de la flamme (vacille autour)

        // Lueur : grand halo chaud qui baigne le mur et le sol + petit cœur brillant sur la flamme
        float g = S.glowStrength;
        var wide = Shapes.GlowSprite(transform, "Halo", new Color(1f, 0.5f, 0.18f, (torch ? 0.32f : 0.28f) * g), 4, default, (torch ? 3.4f : 2.6f) * size);
        var core = Shapes.GlowSprite(transform, "HaloCore", new Color(1f, 0.78f, 0.45f, (torch ? 0.75f : 0.4f) * g), 4, new Vector2(0f, 0.02f) * size, (torch ? 0.9f : 0.55f) * size);
        WallGlow.Clip(transform, default, wide);   // la lueur s'arrête au mur
        fl = LightFlicker.Add(gameObject, lamp, flicker, 1f, false, wide, core);
    }

    void Update()
    {
        // la Light2D et les halos vacillent dans LightFlicker ; la flamme suit la même valeur
        float v = fl != null ? fl.Value : 1f;
        flame.transform.localScale = new Vector3(flameSize * (0.9f + (v - 1f) * 0.5f), flameSize * (0.85f + (v - 1f) * 1.1f + 0.1f * Mathf.PerlinNoise(Time.time * 9f, noise)), 1f);
    }
}
