using System.Collections.Generic;
using UnityEngine;

// Wireframe look for objects: checkpoints, springs, orbs, crystals, crumbling platforms, pegs, pitons, flingers,
// the player and the gun's aim line. Called by WireframeLevel after a level loads.
// Each sprite gets glowing outlines in a shape that fits what it is, and its sprite is hidden with
// forceRenderingOff (so scripts that turn sprites on/off or recolor them still work: the outline follows them).
public class WireframeObjects : MonoBehaviour
{
    enum Shape { Rect, Circle, Diamond, TopStrip, Ring, CrossCircle, PlayerBody, AimLine, Hidden }

    SpriteRenderer sr;
    readonly List<LineRenderer> lines = new List<LineRenderer>();
    bool fixedColor;
    Color baseColor;

    public static float glow = 1.5f;
    public static float maxObjectSize = 6f;

    public static void Apply()
    {
        Material material = WireframeLevel.FindLineMaterial();
        foreach (SpriteRenderer sr in FindObjectsOfType<SpriteRenderer>(true))
        {
            if (sr.GetComponent<WireframeObjects>() != null) continue;
            // Don't skip children of a Tilemap: every placed prefab is a child of Grid/ExtraTilemap
            if (sr.GetComponentInParent<Ghost>() != null) continue;      // outlined by OutlineGhost when it spawns
            if (sr.color.a <= 0.01f) continue;                           // invisible holders (e.g. the spring root)
            if (sr.sprite == null) continue;
            if (sr.bounds.size.magnitude > maxObjectSize) continue;      // big background art stays as it is

            Shape shape = PickShape(sr);
            WireframeObjects w = sr.gameObject.AddComponent<WireframeObjects>();
            w.Init(sr, shape, material);
        }
    }

    static WireframeObjects playerBody;

    // The dash trail: a copy of the player's outline that fades with the ghost's sprite color
    public static void OutlineGhost(SpriteRenderer ghost)
    {
        if (!WireframeLevel.Enabled || playerBody == null || ghost == null) return;
        WireframeObjects w = ghost.gameObject.AddComponent<WireframeObjects>();
        w.sr = ghost;
        Transform body = playerBody.transform;
        foreach (LineRenderer source in playerBody.lines)
        {
            Vector2[] points = new Vector2[source.positionCount];
            for (int i = 0; i < points.Length; i++)
                points[i] = body.parent.InverseTransformPoint(body.TransformPoint(source.GetPosition(i)));
            w.Add(points, source.loop, source.sharedMaterial).widthMultiplier = source.widthMultiplier;
        }
        ghost.forceRenderingOff = true;
        w.LateUpdate();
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
        if (sprite.Contains("Circle") || sprite.Contains("Knob")) return Shape.Circle;
        return Shape.Rect;
    }

