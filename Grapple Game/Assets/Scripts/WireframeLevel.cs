using UnityEngine;
using UnityEngine.Tilemaps;

// The wireframe look (like early Tethergeist): after each scene loads, every tilemap that has a CompositeCollider2D
// is drawn as glowing outlines of its collider shape, its tile art is hidden, and the camera background goes dark.
// Nothing in the scene is changed on disk; turn it off by setting Enabled = false (or untick it in code below).
// Colors: platforms white, semi-solids dimmer white, hazards red. Values above 1 glow with Bloom (see GlowSetup).
public class WireframeLevel : MonoBehaviour
{
    public static bool Enabled = true;

    public static float lineWidth = 0.06f;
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
            if (composite.pathCount == 0) composite.GenerateGeometry();
            if (composite.pathCount == 0) continue;

            int layer = tr.gameObject.layer;
            Color color = layer == hazardLayer ? hazardColor : layer == semiSolidLayer ? semiSolidColor : platformColor;

            GameObject holder = new GameObject("Wireframe");
            holder.transform.SetParent(tr.transform, false);

            for (int p = 0; p < composite.pathCount; p++)
            {
                Vector2[] points = new Vector2[composite.GetPathPointCount(p)];
                composite.GetPath(p, points);
                if (points.Length < 2) continue;

                GameObject line = new GameObject("Path " + p);
                line.transform.SetParent(holder.transform, false);
                LineRenderer lr = line.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.loop = true;
                lr.widthMultiplier = lineWidth;
                lr.numCornerVertices = 2;
                lr.startColor = lr.endColor = color;
                lr.sharedMaterial = material;
                lr.sortingLayerID = tr.sortingLayerID;
                lr.sortingOrder = tr.sortingOrder;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;

                lr.positionCount = points.Length;
                for (int i = 0; i < points.Length; i++)
                    lr.SetPosition(i, points[i]);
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

    // Reuse the rope's material (already known to render in this project), else a built-in sprite shader
    static Material FindLineMaterial()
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
