using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Shows the flat look of Play mode in the Scene view, so the level can be edited by eye.
// Tiles: the scene's TilemapRenderers use the materials in Assets/Graphics/FlatLook, so painted tiles look right at once.
// Edges, semi-solid strips and objects: drawn by the same code as in Play mode (WireframeLevel, WireframeObjects) on hidden
// stand-ins under one holder object. The holder is never saved, and is removed before Play mode, so nothing is drawn twice.
// Clicking a stand-in selects the object it belongs to. Turn it off with Tools > Dark Delvers > Flat Look > Show in Editor.
[InitializeOnLoad]
public static class EditorFlatLook
{
    const string Menu = "Tools/Dark Delvers/Flat Look/";
    const string ShowMenu = Menu + "Show in Editor";
    const string PrefKey = "DarkDelvers.EditorFlatLook";
    const string HolderName = "Flat Look (editor only)";
    const string MaterialFolder = "Assets/Graphics/FlatLook";
    const double EdgeDelay = 0.15;   // seconds after the last tile change before the edge lines are redrawn
    const HideFlags Hidden = HideFlags.HideAndDontSave;

    class StandIn
    {
        public SpriteRenderer source;
        public WireframeObjects shape;
        public Vector3 scale;
    }

    static GameObject holder;
    static readonly List<StandIn> objects = new List<StandIn>();
    static readonly Dictionary<TilemapRenderer, GameObject> tilemaps = new Dictionary<TilemapRenderer, GameObject>();
    static readonly Dictionary<Tilemap, double> changedTiles = new Dictionary<Tilemap, double>();
    static bool rebuild = true, rescan;

