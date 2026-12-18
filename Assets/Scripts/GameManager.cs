using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Construit le monde par code, gère le déroulé (titre → briefing/prêts → compte à rebours → partie KotH → fin),
/// le Switch, la pluie de cire, les popups et quelques utilitaires.
/// Si un GameManager est déjà posé dans la scène, ses réglages (CombatSettings) sont utilisés tels quels.
/// </summary>
[DefaultExecutionOrder(-100)]
public class GameManager : MonoBehaviour
{
    public enum Phase { Title, ModeSelect, Briefing, ClassSelect, MapSelect, MapRoulette, Countdown, Playing, RoundOver, GameOver }

    public static GameManager I;
    static bool startInSelect;
    static readonly int[] lastClass = new int[4];
    static int lastMap;
    static int forcedSeed;
    static bool? shadowOverride;

    /// <summary>Mode 2 joueurs contre IA : équipe des joueurs (0 = bleu, 1 = rouge), -1 = 4 joueurs.</summary>
    static int humanTeam = -1;
    /// <summary>Les explications ont déjà été lues depuis l'écran titre (une revanche ne les remontre pas).</summary>
    static bool briefed;
    public bool VsAI => humanTeam >= 0;
    public int HumanCount => VsAI ? 2 : 4;

    /// <summary>Choix du mode : 0 = 4 joueurs, 1 = 2 joueurs contre IA (un curseur commun à la table).</summary>
    public int modeChoice;
    /// <summary>Équipe qui vient de demander l'IA : l'autre a encore modeJoin secondes pour appuyer et passer en 4 joueurs.</summary>
    public int aiAsk = -1;
    public float aiAskTimer;
    public const float ModeJoinTime = 4f;

    /// <summary>Explications : page affichée à chaque place (0 rôle, 1 capacité, 2 but du jeu, 3 = terminé) et boutons déjà essayés.</summary>
    public readonly int[] briefPage = new int[4];
    public readonly int[] briefTried = new int[4];
    public readonly float[] briefNext = new float[4];
    float briefIdle;

    /// <summary>État gardé d'une manche à l'autre : la scène est rechargée (nouvelle carte, tout repart de zéro).</summary>
    class RoundCarry
    {
        public int round;
        public readonly int[] wins = new int[2];
        public readonly MoverClass[] mover = new MoverClass[2];
        public readonly FighterClass[] fighter = new FighterClass[2];
        public MapKind map;
    }
    static RoundCarry carry;

    public CombatSettings settings = new CombatSettings();

    public Phase phase { get; private set; }
    public float phaseTime { get; private set; }
    /// <summary>Temps écoulé dans la manche en cours (la zone apparaît à hillAppearAt).</summary>
    public float roundTime;
    /// <summary>Manche en cours (1, 2, 3).</summary>
    public int round = 1;
    /// <summary>Vainqueur de la dernière manche (null = aucun).</summary>
    public Team roundWinner;
    /// <summary>Comment la dernière manche a été gagnée (affiché à la fin de la manche).</summary>
    public string roundReason = "";
    /// <summary>Équipe qui vient d'éteindre l'ennemi : la manche se termine à l'image suivante, une fois le coup fini.</summary>
    Team killWinner;
    public Team[] teams;
    public PlayerSlot[] seats;
    /// <summary>Choix de classe (index dans MoverClass ou FighterClass selon le rôle de la place) et validation.</summary>
    public readonly int[] classChoice = new int[4];
    public readonly bool[] classDone = new bool[4];
    /// <summary>Vote de carte (0 = labyrinthe, 1 = forêt) et validation.</summary>
    public readonly int[] mapChoice = new int[4];
    public readonly bool[] mapDone = new bool[4];
    public static readonly string[] MapNames = { "LABYRINTHE", "FORÊT" };
    public Team winner;
    /// <summary>Roulette en cas d'égalité au vote : carte surlignée, carte tirée, roulette arrêtée.</summary>
    public int rouletteIndex, roulettePick;
    public bool RouletteStopped { get; private set; }
    const int RouletteSpins = 14;
    const float RouletteFirstStep = 0.05f, RouletteSlowdown = 1.18f, RouletteHold = 1.4f;
    static float RouletteSpinTime => RouletteFirstStep * (Mathf.Pow(RouletteSlowdown, RouletteSpins) - 1f) / (RouletteSlowdown - 1f);
    public bool HillOpen => hills != null && hills[activeHill].active;
    public float HillOpensIn => Mathf.Max(0f, settings.hillAppearAt - roundTime);
    public Maze maze;
    public MapKind mapKind;
    public Hill[] hills;
    public int activeHill;
    public Hill hill => hills[activeHill];
    public GameHUD hud;
    public int seed;

    float skyTimer, rainTimer;

