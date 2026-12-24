using System.Collections.Generic;
using UnityEngine;

// Flat look for objects: checkpoints, springs, orbs, crystals, crumbling platforms, pegs, pitons, flingers,
// the player and the gun's aim line. Called by WireframeLevel after a level loads.
// Each sprite gets a solid shape with a lighter edge that fits what it is, and its sprite is hidden with
// forceRenderingOff (so scripts that turn sprites on/off or recolor them still work: the shape follows them).
public class WireframeObjects : MonoBehaviour
{
    enum Shape { Rect, Circle, Diamond, TopStrip, Ring, CrossCircle, PlayerBody, AimLine, Hidden }

    SpriteRenderer sr;
    readonly List<LineRenderer> lines = new List<LineRenderer>();
    readonly List<Color> lineColors = new List<Color>();
    readonly List<MeshRenderer> fills = new List<MeshRenderer>();
    readonly List<Color> fillColors = new List<Color>();
    bool fixedColor;           // ignore the sprite's tint (player, aim line, dash trail)
    float alpha = 1f;
    Color startTint;           // the sprite's normal color; any other tint is a state (used orb, crumbling platform...)
    Color shownTint;
    bool shown, drawnOnce;

    public static float maxObjectSize = 6f;

    static WireframeObjects playerBody;

    public static void Apply()
    {
        Material material = WireframeLevel.FindLineMaterial();
        foreach (SpriteRenderer sr in FindObjectsOfType<SpriteRenderer>(true))
        {
            if (sr.GetComponent<WireframeObjects>() != null || !ShouldDraw(sr)) continue;
            Attach(sr, sr.gameObject, material);
        }
    }

    public static bool ShouldDraw(SpriteRenderer sr)
    {
        // Don't skip children of a Tilemap: every placed prefab is a child of Grid/ExtraTilemap
        if (sr.GetComponentInParent<Ghost>() != null) return false;  // filled by OutlineGhost when it spawns
        if (sr.color.a <= 0.01f) return false;                       // invisible holders (e.g. the spring root)
        if (sr.sprite == null) return false;
        return sr.bounds.size.magnitude <= maxObjectSize;            // big background art stays as it is
    }

    // Draws sr's shape on holder: the sprite's own object in Play mode, a hidden stand-in in the editor
    public static WireframeObjects Attach(SpriteRenderer sr, GameObject holder, Material material)
    {
        WireframeObjects w = holder.AddComponent<WireframeObjects>();
        w.Init(sr, PickShape(sr), material);
        return w;
    }

    // The dash trail: the player's shape in one solid color that fades with the ghost's sprite color
    public static void OutlineGhost(SpriteRenderer ghost)
    {
        if (!WireframeLevel.Enabled || playerBody == null || ghost == null) return;
        WireframeObjects w = ghost.gameObject.AddComponent<WireframeObjects>();
        w.sr = ghost;
        w.fixedColor = true;
        w.alpha = LevelPalette.dashTrailAlpha;
        w.AddFill(Silhouette(playerBody.bodyCenter, playerBody.bodyExtents), LevelPalette.dashTrail, 0);
        ghost.forceRenderingOff = true;
        w.LateUpdate();
    }

    Vector2 bodyCenter, bodyExtents;   // the player's collider, in the player's own space

    // Recolors the player's edge (black while you can't grapple)
    public static void SetPlayerEdge(Color color)
    {
        if (playerBody == null) return;
        bool changed = false;
        for (int i = 0; i < playerBody.lineColors.Count; i++)
        {
            if (playerBody.lineColors[i] == color) continue;
            playerBody.lineColors[i] = color;
            changed = true;
        }
        if (!changed) return;
        playerBody.drawnOnce = false;
        playerBody.Refresh();
    }

    static Shape PickShape(SpriteRenderer sr)
    {
        string layer = LayerMask.LayerToName(sr.gameObject.layer);
        string obj = sr.gameObject.name;
        string sprite = sr.sprite.name;
        bool onPlayer = sr.transform.root.CompareTag("Player");

        if (onPlayer)
        {
            if (obj == "Nozzle") return Shape.AimLine;
            if (obj == "Handle") return Shape.Hidden;
            if (obj == "Sprite" && sr.transform.parent != null && sr.transform.parent.CompareTag("Player")) return Shape.PlayerBody;
            return Shape.Rect;
        }

        if (sr.GetComponentInParent<CrumblingPlatform>() != null) return Shape.TopStrip;
        if (sr.GetComponentInParent<Crystal>() != null || layer == "Crystal") return Shape.Diamond;
        if (sr.GetComponentInParent<Orb>() != null || layer == "Orb") return Shape.Ring;
        if (layer == "CheckPoint") return Shape.Ring;
        if (layer == "Piton" || layer == "Flinger") return Shape.CrossCircle;
        // The peg's Grappleable sits on its child collider, so look both ways
        Grappleable grappleable = sr.GetComponentInParent<Grappleable>();
        if (grappleable == null) grappleable = sr.GetComponentInChildren<Grappleable>(true);
        if (grappleable != null && grappleable.type == GrappleableTypes.Peg) return Shape.Circle;   // pegs are always round
        if (sprite.Contains("Circle") || sprite.Contains("Knob")) return Shape.Circle;
        return Shape.Rect;
    }

