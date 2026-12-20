using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Tools > Dark Delvers > Fill Level Gaps.
// Fills solid ground that was only outlined, in PlatformTilemap:
//  1. Closed pockets: empty cells no scene object (player, checkpoints, springs...) can reach by flood fill.
//  2. Under floors: straight down from the bottom of each floor, up to FloorDepth cells. A floor is ground whose top is
//     closer to the route (objects, spikes, semi-solids) than its underside is, so ceilings are not filled.
//     It stops LowerClearance cells above anything on a lower route, and never fills within RouteClearance of an object.
//     Thin slits are then closed, and one or two cell wide teeth and floating pieces are removed.
//  3. Above ceilings: the same rule with the level turned upside down. Small niches and fill that only stands on top
//     of a lone rock are left open.
// Hazard and semi-solid cells are never filled and count as open space, so pits stay pits.
// Only PlatformTilemap is written, so routes stay the same.
// Preview first (cyan boxes in the Scene view), then Apply (one Undo step). The scene must be saved afterwards,
// because ChunkManager reads the tiles from the saved scene on Start.
public static class FillLevelGaps
{
    static readonly List<Vector3> previewCells = new List<Vector3>();
    static Vector3 previewSize = Vector3.one;

    [MenuItem("Tools/Dark Delvers/Fill Level Gaps/Preview")]
    static void Preview()
    {
        Tilemap platform = Find("PlatformTilemap");
        if (platform == null) return;
        List<Vector3Int> cells = Compute(platform, out int seeds);
        previewCells.Clear();
        foreach (Vector3Int c in cells) previewCells.Add(platform.GetCellCenterWorld(c));
        previewSize = platform.layoutGrid.cellSize;
        SceneView.duringSceneGui -= Draw;
        SceneView.duringSceneGui += Draw;
        SceneView.RepaintAll();
        Debug.Log($"[FillLevelGaps] Preview: {cells.Count} cells would be filled ({pockets} in closed pockets, {cells.Count - pockets - ceilings} under floors, {ceilings} above ceilings) ({seeds} seed objects). Use Clear Preview to hide.");
    }

    [MenuItem("Tools/Dark Delvers/Fill Level Gaps/Clear Preview")]
    static void ClearPreview()
    {
        previewCells.Clear();
        SceneView.duringSceneGui -= Draw;
        SceneView.RepaintAll();
    }

    [MenuItem("Tools/Dark Delvers/Fill Level Gaps/Apply")]
    static void Apply()
    {
        Tilemap platform = Find("PlatformTilemap");
        if (platform == null) return;
        TileBase tile = MostUsedTile(platform);
        if (tile == null) { Debug.LogError("[FillLevelGaps] PlatformTilemap has no tiles to copy."); return; }

        List<Vector3Int> cells = Compute(platform, out int seeds);
        Undo.RegisterCompleteObjectUndo(platform, "Fill Level Gaps");
        foreach (Vector3Int c in cells) platform.SetTile(c, tile);

        // The new tiles must reach the collider before it is rebuilt: the wireframe draws the collider paths saved in the scene
        TilemapCollider2D tiles = platform.GetComponent<TilemapCollider2D>();
        if (tiles != null) tiles.ProcessTilemapChanges();
        CompositeCollider2D composite = platform.GetComponent<CompositeCollider2D>();
        if (composite != null) composite.GenerateGeometry();
        EditorSceneManager.MarkSceneDirty(platform.gameObject.scene);
        ClearPreview();
        Debug.Log($"[FillLevelGaps] Filled {cells.Count} cells ({pockets} pockets, {cells.Count - pockets - ceilings} under floors, {ceilings} above ceilings) with '{tile.name}' ({seeds} seed objects). Save the scene to keep it; Ctrl+Z undoes.");
    }

    // Under-floor pass tuning (in PlatformTilemap cells).
    const int FloorDepth = 8;       // how far below a floor's underside the ground is filled
    const int LowerClearance = 4;   // headroom kept above lower floors, spikes, semi-solids and objects
    const int RouteClearance = 16;  // air this close to an object (walking through air) is never filled
    const int SideMargin = 10;      // how much closer to the route a floor's top must be than its underside
    const int LowerRouteRange = 30; // ground whose top is this close to the route counts as a lower floor
    const int MaxSlit = 3;          // gaps up to this wide between filled ground are closed
    const int MinCeiling = 20;      // smaller pieces above ceilings are niches next to a route: left open
    const int Far = 1000000;

