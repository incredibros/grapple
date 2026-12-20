using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class GameData
{
    // Bump this if the save layout changes in a way old saves can't load
    public int saveVersion = 2;

    // Progress
    public int crystal;
    public string currentLevel;
    public bool hasCheckpoint;
    public Vector2 checkpoint;
    // Checkpoints reached in currentLevel, in order (pause menu > Checkpoints)
    public List<Vector2> visitedCheckpoints = new List<Vector2>();
    public int totalDeaths;
    public float gameTimer;
    // IDs of crystals already collected, so they don't come back after reloading (see Crystal.SaveId)
    public List<string> collectedCrystals = new List<string>();

    // Settings
    public float volume = 1.0f;
    public int graphicsQuality = 0;
    public int resolution = 0;
    public bool isFullscreen = false;
}