    static Color PickColor(SpriteRenderer sr, Shape shape)
    {
        string layer = LayerMask.LayerToName(sr.gameObject.layer);
        if (shape == Shape.TopStrip) return LevelPalette.crumbling;
        if (shape == Shape.Diamond) return LevelPalette.crystal;
        if (layer == "CheckPoint") return LevelPalette.checkpoint;
        if (shape == Shape.Ring) return LevelPalette.orb;
        Transform t = sr.transform;
        if (layer == "Spring" || t.name.StartsWith("Spring") || (t.parent != null && t.parent.name.StartsWith("Spring"))) return LevelPalette.spring;
        return LevelPalette.anchor;
    }

    void Init(SpriteRenderer renderer, Shape shape, Material material)
    {
        sr = renderer;
        Bounds b = sr.sprite.bounds;   // local, before the transform's scale
        Vector2 c = b.center;
        Vector2 e = b.extents;
        Vector3 scale = sr.transform.lossyScale;
        startTint = sr.color;
        Color fill = PickColor(sr, shape);
        Color edge = LevelPalette.Edge(fill);

        switch (shape)
        {
            case Shape.Rect:
                AddShape(Rect(c, e), fill, edge, material);
                break;
            case Shape.Circle:
            case Shape.Ring:
            case Shape.CrossCircle:
                AddShape(Ellipse(c, e, 1f), fill, edge, material);
                break;
            case Shape.Diamond:
                AddShape(new[] { c + new Vector2(0, e.y), c + new Vector2(e.x * 0.7f, 0), c + new Vector2(0, -e.y), c + new Vector2(-e.x * 0.7f, 0) }, fill, edge, material);
                break;
            case Shape.TopStrip:
            {
                // Same look as the semi-solid tiles: a fixed-height strip along the top
                float h = WireframeLevel.semiSolidHeight / Mathf.Max(Mathf.Abs(scale.y), 0.0001f);
                float top = c.y + e.y;
                AddShape(new[] { new Vector2(c.x - e.x, top), new Vector2(c.x + e.x, top), new Vector2(c.x + e.x, top - h), new Vector2(c.x - e.x, top - h) }, fill, edge, material);
                break;
            }
            case Shape.PlayerBody:
                playerBody = this;
                fixedColor = true;
                // The sprite has empty space around the character, so size the body from the player's collider (feet on the ground)
                Transform body = sr.transform.parent;
                Collider2D hitbox = body.GetComponent<Collider2D>();
                bodyCenter = Vector2.zero;
                bodyExtents = new Vector2(0.225f, 0.45f);
                if (hitbox != null && hitbox.bounds.extents.y > 0f)
                {
                    bodyCenter = body.InverseTransformPoint(hitbox.bounds.center);
                    bodyExtents = new Vector2(hitbox.bounds.extents.x / Mathf.Abs(body.lossyScale.x), hitbox.bounds.extents.y / Mathf.Abs(body.lossyScale.y));
                }
                c = sr.transform.InverseTransformPoint(body.TransformPoint(bodyCenter));
                e = new Vector2(bodyExtents.x / Mathf.Abs(sr.transform.localScale.x), bodyExtents.y / Mathf.Abs(sr.transform.localScale.y));
                AddPlayer(c, e, material);
                break;
            case Shape.AimLine:
                fixedColor = true;
                AddLine(new[] { c + new Vector2(-e.x, 0), c + new Vector2(e.x, 0) }, false, LevelPalette.aimLine, material, 1);
                break;
            case Shape.Hidden:
                break;
        }

        sr.forceRenderingOff = true;
        LateUpdate();
    }

