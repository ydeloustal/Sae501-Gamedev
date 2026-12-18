using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// Exigences borne, retour au menu Anatidae (http://localhost:3000, méthode BackToMenu de la doc Anatidae) :
/// - 60 s sans aucun appui ;
/// - bouton blanc Home maintenu <see cref="HomeHold"/> s (la doc demande 1,5 s au plus).
///   Le script injecté par Anatidae (/anatidae-back.js, 3 s) ne suffit pas : sous Firefox l'axe du bouton clignote
///   pendant l'appui et une coupure de plus de 0,3 s remet son compteur à zéro, la redirection n'arrive jamais.
///   Ici l'appui est plus court et une coupure n'annule qu'au-delà de <see cref="HomeGap"/> s.
/// En éditeur (Home = Échap) et dans la variante web (WEB_DEMO) on revient simplement à l'écran titre.
/// </summary>
public class ArcadeMenu : MonoBehaviour
{
    public const float IdleLimit = 60f;

    public static float IdleRemaining => IdleLimit - (Time.realtimeSinceStartup - ArcadeInput.LastInputTime);

    /// <summary>Durée d'appui sur Home avant le retour, et coupure tolérée pendant l'appui (secondes, temps réel).</summary>
    public const float HomeHold = 1f, HomeGap = 0.5f;
    float homeSince = -1f, homeSeen;
    int homeReleased;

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
        if (leaving) return;
        if (HomeHeldLongEnough() || IdleRemaining <= 0f) Leave();
    }

    /// <summary>
    /// Appui long sur Home, tolérant au clignotement de l'axe : l'appui n'est annulé qu'après au moins deux lectures
    /// relâchées de suite ET plus de <see cref="HomeGap"/> s sans le voir enfoncé (une seule lecture après une frame
    /// lente ne suffit pas).
    /// </summary>
    bool HomeHeldLongEnough()
    {
        float now = Time.realtimeSinceStartup;
        if (ArcadeInput.HomeHeld)
        {
            if (homeSince < 0f) homeSince = now;
            homeSeen = now;
            homeReleased = 0;
        }
        else if (homeSince >= 0f && ++homeReleased >= 2 && now - homeSeen > HomeGap) homeSince = -1f;
        return homeSince >= 0f && now - homeSince >= HomeHold;
    }

    void Leave()
    {
        homeSince = -1f;
#if UNITY_WEBGL && !UNITY_EDITOR && !WEB_DEMO
        leaving = true;
        BackToMenu();
#else
        ArcadeInput.ResetIdle();
        GameManager.Reload(toSelect: false);
#endif
    }
}
