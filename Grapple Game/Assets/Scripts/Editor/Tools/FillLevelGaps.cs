using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Tools > Dark Delvers > Fill Level Gaps.
// Fills solid ground that was only outlined, in PlatformTilemap:
//  1. Closed pockets: empty cells no scene object (player, checkpoints, springs...) can reach by flood fill.
//  2. Under floors: empty cells up to FloorDepth below a floor's top that are more than RouteClearance cells
//     (walking through air) from anywhere the player can stand or any object. Lower routes keep their space.
// Hazard and semi-solid cells are never filled and count as open space, so pits stay pits.
// Only cells inside PlatformTilemap's bounds are touched, and only PlatformTilemap is written, so routes stay the same.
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
        Debug.Log($"[FillLevelGaps] Preview: {cells.Count} cells would be filled ({pockets} in closed pockets, {cells.Count - pockets} under floors) ({seeds} seed objects). Use Clear Preview to hide.");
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

        CompositeCollider2D composite = platform.GetComponent<CompositeCollider2D>();
        if (composite != null) composite.GenerateGeometry();
        EditorSceneManager.MarkSceneDirty(platform.gameObject.scene);
        ClearPreview();
        Debug.Log($"[FillLevelGaps] Filled {cells.Count} cells ({pockets} pockets, {cells.Count - pockets} under floors) with '{tile.name}' ({seeds} seed objects). Save the scene to keep it; Ctrl+Z undoes.");
    }

    // Under-floor pass tuning (in PlatformTilemap cells).
    // FloorDepth: how far below a floor's top surface the ground is filled.
    // RouteClearance: air this close (walking distance through air) to anywhere the player can stand, or to any object,
    // is treated as part of a route and never filled. Lower rooms under a floor stay open because their own ground is close.
    const int FloorDepth = 8;
    const int RouteClearance = 16;
    // A floor is ground whose top has an object (checkpoint, spring, player...) within this walking distance.
    // This keeps ceilings (whose top faces the outside of the level) from being treated as floors.
    const int FloorObjectRange = 40;

    static List<Vector3Int> Compute(Tilemap platform, out int seedCount)
    {
        platform.CompressBounds();
        BoundsInt b = platform.cellBounds;
        int w = b.size.x, h = b.size.y;
        Tilemap half = Find("HalfPlatformTilemap", false);
        List<Tilemap> others = new List<Tilemap>();
        foreach (string n in new[] { "HazardTilemap", "SemiSolidTilemap", "HalfHazardTilemap", "HalfSemiSolidTilemap" })
        {
            Tilemap m = Find(n, false);
            if (m != null) others.Add(m);
        }

        bool[,] solid = new bool[w, h];
        bool[,] other = new bool[w, h]; // hazard or semi-solid tile: open space, never filled, can be stood on
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                Vector3Int cell = new Vector3Int(b.xMin + x, b.yMin + y, 0);
                Vector3 center = platform.GetCellCenterWorld(cell);
                solid[x, y] = platform.HasTile(cell) || AnyTileIn(half, center, platform.layoutGrid.cellSize);
                foreach (Tilemap m in others)
                    if (AnyTileIn(m, center, platform.layoutGrid.cellSize)) { other[x, y] = true; break; }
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
        int[,] reach = Flood(solid, w, h, objectSeeds, int.MaxValue);

        // Pass 2: ground under floors. Distance from anywhere the player could stand (air above ground, semi-solid or hazard) or any object.
        List<Vector2Int> standSeeds = new List<Vector2Int>(objectSeeds);
        for (int x = 0; x < w; x++)
            for (int y = 1; y < h; y++)
                if (!solid[x, y] && (solid[x, y - 1] || other[x, y - 1])) standSeeds.Add(new Vector2Int(x, y));
        int[,] dist = Flood(solid, w, h, standSeeds, RouteClearance + 1);
        int[,] objDist = Flood(solid, w, h, objectSeeds, FloorObjectRange);

        List<Vector3Int> result = new List<Vector3Int>();
        pockets = 0;
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                if (solid[x, y] || other[x, y]) continue;
                bool pocket = reach[x, y] < 0;
                bool underFloor = !pocket && dist[x, y] < 0 && FloorAbove(solid, objDist, x, y, h);
                if (!pocket && !underFloor) continue;
                if (pocket) pockets++;
                result.Add(new Vector3Int(b.xMin + x, b.yMin + y, 0));
            }
        return result;
    }

    static int pockets;

    // True if, going straight up through air then through solid, that solid's top surface is within FloorDepth of this cell
    // and the air on top of it is near an object (so it is a floor the player walks on, not a ceiling).
    static bool FloorAbove(bool[,] solid, int[,] objDist, int x, int y, int h)
    {
        int yy = y + 1;
        while (yy < h && !solid[x, yy]) { if (yy - y > FloorDepth) return false; yy++; }
        if (yy >= h) return false;
        while (yy < h && solid[x, yy]) yy++;
        if (yy >= h || (yy - 1) - y >= FloorDepth) return false; // yy - 1 is the floor's top tile
        return objDist[x, yy] >= 0;
    }

    // Breadth-first walking distance through non-solid cells. -1 = not reached within maxDist.
    static int[,] Flood(bool[,] solid, int w, int h, List<Vector2Int> seeds, int maxDist)
    {
        int[,] d = new int[w, h];
        for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) d[x, y] = -1;
        Queue<Vector2Int> q = new Queue<Vector2Int>();
        foreach (Vector2Int s in seeds) if (d[s.x, s.y] < 0) { d[s.x, s.y] = 0; q.Enqueue(s); }
        Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        while (q.Count > 0)
        {
            Vector2Int p = q.Dequeue();
            if (d[p.x, p.y] >= maxDist) continue;
            foreach (Vector2Int dir in dirs)
            {
                int nx = p.x + dir.x, ny = p.y + dir.y;
                if (nx < 0 || ny < 0 || nx >= w || ny >= h || solid[nx, ny] || d[nx, ny] >= 0) continue;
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
