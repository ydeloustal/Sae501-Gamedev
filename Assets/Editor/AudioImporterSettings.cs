using UnityEditor;
using UnityEngine;

/// <summary>Import des sons de Resources/Audio : musiques gardées compressées en mémoire, effets décompressés (déclenchement immédiat).</summary>
public class AudioImporterSettings : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if (!assetPath.Contains("/Resources/Audio/")) return;
        var imp = (AudioImporter)assetImporter;
        bool music = assetPath.Contains("/Music/");
        imp.forceToMono = true;
        imp.loadInBackground = music;
        var s = imp.defaultSampleSettings;
        s.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = music ? 0.55f : 0.75f;
        imp.defaultSampleSettings = s;
    }
}
