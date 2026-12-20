using UnityEditor;
using UnityEngine;

// Adds GameObject > Dark Delvers > ... menu items that create ready-to-use mechanics at the scene view center.
// Each one gets a white placeholder sprite, the right collider, layer and component.
public static class DarkDelversCreateMenu
{
    static Sprite WhiteSprite => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

    static GameObject Create(string name, string layer, Vector2 size, Color color, bool trigger)
    {
        GameObject go = new GameObject(name);
        Vector3 pos = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        go.transform.position = new Vector3(Mathf.Round(pos.x * 2f) / 2f, Mathf.Round(pos.y * 2f) / 2f, 0f); // snap to half tiles

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = WhiteSprite;
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.size = size;
        sr.color = color;

        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.size = size;
        col.isTrigger = trigger;

        int l = LayerMask.NameToLayer(layer);
        if (l >= 0) go.layer = l;
        else Debug.LogWarning($"Layer '{layer}' not found; set the layer on {name} by hand.");

        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        Selection.activeGameObject = go;
        return go;
    }

    [MenuItem("GameObject/Dark Delvers/Spring (Up)", false, 10)]
    static void CreateSpringUp()
    {
        GameObject go = Create("Spring", "Spring", new Vector2(1f, 0.5f), Color.white, true);
        go.AddComponent<Spring>().direction = Vector2.up;
    }

    [MenuItem("GameObject/Dark Delvers/Spring (Right)", false, 11)]
    static void CreateSpringRight()
    {
        GameObject go = Create("Spring Right", "Spring", new Vector2(0.5f, 1f), Color.white, true);
        Spring s = go.AddComponent<Spring>();
        s.direction = new Vector2(1f, 0.35f);
        s.keepPerpendicularSpeed = false;
    }

    [MenuItem("GameObject/Dark Delvers/Bounce Block", false, 12)]
    static void CreateBounceBlock()
    {
        GameObject go = Create("Bounce Block", "Platform", new Vector2(2f, 2f), new Color(0.8f, 0.95f, 1f), false);
        go.AddComponent<BounceBlock>();
        go.AddComponent<Grappleable>().type = GrappleableTypes.Platform;
    }

    [MenuItem("GameObject/Dark Delvers/Breakable Wall", false, 13)]
    static void CreateBreakableWall()
    {
        GameObject go = Create("Breakable Wall", "Platform", new Vector2(1f, 3f), new Color(1f, 1f, 1f, 0.6f), false);
        go.AddComponent<BreakableWall>();
        go.AddComponent<Grappleable>().type = GrappleableTypes.Platform;
    }
}
