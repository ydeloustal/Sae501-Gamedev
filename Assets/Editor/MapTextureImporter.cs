using UnityEditor;
using UnityEngine;

/// <summary>
/// Textures des cartes (Assets/Resources/MapTextures) : pixel art net (Point, sans compression ni mipmaps),
/// lisible depuis le code (MapArt crée les sprites à l'exécution, avec leur carte de normales en texture secondaire).
/// </summary>
public class MapTextureImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Resources/MapTextures/")) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Default;
        // Cartes de normales (sous-dossier Normals) : données linéaires, codées en RVB ; lisibles pour les copies retournées (MapArt)
        bool normal = assetPath.Replace('\\', '/').Contains("/Normals/");
        ti.alphaIsTransparency = !normal;
        ti.sRGBTexture = !normal;
        ti.isReadable = true;
        ti.mipmapEnabled = false;
        ti.filterMode = FilterMode.Point;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.maxTextureSize = 256;
    }
}
