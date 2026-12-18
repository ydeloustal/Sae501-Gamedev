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
        // Au moins deux entrées par camp (haut et bas de la place) : on revient sans cesse vers la zone
        // après chaque réapparition, elle ne doit pas se verrouiller en tenant un seul couloir
        hOpen[half - 2, pr[0]] = true;
        hOpen[half - 2, pr[2]] = true;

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
        if (kind != MapKind.Maze) return;
        breakableCores.Remove(a);
        ConceptLighting.RefreshAO(this, a, b);
        BakedWalls.RefreshNear((TileCenter(a.x, a.y) + TileCenter(b.x, b.y)) * 0.5f);
        WallGlow.RefreshNear((TileCenter(a.x, a.y) + TileCenter(b.x, b.y)) * 0.5f, 6f);
    }

    // =====================================================================
    // Construction
    // =====================================================================

    public void Build(CombatSettings s, System.Random rng)
    {
        string F = MapArt.Folder(kind);
        BuildExterior(F);
        BuildFloor(F);

        // Murs : collision et ombres sur de grands rectangles fusionnés (invisibles),
        // rendu tuile par tuile (labyrinthe) ou lisière répétée (forêt)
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
            var sr = Shapes.Sprite(transform, "Wall", Shapes.Square, Color.clear, 0, true, center);
            sr.transform.localScale = new Vector3(w * ts, h * ts, 1);
            sr.gameObject.AddComponent<BoxCollider2D>();
            if (kind == MapKind.Forest) AddShadow(sr.gameObject);
            if (kind == MapKind.Forest)
                MapArt.Tiled(transform, "Hedge", F + "exterieur_lisiere", 1, center, new Vector2(w * ts, h * ts));
        }
        if (kind == MapKind.Maze) { BuildWallTiles(F); BuildWallOverlay(rng); BuildWallCores(); }

        foreach (var (a, b) in breakableSegments)
        {
            var go = new GameObject("BreakableWall");
            go.transform.SetParent(transform, false);
            go.AddComponent<BreakableWall>().Init(this, a, b, s.breakableWallHp);
        }

        if (kind == MapKind.Forest) PlantTrees(s, rng);
        ScatterDecor(F, rng);
    }

    // ---------- Habillage (textures V2) ----------

    /// <summary>Fond autour de la carte : feuillage sombre (labyrinthe : teinte de camp atténuée ; forêt : lisière neutre).</summary>
    void BuildExterior(string F)
    {
        var size = WorldSize + new Vector2(40f, 30f);
        if (kind == MapKind.Maze)
        {
            MapArt.Tiled(transform, "Exterieur Bleu", F + "exterieur_feuillage_bleu", -30, new Vector2(-size.x / 4f, 0), new Vector2(size.x / 2f, size.y));
            MapArt.Tiled(transform, "Exterieur Rouge", F + "exterieur_feuillage_rouge", -30, new Vector2(size.x / 4f, 0), new Vector2(size.x / 2f, size.y));
        }
        else MapArt.Tiled(transform, "Exterieur", F + "exterieur_lisiere", -30, Vector2.zero, size);
    }

    /// <summary>
    /// Sol en blocs de 64 px d'art (4 tuiles), alignés sur l'axe central : le bloc du milieu porte le liseré d'or,
    /// les blocs du bord sont découpés à la taille exacte de la carte. Variantes tirées en miroir gauche/droite.
    /// </summary>
    void BuildFloor(string F)
    {
        float B = 64f * MapArt.Px;
        Vector2 half = WorldSize * 0.5f;
        int nx = Mathf.CeilToInt((half.x - B / 2f) / B), ny = Mathf.CeilToInt(half.y / B);
        for (int i = -nx; i <= nx; i++)
        for (int j = -ny; j < ny; j++)
        {
            float x0 = -B / 2f + i * B, y0 = j * B;
            float cx0 = Mathf.Max(x0, -half.x), cx1 = Mathf.Min(x0 + B, half.x), cy0 = Mathf.Max(y0, -half.y), cy1 = Mathf.Min(y0 + B, half.y);
            if (cx1 <= cx0 || cy1 <= cy0) continue;
            float v = Hash(Mathf.Abs(i), j);
            string tex;
            if (kind == MapKind.Maze)
                tex = i == 0 ? "sol_transition_lisere_or" : i < 0 ? (v < 0.3f ? "sol_dalles_mousse_bleu" : "sol_dalles_bleu") : (v < 0.3f ? "sol_dalles_braise_rouge" : "sol_dalles_rouge");
            else
                tex = i == 0 ? "sol_lisere_or" : Mathf.Abs(i) == 1 && v < 0.5f ? "sol_dalles_enfouies" : "sol_sous_bois";
            // partie visible du bloc, en pixels de texture (origine en bas à gauche)
            var part = new RectInt(Mathf.RoundToInt((cx0 - x0) / MapArt.Px), Mathf.RoundToInt((cy0 - y0) / MapArt.Px),
                                   Mathf.RoundToInt((cx1 - cx0) / MapArt.Px), Mathf.RoundToInt((cy1 - cy0) / MapArt.Px));
            var sp = MapArt.Get(F + tex, part, Vector2.zero);
            if (sp == null) continue;
            MapArt.AddGlow(MapArt.Banded(Shapes.Sprite(transform, "Floor", sp, Color.white, -20, true, new Vector2(cx0, cy0))), 0.35f);   // braises dans les joints
        }
    }

    static float Hash(int a, int b)
    {
        unchecked
        {
            int h = a * 374761393 + b * 668265263 + 1274126177;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0x7fffffff) / (float)int.MaxValue;
        }
    }

    bool WallTile(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && solid[x, y] && !breakable[x, y];

    /// <summary>
    /// Murs du labyrinthe tuile par tuile : module choisi selon les voisins (bloc isolé, embout, droit, angle, T, croisement),
    /// retourné ou pivoté au besoin. Pierre « bleue » à gauche, « rouge » à droite (teintes atténuées en V2).
    /// </summary>
    void BuildWallTiles(string F)
    {
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            if (!WallTile(x, y)) continue;
            int m = (WallTile(x, y + 1) ? 1 : 0) | (WallTile(x + 1, y) ? 2 : 0) | (WallTile(x, y - 1) ? 4 : 0) | (WallTile(x - 1, y) ? 8 : 0);
            string shape; bool fx = false, fy = false; float rot = 0f;
            switch (m)
            {
                case 0: shape = "bloc_isole"; break;
                case 2: shape = "embout_gauche"; break;
                case 8: shape = "embout_gauche"; fx = true; break;
                case 1: shape = "embout_gauche"; rot = 90f; break;
                case 4: shape = "embout_gauche"; rot = -90f; break;
                case 10: shape = "horizontal"; break;
                case 5: shape = "vertical"; break;
                case 6: shape = "angle_bas_droite"; break;
                case 12: shape = "angle_bas_droite"; fx = true; break;
                case 3: shape = "angle_bas_droite"; fy = true; break;
                case 9: shape = "angle_bas_droite"; fx = fy = true; break;
                case 14: shape = "jonction_t_bas"; break;
                case 11: shape = "jonction_t_bas"; fy = true; break;
                case 7: shape = "jonction_t_bas"; rot = 90f; break;
                case 13: shape = "jonction_t_bas"; rot = -90f; break;
                default: shape = "croisement"; break;
            }
            Vector2 p = TileCenter(x, y);
            string side = p.x < -0.01f ? "bleu" : p.x > 0.01f ? "rouge" : (y % 2 == 0 ? "bleu" : "rouge");
            // copie retournée de la texture (et de sa carte de normales) plutôt que flipX/flipY, que l'éclairage 2D ignore pour les normales
            var sp = MapArt.Get($"{F}mur_pierre_{side}_{shape}", null, new Vector2(0.5f, 0.5f), fx, fy);
            if (sp == null) continue;
            var sr = MapArt.Banded(Shapes.Sprite(transform, "WallTile", sp, Color.white, 0, true, p));
            sr.transform.localRotation = Quaternion.Euler(0, 0, rot);
        }
    }

    /// <summary>
    /// Végétation au pied des murs, en miroir, hors de la zone et des départs. Labyrinthe (concept : ~120 touffes) :
    /// fougères bleu-vert / ronces rouges collées aux murs, champignons / braises dont une partie éclaire faiblement (0,12, rayon 26 px).
    /// </summary>
    void ScatterDecor(string F, System.Random rng)
    {
        bool mz = kind == MapKind.Maze;
        string[] left = mz ? new[] { "decor_fougere_bleu", "decor_champignons_bleu" } : new[] { "decor_fougere", "decor_champignons" };
        string[] right = mz ? new[] { "decor_ronces_rouge", "decor_braises_rouge" } : left;
        int wanted = mz ? 30 : 10;
        float spacing = mz ? 1.3f : 2.5f;
        Vector2 spawn = CellCenter(1, rows / 2);
        var spots = new List<(Vector2 p, int v)>();
        for (int attempt = 0; attempt < 1500 && spots.Count < wanted; attempt++)
        {
            Vector2 p = floorTiles[rng.Next(floorTiles.Count)];
            if (p.x > -1.5f) continue;
            var t = TileOf(p);
            // collée au mur voisin (le concept les pose à moins de 5 px d'art d'un mur)
            var dirs = new List<Vector2Int>();
            foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                if (solid[t.x + d.x, t.y + d.y]) dirs.Add(d);
            if (mz && dirs.Count == 0) continue;
            if ((p - spawn).magnitude < 2f) continue;
            if (dirs.Count > 0)
            {
                var d = dirs[rng.Next(dirs.Count)];
                p += (Vector2)d * ts * 0.32f + new Vector2(d.y, d.x) * ((float)rng.NextDouble() - 0.5f) * ts * 0.8f;
            }
            else p += new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.4f;
            bool ok = true;
            foreach (var h in hillCenters) if ((p - h).magnitude < 3.2f) ok = false;
            foreach (var q in spots) if ((p - q.p).magnitude < spacing) ok = false;
            if (!mz)
                foreach (var tr in trees) if ((p - tr.pos).magnitude < tr.r + 0.4f) ok = false;
            if (!ok) continue;
            spots.Add((p, rng.NextDouble() < 0.7 ? 0 : 1));
        }
        foreach (var (p, v) in spots)
        {
            float size = v == 0 ? 1.1f : 0.6f;
            bool lamp = mz && v == 1 && rng.NextDouble() < 0.55;
            foreach (var (q, warm) in new[] { (p, false), (new Vector2(-p.x, p.y), true) })
            {
                var sr = MapArt.Place(transform, "Decor", F + (warm ? right[v] : left[v]), -15, q, size);
                if (lamp)
                    ConceptLighting.Setup(sr.gameObject.AddComponent<UnityEngine.Rendering.Universal.Light2D>(),
                        ConceptLighting.Hex(warm ? "#ff4b00" : "#58d8ff"), 0.12f, 26f / ConceptLighting.Spread, 9f, false);   // lueur collée au mur : trop courte pour le traverser, pas d'ombre à calculer
            }
        }
    }

    // ---------- Lierre et taches sur les murs (concept) ----------

    static float Hash01(int x, int y, int s)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + s * 2147483647);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffffff) / 16777216f;
        }
    }

    static float ValueNoise(float x, float y, int s)
    {
        int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
        float u = x - i, v = y - j;
        u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
        return Mathf.Lerp(Mathf.Lerp(Hash01(i, j, s), Hash01(i + 1, j, s), u), Mathf.Lerp(Hash01(i, j + 1, s), Hash01(i + 1, j + 1, s), u), v);
    }

    static float Fbm(float x, float y, int s) => ValueNoise(x, y, s) * 0.5f + ValueNoise(x * 2f, y * 2f, s + 1) * 0.3f + ValueNoise(x * 4f, y * 4f, s + 2) * 0.2f;

    static Color32 Lin(string hex, float k)
    {
        ColorUtility.TryParseHtmlString(hex, out var c);
        var l = c.linear * k;
        var g = new Color(l.r, l.g, l.b).gamma;
        return new Color32((byte)(Mathf.Clamp01(g.r) * 255f), (byte)(Mathf.Clamp01(g.g) * 255f), (byte)(Mathf.Clamp01(g.b) * 255f), 255);
    }

    /// <summary>
    /// Couche posée sur les murs, pixel d'art par pixel d'art, avec la règle du concept :
    /// côté bleu, lierre (bruit > 0,62) #4a8a76 / #2a564f ; côté rouge, taches (bruit > 0,63) #5b3a3c. Murs fissurés non couverts.
    /// </summary>
    void BuildWallOverlay(System.Random rng)
    {
        int w = W * 16, h = H * 16, seed = rng.Next(1000);
        var px = new Color32[w * h];
        int mid = w / 2, n = 0;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int tx = x / 16, ty = y / 16;
            if (!solid[tx, ty] || breakable[tx, ty]) continue;
            // côté du pixel (mélange bruité près de l'axe, comme le concept), en miroir pour l'équité
            int mx = x < mid ? x : w - 1 - x;
            float tcold = Mathf.Clamp01((float)(mid - x) / 26f + 0.5f + (Fbm(mx / 9f, y / 9f, seed + 40) - 0.5f) * 1.6f * (Mathf.Abs(x - mid) < 30 ? 1f : 0f));
            bool cold = tcold > 0.5f;
            float ivy = Fbm(mx / 10f, y / 10f, seed + 130), g2 = Hash01(mx >> 1, y >> 1, seed + 10);
            if (g2 >= 0.9f) continue;
            if (cold && ivy > 0.62f) { px[y * w + x] = g2 > 0.5f ? Lin("#4a8a76", 0.85f) : Lin("#2a564f", 0.85f); n++; }
            else if (!cold && ivy > 0.63f) { px[y * w + x] = Lin("#5b3a3c", 0.85f + g2 * 0.3f); n++; }
        }
        if (n == 0) return;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "WallOverlay", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.zero, 16f / ts, 0, SpriteMeshType.FullRect);
        Vector2 origin = TileCenter(0, 0) - Vector2.one * ts * 0.5f;
        MapArt.Banded(Shapes.Sprite(transform, "WallOverlay", sp, Color.white, 1, true, origin));
    }

    /// <summary>
    /// Ombres des murs du labyrinthe : une barre fine dans l'axe de chaque alignement de tuiles, en continu d'un croisement à l'autre.
    /// La lumière éclaire la moitié du mur tournée vers elle et s'arrête à l'axe : rien ne passe de l'autre côté, sans coupure nette
    /// sur le dessus des murs (ce que donnaient les grands rectangles, éclairés ou non d'un bloc).
    /// </summary>
    void BuildWallCores()
    {
        for (int axis = 0; axis < 2; axis++)
        {
            int n = axis == 0 ? W : H, rowsN = axis == 0 ? H : W;
            bool Wall(int i, int r) => axis == 0 ? WallTile(i, r) : WallTile(r, i);
            bool Solid(int i, int r) => i >= 0 && i < n && (axis == 0 ? solid[i, r] : solid[r, i]);
            for (int r = 0; r < rowsN; r++)
            for (int i = 0; i < n; i++)
            {
                if (!Wall(i, r)) continue;
                int e = i;
                while (Wall(e + 1, r)) e++;
                bool before = Solid(i - 1, r), after = Solid(e + 1, r);   // mur destructible au bout : la barre va jusqu'à lui
                bool side = r > 0 && Wall(i, r - 1) || r < rowsN - 1 && Wall(i, r + 1);
                if (e > i || before || after || !side)
                {
                    float a = i - (before ? 0.5f : CoreHalf), b = e + (after ? 0.5f : CoreHalf);
                    Vector2 c = axis == 0 ? TileCenter((a + b) * 0.5f, r) : TileCenter(r, (a + b) * 0.5f);
                    float len = (b - a) * ts, th = CoreHalf * 2f * ts;
                    var size = axis == 0 ? new Vector2(len, th) : new Vector2(th, len);
                    wallCores.Add(new Rect(c - size * 0.5f, size));
                    AddCore(transform, c, size);
                }
                i = e;
            }
        }
    }

    public const float CoreHalf = 0.12f;
    readonly List<Rect> wallCores = new();
    readonly Dictionary<Vector2Int, Rect> breakableCores = new();

    /// <summary>Axes de tous les murs encore debout (ce qui arrête la lumière).</summary>
    public List<Rect> WallCores
    {
        get
        {
            var l = new List<Rect>(wallCores);
            l.AddRange(breakableCores.Values);
            return l;
        }
    }

    public void RegisterBreakableCore(Vector2Int tile, Vector2 center, Vector2 size) => breakableCores[tile] = new Rect(center - size * 0.5f, size);


    public static void AddCore(Transform parent, Vector2 localPos, Vector2 size)
    {
        var sr = Shapes.Sprite(parent, "WallCore", Shapes.Square, Color.clear, 0, true, localPos);
        sr.transform.localScale = new Vector3(size.x, size.y, 1f);
        AddShadow(sr.gameObject, true);
    }

    bool IsMergeable(int x, int y, bool[,] used) => solid[x, y] && !breakable[x, y] && !used[x, y];

    public static void AddShadow(GameObject go, bool self = false)
    {
        var sc = go.AddComponent<ShadowCaster2D>();
        sc.castingOption = self ? ShadowCaster2D.ShadowCastingOptions.CastAndSelfShadow : ShadowCaster2D.ShadowCastingOptions.CastShadow;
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
            go.AddComponent<ForestTree>().Init(r);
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

    /// <summary>Emplacements de torche du camp gauche : sol contre un ou deux murs de pierre (pas un mur destructible : la torche resterait en l'air).</summary>
    public IEnumerable<Vector2> WallSpots()
    {
        for (int x = 1; x <= W / 2; x++)
        for (int y = 1; y < H - 1; y++)
        {
            if (solid[x, y]) continue;
            int dx = WallTile(x - 1, y) ? -1 : WallTile(x + 1, y) ? 1 : 0, dy = WallTile(x, y - 1) ? -1 : WallTile(x, y + 1) ? 1 : 0;
            if (dx == 0 && dy == 0) continue;
            yield return TileCenter(x, y) + new Vector2(dx, dy) * 0.3f;
        }
    }

    /// <summary>Y a-t-il un mur (encore debout) à cette position ?</summary>
    public bool SolidAt(Vector2 p)
    {
        var t = TileOf(p);
        return t.x >= 0 && t.y >= 0 && t.x < W && t.y < H && solid[t.x, t.y];
    }
}