    void Init(SpriteRenderer renderer, Shape shape, Material material)
    {
        sr = renderer;
        Bounds b = sr.sprite.bounds;   // local, before the transform's scale
        Vector2 c = b.center;
        Vector2 e = b.extents;
        Vector3 scale = sr.transform.lossyScale;

        switch (shape)
        {
            case Shape.Rect:
                Add(Rect(c, e), true, material);
                break;
            case Shape.Circle:
                Add(Ellipse(c, e, 1f), true, material);
                break;
            case Shape.Ring:
                Add(Ellipse(c, e, 1f), true, material);
                Add(Ellipse(c, e, 0.45f), true, material);
                break;
            case Shape.CrossCircle:
                Add(Ellipse(c, e, 1f), true, material);
                Add(new[] { c + new Vector2(-e.x, 0) * 0.5f, c + new Vector2(e.x, 0) * 0.5f }, false, material);
                Add(new[] { c + new Vector2(0, -e.y) * 0.5f, c + new Vector2(0, e.y) * 0.5f }, false, material);
                break;
            case Shape.Diamond:
                Add(new[] { c + new Vector2(0, e.y), c + new Vector2(e.x * 0.7f, 0), c + new Vector2(0, -e.y), c + new Vector2(-e.x * 0.7f, 0) }, true, material);
                break;
            case Shape.TopStrip:
            {
                // Same look as the semi-solid tiles: a fixed-height strip along the top
                float h = WireframeLevel.semiSolidHeight / Mathf.Max(Mathf.Abs(scale.y), 0.0001f);
                float top = c.y + e.y;
                Add(new[] { new Vector2(c.x - e.x, top), new Vector2(c.x + e.x, top), new Vector2(c.x + e.x, top - h), new Vector2(c.x - e.x, top - h) }, true, material);
                break;
            }
            case Shape.PlayerBody:
                playerBody = this;
                fixedColor = true;
                baseColor = new Color(1.6f, 1.6f, 1.6f, 1f);
                // The sprite has empty space around the character, so size the body from the player's collider (feet on the ground)
                Collider2D hitbox = sr.transform.parent.GetComponent<Collider2D>();
                if (hitbox != null && hitbox.bounds.extents.y > 0f)
                {
                    c = sr.transform.InverseTransformPoint(hitbox.bounds.center);
                    e = new Vector2(hitbox.bounds.extents.x / Mathf.Abs(scale.x), hitbox.bounds.extents.y / Mathf.Abs(scale.y));
                }
                else e *= 0.5f;
                // Hooded cloak + misty head with two eyes (Dark Delver look). Sizes relative to the old sprite
                Add(Ellipse(c + new Vector2(0, e.y * 0.5f), new Vector2(e.x * 0.42f, e.y * 0.36f), 1f), true, material);
                Add(new[]
                {
                    c + new Vector2(-e.x * 0.38f, e.y * 0.3f), c + new Vector2(-e.x * 0.62f, -e.y),
                    c + new Vector2(e.x * 0.62f, -e.y), c + new Vector2(e.x * 0.38f, e.y * 0.3f)
                }, false, material);
                AddEye(c + new Vector2(-e.x * 0.15f, e.y * 0.52f), e, material);
                AddEye(c + new Vector2(e.x * 0.15f, e.y * 0.52f), e, material);
                break;
            case Shape.AimLine:
                fixedColor = true;
                baseColor = new Color(2f, 2f, 2f, 0.9f);
                Add(new[] { c + new Vector2(-e.x, 0), c + new Vector2(e.x, 0) }, false, material);
                break;
            case Shape.Hidden:
                break;
        }

        sr.forceRenderingOff = true;
        LateUpdate();
    }

    void AddEye(Vector2 center, Vector2 e, Material material)
    {
        LineRenderer eye = Add(new[] { center + new Vector2(-e.x * 0.05f, 0), center + new Vector2(e.x * 0.05f, 0) }, false, material);
        eye.widthMultiplier = WireframeLevel.lineWidth * 1.6f;
    }

    LineRenderer Add(Vector2[] points, bool loop, Material material)
    {
        LineRenderer lr = WireframeLevel.MakeLine("Wire", transform, points, loop, Color.white, material, sr);
        lr.sortingOrder = sr.sortingOrder + 1;
        lines.Add(lr);
        return lr;
    }

    // Follow the sprite: on/off and color (orbs gray when used, crumbling platforms red while crumbling, etc.)
    void LateUpdate()
    {
        if (sr == null) return;
        bool visible = sr.enabled && sr.gameObject.activeInHierarchy;
        Color c = fixedColor ? baseColor : Glow(sr.color);
        foreach (LineRenderer lr in lines)
        {
            if (lr == null) continue;
            lr.enabled = visible;
            lr.startColor = lr.endColor = c;
        }
    }

    // Brighten the sprite's tint so dark tints (black, gray) still read on the dark background, then push it into HDR
    static Color Glow(Color tint)
    {
        Color c = Color.Lerp(tint, Color.white, 0.4f) * glow;
        c.a = tint.a;
        return c;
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
