using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// Lecture des 12 boutons de la table (B0..B11), relue à chaque frame, fronts montants/descendants.
/// WebGL : Gamepad API du navigateur via AnatidaeGamepad.jslib (manette DragonRise, numéros de la doc).
/// Éditeur : "joystick button N" + clavier de secours (Q W E / U I O / A S D / J K L).
/// </summary>
[DefaultExecutionOrder(-1000)]
public class ArcadeInput : MonoBehaviour
{
    public const int Count = 12;

    static readonly bool[] cur = new bool[Count];
    static readonly bool[] prev = new bool[Count];

    /// <summary>Instant (temps réel) du dernier bouton enfoncé : sert au retour menu après 60 s.</summary>
    public static float LastInputTime;
    public static bool AnyHeld { get; private set; }
    public static bool AnyDown { get; private set; }
    /// <summary>Bouton blanc Home (axe 0 à -1), lu brut à chaque frame : il peut clignoter pendant l'appui (cf. ArcadeMenu).</summary>
    public static bool HomeHeld { get; private set; }

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int AnatidaeButtons();
    [DllImport("__Internal")] static extern int AnatidaeHome();
#endif

#if UNITY_EDITOR
    /// <summary>Tests automatisés (éditeur) : boutons maintenus simulés, bit N = BN.</summary>
    public static int SimulatedMask;
    public static bool SimulatedHome;
#endif

#if UNITY_EDITOR || UNITY_WEBGL
    // Clavier de secours : éditeur et builds WebGL, en complément des boutons physiques.
    // index = numéro de bouton Bn
    static readonly KeyCode[] keys =
    {
        KeyCode.Q, KeyCode.W, KeyCode.E,   // B0..B2  J1 (bas, rouge)  : Déplacement rouge
        KeyCode.A, KeyCode.S, KeyCode.D,   // B3..B5  J3 (gauche, bleu): Déplacement bleu
        KeyCode.U, KeyCode.I, KeyCode.O,   // B6..B8  J2 (haut, rouge) : Attaque rouge
        KeyCode.J, KeyCode.K, KeyCode.L,   // B9..B11 J4 (droite, bleu): Attaque bleu
    };

    // Unity WebGL lit la position PHYSIQUE des touches (disposition QWERTY) : on affiche la lettre AZERTY correspondante.
    static readonly string[] azerty = { "A", "Z", "E", "Q", "S", "D", "U", "I", "O", "J", "K", "L" };
    public static string KeyName(int button) => azerty[button];
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        var go = new GameObject("Arcade");
        DontDestroyOnLoad(go);
        go.AddComponent<ArcadeInput>();
        go.AddComponent<ArcadeMenu>();
        LastInputTime = Time.realtimeSinceStartup;
    }

    void Update()
    {
        int mask = 0;
#if UNITY_WEBGL && !UNITY_EDITOR
        mask = AnatidaeButtons();
        for (int n = 0; n < Count; n++)
            if (Input.GetKey(keys[n])) mask |= 1 << n;
        HomeHeld = AnatidaeHome() != 0 || Input.GetKey(KeyCode.Escape);
#elif UNITY_EDITOR
        mask = SimulatedMask;
        for (int n = 0; n < Count; n++)
            if (Input.GetKey(keys[n]) || Input.GetKey(KeyCode.JoystickButton0 + n)) mask |= 1 << n;
        HomeHeld = SimulatedHome || Input.GetKey(KeyCode.Escape);   // Échap = bouton Home (comme dans le menu Anatidae)
#endif
        AnyHeld = false;
        AnyDown = false;
        for (int n = 0; n < Count; n++)
        {
            prev[n] = cur[n];
            cur[n] = (mask & (1 << n)) != 0;
            AnyHeld |= cur[n];
            AnyDown |= cur[n] && !prev[n];
        }
        if (AnyHeld) LastInputTime = Time.realtimeSinceStartup;
    }

    public static bool Held(int n) => cur[n];
    public static bool Down(int n) => cur[n] && !prev[n];
    public static bool Up(int n) => !cur[n] && prev[n];
    public static void ResetIdle() => LastInputTime = Time.realtimeSinceStartup;
}
