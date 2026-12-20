using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// The flat look: after each scene loads, every tilemap that has a CompositeCollider2D is drawn in one solid color
// (its own tiles with the FlatColor material, so ChunkManager can stream them in and out), with a light edge line
// around its collider shape. The edges are drawn underneath all the fills, so only the outside half shows and there
// are no lines inside the ground where full and half tiles meet. The camera background goes dark.
// Semi-solid tilemaps are drawn as strips of one fixed height along the top of each run of tiles, so full-size and
// half-size semi-solids look the same.
// Turn it off by setting Enabled = false. Colors are in LevelPalette.
// In the editor, Editor/EditorFlatLook draws the same thing outside Play mode with the methods below.
// Objects (checkpoints, springs, orbs, the player...) are handled by WireframeObjects.
public class WireframeLevel : MonoBehaviour
{
    public static bool Enabled = true;

    public static float lineWidth = 0.06f;
    public static float groundEdgeWidth = 0.12f;  // half of it is hidden under the fill
    public static float semiSolidHeight = 0.2f;   // world units, same for full and half semi-solids and crumbling platforms
    const int edgeOrder = -2;                     // below the rope (-1) and the tiles (0)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (!Enabled) return;
        if (FindObjectOfType<TilemapRenderer>() == null) return;   // menus have no level
        // Build right now: sceneLoaded runs before any Start(), so the tilemaps still hold the whole level.
        // ChunkManager.Start() clears every tile far from the player, so building later would miss most of it.
        new GameObject("Wireframe Level (auto)").AddComponent<WireframeLevel>().Build();
        WireframeObjects.Apply();
    }

    void Build()
    {
        Material material = FindLineMaterial();
        foreach (TilemapRenderer tr in FindObjectsOfType<TilemapRenderer>())
        {
            if (tr.GetComponent<CompositeCollider2D>() == null) continue;

            GameObject holder = new GameObject("Wireframe");
            holder.transform.SetParent(tr.transform, false);
            BuildTilemap(tr, holder.transform, material);

            if (IsSemiSolid(tr)) tr.enabled = false;   // hide the tile art; colliders are untouched
            else tr.sharedMaterial = FlatMaterial(FillColor(tr));
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = LevelPalette.background;
        }
    }

    public static bool IsSemiSolid(TilemapRenderer tr) => tr.gameObject.layer == LayerMask.NameToLayer("SemiSolid");

    public static Color FillColor(TilemapRenderer tr)
    {
        if (IsSemiSolid(tr)) return LevelPalette.semiSolid;
        return tr.gameObject.layer == LayerMask.NameToLayer("Hazard") ? LevelPalette.hazard : LevelPalette.ground;
    }

    // Everything that is drawn besides the tiles themselves: edge lines, or the strips of a semi-solid tilemap
    public static void BuildTilemap(TilemapRenderer tr, Transform holder, Material material)
    {
        if (IsSemiSolid(tr))
        {
            BuildSemiSolidStrips(tr.GetComponent<Tilemap>(), holder, material, tr);
            return;
        }

        CompositeCollider2D composite = tr.GetComponent<CompositeCollider2D>();
        Color fill = FillColor(tr);
        Color edge = fill == LevelPalette.ground ? LevelPalette.groundEdge : LevelPalette.Edge(fill);
        if (composite.pathCount == 0) composite.GenerateGeometry();

        for (int p = 0; p < composite.pathCount; p++)
        {
            Vector2[] points = new Vector2[composite.GetPathPointCount(p)];
            composite.GetPath(p, points);
            if (points.Length < 2) continue;
            LineRenderer line = MakeLine("Path " + p, holder, points, true, edge, material, tr);
            line.widthMultiplier = groundEdgeWidth;
            line.sortingOrder = edgeOrder;
        }
    }

    // Merge each row's neighbouring semi-solid tiles into one strip along the top of the cells
    static void BuildSemiSolidStrips(Tilemap map, Transform parent, Material material, Renderer sortFrom)
    {
        if (map == null) return;
        if (Application.isPlaying) map.CompressBounds();   // in the editor this would change the scene
        BoundsInt b = map.cellBounds;
        Vector3 cell = map.layoutGrid.cellSize;
        int count = 0;

        for (int y = b.yMin; y < b.yMax; y++)
        {
            int x = b.xMin;
            while (x < b.xMax)
            {
                if (!map.HasTile(new Vector3Int(x, y, 0))) { x++; continue; }
                int start = x;
                while (x < b.xMax && map.HasTile(new Vector3Int(x, y, 0))) x++;

                // Local corners of the run (tilemap local space), strip hangs down from the top of the cells
                Vector3 left = map.CellToLocal(new Vector3Int(start, y, 0));
                float top = left.y + cell.y;
                float right = left.x + (x - start) * cell.x;
                float h = Mathf.Min(semiSolidHeight, cell.y);
                Vector2[] rect =
                {
                    new Vector2(left.x, top), new Vector2(right, top),
                    new Vector2(right, top - h), new Vector2(left.x, top - h)
                };
                MakeLine("Strip " + count, parent, rect, true, LevelPalette.Edge(LevelPalette.semiSolid), material, sortFrom)
                    .sortingOrder = edgeOrder;
                SetColor(MakeFill("Strip fill " + count++, parent, rect, sortFrom), LevelPalette.semiSolid);
            }
        }
    }

    public static LineRenderer MakeLine(string name, Transform parent, Vector2[] points, bool loop, Color color, Material material, Renderer sortFrom)
    {
        GameObject line = new GameObject(name);
        line.transform.SetParent(parent, false);
        LineRenderer lr = line.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = loop;
        lr.widthMultiplier = lineWidth;
        lr.numCornerVertices = 2;
        lr.numCapVertices = 2;
        lr.startColor = lr.endColor = color;
        lr.sharedMaterial = material;
        if (sortFrom != null)
        {
            lr.sortingLayerID = sortFrom.sortingLayerID;
            lr.sortingOrder = sortFrom.sortingOrder;
        }
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.positionCount = points.Length;
        for (int i = 0; i < points.Length; i++)
            lr.SetPosition(i, points[i]);
        return lr;
    }

    // A filled shape: points in order around it, all visible from the first one (any convex shape works)
    public static MeshRenderer MakeFill(string name, Transform parent, Vector2[] points, Renderer sortFrom)
    {
        Vector3[] vertices = new Vector3[points.Length];
        Color[] colors = new Color[points.Length];
        int[] triangles = new int[(points.Length - 2) * 3];
        for (int i = 0; i < points.Length; i++)
        {
            vertices[i] = points[i];
            colors[i] = Color.white;
        }
        for (int i = 0; i < points.Length - 2; i++)
        {
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = i + 1;
            triangles[i * 3 + 2] = i + 2;
        }
        Mesh mesh = new Mesh { name = name, vertices = vertices, colors = colors, uv = new Vector2[points.Length], triangles = triangles };
        mesh.RecalculateBounds();

        GameObject fill = new GameObject(name);
        fill.transform.SetParent(parent, false);
        fill.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = fill.AddComponent<MeshRenderer>();
        mr.sharedMaterial = FlatMaterial(Color.white);
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        if (sortFrom != null)
        {
            mr.sortingLayerID = sortFrom.sortingLayerID;
            mr.sortingOrder = sortFrom.sortingOrder;
        }
        return mr;
    }

    static MaterialPropertyBlock block;

    public static void SetColor(MeshRenderer fill, Color color)
    {
        if (block == null) block = new MaterialPropertyBlock();
        block.SetColor("_Color", color);
        fill.SetPropertyBlock(block);
    }

    static readonly Dictionary<Color, Material> flatMaterials = new Dictionary<Color, Material>();

    static Material FlatMaterial(Color color)
    {
        if (flatMaterials.TryGetValue(color, out Material m) && m != null) return m;
        Shader shader = Resources.Load<Shader>("DarkDelversFlatColor");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        m = new Material(shader) { color = color };
        if (!Application.isPlaying) m.hideFlags = HideFlags.HideAndDontSave;
        flatMaterials[color] = m;
        return m;
    }

    // Reuse the rope's material (already known to render in this project), else a built-in sprite shader
    public static Material FindLineMaterial()
    {
        GameObject playerObject = GameObject.FindWithTag("Player");
        Player player = playerObject != null ? playerObject.GetComponent<Player>() : null;
        if (player != null && player.data != null && player.data.grapplePrefab != null)
        {
            LineRenderer rope = player.data.grapplePrefab.GetComponent<LineRenderer>();
            if (rope != null && rope.sharedMaterial != null)
                return rope.sharedMaterial;
        }
        return new Material(Shader.Find("Sprites/Default"));
    }
}
