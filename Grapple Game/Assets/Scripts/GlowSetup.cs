using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Makes white things glow (the tether, UI-white objects, anything with HDR color above 1).
// Runs automatically after every scene loads: if the scene has no post processing Volume, it adds a global
// one with Bloom, and turns post processing on for the main camera. No scene setup needed.
// To tune it by hand instead, add your own Volume to the scene; this script then leaves the scene alone.
public static class GlowSetup
{
    public static float intensity = 1.2f;
    public static float threshold = 0.9f;
    public static float scatter = 0.6f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            if (data != null)
                data.renderPostProcessing = true;
        }

        if (Object.FindObjectOfType<Volume>() != null) return;

        GameObject go = new GameObject("Glow Volume (auto)");
        Volume volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = -10f;

        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        Bloom bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(intensity);
        bloom.threshold.Override(threshold);
        bloom.scatter.Override(scatter);
        volume.sharedProfile = profile;
    }
}
