using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Tools > Dark Delvers > Convert Full Tiles To Half Tiles
// Moves every tile from the 1-unit tilemaps (PlatformTilemap, HazardTilemap, SemiSolidTilemap, SpriteTilemap)
// into their matching "Half..." tilemaps on the HalfGrid, as half-size (0.5 unit) tiles.
// - Ground (rule tile) fills all four half cells, so the rule tile redraws the edges by itself.
// - Spikes and semi-solid platforms only sit on one edge of a tile, so only the two half cells on that edge get
//   the half-size version (this also makes their hit boxes match what you see).
// Run "Preview" first: it only prints what would happen. The real run can be undone with Ctrl+Z.
// Tiles it doesn't know are left where they are and listed in the Console.
public static class HalfTileConverter
{
    enum Region { Full, Top, Bottom, Left, Right }

    struct Mapping
    {
        public string halfTile;
        public Region region;
        public Mapping(string halfTile, Region region) { this.halfTile = halfTile; this.region = region; }
    }

    const string Palettes = "Assets/Graphics/Tilemap/Palettes/";
    const string Brushes = "Assets/Graphics/Tilemap/Brushes/";

    // Full-size tile asset -> half-size tile asset and which part of the full cell it covers.
    // Matched by looking at the sprites: Tilesheet_1 is the 16px (1 unit) sheet, Tilesheet_3 the 8px (0.5 unit) sheet.
    static readonly Dictionary<string, Mapping> map = new Dictionary<string, Mapping>
    {
        { Brushes + "GroundRuleTile.asset", new Mapping(Brushes + "HalfGroundRuleTile.asset", Region.Full) },

        // Semi-solid platforms (thin, along the top edge)
        { Palettes + "Grapple_Game_Tilesheet_1_47.asset", new Mapping(Palettes + "Grapple_Game_Tilesheet_3_51.asset", Region.Top) },
        { Palettes + "Grapple_Game_Tilesheet_1_48.asset", new Mapping(Palettes + "Grapple_Game_Tilesheet_3_52.asset", Region.Top) },
        { Palettes + "Grapple_Game_Tilesheet_1_49.asset", new Mapping(Palettes + "Grapple_Game_Tilesheet_3_53.asset", Region.Top) },
        { Palettes + "Grapple_Game_Tilesheet_1_50.asset", new Mapping(Palettes + "Grapple_Game_Tilesheet_3_54.asset", Region.Top) },

        // Spikes
        { Palettes + "Grapple_Game_Tilesheet_1_52.asset", new Mapping(Palettes + "Grapple_Game_Tilesheet_3_47.asset", Region.Bottom) }, // pointing up
        { Palettes + "Grapple_Game_Tilesheet_1_53.asset", new Mapping(Palettes + "Grapple_Game_Tilesheet_3_48.asset", Region.Left) },   // on left wall
        { Palettes + "Grapple_Game_Tilesheet_1_54.asset", new Mapping(Palettes + "Grapple_Game_Tilesheet_3_49.asset", Region.Top) },    // pointing down
        { Palettes + "Grapple_Game_Tilesheet_1_55.asset", new Mapping(Palettes + "Grapple_Game_Tilesheet_3_50.asset", Region.Right) },  // on right wall
    };

    [MenuItem("Tools/Dark Delvers/Half Tiles/Preview Conversion (no changes)")]
    static void Preview() => Convert(false);

    [MenuItem("Tools/Dark Delvers/Half Tiles/Convert Full Tiles To Half Tiles")]
    static void Run()
    {
        if (!EditorUtility.DisplayDialog("Convert to half tiles",
            "Move every full-size tile in the open scene onto the half grid?\n\nYou can undo with Ctrl+Z. Save the scene afterwards to keep it.",
            "Convert", "Cancel"))
            return;
        Convert(true);
    }

