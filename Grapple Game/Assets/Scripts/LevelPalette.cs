using UnityEngine;

// Every color of the flat look in one place (level, objects, player). Change them here.
// Keep fills at 1 or below: anything brighter than GlowSetup.threshold (0.9) glows, so bright fills glow a little.
public static class LevelPalette
{
    public static Color background = new Color(0.03f, 0.03f, 0.05f, 1f);

    public static Color ground = Hex(0x3B3F4A);
    public static Color groundEdge = Hex(0xC8C8DC);
    public static Color hazard = Hex(0xE04848);
    public static Color semiSolid = Hex(0xF0A040);

    public static Color checkpoint = Hex(0x40D060);
    public static Color crystal = Hex(0xD040E0);
    public static Color orb = Hex(0x4090F0);
    public static Color spring = Hex(0xF0D040);
    public static Color crumbling = Hex(0x9098A8);
    public static Color anchor = Hex(0xC8C8D0);      // pegs, pitons, flingers and anything else

    public static Color player = Hex(0xF2F2F2);
    public static Color playerEdge = Hex(0x60E0FF);
    public static Color playerEyes = Hex(0x10121A);
    public static Color playerEdgeNoGrapple = Color.black;   // the player's edge while you can't grapple or pull
    public static Color aimIndicator = Color.white;          // the circle where a grapple would go
    public static Color aimLine = new Color(2f, 2f, 2f, 0.9f);
    public static Color dashTrail = Hex(0x60E0FF);
    public static float dashTrailAlpha = 0.5f;

    // A lighter version of a fill color, for its edge
    public static Color Edge(Color fill)
    {
        Color c = Color.Lerp(fill, Color.white, 0.45f);
        c.a = fill.a;
        return c;
    }

    static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
}
