using UnityEditor;
using UnityEngine;

// Tools > Dark Delvers > Restyle Particles: gives the gun shot and landing particles the flat look.
// Solid squares with no texture, colors from LevelPalette. Timing, size and shape are left as they are.
// Run it again after changing the palette colors.
public static class FlatParticles
{
    const string folder = "Assets/Graphics/ParticleSystems/";
    const string materialPath = folder + "FlatParticle.mat";

    [MenuItem("Tools/Dark Delvers/Restyle Particles")]
    public static void Run()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            Shader shader = Shader.Find("DarkDelvers/FlatColor");
            if (shader == null) { Debug.LogError("FlatParticles: DarkDelvers/FlatColor shader not found"); return; }
            material = new Material(shader) { name = "FlatParticle" };
            AssetDatabase.CreateAsset(material, materialPath);
        }

        // Gun shot: white and the player's edge color. Landing dust: the ground's edge color and white, fading out
        Restyle(folder + "GunShotEffect.prefab", material, Color.white, LevelPalette.playerEdge, false);
        Restyle(folder + "GroundCollisionEffect.prefab", material, LevelPalette.groundEdge, Color.white, true);
        AssetDatabase.SaveAssets();
    }

    static void Restyle(string path, Material material, Color a, Color b, bool fadeOut)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);

            ParticleSystem.TextureSheetAnimationModule sheet = ps.textureSheetAnimation;
            sheet.enabled = false;

            if (fadeOut)
            {
                ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
                col.enabled = true;
                Gradient g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
                col.color = new ParticleSystem.MinMaxGradient(g);
            }

            ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = material;
            r.trailMaterial = null;
        }
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log("FlatParticles: restyled " + path);
    }
}
