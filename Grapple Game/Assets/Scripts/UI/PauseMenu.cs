using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;

public class PauseMenu : MonoBehaviour
{
    [SerializeField] SettingsMenu settingsMenu;

    Player player;
    UIDocument pauseDocument;
    VisualElement pauseVE;

    Button resumeButton;
    Button restartButton;
    Button optionsButton;
    Button mainMenuButton;

    Label crystalLabel;

    // Checkpoints list
    Button checkpointsButton;
    Button checkpointBackButton;
    VisualElement actions;
    VisualElement checkpointPanel;
    ScrollView checkpointList;

    void Awake()
    {
        player = GameObject.FindWithTag("Player").GetComponent<Player>();

        pauseDocument = GetComponent<UIDocument>();

        FindElements();
    }

    void Start()
    {
        pauseVE.style.display = DisplayStyle.None;
    }

    void FindElements()
    {
        pauseVE = pauseDocument.rootVisualElement;
        resumeButton = pauseVE.Q<Button>("Resume");
        restartButton = pauseVE.Q<Button>("Restart");
        optionsButton = pauseVE.Q<Button>("Options");
        mainMenuButton = pauseVE.Q<Button>("MainMenu");
        crystalLabel = pauseVE.Q<Label>("Crystal");
        checkpointsButton = pauseVE.Q<Button>("Checkpoints");
        checkpointBackButton = pauseVE.Q<Button>("CheckpointBack");
        actions = pauseVE.Q<VisualElement>("Actions");
        checkpointPanel = pauseVE.Q<VisualElement>("CheckpointPanel");
        checkpointList = pauseVE.Q<ScrollView>("CheckpointList");
    }

    void Update()
    {
        crystalLabel.text = player.tempData.Crystals.ToString();
    }

    public void LoadScreen()
    {
        pauseVE.style.display = DisplayStyle.Flex;
        ShowCheckpoints(false);
        MainMenu.GameIsPaused = true;
        Time.timeScale = 0f;

        StartCoroutine(FocusFirstButtonNextFrame());
    }

    #region Event Handlers
    public void OnMenuDown(InputAction.CallbackContext context)
    {
        if (context.performed)
        {
            if (pauseVE.style.display == DisplayStyle.Flex)
            {
                ResumeGame();
            }
            else
            {
                LoadScreen();
            }
        }
    }

    public void OnCancelDown(InputAction.CallbackContext context)
    {
        if (context.performed)
        {
            if (pauseVE.style.display == DisplayStyle.Flex)
            {
                // Back out of the checkpoint list first, then close the menu
                if (checkpointPanel != null && checkpointPanel.style.display == DisplayStyle.Flex)
                    ShowCheckpoints(false);
                else
                    ResumeGame();
            }
        }
    }

    #region Checkpoints
    void OpenCheckpoints() => ShowCheckpoints(true);
    void CloseCheckpoints() => ShowCheckpoints(false);

    void ShowCheckpoints(bool show)
    {
        if (checkpointPanel == null || actions == null) return;
        actions.style.display = show ? DisplayStyle.None : DisplayStyle.Flex;
        checkpointPanel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;

        if (show)
        {
            BuildCheckpointList();
        }
        else if (checkpointsButton != null && pauseVE.style.display == DisplayStyle.Flex)
        {
            checkpointsButton.Focus();
        }
    }

    void BuildCheckpointList()
    {
        checkpointList.Clear();
        List<Vector2> visited = player.tempData.VisitedCheckpoints;

        if (visited == null || visited.Count == 0)
        {
            Label none = new Label("No checkpoints reached yet");
            none.AddToClassList("body-text");
            checkpointList.Add(none);
            checkpointBackButton.Focus();
            return;
        }

        Button first = null;
        for (int i = 0; i < visited.Count; i++)
        {
            Vector2 target = visited[i];
            bool current = player.tempData.LastCheckpoint.HasValue && player.tempData.LastCheckpoint.Value == target;
            Button b = new Button(() => TeleportTo(target));
            b.text = "Checkpoint " + (i + 1) + (current ? "  (current)" : "");
            b.AddToClassList("buttons");
            checkpointList.Add(b);
            if (first == null) first = b;
        }
        first.Focus();
    }

    void TeleportTo(Vector2 checkpoint)
    {
        ResumeGame();
        player.events.OnTeleport?.Invoke(checkpoint);
        player.events.OnRespawn?.Invoke();   // resets held crystals, broken walls and plays the respawn effect
    }
    #endregion

    IEnumerator FocusFirstButtonNextFrame()
    {
        yield return new WaitForEndOfFrame();
        resumeButton.Focus();
    }

    void ResumeGame()
    {
        pauseVE.style.display = DisplayStyle.None;
        MainMenu.GameIsPaused = false;
        Time.timeScale = 1f;
    }

    void RestartGame()
    {
        pauseVE.style.display = DisplayStyle.None;
        player.events.OnDeath?.Invoke();
        MainMenu.GameIsPaused = false;
        Time.timeScale = 1f;
    }

    void OptionsGame()
    {
        pauseVE.style.display = DisplayStyle.None;
        settingsMenu.LoadScreen();
    }

    void MainMenuGame()
    {
        pauseVE.style.display = DisplayStyle.None;
        Time.timeScale = 1f;
        MainMenu.GameIsPaused = false;
        // Save now: once the scene unloads the player is already gone and there is nothing left to save
        if (SaveSystem.Current != null) SaveSystem.Current.SaveCurrentRun();
        SceneManager.LoadScene("MainMenu");
    }
    #endregion

    #region Events
    void OnEnable()
    {
        resumeButton.clicked += ResumeGame;
        restartButton.clicked += RestartGame;
        optionsButton.clicked += OptionsGame;
        mainMenuButton.clicked += MainMenuGame;
        if (checkpointsButton != null) checkpointsButton.clicked += OpenCheckpoints;
        if (checkpointBackButton != null) checkpointBackButton.clicked += CloseCheckpoints;
    }

    void OnDisable()
    {
        resumeButton.clicked -= ResumeGame;
        restartButton.clicked -= RestartGame;
        optionsButton.clicked -= OptionsGame;
        mainMenuButton.clicked -= MainMenuGame;
        if (checkpointsButton != null) checkpointsButton.clicked -= OpenCheckpoints;
        if (checkpointBackButton != null) checkpointBackButton.clicked -= CloseCheckpoints;
    }
    #endregion
}
