using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Équipe jouée par l'ordinateur (mode 2 joueurs contre IA). Elle appuie sur les 6 boutons virtuels de ses deux places :
/// mêmes règles, mêmes recharges et mêmes vitesses que les joueurs. Sa force se règle dans CombatSettings (« Adversaire IA »).
/// </summary>
[DefaultExecutionOrder(-500)]
public class AIPlayer : MonoBehaviour
{
    Candle me, foe;
    PlayerSlot mover, fighter;
    Maze maze;
    GameManager gm;
    static CombatSettings S => GameManager.I.settings;

    public static void Attach(Team t) => t.candle.gameObject.AddComponent<AIPlayer>().Init(t);

    void Init(Team t)
    {
        gm = GameManager.I;
        me = t.candle;
        mover = t.moverSlot;
        fighter = t.fighterSlot;
        maze = gm.maze;
        cost = new float[maze.W * maze.H];
        dist = new float[cost.Length];
        prev = new int[cost.Length];
        noise = Random.value * 100f;
        nextMoverSpecial = 4f;
    }

    // ---------- Boucle ----------

    float noise, thinkTimer, gridTimer, clock;
    float fighterBusyUntil, nextMoverSpecial, guardUntil;
    bool foeWasAttacking, charging;
    float chargeStart, defendAt = -1f;
    readonly float[] holdUntil = new float[6];   // 0-2 déplacement, 3-5 attaque

    Vector2 goal;        // destination
    Vector2 steer;       // prochain point visé
    bool facingFoe, wantMove, sight;
    BreakableWall wallAhead;
    bool chordNext;
    float turnDir, stuckTimer, unstickUntil, unstickTurn;
    Vector2 stuckPos;

    void Update()
    {
        if (foe == null) foe = gm.OtherTeam(me.team).candle;
        mover.AiBegin();
        fighter.AiBegin();
        if (!gm.Playing || me.dead)
        {
            charging = false;
            for (int i = 0; i < 6; i++) holdUntil[i] = 0f;
            return;
        }
        clock += Time.deltaTime;
        gridTimer -= Time.deltaTime;
        if (gridTimer <= 0f) { gridTimer = 1.2f; RefreshGrid(); }
        thinkTimer -= Time.deltaTime;
        if (thinkTimer <= 0f) { thinkTimer = 0.2f; Think(); }
        Steer();
        Fight();
        for (int i = 0; i < 6; i++)
            if (clock < holdUntil[i]) (i < 3 ? mover : fighter).AiPress(i % 3);
    }

    void Tap(int i, float time = 0.06f) => holdUntil[i] = clock + time;
    void Chord(int first) { Tap(first); Tap(first + 2); }

    // ---------- Décision : où aller ----------

    float FoeDist => (foe.Pos - me.Pos).magnitude;
    float FoeAngle => Mathf.Abs(Mathf.DeltaAngle(me.facing, Angle(foe.Pos - me.Pos)));
    static float Angle(Vector2 d) => Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

    /// <summary>Distance à laquelle l'IA veut se battre selon sa classe d'attaque.</summary>
    float FightRange => fighterClass switch { FighterClass.Mage => 5f, FighterClass.Guerrier => 1.35f, _ => 1f };
    FighterClass fighterClass => me.team.fighterClass;

