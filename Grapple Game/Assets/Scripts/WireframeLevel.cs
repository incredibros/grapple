using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// The wireframe look (like early Tethergeist): after each scene loads, every tilemap that has a CompositeCollider2D
// is drawn as glowing outlines of its collider shape, its tile art is hidden, and the camera background goes dark.
// Semi-solid tilemaps are drawn as strips of one fixed height along the top of each run of tiles, so full-size and
// half-size semi-solids look the same (their colliders are only 1 px tall, which drew as a single line).
// Nothing in the scene is changed on disk; turn it off by setting Enabled = false.
// Colors: platforms white, semi-solids dimmer white, hazards red. Values above 1 glow with Bloom (see GlowSetup).
// Objects (checkpoints, springs, orbs, the player...) are handled by WireframeObjects.
public class WireframeLevel : MonoBehaviour
{
    public static bool Enabled = true;

    public static float lineWidth = 0.06f;
    public static float semiSolidHeight = 0.2f;   // world units, same for full and half semi-solids and crumbling platforms
    public static Color platformColor = new Color(1.6f, 1.6f, 1.6f, 1f);
    public static Color semiSolidColor = new Color(1f, 1f, 1f, 0.6f);
    public static Color hazardColor = new Color(2f, 0.35f, 0.4f, 1f);
    public static Color backgroundColor = new Color(0.03f, 0.03f, 0.05f, 1f);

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
        int hazardLayer = LayerMask.NameToLayer("Hazard");
        int semiSolidLayer = LayerMask.NameToLayer("SemiSolid");

        foreach (TilemapRenderer tr in FindObjectsOfType<TilemapRenderer>())
        {
            CompositeCollider2D composite = tr.GetComponent<CompositeCollider2D>();
            if (composite == null) continue;

            int layer = tr.gameObject.layer;
            GameObject holder = new GameObject("Wireframe");
            holder.transform.SetParent(tr.transform, false);

            if (layer == semiSolidLayer)
            {
                BuildSemiSolidStrips(tr.GetComponent<Tilemap>(), holder.transform, material, tr);
                tr.enabled = false;
                continue;
            }

            if (composite.pathCount == 0) composite.GenerateGeometry();
            if (composite.pathCount == 0) continue;

            Color color = layer == hazardLayer ? hazardColor : platformColor;

            for (int p = 0; p < composite.pathCount; p++)
            {
                Vector2[] points = new Vector2[composite.GetPathPointCount(p)];
                composite.GetPath(p, points);
                if (points.Length < 2) continue;
                MakeLine("Path " + p, holder.transform, points, true, color, material, tr);
            }

            tr.enabled = false;   // hide the tile art; colliders are untouched
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = backgroundColor;
        }
    }

    // Merge each row's neighbouring semi-solid tiles into one strip along the top of the cells
    static void BuildSemiSolidStrips(Tilemap map, Transform parent, Material material, Renderer sortFrom)
    {
        if (map == null) return;
        map.CompressBounds();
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
                MakeLine("Strip " + count++, parent, rect, true, semiSolidColor, material, sortFrom);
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