    static List<Vector3Int> Compute(Tilemap platform, out int seedCount)
    {
        platform.CompressBounds();
        BoundsInt b = platform.cellBounds;
        b.yMin -= FloorDepth + LowerClearance + 1; // room for ground under the level's lowest floor
        b.yMax += FloorDepth + LowerClearance + 1; // and above its highest ceiling
        int w = b.size.x, h = b.size.y;
        Tilemap half = Find("HalfPlatformTilemap", false);
        List<Tilemap> others = new List<Tilemap>();
        foreach (string n in new[] { "HazardTilemap", "SemiSolidTilemap", "HalfHazardTilemap", "HalfSemiSolidTilemap" })
        {
            Tilemap m = Find(n, false);
            if (m != null) others.Add(m);
        }

        bool[,] solid = new bool[w, h];
        bool[,] other = new bool[w, h];  // hazard or semi-solid tile: open space, never filled
        bool[,] hazard = new bool[w, h];
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                Vector3Int cell = new Vector3Int(b.xMin + x, b.yMin + y, 0);
                Vector3 center = platform.GetCellCenterWorld(cell);
                solid[x, y] = platform.HasTile(cell) || AnyTileIn(half, center, platform.layoutGrid.cellSize);
                foreach (Tilemap m in others)
                    if (AnyTileIn(m, center, platform.layoutGrid.cellSize)) 
                    {
                        other[x, y] = true;
                        if (m.name.Contains("Hazard")) hazard[x, y] = true;
                    }
            }

        // Object seeds: every scene object that is not a tilemap or grid itself (placed prefabs live under Grid/ExtraTilemap).
        List<Vector2Int> objectSeeds = new List<Vector2Int>();
        foreach (Transform t in Object.FindObjectsOfType<Transform>())
        {
            if (t.GetComponent<Tilemap>() != null || t.GetComponent<Grid>() != null) continue;
            if (t.GetComponent<Collider2D>() == null && t.GetComponent<SpriteRenderer>() == null) continue;
            Vector3Int c = platform.WorldToCell(t.position);
            int x = c.x - b.xMin, y = c.y - b.yMin;
            if (x < 0 || y < 0 || x >= w || y >= h || solid[x, y]) continue;
            objectSeeds.Add(new Vector2Int(x, y));
        }
        seedCount = objectSeeds.Count;

        // Pass 1: closed pockets. Air no object can reach is inside a closed block.
        int[,] reach = Flood(solid, null, w, h, objectSeeds);

        bool[,] pocket = new bool[w, h];
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
                pocket[x, y] = !solid[x, y] && !other[x, y] && reach[x, y] < 0;

        // Pass 2: ground under floors.
        bool[,] fill = UnderFloors(solid, hazard, other, pocket, w, h, objectSeeds);

        // Pass 3: ground above ceilings, on the level turned upside down.
        bool[,] ground = new bool[w, h];
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
                ground[x, y] = solid[x, y] || fill[x, y];
        List<Vector2Int> flippedSeeds = new List<Vector2Int>();
        foreach (Vector2Int s in objectSeeds) flippedSeeds.Add(new Vector2Int(s.x, h - 1 - s.y));
        bool[,] above = Flip(UnderFloors(Flip(ground, w, h), Flip(hazard, w, h), Flip(other, w, h), Flip(pocket, w, h), w, h, flippedSeeds), w, h);
        DropLooseCeilings(above, ground, w, h);