    // For command line use: Unity.exe -batchmode -projectPath "<Grapple Game folder>" -executeMethod HalfTileConverter.BatchConvertGameScene -quit -logFile convert.log
    public static void BatchConvertGameScene()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        Convert(true);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[HalfTiles] Game scene converted and saved.");
    }

    static void Convert(bool apply)
    {
        Tilemap[] all = Object.FindObjectsOfType<Tilemap>(true);
        var byName = new Dictionary<string, Tilemap>();
        foreach (Tilemap t in all) byName[t.gameObject.name] = t;

        var tileCache = new Dictionary<string, TileBase>();
        var unknown = new Dictionary<string, int>();
        int moved = 0, placed = 0;

        foreach (Tilemap full in all)
        {
            if (full.gameObject.name.StartsWith("Half")) continue;
            if (!byName.TryGetValue("Half" + full.gameObject.name, out Tilemap half))
            {
                full.CompressBounds();
                bool hasTiles = false;
                foreach (Vector3Int c in full.cellBounds.allPositionsWithin)
                    if (full.HasTile(c)) { hasTiles = true; break; }
                if (hasTiles)
                    Debug.LogWarning($"[HalfTiles] {full.name} has tiles but no matching 'Half{full.name}' tilemap; left as is.");
                continue;
            }

            if (apply)
            {
                Undo.RegisterCompleteObjectUndo(full, "Convert to half tiles");
                Undo.RegisterCompleteObjectUndo(half, "Convert to half tiles");
            }

            full.CompressBounds();
            foreach (Vector3Int cell in full.cellBounds.allPositionsWithin)
            {
                TileBase tile = full.GetTile(cell);
                if (tile == null) continue;

                string path = AssetDatabase.GetAssetPath(tile);
                if (!map.TryGetValue(path, out Mapping m))
                {
                    unknown[path] = unknown.TryGetValue(path, out int n) ? n + 1 : 1;
                    continue;
                }

                if (!tileCache.TryGetValue(m.halfTile, out TileBase halfTile))
                {
                    halfTile = AssetDatabase.LoadAssetAtPath<TileBase>(m.halfTile);
                    tileCache[m.halfTile] = halfTile;
                }
                if (halfTile == null)
                {
                    Debug.LogError($"[HalfTiles] Missing half tile asset {m.halfTile}. Nothing was changed for {path}.");
                    continue;
                }

                // World-space corner of the full cell, then the four half cells inside it
                Vector3 corner = full.CellToWorld(cell);
                float q = half.layoutGrid.cellSize.x * 0.5f;
                Vector3 h = half.layoutGrid.cellSize;
                Vector3Int bl = half.WorldToCell(corner + new Vector3(q, q, 0f));
                Vector3Int br = half.WorldToCell(corner + new Vector3(h.x + q, q, 0f));
                Vector3Int tl = half.WorldToCell(corner + new Vector3(q, h.y + q, 0f));
                Vector3Int tr = half.WorldToCell(corner + new Vector3(h.x + q, h.y + q, 0f));

                List<Vector3Int> targets = new List<Vector3Int>(4);
                switch (m.region)
                {
                    case Region.Full: targets.AddRange(new[] { bl, br, tl, tr }); break;
                    case Region.Top: targets.Add(tl); targets.Add(tr); break;
                    case Region.Bottom: targets.Add(bl); targets.Add(br); break;
                    case Region.Left: targets.Add(bl); targets.Add(tl); break;
                    case Region.Right: targets.Add(br); targets.Add(tr); break;
                }

                if (apply)
                {
                    foreach (Vector3Int t in targets) half.SetTile(t, halfTile);
                    full.SetTile(cell, null);
                }
                moved++;
                placed += targets.Count;
            }
        }

        string verb = apply ? "Moved" : "Would move";
        Debug.Log($"[HalfTiles] {verb} {moved} full tiles -> {placed} half tiles.");
        foreach (var kv in unknown)
            Debug.LogWarning($"[HalfTiles] Unknown tile left on the full grid ({kv.Value}x): {kv.Key}. Add it to HalfTileConverter.map.");

        if (apply)
            EditorSceneManager.MarkAllScenesDirty();
    }
}
