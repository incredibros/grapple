using System.Collections;
using UnityEngine;

// Freeze frames ("hit stop"). Briefly sets Time.timeScale to 0 using real time, then restores it.
// Used at the start of a grapple, the start of a pull, and the end of a grapple to make them feel punchy.
// Never unpauses the game: if the pause menu opens during a freeze, the pause menu keeps control of timeScale.
public class HitStop : MonoBehaviour
{
    static HitStop instance;
    float freezeUntil;      // real time when the current freeze ends
    bool freezing;

    public static void Freeze(float seconds)
    {
        if (seconds <= 0f || MainMenu.GameIsPaused) return;

        if (instance == null)
        {
            GameObject go = new GameObject("HitStop");
            go.hideFlags = HideFlags.HideInHierarchy;
            instance = go.AddComponent<HitStop>();
        }
        instance.Begin(seconds);
    }

    void Begin(float seconds)
    {
        // Overlapping freezes extend instead of stacking
        freezeUntil = Mathf.Max(freezeUntil, Time.unscaledTime + seconds);
        if (!freezing)
            StartCoroutine(FreezeRoutine());
    }

    IEnumerator FreezeRoutine()
    {
        freezing = true;
        Time.timeScale = 0f;
        while (Time.unscaledTime < freezeUntil)
            yield return null;

        if (!MainMenu.GameIsPaused)
            Time.timeScale = 1f;
        freezing = false;
    }

    void OnDestroy()
    {
        if (instance == this && !MainMenu.GameIsPaused)
            Time.timeScale = 1f;
    }
}