        List<Vector3Int> result = new List<Vector3Int>();
        pockets = ceilings = 0;
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                if (!pocket[x, y] && !fill[x, y] && !above[x, y]) continue;
                if (pocket[x, y]) pockets++;
                else if (!fill[x, y]) ceilings++;
                result.Add(new Vector3Int(b.xMin + x, b.yMin + y, 0));
            }
        return result;
    }

    static int pockets, ceilings;

    static bool[,] Flip(bool[,] cells, int w, int h)
    {
        bool[,] flipped = new bool[w, h];
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
                flipped[x, h - 1 - y] = cells[x, y];
        return flipped;
    }

    // Leave out pieces that are tiny, or that touch no ground on their left or right (a tower on top of a lone rock)
    static void DropLooseCeilings(bool[,] above, bool[,] ground, int w, int h)
    {
        bool[,] seen = new bool[w, h];
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                if (!above[x, y] || seen[x, y]) continue;
                List<Vector2Int> piece = new List<Vector2Int> { new Vector2Int(x, y) };
                seen[x, y] = true;
                bool held = false;
                for (int i = 0; i < piece.Count; i++)
                    foreach (Vector2Int dir in dirs)
                    {
                        int nx = piece[i].x + dir.x, ny = piece[i].y + dir.y;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        if (dir.x != 0 && ground[nx, ny]) held = true;
                        if (!above[nx, ny] || seen[nx, ny]) continue;
                        seen[nx, ny] = true;
                        piece.Add(new Vector2Int(nx, ny));
                    }
                if (held && piece.Count >= MinCeiling) continue;
                foreach (Vector2Int c in piece) above[c.x, c.y] = false;
            }
    }

    static readonly Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

    static bool[,] UnderFloors(bool[,] solid, bool[,] hazard, bool[,] other, bool[,] pocket, int w, int h, List<Vector2Int> objectSeeds)
    {
        bool In(int x, int y) => x >= 0 && y >= 0 && x < w && y < h;
        bool Solid(int x, int y) => In(x, y) && solid[x, y];

        // Route distance: from objects, the open side of spikes, and semi-solids that touch ground.
        // Spikes block it, and spikes that touch no ground (the kill lines under pits) are not part of the route.
        List<Vector2Int> routeSeeds = new List<Vector2Int>(objectSeeds);
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                if (!other[x, y] || solid[x, y]) continue; // half spike, half ground counts as ground
                foreach (Vector2Int dir in dirs)
                {
                    if (!Solid(x + dir.x, y + dir.y)) continue;
                    if (!hazard[x, y]) routeSeeds.Add(new Vector2Int(x, y));
                    else if (In(x - dir.x, y - dir.y)) routeSeeds.Add(new Vector2Int(x - dir.x, y - dir.y));
                }
            }
        int[,] route = Flood(solid, hazard, w, h, routeSeeds);
        int[,] toObject = Flood(solid, hazard, w, h, objectSeeds);
        int Route(int x, int y) => In(x, y) && route[x, y] >= 0 ? route[x, y] : Far;
        bool NearObject(int x, int y) => toObject[x, y] >= 0 && toObject[x, y] <= RouteClearance;
        bool[,] isObject = new bool[w, h];
        foreach (Vector2Int s in objectSeeds) isObject[s.x, s.y] = true;

        bool[,] fill = new bool[w, h];
        bool Ground(int x, int y) => In(x, y) && (solid[x, y] || pocket[x, y] || fill[x, y]);

        for (int x = 0; x < w; x++)
            for (int y = 1; y < h; y++)
            {
                // (x, y) is the bottom tile of some ground with open air under it
                if (!solid[x, y] || solid[x, y - 1] || other[x, y - 1] || pocket[x, y - 1] || NearObject(x, y - 1)) continue;
                int top = y;
                while (In(x, top) && (solid[x, top] || hazard[x, top])) top++;
                if (!In(x, top)) continue;
                if (top - y > FloorDepth) continue;       // thick enough already (also makes the tool safe to run twice)
                int under = Route(x, y - 1);
                if (Route(x, top) + SideMargin > under) continue; // a ceiling, or a platform with route on both sides

                int lowest = y - FloorDepth;
                int limit = y - FloorDepth - LowerClearance - 1;
                int below = y - 1;
                while (below >= 0 && below >= limit && !solid[x, below] && !other[x, below] && !isObject[x, below]) below--;
                if (below >= 0 && below >= limit)
                {
                    int above = Route(x, below + 1);
                    bool lowerRoute = other[x, below] || isObject[x, below] || (above < under && above < LowerRouteRange);
                    lowest = Mathf.Max(lowest, below + 1 + (lowerRoute ? LowerClearance : 0));
                }
                for (int yy = y - 1; yy >= Mathf.Max(lowest, 0); yy--)
                    if (!NearObject(x, yy)) fill[x, yy] = true;
            }

        // Close thin slits, from the top down so each row can hang from the one above
        for (int y = h - 2; y >= 0; y--)
        {
            int last = -1;
            for (int x = 0; x < w; x++)
            {
                if (!Ground(x, y)) continue;
                int from = last + 1, width = x - from;
                bool close = last >= 0 && width > 0 && width <= MaxSlit
                    && (fill[last, y] || fill[x, y] || pocket[from, y + 1] || fill[from, y + 1]);
                for (int i = from; close && i < x; i++)
                    if (other[i, y] || NearObject(i, y) || !Ground(i, y + 1)) close = false;
                for (int i = from; close && i < x; i++) fill[i, y] = true;
                last = x;
            }
        }

        // Remove teeth: one or two cells wide with air beside them
        List<Vector2Int> teeth = new List<Vector2Int>();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!fill[x, y]) continue;
                int from = x;
                while (x + 1 < w && fill[x + 1, y]) x++;
                bool leftHeld = Ground(from - 1, y) || (In(from - 1, y) && other[from - 1, y]);
                bool rightHeld = Ground(x + 1, y) || (In(x + 1, y) && other[x + 1, y]);
                if (x - from < 2 && !(leftHeld && rightHeld))
                    for (int i = from; i <= x; i++) teeth.Add(new Vector2Int(i, y));
            }
        foreach (Vector2Int s in teeth) fill[s.x, s.y] = false;

        // Every filled cell must hang from ground, so nothing floats
        for (int y = h - 1; y >= 0; y--)
            for (int x = 0; x < w; x++)
                if (fill[x, y] && !Ground(x, y + 1)) fill[x, y] = false;
        return fill;
    }

    // Breadth-first walking distance through non-solid cells (and around walls, if given). -1 = not reached.
    static int[,] Flood(bool[,] solid, bool[,] walls, int w, int h, List<Vector2Int> seeds)
    {
        int[,] d = new int[w, h];
        for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) d[x, y] = -1;
        bool Blocked(int x, int y) => solid[x, y] || (walls != null && walls[x, y]);
        Queue<Vector2Int> q = new Queue<Vector2Int>();
        foreach (Vector2Int s in seeds) if (d[s.x, s.y] < 0 && !Blocked(s.x, s.y)) { d[s.x, s.y] = 0; q.Enqueue(s); }
        while (q.Count > 0)
        {
            Vector2Int p = q.Dequeue();
            foreach (Vector2Int dir in dirs)
            {
                int nx = p.x + dir.x, ny = p.y + dir.y;
                if (nx < 0 || ny < 0 || nx >= w || ny >= h || Blocked(nx, ny) || d[nx, ny] >= 0) continue;
                d[nx, ny] = d[p.x, p.y] + 1;
                q.Enqueue(new Vector2Int(nx, ny));
            }
        }
        return d;
    }

    // Any tile of map inside the 1-unit cell centered at center (handles the 0.5-unit Half tilemaps).
    static bool AnyTileIn(Tilemap map, Vector3 center, Vector3 size)
    {
        if (map == null) return false;
        Vector3 q = size * 0.25f;
        return map.HasTile(map.WorldToCell(center + new Vector3(-q.x, -q.y)))
            || map.HasTile(map.WorldToCell(center + new Vector3(q.x, -q.y)))
            || map.HasTile(map.WorldToCell(center + new Vector3(-q.x, q.y)))
            || map.HasTile(map.WorldToCell(center + new Vector3(q.x, q.y)));
    }

    static TileBase MostUsedTile(Tilemap map)
    {
        Dictionary<TileBase, int> counts = new Dictionary<TileBase, int>();
        foreach (Vector3Int c in map.cellBounds.allPositionsWithin)
        {
            TileBase t = map.GetTile(c);
            if (t == null) continue;
            counts.TryGetValue(t, out int n);
            counts[t] = n + 1;
        }
        TileBase best = null; int bestN = 0;
        foreach (var kv in counts) if (kv.Value > bestN) { best = kv.Key; bestN = kv.Value; }
        return best;
    }

    static Tilemap Find(string name, bool required = true)
    {
        foreach (Tilemap t in Object.FindObjectsOfType<Tilemap>())
            if (t.name == name) return t;
        if (required) Debug.LogError($"[FillLevelGaps] No tilemap named {name} in the open scene.");
        return null;
    }

    static void Draw(SceneView view)
    {
        Handles.color = new Color(0f, 1f, 1f, 0.8f);
        foreach (Vector3 c in previewCells) Handles.DrawWireCube(c, previewSize * 0.9f);
    }
}