    // Hooded cloak with two dark eyes (Dark Delver look). c and e: center and half size of the hitbox
    void AddPlayer(Vector2 c, Vector2 e, Material material)
    {
        Vector2[] cloak =
        {
            c + new Vector2(-e.x * 0.5f, e.y * 0.35f), c + new Vector2(e.x * 0.5f, e.y * 0.35f),
            c + new Vector2(e.x, -e.y), c + new Vector2(-e.x, -e.y)
        };
        Vector2 head = c + new Vector2(0, e.y * 0.55f);
        Vector2[] hood = Ellipse(head, new Vector2(e.x * 0.85f, e.y * 0.45f), 1f);

        // Edges first, then both fills on top, so there is no line between hood and cloak
        AddLine(cloak, true, LevelPalette.playerEdge, material, 1).widthMultiplier = WireframeLevel.lineWidth * 1.6f;
        AddLine(hood, true, LevelPalette.playerEdge, material, 1).widthMultiplier = WireframeLevel.lineWidth * 1.6f;
        AddFill(cloak, LevelPalette.player, 2);
        AddFill(hood, LevelPalette.player, 2);
        AddFill(Ellipse(head + new Vector2(-e.x * 0.35f, 0), new Vector2(e.x * 0.17f, e.y * 0.16f), 1f, 12), LevelPalette.playerEyes, 3);
        AddFill(Ellipse(head + new Vector2(e.x * 0.35f, 0), new Vector2(e.x * 0.17f, e.y * 0.16f), 1f, 12), LevelPalette.playerEyes, 3);
    }

    // Hood and cloak as one shape, so a see-through copy has no overlaps. Starts at the neck, which every other point can see
    static Vector2[] Silhouette(Vector2 c, Vector2 e)
    {
        List<Vector2> points = new List<Vector2> { c + new Vector2(0, e.y * 0.35f) };
        Vector2 head = c + new Vector2(0, e.y * 0.55f);
        points.Add(c + new Vector2(e.x, -e.y));
        for (int deg = -50; deg <= 230; deg += 10)
            points.Add(head + new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad) * e.x * 0.85f, Mathf.Sin(deg * Mathf.Deg2Rad) * e.y * 0.45f));
        points.Add(c + new Vector2(-e.x, -e.y));
        points.Add(c + new Vector2(e.x, -e.y));
        return points.ToArray();
    }

    void AddShape(Vector2[] points, Color fill, Color edge, Material material)
    {
        AddFill(points, fill, 1);
        AddLine(points, true, edge, material, 2);
    }

    void AddFill(Vector2[] points, Color color, int order)
    {
        MeshRenderer fill = WireframeLevel.MakeFill("Fill", transform, points, sr);
        fill.sortingOrder = sr.sortingOrder + order;
        fills.Add(fill);
        fillColors.Add(color);
    }

    LineRenderer AddLine(Vector2[] points, bool loop, Color color, Material material, int order)
    {
        LineRenderer lr = WireframeLevel.MakeLine("Wire", transform, points, loop, color, material, sr);
        lr.sortingOrder = sr.sortingOrder + order;
        lines.Add(lr);
        lineColors.Add(color);
        return lr;
    }

    // Follow the sprite: on/off and color (orbs gray when used, crumbling platforms red while crumbling, etc.)
    void LateUpdate() => Refresh();

    public void Refresh()
    {
        if (sr == null) return;
        bool visible = sr.enabled && sr.gameObject.activeInHierarchy;
        if (drawnOnce && visible == shown && sr.color == shownTint) return;
        drawnOnce = true;
        shown = visible;
        shownTint = sr.color;

        for (int i = 0; i < fills.Count; i++)
        {
            fills[i].enabled = visible;
            WireframeLevel.SetColor(fills[i], Tinted(fillColors[i], false));
        }
        for (int i = 0; i < lines.Count; i++)
        {
            lines[i].enabled = visible;
            lines[i].startColor = lines[i].endColor = Tinted(lineColors[i], true);
        }
    }

    Color Tinted(Color normal, bool edge)
    {
        Color c = normal;
        Color tint = sr.color;
        if (!fixedColor && new Color(tint.r, tint.g, tint.b) != new Color(startTint.r, startTint.g, startTint.b))
        {
            c = Color.Lerp(new Color(tint.r, tint.g, tint.b), Color.white, 0.2f);   // so black still reads on the dark background
            if (edge) c = LevelPalette.Edge(c);
        }
        c.a = normal.a * tint.a * alpha;
        return c;
    }

    // Fills made by MakeFill own their mesh, so free it with the object (dash trail copies come and go)
    void OnDestroy()
    {
        foreach (MeshRenderer fill in fills)
            if (fill != null) Destroy(fill.GetComponent<MeshFilter>().sharedMesh);
    }

    static Vector2[] Rect(Vector2 c, Vector2 e) => new[]
    {
        c + new Vector2(-e.x, -e.y), c + new Vector2(-e.x, e.y), c + new Vector2(e.x, e.y), c + new Vector2(e.x, -e.y)
    };

    static Vector2[] Ellipse(Vector2 c, Vector2 e, float scale, int segments = 28)
    {
        Vector2[] pts = new Vector2[segments];
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            pts[i] = c + new Vector2(Mathf.Cos(a) * e.x, Mathf.Sin(a) * e.y) * scale;
        }
        return pts;
    }
}
