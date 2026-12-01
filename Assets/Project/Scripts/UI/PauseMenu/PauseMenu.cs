using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// =====================================================================
// PauseMenu  =  the in-game pause menu ("Relics Beyond Kingdoms")
//
// Drop the "Pause Menu" prefab into any level. That's it.
//
//   Esc            -> pause / resume (from a sub page: back to the list first)
//   While paused   -> time and sounds stop, the mouse is free, and the
//                     player's controls are switched off
//
// MODULAR
//   - Each button has a PauseMenuButton: pick what it does in the Inspector
//     (Resume, open a page, Main Menu, Quit, or your own Custom event).
//     To add a button: duplicate one in the button list and change it.
//   - Each sub screen (Inventory, Quests, Settings) is a PauseMenuPage.
//     Build its content inside the page object.
//   - Chapter line and footer text are set per level in the Inspector.
//   - Other scripts can call PauseMenu.Instance.Pause() / Resume(), check
//     PauseMenu.IsPaused, or listen to On Paused / On Resumed.
// =====================================================================

public class PauseMenu : MonoBehaviour
{
    public static PauseMenu Instance { get; private set; }

    /// True while the game is paused by this menu.
    public static bool IsPaused { get; private set; }

    [Header("Open / close")]
    [SerializeField] private KeyCode toggleKey = KeyCode.Escape;

    [Tooltip("Stop time while paused (enemies, physics, animations freeze).")]
    [SerializeField] private bool pauseTime = true;

    [Tooltip("Pause all sounds while paused.")]
    [SerializeField] private bool pauseAudio = true;

    [Tooltip("Open the menu as soon as the scene starts (used by the Pause Menu preview scene).")]
    [SerializeField] private bool openOnStart = false;

    [Tooltip("Fade in / out time (real seconds).")]
    [SerializeField] private float fadeTime = 0.15f;

    [Header("Text (set per level)")]
    [SerializeField] private string gameTitle = "RELICS BEYOND KINGDOMS";
    [SerializeField] private string chapterText = "CHAPTER I: Kingdom of life";
    [SerializeField] private string footerText = "Your journey is saved at the last shrine.";

    [Header("Main Menu button")]
    [Tooltip("Scene loaded by the Main Menu button. It must be in Build Settings.")]
    [SerializeField] private string mainMenuScene = "";

    [Header("While paused, also switch off (optional)")]
    [Tooltip("Extra scripts to switch off while paused.")]
    [SerializeField] private List<Behaviour> disableWhilePaused = new List<Behaviour>();

    [Tooltip("Switches off these scripts on the player / in the scene automatically (by type name), so the player can't attack, move the camera, drink flasks or lock on while paused.")]
    [SerializeField] private string[] autoDisableTypes =
    {
        "PlayerController", "ThirdPersonController", "PlayerInput",
        "HealingFlaskSystem", "LockOnManager"
    };

    [Serializable]
    public class PageHotkey
    {
        public KeyCode key = KeyCode.I;
        public PauseMenuPage page;
    }

    [Header("Hotkeys that open a page straight from the game")]
    [Tooltip("e.g. I = Inventory. Pressing the key again (or Esc) goes back to the game.")]
    [SerializeField] private List<PageHotkey> pageHotkeys = new List<PageHotkey>();

    [Header("Full-screen pages (Inventory)")]
    [Tooltip("Hidden while a page marked 'Full Screen' is open (the small panel and the game title).")]
    [SerializeField] private GameObject[] hideOnFullScreenPage;

    [Header("Events")]
    [SerializeField] private UnityEvent onPaused;
    [SerializeField] private UnityEvent onResumed;

    [Header("References (inside the prefab)")]
    [SerializeField] private CanvasGroup menuGroup;
    [SerializeField] private TMP_Text titleLabel;
    [SerializeField] private TMP_Text chapterLabel;
    [SerializeField] private TMP_Text footerLabel;
    [SerializeField] private PauseMenuPage mainPage;
    [SerializeField] private PauseMenuPage[] pages;

    public event Action Paused;
    public event Action Resumed;

    private PauseMenuPage currentPage;
    private bool openedDirectly;