    void Think()
    {
        bool foeUp = foe.Targetable;
        float d = FoeDist;
        sight = foeUp && GameManager.ClearPath(me.Pos, foe.Pos, 0.12f, me, foe);
        goal = foeUp ? foe.Pos : me.team.spawn;
        bool fightHere = foeUp && sight && d < FightRange + 1.2f;

        // 1) Se soigner quand elle est faible
        float life = me.HpFrac;
        WaxBlob wax = null;
        float waxD = life < 0.45f ? 12f : life < 0.75f ? 4.5f : 0f;
        foreach (var b in WaxBlob.All)
        {
            float bd = ((Vector2)b.transform.position - me.Pos).magnitude;
            if (foeUp && ((Vector2)b.transform.position - foe.Pos).magnitude < 1.4f) continue;   // sous l'ennemi : inaccessible
            if (bd < waxD) { waxD = bd; wax = b; }
        }
        bool healing = wax != null && !(fightHere && life > 0.3f);
        if (healing) { goal = wax.transform.position; fightHere = false; }
        // 2) Zone : la prendre, puis la défendre
        else if (gm.HillOpen)
        {
            var hill = gm.hill;
            Vector2 hp = hill.transform.position;
            bool inside = (me.Pos - hp).magnitude < S.hillRadius * 0.8f, foeInside = foeUp && hill.InZone(foe);
            if (hill.owner != me.team || foeInside)
            {
                if (!inside) { goal = ZoneSpot(hp); fightHere = fightHere && d < FightRange; }
                else if (!foeInside) { goal = me.Pos; fightHere = sight; }
            }
            else if (d > 7f) goal = ZoneSpot(hp);   // zone à elle : reste dans les parages
        }

        facingFoe = fightHere || (foeUp && sight && fighterClass == FighterClass.Mage && d < 11f && !healing);
        // tient ses distances : n'avance que si la cible est hors de portée
        wantMove = fightHere ? d > FightRange && (goal - me.Pos).magnitude > 0.2f : (goal - me.Pos).magnitude > 0.35f;
        if (facingFoe && !fightHere && fighterClass == FighterClass.Mage && d < FightRange && !gm.HillOpen) wantMove = false;

        wallAhead = null;
        steer = goal;
        if (!fightHere && wantMove) steer = FindPath(me.Pos, goal);
    }

    Vector2 ZoneSpot(Vector2 center)
    {
        // un point du cercle du côté où se trouve l'IA (la grande bougie occupe le milieu)
        Vector2 d = me.Pos - center;
        d = d.sqrMagnitude > 0.1f ? d.normalized : Vector2.right;
        return center + d * S.hillRadius * 0.62f;
    }

    // ---------- Joueur Déplacement ----------

    void Steer()
    {
        if (chordNext) { chordNext = false; Chord(0); return; }
        if (clock < unstickUntil) { Press(unstickTurn > 0 ? 0 : 2); Press(1); return; }
        Vector2 look = (facingFoe && !wantMove || facingFoe && FoeDist < FightRange + 1.2f) && foe.Targetable ? foe.Pos - me.Pos : steer - me.Pos;
        if (look.sqrMagnitude < 0.01f) return;
        // visée imparfaite, qui dérive lentement
        float aim = facingFoe ? (Mathf.PerlinNoise(clock * 0.9f, noise) - 0.5f) * 2f * S.aiAimError : 0f;
        float delta = Mathf.DeltaAngle(me.facing, Angle(look) + aim);
        float ad = Mathf.Abs(delta);
        if (turnDir == 0f ? ad > 8f : ad > 3f && Mathf.Sign(delta) == turnDir) turnDir = Mathf.Sign(delta);
        else turnDir = 0f;
        if (turnDir > 0f) Press(0);
        else if (turnDir < 0f) Press(2);
        bool go = wantMove && ad < 40f;
        if (go) Press(1);

        // bloquée contre un obstacle : se dégage
        if (go && me.CanMove && wallAhead == null)
        {
            stuckTimer += Time.deltaTime;
            if (stuckTimer > 0.8f)
            {
                if ((me.Pos - stuckPos).magnitude < 0.25f) { unstickUntil = clock + 0.45f; unstickTurn = Random.value < 0.5f ? 1f : -1f; gridTimer = 0f; }
                stuckPos = me.Pos;
                stuckTimer = 0f;
            }
        }
        else { stuckTimer = 0f; stuckPos = me.Pos; }
        MoverSpecial();
    }

    void Press(int i) => mover.AiPress(i);