    public bool Playing => phase == Phase.Playing;
    public static readonly Color Blue = new Color(0.3f, 0.6f, 1f);
    public static readonly Color Red = new Color(1f, 0.35f, 0.3f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        Ensure();
        // RuntimeInitializeOnLoadMethod ne s'exécute qu'au premier chargement : on recrée aussi après un rechargement de scène
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode mode) => Ensure();

    static void Ensure()
    {
        if (FindAnyObjectByType<GameManager>() == null)
            new GameObject("GameManager").AddComponent<GameManager>();
    }

    public static void Reload(bool toSelect)
    {
        startInSelect = toSelect;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void Awake()
    {
        I = this;
        if (shadowOverride.HasValue) settings.shadows = shadowOverride.Value;
        Shapes.Init();
        BuildSeats();
        phase = startInSelect ? Phase.ModeSelect : Phase.Title;
        startInSelect = false;
        if (phase == Phase.Title && carry == null) { humanTeam = -1; briefed = false; }
        modeChoice = VsAI ? 1 : 0;
        ApplyMode();
        if (carry != null) StartCarriedRound();
    }

    /// <summary>Manche suivante : mêmes classes et même type de carte, nouvelle génération, manches gagnées conservées.</summary>
    void StartCarriedRound()
    {
        var c = carry;
        carry = null;
        for (int i = 0; i < 2; i++) { teams[i].moverClass = c.mover[i]; teams[i].fighterClass = c.fighter[i]; }
        for (int i = 0; i < 4; i++) classDone[i] = mapDone[i] = true;
        BuildMap(c.map);
        round = c.round;
        for (int i = 0; i < 2; i++) teams[i].roundsWon = c.wins[i];
        foreach (var st in seats) st.Lock();
        SetPhase(Phase.Countdown);
    }

    // ---------- Construction ----------

    /// <summary>Places, équipes et HUD : construits dès le lancement (la carte attend le vote).</summary>
    void BuildSeats()
    {
        // Places à la table (cf. guide) : J1 bas B0-B2, J2 haut B6-B8, J3 gauche B3-B5, J4 droite B9-B11
        var j1 = new PlayerSlot(0, 0, 1, 2);
        var j2 = new PlayerSlot(1, 6, 7, 8);
        var j3 = new PlayerSlot(2, 3, 4, 5);
        var j4 = new PlayerSlot(3, 9, 10, 11);
        seats = new[] { j1, j2, j3, j4 };
        var blue = new Team(0, "BLEU", Blue, j3, j4);
        var red = new Team(1, "ROUGE", Red, j1, j2);
        teams = new[] { blue, red };
        for (int i = 0; i < 4; i++) { classChoice[i] = lastClass[i]; mapChoice[i] = lastMap; }

        SetupCamera();
        SetupGlobalLight();
        hud = new GameObject("HUD").AddComponent<GameHUD>();
        hud.Build(this);
    }

    public bool IsMover(PlayerSlot s) => s.team.moverSlot == s;

    /// <summary>Construit la carte choisie, les bougies (avec leurs classes) et tout le reste.</summary>
    void BuildMap(MapKind kind)
    {
        seed = forcedSeed != 0 ? forcedSeed : settings.seed != 0 ? settings.seed : Random.Range(1, int.MaxValue);
        forcedSeed = 0;
        var rng = new System.Random(seed);
        mapKind = kind;
        Teleporter.ResetCooldowns();

        maze = new GameObject("Maze").AddComponent<Maze>();
        maze.Generate(settings, rng, mapKind);
        maze.Build(settings, rng);
        SetupCamera();
        SetupGlobalLight();

        var blue = teams[0];
        var red = teams[1];
        int midRow = maze.rows / 2;
        blue.spawn = maze.CellCenter(1, midRow);
        blue.spawnFacing = 0f;
        red.spawn = maze.CellCenter(maze.cols - 2, midRow);
        red.spawnFacing = 180f;
        foreach (var t in teams)
        {
            var go = new GameObject("Candle " + t.name);
            t.candle = go.AddComponent<Candle>();
            t.candle.Init(t);
        }
        foreach (var t in teams) if (t.moverSlot.ai) AIPlayer.Attach(t);

        // Deux points à capturer (bas et haut), un seul actif à la fois
        hills = new Hill[maze.hillCenters.Length];
        for (int i = 0; i < hills.Length; i++)
        {
            hills[i] = new GameObject("Hill " + i).AddComponent<Hill>();
            hills[i].transform.position = maze.hillCenters[i];
            hills[i].Init();
        }
        // Aucune zone au début de la manche : elle apparaît après hillAppearAt secondes
        activeHill = rng.Next(hills.Length);
        for (int i = 0; i < hills.Length; i++) hills[i].SetActive(false);

        Physics2D.SyncTransforms();
        var reserved = new List<Vector2> { blue.spawn, red.spawn };
        if (mapKind == MapKind.Maze) BuildMazeFeatures(rng, reserved);
        PlaceDecorCandles(rng, reserved);
        BuildAtmosphere(rng);
        rainTimer = Random.Range(settings.rainMinInterval * 0.4f, settings.rainMinInterval);

        skyTimer = Random.Range(settings.skyWaxMinInterval, settings.skyWaxMaxInterval);
        round = 1;
        roundTime = 0f;
        foreach (var t in teams) { t.score = 0f; t.roundsWon = 0; t.kills = 0; }
    }

    void SetupCamera()
    {
        var cam = Camera.main;
        if (cam == null)
        {
            cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
        }
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.transform.position = new Vector3(0, 0, -10);
        var data = cam.GetComponent<UniversalAdditionalCameraData>();
        if (data != null)
        {
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
        }
        // Bandes réservées aux HUD : haut/bas (J1/J2) et gauche/droite (J3/J4)
        float hudFrac = GameHUD.BandPx / GameHUD.RefHeight;
        float aspect = GameHUD.RefWidth / GameHUD.RefHeight;
        Vector2 size = maze != null ? maze.WorldSize : new Vector2(44f, 26f);
        float byHeight = size.y / 2f / (1f - 2f * hudFrac);
        float sideFrac = GameHUD.BandPx / GameHUD.RefWidth;
        float byWidth = size.x / 2f / aspect / (1f - 2f * sideFrac);
        cam.orthographicSize = Mathf.Max(byHeight, byWidth);
    }

    void SetupGlobalLight()
    {
        Light2D global = null;
        foreach (var l in FindObjectsByType<Light2D>())
            if (l.lightType == Light2D.LightType.Global) { global = l; break; }
        if (global == null)
        {
            global = new GameObject("Global Light 2D").AddComponent<Light2D>();
            global.lightType = Light2D.LightType.Global;
        }
        // En jeu : lumière ambiante, occlusion et rendu des concepts V2 ; menus : ambiance d'origine
        if (maze != null) ConceptLighting.Apply(global, maze);
        else
        {
            global.intensity = settings.ambientLight;
            global.color = settings.ambientColor;
            ConceptLighting.Apply(global, null);
            global.intensity = settings.ambientLight;
            global.color = settings.ambientColor;
        }
    }

    void BuildMazeFeatures(System.Random rng, List<Vector2> reserved)
    {
        // Téléporteurs muraux, reliés deux à deux
        var tps = new List<Teleporter>();
        for (int i = 0; i < maze.teleporterSpots.Count; i++)
        {
            var (pos, normal) = maze.teleporterSpots[i];
            var tp = new GameObject("Teleporter " + i).AddComponent<Teleporter>();
            tp.transform.position = pos;
            tp.Init(normal, Teleporter.PairColors[(i / 2) % Teleporter.PairColors.Length]);
            tps.Add(tp);
            reserved.Add(pos + normal * 0.75f);
        }
        for (int i = 0; i + 1 < tps.Count; i += 2) Teleporter.Link(tps[i], tps[i + 1]);

        // Scies qui vont d'un mur à l'autre (en miroir pour l'équité)
        for (int i = 0; i < maze.sawRails.Count; i++)
        {
            var (ra, rb) = maze.sawRails[i];
            var trap = new GameObject("Trap").AddComponent<Trap>();
            trap.Init(ra, rb, (i / 2) * 0.37f);   // même phase pour une scie et son symétrique
            reserved.Add((ra + rb) * 0.5f);
        }
    }

    /// <summary>Bords de carte assombris et particules qui flottent, pour l'ambiance des concepts V2.</summary>
    void BuildAtmosphere(System.Random rng)
    {
        var root = new GameObject("Atmosphere").transform;
        if (settings.vignetteStrength > 0f)
        {
            var v = Shapes.Sprite(root, "Vignette", Shapes.Vignette, new Color(0f, 0f, 0f, settings.vignetteStrength), 9, false);   // sous les bougies joueurs : elles restent lisibles au bord
            // vignette du concept, calée sur son cadre (la carte + 24 px d'art à gauche/droite, 4 px en haut/bas) ;
            // le sprite fait deux fois ce cadre et devient noir avant ses bords : aucune marche à l'écran
            Vector2 frame = maze.WorldSize + new Vector2(48f, 8f) * ConceptLighting.ArtPx;
            v.transform.localScale = new Vector3(frame.x * 2f, frame.y * 2f, 1f);
        }
        if (settings.ambientMotes > 0)
            root.gameObject.AddComponent<AmbientMotes>().Init(mapKind, maze.WorldSize, settings.ambientMotes, rng);
    }

    void PlaceDecorCandles(System.Random rng, List<Vector2> reserved)
    {
        // Labyrinthe : torches et bougies contre les murs ; forêt : bougies au pied des arbres
        bool torches = mapKind == MapKind.Maze;
        if (torches) { PlaceMazeLights(rng, reserved); return; }
        int wanted = settings.decorCandlesPerSide;
        var spots = new List<Vector2>();
        int placed = 0;
        for (int attempt = 0; attempt < 400 && placed < wanted; attempt++)
        {
            // au pied des arbres
            if (maze.trees.Count == 0) break;
            var (tp, tr) = maze.trees[rng.Next(maze.trees.Count)];
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            Vector2 p = tp + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (tr + 0.35f);
            if (p.x > -1f) continue;
            if (WallAt(p, 0.12f)) continue;
            bool ok = true;
            foreach (var r in reserved) if ((p - r).magnitude < 1.2f) ok = false;
            foreach (var h in maze.hillCenters) if ((p - h).magnitude < settings.hillRadius + 0.5f) ok = false;
            foreach (var q in spots) if ((p - q).magnitude < 4f) ok = false;
            if (!ok) continue;
            spots.Add(p);
            placed++;
        }
        foreach (var p in spots)
            foreach (var q in new[] { p, new Vector2(-p.x, p.y) })
            {
                var d = new GameObject("DecorCandle").AddComponent<DecorCandle>();
                d.transform.position = q;
                d.Init();
            }
    }

    /// <summary>
    /// Torches murales puis petits groupes de bougies contre les murs du labyrinthe, en miroir. Chaque source prend, parmi les emplacements libres,
    /// le plus éloigné des sources déjà posées : la lumière se répartit et aucun couloir ne reste noir.
    /// </summary>
    void PlaceMazeLights(System.Random rng, List<Vector2> reserved)
    {
        var free = new List<Vector2>();
        foreach (var p in maze.WallSpots())
        {
            bool ok = p.x < -1f;
            foreach (var r in reserved) if ((p - r).magnitude < 1.2f) ok = false;
            foreach (var h in maze.hillCenters) if ((p - h).magnitude < settings.hillRadius + 0.5f) ok = false;
            if (ok) free.Add(p);
        }
        var spots = new List<Vector2>();
        int torchCount = settings.mazeTorchesPerSide, total = torchCount + settings.mazeCandlesPerSide;
        while (spots.Count < total && free.Count > 0)
        {
            int best = rng.Next(free.Count);
            float bestD = -1f;
            if (spots.Count > 0)
                for (int i = 0; i < free.Count; i++)
                {
                    float d = 99f;
                    foreach (var q in spots) d = Mathf.Min(d, (free[i] - q).magnitude, (free[i] - new Vector2(-q.x, q.y)).magnitude);
                    d *= 0.75f + 0.25f * (float)rng.NextDouble();   // un peu d'irrégularité
                    if (d > bestD) { bestD = d; best = i; }
                }
            if (spots.Count > 0 && bestD < 1.8f) break;
            var s = free[best];
            free.RemoveAt(best);
            bool torch = spots.Count < torchCount;
            spots.Add(s);
            foreach (var q in new[] { s, new Vector2(-s.x, s.y) })
            {
                var d = new GameObject(torch ? "Torch" : "DecorCandle").AddComponent<DecorCandle>();
                d.transform.position = q;
                d.Init(torch ? 1f : 0.75f, torch);
            }
        }
    }

    // ---------- Déroulé ----------

    void Update()
    {
        phaseTime += Time.deltaTime;
        switch (phase)
        {
            case Phase.Title:
                if (ArcadeInput.AnyDown)
                {
                    GameAudio.Play("menu_valider");
                    foreach (var st in seats) st.Lock();
                    SetPhase(Phase.ModeSelect);
                }
                break;

            case Phase.ModeSelect:
                UpdateMode();
                break;

            case Phase.Briefing:
                UpdateBriefing();
                break;

            case Phase.ClassSelect:
                if (UpdateChoices(classChoice, classDone, 3))
                {
                    foreach (var st in seats)
                        if (st.ai) classChoice[st.seat] = Random.Range(0, 3);   // classes de l'IA : au hasard
                        else lastClass[st.seat] = classChoice[st.seat];
                    foreach (var t in teams)
                    {
                        t.moverClass = (MoverClass)classChoice[t.moverSlot.seat];
                        t.fighterClass = (FighterClass)classChoice[t.fighterSlot.seat];
                    }
                    foreach (var st in seats) st.Lock();
                    SetPhase(Phase.MapSelect);
                }
                break;

            case Phase.MapSelect:
                if (UpdateChoices(mapChoice, mapDone, 2))
                {
                    // Majorité des votes ; égalité → roulette
                    int forest = 0;
                    foreach (var st in seats) if (!st.ai && mapChoice[st.seat] == 1) forest++;
                    if (forest * 2 == HumanCount)
                    {
                        roulettePick = Random.Range(0, 2);
                        rouletteIndex = (roulettePick + RouletteSpins) % 2;
                        RouletteStopped = false;
                        SetPhase(Phase.MapRoulette);
                    }
                    else StartMap(forest * 2 > HumanCount ? 1 : 0);
                }
                break;

            case Phase.MapRoulette:
            {
                // Le surlignage passe d'une carte à l'autre de plus en plus lentement, puis s'arrête sur la carte tirée
                float t = phaseTime;
                int k = 0, wasIndex = rouletteIndex;
                bool wasStopped = RouletteStopped;
                while (k < RouletteSpins && t >= RouletteFirstStep * Mathf.Pow(RouletteSlowdown, k)) { t -= RouletteFirstStep * Mathf.Pow(RouletteSlowdown, k); k++; }
                rouletteIndex = (roulettePick + RouletteSpins - k) % 2;
                RouletteStopped = k >= RouletteSpins;
                if (RouletteStopped && !wasStopped) GameAudio.Play("menu_valider");
                else if (rouletteIndex != wasIndex) GameAudio.Play("menu_deplacer");
                if (phaseTime >= RouletteSpinTime + RouletteHold) StartMap(roulettePick);
                break;
            }

            case Phase.Countdown:
                int left = Mathf.CeilToInt(CountdownTime - phaseTime);
                if (left != lastTick && left > 0 && left <= 3) GameAudio.Play("decompte", 1f, 0f);
                lastTick = left;
                // anneau autour de chaque bougie : montre à chaque duo où est la sienne
                ringTimer -= Time.deltaTime;
                if (ringTimer <= 0f)
                {
                    ringTimer = 0.7f;
                    foreach (var t in teams) Fx.Ring(t.candle.Pos, 3.4f, 0.9f, 0.65f, t.color);
                }
                if (phaseTime >= CountdownTime)
                {
                    GameAudio.Play("depart", 1f, 0f);
                    foreach (var s in seats) s.Lock();   // pas d'action fantôme avec le bouton du « prêt »
                    SetPhase(Phase.Playing);
                }
                break;

            case Phase.Playing:
                UpdateMatch();
                break;

            case Phase.RoundOver:
                if (phaseTime >= settings.roundOverTime) StartNextRound();
                break;

            case Phase.GameOver:
                if (phaseTime > settings.gameOverLock && ArcadeInput.AnyDown) Reload(toSelect: true);
                break;
        }

#if UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.F5)) { forcedSeed = Random.Range(1, int.MaxValue); Reload(phase != Phase.Title); }
        if (Input.GetKeyDown(KeyCode.F6))
        {
            settings.shadows = !settings.shadows;
            shadowOverride = settings.shadows;
            ConceptLighting.SetShadows(settings.shadows);
            Debug.Log("Ombres 2D : " + settings.shadows);
        }
        // Tests des règles de manche : F2 éteint la bougie bleue (élimination), F3 donne les points de zone au rouge
        if (Playing && Input.GetKeyDown(KeyCode.F2) && !teams[0].candle.dead) teams[0].candle.Damage(9999f);
        if (Playing && Input.GetKeyDown(KeyCode.F3)) teams[1].score = settings.scoreToWin;
#endif
    }

    /// <summary>Sélection : Gauche / Droite = changer, Milieu = valider (Gauche/Droite après validation = revenir sur son choix).</summary>
    bool UpdateChoices(int[] choice, bool[] done, int count)
    {
        for (int i = 0; i < 4; i++)
        {
            var st = seats[i];
            if (st.ai) continue;
            int delta = (st.Down(0) ? -1 : 0) + (st.Down(2) ? 1 : 0);
            if (delta != 0)
            {
                done[i] = false;
                GameAudio.Play("menu_deplacer");
                choice[i] = (choice[i] + delta + count) % count;
            }
            else if (st.Down(1) && !done[i]) { done[i] = true; GameAudio.Play("menu_valider"); }
        }
#if UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.F1)) for (int i = 0; i < 4; i++) done[i] = true;
#endif
        return done[0] && done[1] && done[2] && done[3];
    }

    public static int LastMapVote => lastMap;

    int lastTick;
    float ringTimer;
    /// <summary>Décompte : plus long à la première manche, le temps de lire son rôle.</summary>
    public float CountdownTime => settings.countdown + (round == 1 ? settings.firstCountdownExtra : 0f);

    // ---------- Mode (4 joueurs / contre IA) ----------

    /// <summary>Répartit les places entre joueurs et ordinateur selon le mode.</summary>
    void ApplyMode()
    {
        foreach (var st in seats)
        {
            st.ai = VsAI && st.team.index != humanTeam;
            classDone[st.seat] = mapDone[st.seat] = st.ai;
        }
    }

    /// <summary>
    /// Un curseur commun : Gauche / Droite changent le mode, Milieu valide. Contre l'IA, les joueurs sont l'équipe qui a validé ;
    /// l'autre équipe a quelques secondes pour appuyer et rejoindre la partie (4 joueurs).
    /// </summary>
    void UpdateMode()
    {
        if (aiAsk >= 0) aiAskTimer -= Time.deltaTime;
        foreach (var st in seats)
        {
            bool side = st.Down(0) || st.Down(2), ok = st.Down(1);
            if (!side && !ok) continue;
            if (aiAsk >= 0)
            {
                if (st.team.index != aiAsk) { StartMode(-1); return; }   // l'autre équipe est là : 2 contre 2
                if (side) { aiAsk = -1; modeChoice = 0; GameAudio.Play("menu_retour"); }
                else { StartMode(aiAsk); return; }   // deuxième validation : on n'attend pas
                continue;
            }
            if (side) { modeChoice = 1 - modeChoice; GameAudio.Play("menu_deplacer"); }
            else if (modeChoice == 0) { StartMode(-1); return; }
            else { aiAsk = st.team.index; aiAskTimer = ModeJoinTime; GameAudio.Play("menu_valider"); }
        }
        if (aiAsk >= 0 && aiAskTimer <= 0f) StartMode(aiAsk);
    }

    void StartMode(int humans)
    {
        humanTeam = humans;
        ApplyMode();
        GameAudio.Play("menu_valider");
        foreach (var st in seats) { st.Lock(); briefPage[st.seat] = st.ai ? 3 : 0; }
        SetPhase(briefed ? Phase.ClassSelect : Phase.Briefing);
    }

    // ---------- Explications ----------

    const int BriefMaxPresses = 10;
    readonly int[] briefPresses = new int[4];

    /// <summary>
    /// Trois pages, chacun à son rythme : essayer ses 3 boutons (rôle), appuyer sur Gauche + Droite (capacité), lire le but du jeu (Milieu).
    /// Si des places restent vides, la partie continue sans les attendre.
    /// </summary>
    void UpdateBriefing()
    {
        bool all = true, any = false;
        briefIdle += Time.deltaTime;
        foreach (var st in seats)
        {
            int i = st.seat;
            if (st.ai) continue;
            if (briefPage[i] >= 3) { any = true; continue; }
            all = false;
            for (int b = 0; b < 3; b++)
                if (st.Down(b))
                {
                    briefIdle = 0f;
                    briefPresses[i]++;
                    if (briefPage[i] == 0 && (briefTried[i] & 1 << b) == 0) { briefTried[i] |= 1 << b; GameAudio.Play("menu_deplacer"); }
                }
            bool done = briefPage[i] switch
            {
                // un joueur qui insiste sans suivre la consigne passe quand même à la suite
                0 => briefTried[i] == 7 || briefPresses[i] >= BriefMaxPresses,
                1 => st.Held(0) && st.Held(2) || briefPresses[i] >= BriefMaxPresses,
                _ => st.Down(1),
            };
            if (briefNext[i] > 0f)
            {
                // petite pause pour voir le résultat avant de tourner la page
                briefNext[i] -= Time.deltaTime;
                if (briefNext[i] <= 0f) { briefPage[i]++; briefPresses[i] = 0; st.Lock(); }
            }
            else if (done) { briefNext[i] = briefPage[i] == 2 ? 0.01f : 1f; GameAudio.Play("menu_valider"); }
        }
#if UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.F1)) all = true;
#endif
        if (!all && !(any && briefIdle > 15f)) return;
        briefed = true;
        foreach (var st in seats) st.Lock();
        SetPhase(Phase.ClassSelect);
    }

    /// <summary>Message court pour un seul joueur (capacité refusée, recharge…), affiché sur son panneau.</summary>
    public void Tell(PlayerSlot s, string text)
    {
        if (!s.ai) hud.Tell(s, text);
    }

    void StartMap(int pick)
    {
        lastMap = pick;
        BuildMap(pick == 0 ? MapKind.Maze : MapKind.Forest);
        foreach (var st in seats) st.Lock();
        SetPhase(Phase.Countdown);
    }

    void SetPhase(Phase p)
    {
        phase = p;
        phaseTime = 0f;
    }

    void UpdateMatch()
    {
        if (killWinner != null) { var k = killWinner; killWinner = null; EndRound(k, "ÉLIMINATION"); return; }
        float dt = Time.deltaTime;
        roundTime += dt;

        // La zone apparaît au bout d'une minute de manche
        if (!hills[activeHill].active && roundTime >= settings.hillAppearAt)
        {
            hills[activeHill].SetActive(true);
            hud.Announce("LA ZONE EST OUVERTE AU CENTRE !", Hill.NeutralFlame);
            GameAudio.Play("zone_ouverte", 1f, 0f);
        }

        skyTimer -= dt;
        if (skyTimer <= 0f)
        {
            skyTimer = Random.Range(settings.skyWaxMinInterval, settings.skyWaxMaxInterval);
            if (WaxBlob.SkyCount + SkyWaxDrop.Pending < settings.skyWaxMax) SpawnSkyDrop();
        }

        if (mapKind == MapKind.Forest)
        {
            rainTimer -= dt;
            if (rainTimer <= 0f)
            {
                rainTimer = Random.Range(settings.rainMinInterval, settings.rainMaxInterval);
                if (RainZone.All.Count < settings.rainMaxZones)
                {
                    RainZone.Spawn(settings, maze.WorldSize * 0.5f);
                    hud.Announce("UNE AVERSE ARRIVE !", new Color(0.55f, 0.75f, 1f));
                    GameAudio.Play("averse");
                }
            }
        }

        foreach (var t in teams)
            if (t.score >= settings.scoreToWin) { EndRound(t, $"{settings.scoreToWin:0} POINTS DE ZONE"); return; }
    }

    /// <summary>Une bougie s'est éteinte : l'autre équipe a éliminé l'adversaire et gagne la manche aussitôt.</summary>
    public void OnCandleKilled(Candle victim)
    {
        if (!Playing) return;
        var t = OtherTeam(victim.team);
        if (killWinner != null) return;   // les deux bougies éteintes dans la même image : la première compte
        t.kills++;
        hud.Announce($"{t.name} ÉTEINT {victim.team.name} !", t.color);
        // Pas de fin de manche ici : on est au milieu du coup qui a tué (CandleCombat), qui doit pouvoir se terminer
        killWinner = t;
    }

    /// <summary>
    /// Point de réapparition : une cellule du fond de son camp (2 premières colonnes), la plus éloignée de l'ennemi,
    /// hors des cellules à scie, pour éviter de se rallumer sous le nez de l'adversaire.
    /// </summary>
    public Vector2 RespawnPoint(Team t)
    {
        if (maze == null) return t.spawn;
        Vector2 enemy = OtherTeam(t).candle.Pos;
        Vector2 best = t.spawn;
        float bestDist = -1f;
        for (int i = 0; i < 2; i++)
        for (int cy = 0; cy < maze.rows; cy++)
        {
            int cx = t.index == 0 ? i : maze.cols - 1 - i;
            Vector2 p = maze.CellCenter(cx, cy);
            bool saw = false;
            foreach (var (a, b) in maze.sawRails) if (((a + b) * 0.5f - p).magnitude < 1.5f) saw = true;
            if (saw || InRain(p) || WallAt(p, settings.radius)) continue;
            float d = (p - enemy).magnitude;
            if (d > bestDist) { bestDist = d; best = p; }
        }
        return best;
    }

    void EndRound(Team w, string reason)
    {
        roundWinner = w;
        roundReason = reason;
        w.roundsWon++;
        foreach (var t in teams) t.candle.combat.Interrupt();
        GameAudio.Play(w.roundsWon >= settings.roundsToWin || round >= settings.roundsTotal ? "victoire" : "manche_gagnee", 1f, 0f);
        if (w.roundsWon >= settings.roundsToWin || round >= settings.roundsTotal) { EndMatch(w); return; }
        SetPhase(Phase.RoundOver);
    }

    /// <summary>Nouvelle manche sur la même carte : bougies rallumées au départ, zone refermée, points remis à zéro.</summary>
    void StartNextRound()
    {
        // Tout repart de zéro : réapparition, PV, recharges, nouvelle carte (même type)
        carry = new RoundCarry { round = round + 1, map = mapKind };
        for (int i = 0; i < 2; i++)
        {
            carry.wins[i] = teams[i].roundsWon;
            carry.mover[i] = teams[i].moverClass;
            carry.fighter[i] = teams[i].fighterClass;
        }
        Reload(toSelect: false);
    }

    /// <summary>La bougie est-elle sous une averse ? (forêt uniquement)</summary>
    public bool InRain(Vector2 p) => mapKind == MapKind.Forest && RainZone.Any(p);

    void EndMatch(Team w)
    {
        winner = w;
        roundWinner = w;
        SetPhase(Phase.GameOver);
        foreach (var t in teams) t.candle.combat.Interrupt();
    }

    // ---------- Cire ----------

    void SpawnSkyDrop()
    {
        Vector2 p = RandomFloorPoint(avoidHill: true);
        var d = new GameObject("SkyWaxDrop").AddComponent<SkyWaxDrop>();
        d.transform.position = p;
        d.Init();
    }

    public WaxBlob SpawnBlob(Vector2 pos, float heal, float size, WaxKind kind, Candle owner, float pickupDelay)
    {
        var b = new GameObject("Wax " + kind).AddComponent<WaxBlob>();
        b.transform.position = pos;
        b.Init(heal, size, kind, owner, pickupDelay);
        return b;
    }

    public void OnWaxPicked(WaxBlob blob, Candle c)
    {
        c.Heal(blob.heal);
        GameAudio.Play("cire");
        Popup(c.Pos, "+" + Mathf.RoundToInt(blob.heal), new Color(1f, 0.95f, 0.7f), 0.9f);
    }

    /// <summary>Gros coup : la cire tombe en éventail du côté de l'attaquant, en évitant les murs.</summary>
    public void DropWaxFrom(Candle target, Vector2 towardAttacker, float totalHeal)
    {
        int n = totalHeal >= 10f ? 2 : 1;
        float baseAngle = Mathf.Atan2(towardAttacker.y, towardAttacker.x) * Mathf.Rad2Deg;
        for (int i = 0; i < n; i++)
        {
            float a = baseAngle + (n == 1 ? 0f : Mathf.Lerp(-settings.heavyWaxSpread, settings.heavyWaxSpread, i / (float)(n - 1)));
            Vector2 dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
            Vector2 p = target.Pos;
            foreach (float dist in new[] { 1.1f, 0.8f, 0.5f })
            {
                Vector2 q = target.Pos + dir * dist;
                if (!WallAt(q, settings.heavyWaxSize * 0.5f)) { p = q; break; }
            }
            SpawnBlob(p, totalHeal / n, settings.heavyWaxSize, WaxKind.Normal, null, settings.waxPickupDelay);
        }
    }

    static readonly List<RaycastHit2D> castHits = new();

    /// <summary>Aucun obstacle (mur, arbre, grande bougie) entre a et b ? Les bougies listées sont ignorées.</summary>
    public static bool ClearPath(Vector2 a, Vector2 b, float radius, Candle ignoreA = null, Candle ignoreB = null)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 0.001f) return true;
        castHits.Clear();
        Physics2D.CircleCast(a, radius, d / len, ContactFilter2D.noFilter, castHits, len);
        foreach (var h in castHits)
        {
            var c = h.collider;
            if (c.isTrigger) continue;
            if (c.attachedRigidbody != null) continue;   // bougies
            return false;
        }
        return true;
    }

    static readonly List<Collider2D> overlap = new();

    public static bool WallAt(Vector2 p, float radius)
    {
        overlap.Clear();
        Physics2D.OverlapCircle(p, radius, ContactFilter2D.noFilter, overlap);
        foreach (var c in overlap)
            if (!c.isTrigger && c.attachedRigidbody == null) return true;
        return false;
    }

    // ---------- Utilitaires ----------

    float S_Radius => settings.radius + 0.1f;

    public Team OtherTeam(Team t) => teams[1 - t.index];

    public Vector2 RandomFloorPoint(bool avoidHill)
    {
        for (int i = 0; i < 40; i++)
        {
            Vector2 p = maze.floorTiles[Random.Range(0, maze.floorTiles.Count)];
            if (avoidHill && (p - (Vector2)hill.transform.position).magnitude < 1.2f) continue;
            if (InRain(p)) continue;
            if (WallAt(p, 0.3f)) continue;
            return p;
        }
        return maze.floorTiles[Random.Range(0, maze.floorTiles.Count)];
    }

    /// <summary>Téléportation du Magicien : loin de l'ennemi, mais en le gardant en vue (rien entre les deux).</summary>
    public Vector2 TeleportPoint(Candle c)
    {
        Vector2 enemy = OtherTeam(c.team).candle.Pos;
        Vector2 best = c.Pos;
        float bestScore = -1f;
        for (int i = 0; i < 80; i++)
        {
            Vector2 p = maze.floorTiles[Random.Range(0, maze.floorTiles.Count)];
            bool nearHill = false;
            foreach (var h in hills) if ((p - (Vector2)h.transform.position).magnitude < 1.2f) nearHill = true;
            if (nearHill || WallAt(p, S_Radius) || InRain(p)) continue;
            float d = (p - enemy).magnitude;
            bool sight = ClearPath(p, enemy, 0.05f);
            if (sight && d >= settings.magMinDistance) return p;
            float score = d + (sight ? 100f : 0f);
            if (score > bestScore) { bestScore = score; best = p; }
        }
        return best;
    }

    public void Popup(Vector2 worldPos, string text, Color color, float scale = 1f) => hud.Popup(worldPos, text, color, scale);
}