    public PauseMenuPage CurrentPage { get { return currentPage; } }
    private float savedTimeScale = 1f;
    private CursorLockMode savedLock;
    private bool savedCursorVisible;
    private readonly List<Behaviour> switchedOff = new List<Behaviour>();
    private Coroutine fade;

    // =================================================================

    private void Awake()
    {
        Instance = this;

        ApplyTexts();
        EnsureEventSystem();

        if (menuGroup != null)
        {
            menuGroup.alpha = 0f;
            menuGroup.gameObject.SetActive(false);
        }
    }

    private void Start()
    {
        if (openOnStart)
            Pause();
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        // leaving the scene while paused: never leave the game frozen or muted
        if (IsPaused)
        {
            IsPaused = false;

            if (pauseTime)
                Time.timeScale = savedTimeScale;

            if (pauseAudio)
                AudioListener.pause = false;

            SwitchGameplayBackOn();
        }

        Instance = null;
    }

    private void OnValidate()
    {
        ApplyTexts();
    }

    private void Update()
    {
        // a shop window is open: Esc closes the shop, not this menu
        if (ShopUI.BlocksInput)
            return;

        // the Settings screen handles its own keys (Esc closes it, not this menu)
        if (SettingsScreen.IsOpen)
            return;

        if (GameInput.Down(toggleKey, Act.Pause) || (IsPaused && GameInput.PadDown(Act.Cancel)))
        {
            if (!IsPaused)
                Pause();
            else if (currentPage != null && currentPage != mainPage)
                Back();
            else
                Resume();
        }
        else
        {
            foreach (PageHotkey hotkey in pageHotkeys)
            {
                if (hotkey == null || hotkey.page == null || !GameInput.Down(hotkey.key, IsPaused ? Act.None : GameInput.ActForKey(hotkey.key.ToString())))
                    continue;

                if (!IsPaused)
                    OpenPageDirect(hotkey.page);
                else if (currentPage == hotkey.page)
                    Resume();

                break;
            }
        }

        // controller: D-pad / stick moves between buttons, A / Cross presses
        if (IsPaused)
            GameInput.NavigateUI();

        // keep the mouse free while the menu is open (player scripts may try to re-lock it)
        if (IsPaused)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    // =================================================================
    // PUBLIC
    // =================================================================

    public void TogglePause()
    {
        if (IsPaused) Resume();
        else Pause();
    }

    public void Pause()
    {
        if (IsPaused)
            return;

        IsPaused = true;

        if (pauseTime)
        {
            savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
        }

        if (pauseAudio)
            AudioListener.pause = true;

        savedLock = Cursor.lockState;
        savedCursorVisible = Cursor.visible;

        SwitchOffGameplay();

        if (menuGroup != null)
        {
            menuGroup.gameObject.SetActive(true);
            Fade(1f);
        }

        ShowPage(mainPage);

        if (onPaused != null) onPaused.Invoke();
        if (Paused != null) Paused();
    }

    public void Resume()
    {
        if (!IsPaused)
            return;

        IsPaused = false;

        if (pauseTime)
            Time.timeScale = savedTimeScale;

        if (pauseAudio)
            AudioListener.pause = false;

        SwitchGameplayBackOn();

        Cursor.lockState = savedLock;
        Cursor.visible = savedCursorVisible;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        Fade(0f);

        if (onResumed != null) onResumed.Invoke();
        if (Resumed != null) Resumed();
    }

    /// Shows one page (the button list or a sub page like Inventory).
    public void ShowPage(PauseMenuPage page)
    {
        if (page == null)
            page = mainPage;

        if (mainPage != null)
            mainPage.SetVisible(mainPage == page);

        if (pages != null)
        {
            foreach (PauseMenuPage p in pages)
            {
                if (p != null && p != mainPage)
                    p.SetVisible(p == page);
            }
        }

        currentPage = page;

        if (page == mainPage)
            openedDirectly = false;

        bool fullScreen = page != null && page.FullScreen;

        if (hideOnFullScreenPage != null)
        {
            foreach (GameObject go in hideOnFullScreenPage)
            {
                if (go != null) go.SetActive(!fullScreen);
            }
        }

        if (page != null)
            page.SelectFirst();
    }

    /// Back to the button list.
    /// Back to the button list (or straight back to the game if the page was opened with its hotkey).
    public void Back()
    {
        if (openedDirectly)
            Resume();
        else
            ShowPage(mainPage);
    }

    /// Pauses and opens a page directly (e.g. the I key opens the Inventory).
    public void OpenPageDirect(PauseMenuPage page)
    {
        if (!IsPaused)
            Pause();

        ShowPage(page);
        openedDirectly = page != mainPage;
    }

    public void GoToMainMenu()
    {
        if (string.IsNullOrEmpty(mainMenuScene))
        {
            Debug.LogWarning("PauseMenu: set 'Main Menu Scene' in the Inspector (and add that scene to Build Settings).", this);
            return;
        }

        Resume();
        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuScene);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// Called by PauseMenuButton.
    public void HandleButton(PauseMenuButton button)
    {
        switch (button.Action)
        {
            case PauseMenuButton.ButtonAction.Resume: Resume(); break;
            case PauseMenuButton.ButtonAction.OpenPage: ShowPage(button.Page); break;
            case PauseMenuButton.ButtonAction.Back: Back(); break;
            case PauseMenuButton.ButtonAction.MainMenu: GoToMainMenu(); break;
            case PauseMenuButton.ButtonAction.QuitGame: QuitGame(); break;
        }
    }

    // =================================================================
    // INTERNAL
    // =================================================================

    private void ApplyTexts()
    {
        if (titleLabel != null) titleLabel.text = gameTitle;
        if (chapterLabel != null)
        {
            // the chapter you're in, from the Quest Journal (falls back to the Inspector text)
            ChapterInfo chapter = Chapters.Count > 0 ? Chapters.Current : null;
            chapterLabel.text = chapter != null ? "CHAPTER " + chapter.number + ": " + chapter.title : chapterText;
        }
        if (footerLabel != null) footerLabel.text = footerText;
    }

    public void SetChapter(string chapter)
    {
        chapterText = chapter;
        ApplyTexts();
    }

    private void SwitchOffGameplay()
    {
        switchedOff.Clear();

        foreach (Behaviour b in disableWhilePaused)
            TurnOff(b);

        if (autoDisableTypes == null || autoDisableTypes.Length == 0)
            return;

        var names = new HashSet<string>(autoDisableTypes);

        foreach (Behaviour b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
        {
            if (b != null && names.Contains(b.GetType().Name) && !b.transform.IsChildOf(transform))
                TurnOff(b);
        }
    }

    private void TurnOff(Behaviour b)
    {
        if (b == null || !b.enabled)
            return;

        b.enabled = false;
        switchedOff.Add(b);
    }

    private void SwitchGameplayBackOn()
    {
        foreach (Behaviour b in switchedOff)
        {
            if (b != null)
                b.enabled = true;
        }

        switchedOff.Clear();
    }

    private void Fade(float target)
    {
        if (menuGroup == null)
            return;

        if (fade != null)
            StopCoroutine(fade);

        fade = StartCoroutine(FadeRoutine(target));
    }

    private IEnumerator FadeRoutine(float target)
    {
        menuGroup.interactable = target > 0.5f;
        menuGroup.blocksRaycasts = target > 0.5f;

        float start = menuGroup.alpha;
        float t = 0f;

        while (t < fadeTime)
        {
            t += Time.unscaledDeltaTime;
            menuGroup.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(t / Mathf.Max(0.001f, fadeTime)));
            yield return null;
        }

        menuGroup.alpha = target;

        if (target <= 0f)
            menuGroup.gameObject.SetActive(false);

        fade = null;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null)
            return;

        GameObject es = new GameObject("EventSystem", typeof(EventSystem));

        // new Input System UI module if the project uses it, otherwise the classic one
        Type inputSystemModule = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");

        if (inputSystemModule != null)
            es.AddComponent(inputSystemModule);
        else
            es.AddComponent<StandaloneInputModule>();
    }
}