    void MoverSpecial()
    {
        if (me.specialCd > 0f || !me.CanMove) { nextMoverSpecial = Mathf.Max(nextMoverSpecial, clock + 0.4f); return; }
        if (clock < nextMoverSpecial || !foe.Targetable) return;
        float d = FoeDist;
        bool use = me.MoverClass switch
        {
            MoverClass.Tank => sight && d > 1.2f && d < 4f && FoeAngle < 12f,
            MoverClass.Magicien => d < 1.5f || (me.HpFrac < 0.35f && d < 4f),
            _ => sight && d > S.banditDashMin + 0.2f && d < S.banditDashMax - 0.5f,
        };
        if (!use) return;
        nextMoverSpecial = clock + Random.Range(0.8f, 2.5f);
        // relâche tout une image : l'accord Gauche + Droite doit partir de boutons levés
        mover.AiRelease();
        turnDir = 0f;
        chordNext = true;
    }

    // ---------- Joueur Attaque ----------

    void Fight()
    {
        var cb = me.combat;
        if (!me.CanAct) { charging = false; defendAt = -1f; return; }
        float d = FoeDist, ang = FoeAngle;
        bool up = foe.Targetable;

        // Réflexe de défense : décidé une fois par attaque adverse, après un temps de réaction
        bool foeAttacks = up && foe.combat.Attacking && foe.combat.CurrentAttack != AttackKind.Push && foe.combat.AttackRemaining > 0.5f;
        if (foeAttacks && !foeWasAttacking && Random.value < S.aiDefend) defendAt = clock + S.aiReaction * Random.Range(0.7f, 1.2f);
        foeWasAttacking = foeAttacks;
        if (defendAt > 0f && clock >= defendAt)
        {
            defendAt = -1f;
            if (fighterClass == FighterClass.Guerrier && ang < 80f && d < 8f && !cb.Attacking) { charging = false; guardUntil = clock + 0.55f; }
            else if (fighterClass == FighterClass.Assassin && d < 2.2f && cb.utilCd <= 0f) { charging = false; Tap(4); fighterBusyUntil = clock + 0.35f; return; }
        }
        if (clock < guardUntil) { fighter.AiPress(1); return; }

        if (charging) { Charge(d, ang, up); return; }
        if (cb.Attacking || clock < fighterBusyUntil) return;

        // Mur de cire sur le chemin : le casser
        if (wallAhead != null)
        {
            Vector2 w = (Vector2)wallAhead.transform.position - me.Pos;
            if (w.magnitude < (fighterClass == FighterClass.Mage ? 5f : 1.75f) && Mathf.Abs(Mathf.DeltaAngle(me.facing, Angle(w))) < 30f) Act(5);
            return;
        }
        if (!up || !sight) return;

        bool foeOpen = foe.combat.blocking || foe.mobility == Candle.Mobility.MagCharge || foe.mobility == Candle.Mobility.BanditWindup;
        switch (fighterClass)
        {
            case FighterClass.Guerrier:
                if (foeOpen && d < 1.6f && ang < 30f && cb.pushCd <= 0f) Act(3);
                else if (cb.specialCd <= 0f && d < 3f) Special();
                else if (d < 1.6f && ang < 28f) Act(5);
                else if (d > 1.8f && d < 4f && Random.value < Time.deltaTime * 0.8f) StartCharge();
                break;
            case FighterClass.Mage:
                if (d < 2f && ang < 50f && cb.pushCd <= 0f) Act(3);
                else if (d < 1.7f && cb.utilCd <= 0f && ang < 70f) Act(4);
                else if (cb.specialCd <= 0f && ang < 5f) Special();
                else if (d > 4.5f && ang < 25f && Random.value < Time.deltaTime * 0.6f) StartCharge();
                else if (d < 12f && ang < Mathf.Max(4f, Mathf.Atan2(0.6f, d) * Mathf.Rad2Deg)) Act(5);
                break;
            default:
                bool behind = Vector2.Dot(foe.Dir, me.Pos - foe.Pos) < 0f;
                if ((behind || foeOpen) && d < 1.4f && ang < 30f && cb.pushCd <= 0f) Act(3);
                else if (cb.specialCd <= 0f && d < 1.3f && ang < 25f) Special();
                else if (d < 1.2f && ang < 30f) Act(5);
                else if (d > 2f && d < 5.5f && ang < 40f && Random.value < Time.deltaTime * 1.2f) StartCharge();
                break;
        }
    }

