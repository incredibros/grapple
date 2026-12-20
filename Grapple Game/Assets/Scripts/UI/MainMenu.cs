using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    [SerializeField] SettingsMenu settingsMenu;
    [SerializeField] CreditsMenu creditsMenu;
    [HideInInspector] public static bool GameIsPaused;

    UIDocument mainMenuDocument;
    VisualElement mainMenuVE;

    Button playButton;      // "Continue", only shown when there is a save
    Button newGameButton;
    Button optionsButton;
    Button creditsButton;
    Button quitButton;

    // "Erase your progress?" box
    VisualElement actions;
    VisualElement confirmPanel;
    Button confirmYesButton;
    Button confirmNoButton;
    int confirmClosedFrame = -1;

    void Awake()
    {
        GameIsPaused = true;

        mainMenuDocument = GetComponent<UIDocument>();

        FindElements();
    }

    void Start()
    {
        LoadScreen();
    }

    void FindElements()
    {
        mainMenuVE = mainMenuDocument.rootVisualElement;
        playButton = mainMenuVE.Q<Button>("Play");
        newGameButton = mainMenuVE.Q<Button>("NewGame");
        optionsButton = mainMenuVE.Q<Button>("Options");
        creditsButton = mainMenuVE.Q<Button>("Credits");
        quitButton = mainMenuVE.Q<Button>("Quit");
        actions = mainMenuVE.Q<VisualElement>("Actions");
        confirmPanel = mainMenuVE.Q<VisualElement>("NewGameConfirm");
        confirmYesButton = mainMenuVE.Q<Button>("NewGameYes");
        confirmNoButton = mainMenuVE.Q<Button>("NewGameNo");
    }

    public void LoadScreen()
    {
        mainMenuVE.style.display = DisplayStyle.Flex;
        playButton.text = "Continue";
        playButton.style.display = HasSave ? DisplayStyle.Flex : DisplayStyle.None;
        ShowConfirm(false);
    }

    bool HasSave => SaveSystem.Current != null && SaveSystem.Current.HasProgress;

    void ShowConfirm(bool show)
    {
        actions.style.display = show ? DisplayStyle.None : DisplayStyle.Flex;
        confirmPanel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;

        if (show) confirmNoButton.Focus();
        else if (HasSave) playButton.Focus();
        else newGameButton.Focus();
    }

    void LoadAsync()
    {
        // Continue from the level in the save file if there is one, otherwise start at "Game"
        string level = "Game";
        SaveSystem save = SaveSystem.Current;
        if (save != null && save.HasProgress && Application.CanStreamedLevelBeLoaded(save.Data.currentLevel))
            level = save.Data.currentLevel;

        AsyncOperation operation = SceneManager.LoadSceneAsync(level);
        /*operation.allowSceneActivation = false;

        loadingSlider.minValue = 0f;
        loadingSlider.maxValue = 1f;
        loadingSlider.value = 0f;
        progressText.text = "0%";

        yield return null;

        while (!operation.isDone)
        {
            float progressValue = Mathf.Clamp01(operation.progress / 0.9f);

            loadingSlider.value = progressValue;

            progressText.text = Mathf.RoundToInt(progressValue * 100f) + "%";

            if (operation.progress >= 0.9f)
            {
                operation.allowSceneActivation = true;
            }
            
            yield return null;
        }*/
    }

    #region Event Handlers
    void PlayGame()
    {
        GameIsPaused = false;
        LoadAsync();
    }

    void NewGame()
    {
        if (HasSave) ShowConfirm(true);
        else PlayGame();
    }

    void ConfirmNewGame()
    {
        SaveSystem.Current.ResetProgress();
        PlayGame();
    }

    void CancelNewGame() => ShowConfirm(false);

    // Esc or the controller's back button
    void OnCancel(NavigationCancelEvent evt) => CloseConfirm();

    // True if Esc was used up by closing the "Erase your progress?" box.
    // SettingsMenu asks first, because Esc on the title screen also opens the options
    public bool CloseConfirm()
    {
        if (confirmPanel.style.display == DisplayStyle.Flex)
        {
            CancelNewGame();
            confirmClosedFrame = Time.frameCount;
        }
        return confirmClosedFrame == Time.frameCount;
    }

    void OptionsGame()
    {
        mainMenuVE.style.display = DisplayStyle.None;
        settingsMenu.LoadScreen();
    }

    void CreditsGame()
    {
        mainMenuVE.style.display = DisplayStyle.None;
        creditsMenu.LoadScreen();
    }

    void QuitGame()
    {
        GameIsPaused = false;
        Debug.Log("Quit");
        Application.Quit();
    }
    #endregion

    #region Events
    void OnEnable()
    {
        playButton.clicked += PlayGame;
        newGameButton.clicked += NewGame;
        confirmYesButton.clicked += ConfirmNewGame;
        confirmNoButton.clicked += CancelNewGame;
        mainMenuVE.RegisterCallback<NavigationCancelEvent>(OnCancel);
        optionsButton.clicked += OptionsGame;
        creditsButton.clicked += CreditsGame;
        quitButton.clicked += QuitGame;
    }

    void OnDisable()
    {
        playButton.clicked -= PlayGame;
        newGameButton.clicked -= NewGame;
        confirmYesButton.clicked -= ConfirmNewGame;
        confirmNoButton.clicked -= CancelNewGame;
        mainMenuVE.UnregisterCallback<NavigationCancelEvent>(OnCancel);
        optionsButton.clicked -= OptionsGame;
        creditsButton.clicked -= CreditsGame;
        quitButton.clicked -= QuitGame;
    }
    #endregion
}
