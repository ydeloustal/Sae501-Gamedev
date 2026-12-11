using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Carte de jeu, sur une grille de cellules de 2×2 tuiles (murs d'une tuile entre les cellules).
/// - Labyrinthe : DFS sur la moitié gauche, boucles, miroir gauche → droite, passages entre camps,
///   AUCUN cul-de-sac, deux places pour les points à capturer, murs fissurés destructibles.
/// - Forêt : arène vide entourée d'une haie, quelques arbres (inflammables) placés en miroir.
/// </summary>
public class Maze : MonoBehaviour
{
    public MapKind kind;
    public int cols, rows, W, H;
    public float ts;
    public bool[,] hOpen;   // passage entre (cx,cy) et (cx+1,cy)
    public bool[,] vOpen;   // passage entre (cx,cy) et (cx,cy+1)
    public bool[,] solid;
    bool[,] breakable;
    public readonly List<Vector2> floorTiles = new();
    public Vector2[] hillCenters;
    public readonly List<(Vector2 pos, Vector2 normal)> teleporterSpots = new();
    readonly List<(Vector2Int a, Vector2Int b)> breakableSegments = new();

    public int Half => cols / 2;
    public Vector2 WorldSize => new Vector2(W * ts, H * ts);
    public Vector2 TileCenter(float x, float y) => new Vector2((x - (W - 1) / 2f) * ts, (y - (H - 1) / 2f) * ts);
    public Vector2 CellCenter(int cx, int cy) => (TileCenter(3 * cx + 1, 3 * cy + 1) + TileCenter(3 * cx + 2, 3 * cy + 2)) * 0.5f;
    public Vector2Int TileOf(Vector2 p) => new Vector2Int(Mathf.RoundToInt(p.x / ts + (W - 1) / 2f), Mathf.RoundToInt(p.y / ts + (H - 1) / 2f));

    /// <summary>Rangées basses des deux places 2×2 (points à capturer) : une en bas, une en haut.</summary>
    /// <summary>Rangée centrale : la place de la zone (2 cellules × 3 rangées) est centrée dessus, au milieu exact de la carte.</summary>
    int MidRow => rows / 2;
    /// <summary>Rangées de la place centrale.</summary>
    int[] PlazaRows => new[] { MidRow - 1, MidRow, MidRow + 1 };

    // =====================================================================
    // Génération
    // =====================================================================

    public void Generate(CombatSettings s, System.Random rng, MapKind mapKind)
    {
        kind = mapKind;
        cols = Mathf.Max(6, s.cols);
        if (cols % 2 == 1) cols++;
        rows = Mathf.Max(5, s.rows);
        ts = s.tileSize;
        W = 3 * cols + 1;
        H = 3 * rows + 1;
        hOpen = new bool[cols - 1, rows];
        vOpen = new bool[cols, rows - 1];
        breakable = new bool[W, H];
        breakableSegments.Clear();
        teleporterSpots.Clear();

        if (kind == MapKind.Maze) GenerateMaze(s, rng);
        else
        {
            for (int x = 0; x < cols - 1; x++) for (int y = 0; y < rows; y++) hOpen[x, y] = true;
            for (int x = 0; x < cols; x++) for (int y = 0; y < rows - 1; y++) vOpen[x, y] = true;
        }

        // Tuiles
        solid = new bool[W, H];
        for (int x = 0; x < W; x++)
        for (int y = 0; y < H; y++)
            solid[x, y] = true;
        for (int cx = 0; cx < cols; cx++)
        for (int cy = 0; cy < rows; cy++)
        {
            for (int i = 1; i <= 2; i++)
            for (int j = 1; j <= 2; j++)
                solid[3 * cx + i, 3 * cy + j] = false;
            if (cx < cols - 1 && hOpen[cx, cy]) { solid[3 * cx + 3, 3 * cy + 1] = false; solid[3 * cx + 3, 3 * cy + 2] = false; }
            if (cy < rows - 1 && vOpen[cx, cy]) { solid[3 * cx + 1, 3 * cy + 3] = false; solid[3 * cx + 2, 3 * cy + 3] = false; }
        }
        // Piliers entourés de 4 passages → retirés (petites places ; toute l'arène en forêt)
        for (int i = 1; i < cols; i++)
        for (int j = 1; j < rows; j++)
            if (vOpen[i - 1, j - 1] && vOpen[i, j - 1] && hOpen[i - 1, j - 1] && hOpen[i - 1, j])
                solid[3 * i, 3 * j] = false;

        if (kind == MapKind.Maze) PickBreakableWalls(s, rng);

        // Une seule zone, au centre de la carte
        int mr = MidRow;
        hillCenters = new[] { (TileCenter(3 * Half, 3 * mr + 1) + TileCenter(3 * Half, 3 * mr + 2)) * 0.5f };

        sawRails.Clear();
        if (kind == MapKind.Maze) PlaceWallFeatures(s, rng);

        RebuildFloorList();
    }

    // ---------- Téléporteurs muraux et scies ----------

    public readonly List<(Vector2 a, Vector2 b)> sawRails = new();

    /// <summary>Face d'un mur fermé (non fissuré) d'une cellule, vue depuis l'intérieur de la cellule.</summary>
    bool Face(int cx, int cy, int dir, out Vector2 pos, out Vector2 normal)
    {
        int bx = 3 * cx, by = 3 * cy;
        Vector2Int t1, t2;
        Vector2 cc = CellCenter(cx, cy);
        switch (dir)
        {
            case 0: t1 = new Vector2Int(bx, by + 1); t2 = new Vector2Int(bx, by + 2); normal = Vector2.right;
                pos = new Vector2(TileCenter(bx, 0).x + ts * 0.5f, cc.y); break;           // mur gauche
            case 1: t1 = new Vector2Int(bx + 3, by + 1); t2 = new Vector2Int(bx + 3, by + 2); normal = Vector2.left;
                pos = new Vector2(TileCenter(bx + 3, 0).x - ts * 0.5f, cc.y); break;       // mur droit
            case 2: t1 = new Vector2Int(bx + 1, by); t2 = new Vector2Int(bx + 2, by); normal = Vector2.up;
                pos = new Vector2(cc.x, TileCenter(0, by).y + ts * 0.5f); break;           // mur bas
            default: t1 = new Vector2Int(bx + 1, by + 3); t2 = new Vector2Int(bx + 2, by + 3); normal = Vector2.down;
                pos = new Vector2(cc.x, TileCenter(0, by + 3).y - ts * 0.5f); break;       // mur haut
        }
        return solid[t1.x, t1.y] && solid[t2.x, t2.y] && !breakable[t1.x, t1.y] && !breakable[t2.x, t2.y];
    }

    /// <summary>
    /// Téléporteurs posés sur des murs générés (intérieurs comme extérieurs), chacun relié à son symétrique de l'autre camp ;
    /// scies qui font l'aller-retour d'un mur à l'autre d'une cellule-couloir. Tout est placé en miroir.
    /// </summary>
    void PlaceWallFeatures(CombatSettings s, System.Random rng)
    {
        var pr = PlazaRows;
        var used = new HashSet<Vector2Int> { new Vector2Int(1, rows / 2), new Vector2Int(0, rows / 2) };
        foreach (int r in pr) used.Add(new Vector2Int(Half - 1, r));

        bool FarFromUsed(Vector2Int c)
        {
            foreach (var u in used) if (Mathf.Abs(u.x - c.x) + Mathf.Abs(u.y - c.y) < 2) return false;
            return true;
        }

        // Téléporteurs
        var faces = new List<(Vector2Int cell, Vector2 pos, Vector2 n)>();
        for (int cx = 0; cx < Half; cx++)
        for (int cy = 0; cy < rows; cy++)
        for (int d = 0; d < 4; d++)
        {
            if (cx == Half - 1 && d == 1) continue;   // mur central : son symétrique serait l'autre face du même mur
            if (Face(cx, cy, d, out var p, out var n)) faces.Add((new Vector2Int(cx, cy), p, n));
        }
        for (int i = 0; i < s.teleporterPairs && faces.Count > 0; i++)
        {
            for (int attempt = 0; attempt < 60; attempt++)
            {
                var f = faces[rng.Next(faces.Count)];
                if (!FarFromUsed(f.cell)) continue;
                used.Add(f.cell);
                teleporterSpots.Add((f.pos, f.n));
                teleporterSpots.Add((new Vector2(-f.pos.x, f.pos.y), new Vector2(-f.n.x, f.n.y)));
                break;
            }
        }

        // Scies : cellules fermées des deux côtés opposés
        var rails = new List<(Vector2Int cell, Vector2 a, Vector2 b)>();
        for (int cx = 0; cx < Half; cx++)
        for (int cy = 0; cy < rows; cy++)
        {
            if (Face(cx, cy, 0, out var l, out _) && Face(cx, cy, 1, out var r, out _))
                rails.Add((new Vector2Int(cx, cy), l + Vector2.right * 0.3f, r + Vector2.left * 0.3f));
            if (Face(cx, cy, 2, out var dn, out _) && Face(cx, cy, 3, out var up, out _))
                rails.Add((new Vector2Int(cx, cy), dn + Vector2.up * 0.3f, up + Vector2.down * 0.3f));
        }
        for (int i = 0; i < s.trapsPerSide && rails.Count > 0; i++)
        {
            for (int attempt = 0; attempt < 60; attempt++)
            {
                var r = rails[rng.Next(rails.Count)];
                if (!FarFromUsed(r.cell)) continue;
                used.Add(r.cell);
                sawRails.Add((r.a, r.b));
                sawRails.Add((new Vector2(-r.a.x, r.a.y), new Vector2(-r.b.x, r.b.y)));
                break;
            }
        }
    }

    void GenerateMaze(CombatSettings s, System.Random rng)
    {
        int half = Half;
        // 1) DFS sur la moitié gauche
        var visited = new bool[half, rows];
        var stack = new Stack<Vector2Int>();
        var start = new Vector2Int(0, rows / 2);
        visited[start.x, start.y] = true;
        stack.Push(start);
        var options = new List<Vector2Int>(4);
        while (stack.Count > 0)
        {
            var c = stack.Peek();
            options.Clear();
            foreach (var d in Dirs)
            {
                var n = c + d;
                if (n.x >= 0 && n.x < half && n.y >= 0 && n.y < rows && !visited[n.x, n.y]) options.Add(n);
            }
            if (options.Count == 0) { stack.Pop(); continue; }
            var next = options[rng.Next(options.Count)];
            Open(c, next);
            visited[next.x, next.y] = true;
            stack.Push(next);
        }

        // 2) Boucles supplémentaires
        for (int cx = 0; cx < half - 1; cx++)
        for (int cy = 0; cy < rows; cy++)
            if (!hOpen[cx, cy] && rng.NextDouble() < s.extraPassages) hOpen[cx, cy] = true;
        for (int cx = 0; cx < half; cx++)
        for (int cy = 0; cy < rows - 1; cy++)
            if (!vOpen[cx, cy] && rng.NextDouble() < s.extraPassages) vOpen[cx, cy] = true;

        // 3) Une place 2 × 3 au centre exact de la carte pour la zone à capturer
        var pr = PlazaRows;
        vOpen[half - 1, pr[0]] = true;
        vOpen[half - 1, pr[1]] = true;

        // 4) Miroir gauche → droite
        for (int cx = 0; cx < half - 1; cx++)
        for (int cy = 0; cy < rows; cy++)
            hOpen[cols - 2 - cx, cy] = hOpen[cx, cy];
        for (int cx = 0; cx < half; cx++)
        for (int cy = 0; cy < rows - 1; cy++)
            vOpen[cols - 1 - cx, cy] = vOpen[cx, cy];

        // 5) Passages entre les camps
        for (int cy = 0; cy < rows; cy++)
        {
            bool forced = cy == 1 || cy == rows - 2 || System.Array.IndexOf(pr, cy) >= 0;
            hOpen[half - 1, cy] = forced || rng.NextDouble() < s.crossPassageChance;
        }

        // 6) Aucun cul-de-sac : toute cellule a au moins 2 sorties
        RemoveDeadEnds(rng);
    }

    static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

    bool InGrid(Vector2Int c) => c.x >= 0 && c.x < cols && c.y >= 0 && c.y < rows;
    Vector2Int Mirror(Vector2Int c) => new Vector2Int(cols - 1 - c.x, c.y);

    bool IsOpen(Vector2Int a, Vector2Int b)
    {
        if (b.x == a.x + 1) return hOpen[a.x, a.y];
        if (b.x == a.x - 1) return hOpen[b.x, b.y];
        if (b.y == a.y + 1) return vOpen[a.x, a.y];
        return vOpen[b.x, b.y];
    }

    int Degree(Vector2Int c)
    {
        int n = 0;
        foreach (var d in Dirs) { var o = c + d; if (InGrid(o) && IsOpen(c, o)) n++; }
        return n;
    }

    void RemoveDeadEnds(System.Random rng)
    {
        var options = new List<Vector2Int>(4);
        bool changed = true;
        int guard = 0;
        while (changed && guard++ < 50)
        {
            changed = false;
            for (int cx = 0; cx < Half; cx++)
            for (int cy = 0; cy < rows; cy++)
            {
                var c = new Vector2Int(cx, cy);
                if (Degree(c) >= 2) continue;
                // on ouvre de préférence vers une autre impasse
                options.Clear();
                int best = int.MaxValue;
                foreach (var d in Dirs)
                {
                    var o = c + d;
                    if (!InGrid(o) || IsOpen(c, o)) continue;
                    int deg = Degree(o);
                    if (deg < best) { best = deg; options.Clear(); }
                    if (deg == best) options.Add(o);
                }
                if (options.Count == 0) continue;
                var target = options[rng.Next(options.Count)];
                Open(c, target);
                Open(Mirror(c), Mirror(target));
                changed = true;
            }
        }
    }

    void Open(Vector2Int a, Vector2Int b)
    {
        if (b.x == a.x + 1) hOpen[a.x, a.y] = true;
        else if (b.x == a.x - 1) hOpen[b.x, b.y] = true;
        else if (b.y == a.y + 1) vOpen[a.x, a.y] = true;
        else vOpen[b.x, b.y] = true;
    }

    /// <summary>Murs intérieurs fermés (segments de 2 tuiles entre deux cellules) rendus destructibles, en miroir.</summary>
    void PickBreakableWalls(CombatSettings s, System.Random rng)
    {
        int half = Half;
        for (int cx = 0; cx < half; cx++)
        for (int cy = 0; cy < rows; cy++)
        {
            if (cx < cols - 1 && !hOpen[cx, cy] && rng.NextDouble() < s.breakableWallChance)
            {
                MarkSegment(new Vector2Int(3 * cx + 3, 3 * cy + 1), new Vector2Int(3 * cx + 3, 3 * cy + 2));
                if (cx != half - 1)   // le passage central est son propre miroir
                {
                    int mx = cols - 2 - cx;
                    MarkSegment(new Vector2Int(3 * mx + 3, 3 * cy + 1), new Vector2Int(3 * mx + 3, 3 * cy + 2));
                }
            }
            if (cy < rows - 1 && !vOpen[cx, cy] && rng.NextDouble() < s.breakableWallChance)
            {
                MarkSegment(new Vector2Int(3 * cx + 1, 3 * cy + 3), new Vector2Int(3 * cx + 2, 3 * cy + 3));
                int mx = cols - 1 - cx;
                MarkSegment(new Vector2Int(3 * mx + 1, 3 * cy + 3), new Vector2Int(3 * mx + 2, 3 * cy + 3));
            }
        }
    }

    void MarkSegment(Vector2Int a, Vector2Int b)
    {
        breakable[a.x, a.y] = breakable[b.x, b.y] = true;
        breakableSegments.Add((a, b));
    }

    void RebuildFloorList()
    {
        floorTiles.Clear();
        for (int x = 1; x < W - 1; x++)
        for (int y = 1; y < H - 1; y++)
            if (!solid[x, y]) floorTiles.Add(TileCenter(x, y));
    }

    /// <summary>Un mur fissuré a cédé : ses tuiles deviennent du sol.</summary>
    public void OpenTiles(Vector2Int a, Vector2Int b)
    {
        solid[a.x, a.y] = solid[b.x, b.y] = false;
        floorTiles.Add(TileCenter(a.x, a.y));
        floorTiles.Add(TileCenter(b.x, b.y));
    }

    // =====================================================================
    // Construction
    // =====================================================================

    public static Color WallColor(MapKind k) => k == MapKind.Maze ? new Color(0.66f, 0.60f, 0.54f) : new Color(0.20f, 0.36f, 0.18f);

    public void Build(CombatSettings s, System.Random rng)
    {
        var size = WorldSize;
        Color left = kind == MapKind.Maze ? new Color(0.40f, 0.42f, 0.54f) : new Color(0.27f, 0.42f, 0.36f);
        Color right = kind == MapKind.Maze ? new Color(0.54f, 0.40f, 0.40f) : new Color(0.40f, 0.42f, 0.27f);
        var fl = Shapes.Sprite(transform, "Floor Bleu", Shapes.Square, left, -20, true, new Vector2(-size.x / 4f, 0));
        fl.transform.localScale = new Vector3(size.x / 2f, size.y, 1);
        var fr = Shapes.Sprite(transform, "Floor Rouge", Shapes.Square, right, -20, true, new Vector2(size.x / 4f, 0));
        fr.transform.localScale = new Vector3(size.x / 2f, size.y, 1);

        // Murs fusionnés en grands rectangles (hors murs fissurés)
        Color wallColor = WallColor(kind);
        var used = new bool[W, H];
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            if (!IsMergeable(x, y, used)) continue;
            int w = 1;
            while (x + w < W && IsMergeable(x + w, y, used)) w++;
            int h = 1;
            while (y + h < H)
            {
                bool ok = true;
                for (int i = 0; i < w && ok; i++) ok = IsMergeable(x + i, y + h, used);
                if (!ok) break;
                h++;
            }
            for (int i = 0; i < w; i++)
            for (int j = 0; j < h; j++)
                used[x + i, y + j] = true;

            Vector2 center = (TileCenter(x, y) + TileCenter(x + w - 1, y + h - 1)) * 0.5f;
            var sr = Shapes.Sprite(transform, "Wall", Shapes.Square, wallColor, 0, true, center);
            sr.transform.localScale = new Vector3(w * ts, h * ts, 1);
            sr.gameObject.AddComponent<BoxCollider2D>();
            if (s.shadows) AddShadow(sr.gameObject);
        }

        foreach (var (a, b) in breakableSegments)
        {
            var go = new GameObject("BreakableWall");
            go.transform.SetParent(transform, false);
            go.AddComponent<BreakableWall>().Init(this, a, b, s.breakableWallHp, s.shadows);
        }

        if (kind == MapKind.Forest) PlantTrees(s, rng);
    }

    bool IsMergeable(int x, int y, bool[,] used) => solid[x, y] && !breakable[x, y] && !used[x, y];

    public static void AddShadow(GameObject go)
    {
        var sc = go.AddComponent<ShadowCaster2D>();
        sc.castingOption = ShadowCaster2D.ShadowCastingOptions.CastShadow;
    }

    // ---------- Forêt ----------

    public readonly List<(Vector2 pos, float r)> trees = new();

    void PlantTrees(CombatSettings s, System.Random rng)
    {
        trees.Clear();
        Vector2 size = WorldSize;
        float minX = -size.x / 2f + ts * 1.6f, maxX = -1.4f;
        float minY = -size.y / 2f + ts * 1.6f, maxY = size.y / 2f - ts * 1.6f;
        Vector2 spawn = CellCenter(1, rows / 2);
        int placed = 0;
        for (int attempt = 0; attempt < 600 && placed < s.treesPerSide; attempt++)
        {
            float r = Mathf.Lerp(s.treeRadiusMin, s.treeRadiusMax, (float)rng.NextDouble());
            var p = new Vector2(Mathf.Lerp(minX, maxX, (float)rng.NextDouble()), Mathf.Lerp(minY, maxY, (float)rng.NextDouble()));
            if ((p - spawn).magnitude < 2.4f) continue;
            bool ok = true;
            foreach (var h in hillCenters) if ((p - h).magnitude < s.hillRadius + r + 0.8f) ok = false;
            foreach (var t in trees) if ((p - t.pos).magnitude < r + t.r + 1.4f) ok = false;   // couloirs d'au moins ~1,4 u
            if (!ok) continue;
            trees.Add((p, r));
            trees.Add((new Vector2(-p.x, p.y), r));
            placed++;
        }
        foreach (var (p, r) in trees)
        {
            var go = new GameObject("Tree");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = p;
            go.AddComponent<Tree>().Init(r);
        }
    }

    // ---------- Emplacements libres (bougies de décor, pièges) ----------

    /// <summary>Points du camp gauche libres de tout obstacle et loin des zones réservées.</summary>
    public bool IsFreeSpot(Vector2 p, float clearance, List<Vector2> reserved, float reservedDist)
    {
        if (p.x > -0.8f) return false;
        if (GameManager.WallAt(p, clearance)) return false;
        foreach (var h in hillCenters) if ((p - h).magnitude < 3.2f) return false;
        foreach (var r in reserved) if ((p - r).magnitude < reservedDist) return false;
        return true;
    }

    /// <summary>Coin de cellule contre deux murs (labyrinthe) : joli emplacement pour une bougie de décor.</summary>
    public bool CornerSpot(System.Random rng, out Vector2 p)
    {
        int cx = rng.Next(0, Half), cy = rng.Next(0, rows);
        int ix = rng.Next(0, 2), iy = rng.Next(0, 2);
        int tx = 3 * cx + 1 + ix, ty = 3 * cy + 1 + iy;
        int wx = ix == 0 ? tx - 1 : tx + 1, wy = iy == 0 ? ty - 1 : ty + 1;
        p = TileCenter(tx, ty) + new Vector2(ix == 0 ? -0.3f : 0.3f, iy == 0 ? -0.3f : 0.3f);
        return solid[wx, ty] && solid[tx, wy];
    }
}