    void Act(int button)
    {
        Tap(button);
        fighterBusyUntil = clock + S.aiAttackPause * Random.Range(0.6f, 1.5f);
    }

    void Special()
    {
        Chord(3);
        fighterBusyUntil = clock + S.aiAttackPause * Random.Range(1f, 1.6f);
    }

    void StartCharge() { charging = true; chargeStart = clock; fighter.AiPress(2); }

    /// <summary>Maintient l'attaque, puis la relâche quand elle est chargée et que l'ennemi est à portée.</summary>
    void Charge(float d, float ang, bool up)
    {
        float held = clock - chargeStart;
        bool ready = held > me.combat.ChargeMax + 0.1f;
        bool good = up && sight && fighterClass switch
        {
            FighterClass.Guerrier => d < S.warSpinRadius + S.radius - 0.1f,
            FighterClass.Mage => ang < Mathf.Max(4f, Mathf.Atan2(0.8f, d) * Mathf.Rad2Deg),
            _ => ang < 9f && d < S.assLeapDistance,
        };
        if (ready && (good || held > me.combat.ChargeMax + 2.5f))
        {
            charging = false;
            fighterBusyUntil = clock + S.aiAttackPause * Random.Range(1f, 1.8f);
            return;
        }
        fighter.AiPress(2);
    }

    // ---------- Chemin (Dijkstra sur les tuiles) ----------

    float[] cost, dist;
    int[] prev;
    readonly List<(float d, int i)> heap = new();
    static readonly List<Collider2D> hits = new();
    readonly List<int> route = new();