    static bool Show
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    static EditorFlatLook()
    {
        EditorApplication.update += Update;
        EditorApplication.hierarchyChanged += () => rescan = true;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode) Clear();
            if (state == PlayModeStateChange.EnteredEditMode) rebuild = true;
        };
        EditorSceneManager.sceneOpened += (scene, mode) => rebuild = true;
        EditorSceneManager.sceneClosing += (scene, removing) => { Clear(); rebuild = true; };
        AssemblyReloadEvents.beforeAssemblyReload += Clear;
        Undo.undoRedoPerformed += () => { foreach (TilemapRenderer tr in tilemaps.Keys) if (tr != null) TilesChanged(tr.GetComponent<Tilemap>()); };
        Tilemap.tilemapTileChanged += (map, tiles) => TilesChanged(map);
        Selection.selectionChanged += SelectSource;
    }

    [MenuItem(ShowMenu, false, 100)]
    static void ToggleShow()
    {
        Show = !Show;
        rebuild = true;
    }

    [MenuItem(ShowMenu, true)]
    static bool ToggleShowCheck()
    {
        UnityEditor.Menu.SetChecked(ShowMenu, Show);
        return true;
    }

    [MenuItem(Menu + "Refresh", false, 101)]
    static void RefreshMenu() => rebuild = true;

    // For a new level: gives its tilemaps the flat materials (saved with the scene, one Undo step)
    [MenuItem(Menu + "Set Up Tilemaps in This Scene", false, 102)]
    public static void SetUpTilemaps()
    {
        foreach (TilemapRenderer tr in Object.FindObjectsOfType<TilemapRenderer>())
        {
            if (tr.GetComponent<CompositeCollider2D>() == null) continue;
            Undo.RecordObject(tr, "Flat Look Tilemaps");
            tr.sharedMaterial = TileMaterial(tr);
            EditorUtility.SetDirty(tr);
            EditorSceneManager.MarkSceneDirty(tr.gameObject.scene);
        }
        rebuild = true;
    }

    static Material TileMaterial(TilemapRenderer tr)
    {
        Color color = WireframeLevel.FillColor(tr);
        string name = color == LevelPalette.ground ? "FlatGround" : color == LevelPalette.hazard ? "FlatHazard" : "FlatSemiSolid";
        string path = $"{MaterialFolder}/{name}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Graphics", "FlatLook");
        m = new Material(Resources.Load<Shader>("DarkDelversFlatColor")) { color = color };
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static void TilesChanged(Tilemap map)
    {
        if (map != null && !EditorApplication.isPlayingOrWillChangePlaymode) changedTiles[map] = EditorApplication.timeSinceStartup;
    }

    static void Update()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (StageUtility.GetCurrentStageHandle() != StageUtility.GetMainStageHandle()) return;   // editing a prefab on its own
        if (rebuild) Rebuild();
        if (holder == null) return;
        if (rescan) ScanObjects();
        FollowObjects();
        RedrawChangedTiles();
    }

    public static void Rebuild()
    {
        Clear();
        rebuild = rescan = false;
        changedTiles.Clear();
        if (!Show || !WireframeLevel.Enabled) return;

        foreach (TilemapRenderer tr in Object.FindObjectsOfType<TilemapRenderer>())
        {
            if (tr.GetComponent<CompositeCollider2D>() == null) continue;
            if (holder == null) holder = EditorUtility.CreateGameObjectWithHideFlags(HolderName, Hidden);
            DrawTilemap(tr);
        }
        if (holder == null) return;   // not a level

        // The Scene view's gray is almost the color of the ground, so put the game's background behind everything
        Vector2 s = new Vector2(4000f, 2000f);
        MeshRenderer background = WireframeLevel.MakeFill("Background", holder.transform, new[] { new Vector2(-s.x, -s.y), new Vector2(-s.x, s.y), new Vector2(s.x, s.y), new Vector2(s.x, -s.y) }, null);
        background.sortingOrder = short.MinValue;
        WireframeLevel.SetColor(background, LevelPalette.background);
        Hide(background.gameObject);

        ScanObjects();
        SceneView.RepaintAll();
    }

    static void DrawTilemap(TilemapRenderer tr)
    {
        if (tilemaps.TryGetValue(tr, out GameObject old)) Remove(old);
        GameObject lines = NewStandIn(tr.transform);
        tilemaps[tr] = lines;
        WireframeLevel.BuildTilemap(tr, lines.transform, WireframeLevel.FindLineMaterial());
        if (WireframeLevel.IsSemiSolid(tr)) SetSeeThrough(tr, true);   // the strips replace its tiles
        else KeepPaletteColor(tr);
        Hide(lines);
    }

    // A color changed in LevelPalette also reaches the material used by the tiles
    static void KeepPaletteColor(TilemapRenderer tr)
    {
        Material m = tr.sharedMaterial;
        Color color = WireframeLevel.FillColor(tr);
        if (m == null || !AssetDatabase.GetAssetPath(m).StartsWith(MaterialFolder) || m.color == color) return;
        m.color = color;
        EditorUtility.SetDirty(m);
    }

    static void RedrawChangedTiles()
    {
        if (changedTiles.Count == 0) return;
        foreach (Tilemap map in new List<Tilemap>(changedTiles.Keys))
        {
            TilemapRenderer tr = map != null ? map.GetComponent<TilemapRenderer>() : null;
            if (tr == null || !tilemaps.ContainsKey(tr)) { changedTiles.Remove(map); continue; }
            bool strips = WireframeLevel.IsSemiSolid(tr);   // these are the tiles themselves, so no waiting
            if (!strips && EditorApplication.timeSinceStartup - changedTiles[map] < EdgeDelay) continue;
            changedTiles.Remove(map);
            if (!strips)
            {
                TilemapCollider2D tiles = tr.GetComponent<TilemapCollider2D>();
                if (tiles != null) tiles.ProcessTilemapChanges();
                tr.GetComponent<CompositeCollider2D>().GenerateGeometry();
            }
            DrawTilemap(tr);
            SceneView.RepaintAll();
        }
    }

    static void ScanObjects()
    {
        rescan = false;
        HashSet<SpriteRenderer> known = new HashSet<SpriteRenderer>();
        foreach (StandIn o in objects) known.Add(o.source);
        Material material = null;
        foreach (SpriteRenderer sr in Object.FindObjectsOfType<SpriteRenderer>(true))
        {
            if (known.Contains(sr) || !WireframeObjects.ShouldDraw(sr)) continue;
            if (StageUtility.GetStageHandle(sr.gameObject) != StageUtility.GetMainStageHandle()) continue;
            if (material == null)
            {
                material = WireframeLevel.FindLineMaterial();
                Physics2D.SyncTransforms();   // the player's shape is sized from its collider
            }
            GameObject standIn = NewStandIn(sr.transform);
            objects.Add(new StandIn { source = sr, shape = WireframeObjects.Attach(sr, standIn, material), scale = sr.transform.lossyScale });
            Hide(standIn);
            sr.forceRenderingOff = false;
            SetSeeThrough(sr, true);
        }
    }

    // The old art stays there but invisible, so it can still be clicked and box-selected. Property blocks are not saved
    static void SetSeeThrough(Renderer r, bool on)
    {
        MaterialPropertyBlock block = null;
        if (on)
        {
            block = new MaterialPropertyBlock();
            block.SetColor("_Color", Color.clear);
        }
        r.SetPropertyBlock(block);
    }

    static void FollowObjects()
    {
        for (int i = objects.Count - 1; i >= 0; i--)
        {
            StandIn o = objects[i];
            if (o.source == null || o.shape == null || o.source.transform.lossyScale != o.scale || !WireframeObjects.ShouldDraw(o.source))
            {
                if (o.source != null) SetSeeThrough(o.source, false);
                if (o.shape != null) Remove(o.shape.gameObject);
                objects.RemoveAt(i);
                rescan = true;   // drawn again if it still exists
                continue;
            }
            Transform from = o.source.transform, to = o.shape.transform;
            if (to.position != from.position || to.rotation != from.rotation) to.SetPositionAndRotation(from.position, from.rotation);
            bool hidden = SceneVisibilityManager.instance.IsHidden(o.source.gameObject);   // the eye icon in the Hierarchy
            if (o.shape.gameObject.activeSelf == hidden) o.shape.gameObject.SetActive(!hidden);
            o.shape.Refresh();
        }
    }

    static GameObject NewStandIn(Transform source)
    {
        GameObject go = EditorUtility.CreateGameObjectWithHideFlags(source.name, Hidden);
        go.transform.SetParent(holder.transform, false);
        go.transform.SetPositionAndRotation(source.position, source.rotation);
        go.transform.localScale = source.lossyScale;
        return go;
    }

    static void Hide(GameObject go)
    {
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = Hidden;
    }

    static void Remove(GameObject go)
    {
        if (go == null) return;
        foreach (MeshFilter f in go.GetComponentsInChildren<MeshFilter>(true)) Object.DestroyImmediate(f.sharedMesh);
        Object.DestroyImmediate(go);
    }

    public static void Clear()
    {
        foreach (StandIn o in objects) if (o.source != null) SetSeeThrough(o.source, false);
        foreach (TilemapRenderer tr in tilemaps.Keys) if (tr != null) SetSeeThrough(tr, false);
        objects.Clear();
        tilemaps.Clear();
        Remove(holder);
        holder = null;
    }

    // Clicking a stand-in in the Scene view selects what it stands for: the placed prefab, the player, or the tilemap
    static void SelectSource()
    {
        if (holder == null) return;
        bool changed = false;
        List<Object> selection = new List<Object>();
        foreach (Object o in Selection.objects)
        {
            GameObject go = o as GameObject;
            if (go == null || !go.transform.IsChildOf(holder.transform))
            {
                if (o != null && !selection.Contains(o)) selection.Add(o);
                continue;
            }
            changed = true;
            GameObject source = SourceOf(go.transform);
            if (source != null && !selection.Contains(source)) selection.Add(source);
        }
        if (changed) Selection.objects = selection.ToArray();
    }

    static GameObject SourceOf(Transform t)
    {
        foreach (StandIn o in objects)
        {
            if (o.source == null || o.shape == null || !t.IsChildOf(o.shape.transform)) continue;
            GameObject prefab = PrefabUtility.GetOutermostPrefabInstanceRoot(o.source.gameObject);
            if (prefab != null) return prefab;
            Player player = o.source.GetComponentInParent<Player>();
            return player != null ? player.gameObject : o.source.gameObject;
        }
        foreach (KeyValuePair<TilemapRenderer, GameObject> map in tilemaps)
            if (map.Key != null && map.Value != null && t.IsChildOf(map.Value.transform)) return map.Key.gameObject;
        return null;   // the background
    }
}
