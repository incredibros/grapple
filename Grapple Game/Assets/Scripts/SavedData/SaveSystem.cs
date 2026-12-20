using System;
using System.IO;
using System.Text;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SaveSystem : MonoBehaviour
{
    [Header("Save Settings")]
    [SerializeField] string fileName = "savefile.json";
    [SerializeField] bool useEncryption = true;
    [SerializeField] string encryptionKey = "SecretKey";

    string saveFilePath;
    
    // Keeps a running cache of the game data in memory
    public GameData Data { get; private set; } = new GameData();

    // The SaveSystem in the currently loaded scene (there is one tagged SaveManager in each scene)
    public static SaveSystem Current { get; private set; }

    // Set when a scene has a Player: the save system then restores and records progress for it
    Player player;
    Vector2? lastSavedCheckpoint;

    void Awake()
    {
        Current = this;
        saveFilePath = Path.Combine(Application.persistentDataPath, fileName);
        LoadGame();
    }

    void Start()
    {
        GameObject playerObject = GameObject.FindWithTag("Player");
        if (playerObject != null)
            player = playerObject.GetComponent<Player>();
        if (player != null)
            RestoreProgress();
    }

    void Update()
    {
        if (player == null) return;

        if (!MainMenu.GameIsPaused)
            player.tempData.GameTimer += Time.unscaledDeltaTime;

        // Autosave whenever a new checkpoint is reached
        if (player.tempData.LastCheckpoint != lastSavedCheckpoint)
        {
            lastSavedCheckpoint = player.tempData.LastCheckpoint;
            SaveCurrentRun();
        }
    }

    void OnApplicationQuit() => SaveCurrentRun();

    void OnApplicationPause(bool paused)
    {
        if (paused) SaveCurrentRun();
    }

    void OnDestroy()
    {
        // Leaving the scene (e.g. back to the main menu) saves too
        SaveCurrentRun();
        if (Current == this) Current = null;
    }

    #region Gameplay Progress
    // Puts the player back where the save says: level, checkpoint, crystals, deaths and play time
    void RestoreProgress()
    {
        // Totals carry across levels
        player.tempData.Crystals = Data.crystal;
        player.tempData.TotalDeaths = Data.totalDeaths;
        player.tempData.GameTimer = Data.gameTimer;

        string scene = SceneManager.GetActiveScene().name;
        if (Data.currentLevel != scene)
        {
            // The checkpoint belongs to a different level (or there is none): start this level from its spawn
            Data.currentLevel = scene;
            Data.hasCheckpoint = false;
            Data.visitedCheckpoints.Clear();
            return;
        }

        player.tempData.VisitedCheckpoints = new List<Vector2>(Data.visitedCheckpoints);

        if (Data.hasCheckpoint)
        {
            player.tempData.LastCheckpoint = Data.checkpoint;
            lastSavedCheckpoint = Data.checkpoint;
            player.transform.position = Data.checkpoint;
            Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.position = Data.checkpoint;
                rb.velocity = Vector2.zero;
            }
        }
    }

    // Copies the live run into the save file
    public void SaveCurrentRun()
    {
        if (player == null) return;

        Data.currentLevel = SceneManager.GetActiveScene().name;
        Data.crystal = player.tempData.Crystals;
        Data.totalDeaths = player.tempData.TotalDeaths;
        Data.gameTimer = player.tempData.GameTimer;
        Data.hasCheckpoint = player.tempData.LastCheckpoint.HasValue;
        if (Data.hasCheckpoint)
            Data.checkpoint = player.tempData.LastCheckpoint.Value;
        Data.visitedCheckpoints = player.tempData.VisitedCheckpoints != null
            ? new List<Vector2>(player.tempData.VisitedCheckpoints)
            : new List<Vector2>();
        WriteToFile();
    }

    public bool IsCrystalCollected(string id) => Data.collectedCrystals.Contains(id);

    public void MarkCrystalCollected(string id)
    {
        if (!Data.collectedCrystals.Contains(id))
            Data.collectedCrystals.Add(id);
        SaveCurrentRun();
    }

    public bool HasProgress => !string.IsNullOrEmpty(Data.currentLevel);

    // Wipes progress but keeps settings (for a "New Game" button)
    public void ResetProgress()
    {
        Data.crystal = 0;
        Data.currentLevel = null;
        Data.hasCheckpoint = false;
        Data.totalDeaths = 0;
        Data.gameTimer = 0f;
        Data.collectedCrystals.Clear();
        Data.visitedCheckpoints.Clear();
        WriteToFile();
    }
    #endregion

    // Saves gameplay progression data.
    public void SaveProgression(int crystalAmount, string levelString)
    {
        Data.crystal = crystalAmount;
        Data.currentLevel = levelString;
        WriteToFile();
    }

    // Saves the audio and visual configuration states.
    public void SaveSettings(float volume, int graphicsQuality, bool isFullscreen, int resolution)
    {
        Data.volume = volume;
        Data.graphicsQuality = graphicsQuality;
        Data.isFullscreen = isFullscreen;
        Data.resolution = resolution;
        WriteToFile();
    }

    /// Loads the file from disk or instantiates a fresh default template.
    public GameData LoadGame()
    {
        if (!File.Exists(saveFilePath))
        {
            Debug.LogWarning("No save file found. Creating default template.");
            Data = new GameData();
            return Data;
        }

        try
        {
            string jsonString = File.ReadAllText(saveFilePath);

            if (useEncryption)
                jsonString = EncryptDecrypt(jsonString);

            Data = JsonUtility.FromJson<GameData>(jsonString) ?? new GameData();
            if (Data.collectedCrystals == null)
                Data.collectedCrystals = new List<string>();
            if (Data.visitedCheckpoints == null)
                Data.visitedCheckpoints = new List<Vector2>();
            return Data;
        }
        catch (Exception e)
        {
            Debug.LogError($"Save file corrupted. Resetting data. Error: {e.Message}");
            Data = new GameData();
            return Data;
        }
    }

    private void WriteToFile()
    {
        try
        {
            string jsonString = JsonUtility.ToJson(Data, true);

            if (useEncryption)
                jsonString = EncryptDecrypt(jsonString);

            // Write to a temp file first, then swap it in, so a crash mid-save can't corrupt the save
            string tempPath = saveFilePath + ".tmp";
            File.WriteAllText(tempPath, jsonString);
            if (File.Exists(saveFilePath))
                File.Delete(saveFilePath);
            File.Move(tempPath, saveFilePath);
        }
        catch (Exception e)
        {
            Debug.LogError($"Failed to write game data to disk: {e.Message}");
        }
    }

    string EncryptDecrypt(string data)
    {
        // StringBuilder instead of string += (which copied the whole string for every character)
        StringBuilder result = new StringBuilder(data.Length);
        for (int i = 0; i < data.Length; i++)
        {
            result.Append((char)(data[i] ^ encryptionKey[i % encryptionKey.Length]));
        }
        return result.ToString();
    }

    [ContextMenu("Open Save Folder")]
    public void OpenSaveFolder()
    {
        System.Diagnostics.Process.Start(Application.persistentDataPath);
    }
}