    /// <summary>Coût de chaque tuile : infranchissable contre un mur ou un arbre, cher à travers un mur de cire, une scie, la pluie ou le feu.</summary>
    void RefreshGrid()
    {
        for (int y = 0; y < maze.H; y++)
        for (int x = 0; x < maze.W; x++)
        {
            Vector2 p = maze.TileCenter(x, y);
            float c = 1f;
            hits.Clear();
            Physics2D.OverlapCircle(p, S.radius + 0.02f, ContactFilter2D.noFilter, hits);
            foreach (var h in hits)
            {
                if (h.isTrigger || h.attachedRigidbody != null) continue;
                if (h.GetComponent<BreakableWall>() != null) c = Mathf.Max(c, 9f);
                else { c = -1f; break; }
            }
            if (c > 0f)
            {
                foreach (var (a, b) in maze.sawRails)
                {
                    Vector2 ab = b - a;
                    float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.01f, ab.sqrMagnitude));
                    if ((a + ab * k - p).magnitude < 0.9f) { c += 4f; break; }
                }
                if (gm.InRain(p)) c += 5f;
            }
            cost[y * maze.W + x] = c;
        }
        if (gm.mapKind == MapKind.Forest)
            foreach (var t in FindObjectsByType<ForestTree>())
            {
                if (!t.Burning) continue;
                var c = maze.TileOf(t.transform.position);
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = c.x + dx, y = c.y + dy;
                    if (x >= 0 && y >= 0 && x < maze.W && y < maze.H && cost[y * maze.W + x] > 0f) cost[y * maze.W + x] += 6f;
                }
            }
    }

    int Nearest(Vector2 p)
    {
        var t = maze.TileOf(p);
        int best = -1;
        float bestD = 99f;
        for (int dy = -2; dy <= 2; dy++)
        for (int dx = -2; dx <= 2; dx++)
        {
            int x = t.x + dx, y = t.y + dy;
            if (x < 0 || y < 0 || x >= maze.W || y >= maze.H || cost[y * maze.W + x] < 0f) continue;
            float d = (maze.TileCenter(x, y) - p).sqrMagnitude;
            if (d < bestD) { bestD = d; best = y * maze.W + x; }
        }
        return best;
    }

    /// <summary>Prochain point à viser pour aller de a à b : le plus lointain du chemin atteignable en ligne droite.</summary>
    Vector2 FindPath(Vector2 a, Vector2 b)
    {
        if ((b - a).magnitude < 6f && GameManager.ClearPath(a, b, S.radius, me, foe) && !CrossesDanger(a, b)) return b;
        int s = Nearest(a), e = Nearest(b), W = maze.W;
        if (s < 0 || e < 0 || s == e) return b;
        for (int i = 0; i < dist.Length; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
        heap.Clear();
        dist[s] = 0f;
        HeapPush(0f, s);
        while (heap.Count > 0)
        {
            var (d, i) = HeapPop();
            if (i == e) break;
            if (d > dist[i]) continue;
            int x = i % W, y = i / W;
            if (x > 0) Relax(i, i - 1);
            if (x < W - 1) Relax(i, i + 1);
            if (y > 0) Relax(i, i - W);
            if (y < maze.H - 1) Relax(i, i + W);
        }
        if (prev[e] < 0) return b;
        route.Clear();
        for (int i = e; i != s && i >= 0; i = prev[i]) route.Add(i);
        route.Reverse();

        Vector2 target = maze.TileCenter(route[0] % W, route[0] / W);
        for (int k = 0; k < Mathf.Min(route.Count, 9); k++)
        {
            Vector2 p = maze.TileCenter(route[k] % W, route[k] / W);
            if (cost[route[k]] >= 9f)
            {
                // mur de cire à franchir : s'en approcher et le frapper
                foreach (var h in Physics2D.OverlapCircleAll(p, 0.2f))
                {
                    var w = h.GetComponent<BreakableWall>();
                    if (w != null && (p - a).magnitude < 5f) { wallAhead = w; return p; }
                }
                break;
            }
            if (k > 0 && !GameManager.ClearPath(a, p, S.radius, me, foe)) break;
            target = p;
        }
        return target;
    }

    bool CrossesDanger(Vector2 a, Vector2 b)
    {
        for (float k = 0f; k <= 1f; k += 0.1f)
        {
            var t = maze.TileOf(Vector2.Lerp(a, b, k));
            if (t.x >= 0 && t.y >= 0 && t.x < maze.W && t.y < maze.H && cost[t.y * maze.W + t.x] > 3f) return true;
        }
        return false;
    }

    void Relax(int from, int to)
    {
        if (cost[to] < 0f) return;
        float d = dist[from] + cost[to];
        if (d >= dist[to]) return;
        dist[to] = d;
        prev[to] = from;
        HeapPush(d, to);
    }

    void HeapPush(float d, int i)
    {
        heap.Add((d, i));
        int c = heap.Count - 1;
        while (c > 0)
        {
            int p = (c - 1) / 2;
            if (heap[p].d <= heap[c].d) break;
            (heap[p], heap[c]) = (heap[c], heap[p]);
            c = p;
        }
    }

    (float d, int i) HeapPop()
    {
        var top = heap[0];
        int last = heap.Count - 1;
        heap[0] = heap[last];
        heap.RemoveAt(last);
        int c = 0;
        while (true)
        {
            int l = c * 2 + 1, r = l + 1, m = c;
            if (l < last && heap[l].d < heap[m].d) m = l;
            if (r < last && heap[r].d < heap[m].d) m = r;
            if (m == c) break;
            (heap[m], heap[c]) = (heap[c], heap[m]);
            c = m;
        }
        return top;
    }
}
