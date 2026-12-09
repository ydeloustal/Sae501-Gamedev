using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Configuration du projet pour la borne Anatidae + build WebGL.
/// Menu « Anatidae » ou en ligne de commande :
///   Unity -batchmode -quit -projectPath . -executeMethod WebGLBuilder.Build
/// Sortie : ../anatidae/public/meltout/ si le serveur Anatidae est à côté du projet, sinon Builds/meltout/.
/// </summary>
public static class WebGLBuilder
{
    public const string GameName = "meltout";

    [MenuItem("Anatidae/Configurer le projet")]
    public static void Setup()
    {
        PlayerSettings.productName = "MeltOut";
        PlayerSettings.companyName = "SAE501";
        PlayerSettings.bundleVersion = "1.0";
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.defaultWebScreenWidth = 1920;
        PlayerSettings.defaultWebScreenHeight = 1080;
        PlayerSettings.runInBackground = true;

        // WebGL : le serveur Anatidae (express.static) n'envoie pas de Content-Encoding → compression désactivée
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.decompressionFallback = false;
        PlayerSettings.WebGL.template = "PROJECT:Anatidae";
        PlayerSettings.WebGL.dataCaching = false;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;
        PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
        PlayerSettings.stripEngineCode = true;

        // Perfs iGPU : pas de MSAA, pas de HDR
        if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            urp.msaaSampleCount = 1;
            urp.supportsHDR = false;
            urp.renderScale = 1f;
            EditorUtility.SetDirty(urp);
        }

        // Matériaux référencés dans Resources → les shaders sprite Lit/Unlit sont inclus dans le build
        EnsureMaterial("Assets/Resources/SpriteLit.mat", "Universal Render Pipeline/2D/Sprite-Lit-Default");
        EnsureMaterial("Assets/Resources/SpriteUnlit.mat", "Universal Render Pipeline/2D/Sprite-Unlit-Default");

        AssetDatabase.SaveAssets();
        Debug.Log("[Anatidae] Projet configuré.");
    }

    static void EnsureMaterial(string path, string shader)
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
        var sh = Shader.Find(shader);
        if (sh == null) { Debug.LogError("Shader introuvable : " + shader); return; }
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        AssetDatabase.CreateAsset(new Material(sh), path);
    }

    static string OutputDir()
    {
        string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string anatidae = Path.GetFullPath(Path.Combine(project, "..", "anatidae", "public"));
        return Directory.Exists(anatidae)
            ? Path.Combine(anatidae, GameName)
            : Path.Combine(project, "Builds", GameName);
    }

    [MenuItem("Anatidae/Build WebGL")]
    public static void Build() => BuildTo(OutputDir(), webDemo: false);

    /// <summary>
    /// Variante pour GitHub Pages (define WEB_DEMO) : clavier actif (Q W E / U I O / A S D / J K L),
    /// pas de redirection vers localhost:3000 (retour à l'écran titre après 60 s). Sortie : Builds/web/.
    /// </summary>
    [MenuItem("Anatidae/Build WebGL (GitHub Pages)")]
    public static void BuildWeb()
    {
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "web"));
        BuildTo(outDir, webDemo: true);
    }

    static void BuildTo(string outDir, bool webDemo)
    {
        Setup();
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);

        Directory.CreateDirectory(outDir);
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
            extraScriptingDefines = webDemo ? new[] { "WEB_DEMO" } : null,
        });

        bool ok = report.summary.result == BuildResult.Succeeded;
        if (ok && webDemo)
        {
            File.WriteAllText(Path.Combine(outDir, ".nojekyll"), "");
            Debug.Log($"[Anatidae] Build web OK → {outDir} ({report.summary.totalSize / (1024 * 1024)} Mo)");
        }
        else if (ok)
        {
            string deploy = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Deploy"));
            foreach (var f in new[] { "info.json", "thumbnail.png" })
            {
                string src = Path.Combine(deploy, f);
                if (File.Exists(src)) File.Copy(src, Path.Combine(outDir, f), true);
                else Debug.LogWarning("[Anatidae] Fichier manquant : Deploy/" + f);
            }
            Debug.Log($"[Anatidae] Build OK → {outDir} ({report.summary.totalSize / (1024 * 1024)} Mo)");
        }
        else Debug.LogError("[Anatidae] Build échoué : " + report.summary.result);

        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }
}
