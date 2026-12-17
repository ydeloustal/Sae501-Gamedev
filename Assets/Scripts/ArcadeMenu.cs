using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// Exigence borne : 60 s sans aucun appui → retour au menu Anatidae (http://localhost:3000).
/// En éditeur et dans la variante web (WEB_DEMO) on revient simplement à l'écran titre. Le bouton Home n'est PAS géré ici (la borne s'en charge).
/// </summary>
public class ArcadeMenu : MonoBehaviour
{
    public const float IdleLimit = 60f;

    public static float IdleRemaining => IdleLimit - (Time.realtimeSinceStartup - ArcadeInput.LastInputTime);

#if UNITY_WEBGL && !UNITY_EDITOR && !WEB_DEMO
    [DllImport("__Internal")] static extern void BackToMenu();
#endif

    bool leaving;

    void Start()
    {
        Cursor.visible = false;
        Application.runInBackground = true;
    }

    void Update()
    {
        if (leaving || IdleRemaining > 0f) return;
#if UNITY_WEBGL && !UNITY_EDITOR && !WEB_DEMO
        leaving = true;
        BackToMenu();
#else
        ArcadeInput.ResetIdle();
        GameManager.Reload(toSelect: false);
#endif
    }
}
