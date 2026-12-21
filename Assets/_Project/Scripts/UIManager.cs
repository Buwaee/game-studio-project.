// Written with AI assistance (Claude); to be reviewed by Baha.
// The game's main interface (uGUI + TextMeshPro), built entirely from code at runtime; nothing is laid out in the scene
// or in a prefab. It creates itself if there is a GameManager in the scene (RuntimeInitializeOnLoadMethod).
// Screens: main menu → case file → interrogation (partner panel, suspect panel, bottom bar) → result.
// The menu, how to play, pause and credits screens are in UIManager.Menus.cs and the UI/Screens folder.
// Contract: no game logic here. The interface only listens to GameManager events and calls its public
// methods (StartInterrogation, SubmitQuestion, SubmitChoice, SubmitAccusation,
// SubmitAccusationChoice, RestartGame, SetPaused). It subscribes in OnEnable and unsubscribes in OnDisable.
//
// ---- Taken from Eren's interface (origin/main 41a7dd0) ----
//  * Layout: "PARTNER DETECTIVE" hint panel on the left; "INTERROGATION ROOM" on the right (portrait, name, chat bubbles);
//    input box, ASK, ACCUSE and the "LAWYER ETA" timer at the bottom; player bubble on the right, suspect bubble on the left.
//  * Look: bg_interrogation_room.png is the background of every screen; colors come from Eren's drawings (NoirArt) and
//    timer colors from Eren's code (UITheme.TimerNormal / TimerUrgent: normal .92/.88/.78, last 30 s .88/.22/.20).
//  * Behavior: screen shake (0.25 s / 8, UITheme), the "Waiting for response..." state and the TR/EN language
//    button (LocalizationManager; default English). Prepared case texts are
//    translated to Turkish with SuspectText; answers the AI has already written are not translated.
//  * Images: three silhouettes on the main menu; the 1 pixel light edge line of the PNGs is hidden by enlarging and cropping the image.
// Eren's UIManager.cs file was not copied as is: it expected scene wiring and did not fit our GameManager
// (GameOverReason, evidence cards, prepared questions, mood). This file keeps our functionality.

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GameStudio
{
    public partial class UIManager : MonoBehaviour
    {
        // ---- Layout (1920x1080 reference units) ----
        private const float Margin = 24f;
        private const float HeaderHeight = 56f;
        private const float BottomBarOnline = 150f;
        private const float BottomBarOffline = 330f;
        private const float PartnerWidth = 430f;
        private const float PartnerNameHeight = 76f;                 // partner name: at most two lines
        private const float PartnerNameShift = PartnerNameHeight - 40f; // downward shift compared with the old single-line name
        private const float Gap = 16f;
        private const float PortraitWidth = 256f;   // width of the portrait column (largest portrait)
        private const float PortraitHeight = 320f;  // largest portrait height (4:5)
        private const float PortraitMinHeight = 120f;
        private const float PortraitTop = 28f;
        private const float PortraitInfoGap = 16f;
        private const float InfoBottom = 16f;
        private const float InfoMinHeight = 230f;   // guaranteed space for name (2 lines) + role (3 lines) + mood
        private const float RoomLabelX = 580f;
        private const float BadgeWidth = 560f;
        private const float HeaderButtonsWidth = UITheme.LangButtonWidth + 12f + UITheme.PauseHeaderButtonWidth + 12f; // PAUSE + TR/EN + gaps
        private const float TimerBlockWidth = 270f;
        private const float BarButtonWidth = 230f;

        // ---- Behavior ----
        private const float DangerSeconds = UITheme.UrgentSeconds; // Eren: last 30 s red
        private const float FlashPeak = 0.55f;
        private const int MaxChatEntries = 200;
        private const float CaseFileEnterDelay = 0.4f; // so Enter does not start by accident as soon as the case file opens

        // ---- Player-visible texts: from the LocalizationManager table (default English) ----
        private const string GameTitle = "TRUTH OR LIES NOIR";
        private static string RulesText { get { return LocalizationManager.Get("ui_rules"); } }
        private static string NoApiText { get { return LocalizationManager.Get("ui_no_api"); } }
        private static string NoApiNoQuestionsText { get { return LocalizationManager.Get("ui_no_api_no_q"); } }
        private static string PartnerWaitingText { get { return LocalizationManager.Get("ui_partner_waiting"); } }
        private static string NoChoicesText { get { return LocalizationManager.Get("ui_no_choices"); } }
        private static string AccusePromptText { get { return LocalizationManager.Get("ui_accuse_prompt"); } }
        private static string AccuseOptionsPromptText { get { return LocalizationManager.Get("ui_accuse_options_prompt"); } }
        private static string AccuseWarningText { get { return LocalizationManager.Get("ui_accuse_warning"); } }
        private static string WeighingText { get { return LocalizationManager.Get("ui_weighing"); } }
        private static string WaitSuspectText { get { return LocalizationManager.Get("ui_wait_suspect"); } }
        private static string ClockRunningText { get { return LocalizationManager.Get("ui_clock_running"); } }
        private static string InterviewStartText { get { return LocalizationManager.Get("ui_interview_start"); } }

        private enum ChatKind { Detective, Suspect, Accusation, System, Error }

        // The case file view is built in two places: the opening screen and the window opened during the interrogation.
        private class CaseFileView
        {
            public TextMeshProUGUI name;
            public TextMeshProUGUI role;
            public TextMeshProUGUI summary;
            public TextMeshProUGUI evidenceHeading;
            public TextMeshProUGUI evidence;
            public TextMeshProUGUI status;
            public ScrollRect scroll;
        }

        private GameManager gm;
        private bool built;
        private bool subscribed;

        // State coming from events
        private GameState state = GameState.CaseFile;
        private float remaining;
        private bool busy;
        private bool offline;
        private bool accusationPending; // accusation accepted, waiting for the verdict
        private bool hasReason;
        private GameOverReason reason;
        private string lastAccusation;
        private string dialogError;
        private string screenError;
        private float stateShownTime;
        private bool pendingFocus;
        private int lastSubmitFrame = -1;
        private int chatScrollFrames;
        private int hintScrollFrames;
        private float flashAlpha;
        private Coroutine shakeRoutine;
        private int shownSeconds = -1;
        private int shownDots = -1;

        // ---- Root ----
        private RectTransform shakeRoot;
        private Image flashImage;
        private GameObject caseFileScreen;
        private GameObject interrogationScreen;
        private GameObject resultScreen;
        private CaseFileView caseFileView;

        // ---- Interrogation screen ----
        private GameObject offlineBadge;
        private RectTransform partnerPanel;
        private RectTransform suspectPanel;
        private RectTransform bottomBar;
        private TextMeshProUGUI partnerTitle;
        private TextMeshProUGUI partnerSub;
        private Button pauseButton;
        private ScrollRect hintsScroll;
        private RectTransform hintsContent;
        private TextMeshProUGUI hintsEmpty;
        private readonly List<TextMeshProUGUI> hintTexts = new List<TextMeshProUGUI>();
        private readonly List<string> hintRaw = new List<string>();          // hint text without quotes, in the same order as hintTexts
        private readonly List<ChatLine> chatLines = new List<ChatLine>();    // chat lines to be retranslated when the language changes

        // A line shown in the chat: prepared texts are translated to the new language when the language changes.
        private class ChatLine
        {
            public ChatKind kind;
            public TextMeshProUGUI speaker;
            public TextMeshProUGUI body;
            public string text;
        }
        private RectTransform portraitBox;
        private RectTransform infoColumn;
        private float laidOutPanelHeight = -1f;
        private Image portraitImage;
        private Image portraitFrame;
        private TextMeshProUGUI suspectName;
        private TextMeshProUGUI suspectRole;
        private TextMeshProUGUI moodText;
        private ScrollRect chatScroll;
        private RectTransform chatContent;
        private TextMeshProUGUI typingText;
        private TextMeshProUGUI timerText;
        private Button caseFileButton;
        private Button accuseButton;
        private TextMeshProUGUI accuseButtonLabel;
        private GameObject onlineGroup;
        private GameObject offlineGroup;
        private TMP_InputField questionInput;
        private Button askButton;
        private TextMeshProUGUI charCounter;
        private RectTransform choicesContent;
        private ScrollRect choicesScroll;
        private TextMeshProUGUI noChoices;
        private readonly List<Button> choiceButtons = new List<Button>();
        private readonly List<string> choiceIds = new List<string>();

        // ---- Windows ----
        private GameObject caseOverlay;
        private CaseFileView overlayView;
        private GameObject accuseDialog;
        private TextMeshProUGUI accusePrompt;
        private TMP_InputField accuseInput;
        private GameObject accuseOptionsRoot;
        private RectTransform accuseOptionsContent;
        private readonly List<Button> optionButtons = new List<Button>();
        private readonly List<TextMeshProUGUI> optionLabels = new List<TextMeshProUGUI>();
        private int selectedOption = -1;
        private bool usesOptions;
        private TextMeshProUGUI accuseStatus;
        private Button confirmButton;
        private TextMeshProUGUI confirmLabel;
        private Button cancelButton;

        // ---- Result screen ----
        private TextMeshProUGUI resultTitle;
        private TextMeshProUGUI resultSubtitle;
        private TextMeshProUGUI resultEpilogue; // top of the body; hidden if empty or if time ran out
        private TextMeshProUGUI resultLie;
        private TextMeshProUGUI resultCallHeading;
        private TextMeshProUGUI resultCall;
        private TextMeshProUGUI resultTime;
        private TextMeshProUGUI resultError;
        private ScrollRect resultScroll;

        // Menu and pause also count as a "window": while open, game buttons and the input box are locked.
        private bool AnyDialogOpen
        {
            get { return MenuOpen || (caseOverlay != null && caseOverlay.activeSelf) || (accuseDialog != null && accuseDialog.activeSelf); }
        }

        // ================================================================
        // Self-start
        // ================================================================

        // Is the application quitting (including leaving Play in the editor)? Events arriving while quitting are ignored.
        private static bool appQuitting;

        // Static state is reset at the start of every Play, even when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            appQuitting = false;
            Application.quitting -= OnAppQuitting;
            Application.quitting += OnAppQuitting;
        }

        private static void OnAppQuitting()
        {
            appQuitting = true;
#if UNITY_EDITOR
            // In the editor, textures generated from code are released when leaving Play (so they do not pile up on every Play).
            NoirArt.ReleaseAll();
#endif
        }

        // Event handlers only run while the interface is alive: they return early if the application is quitting,
        // the scene is being unloaded, or the interface objects have been destroyed.
        private bool CanHandleEvents()
        {
            if (appQuitting || this == null || !built)
            {
                return false;
            }
            if (!gameObject.scene.isLoaded)
            {
                return false;
            }
            return shakeRoot != null && chatContent != null && hintsContent != null && choicesContent != null
                && accuseOptionsContent != null && questionInput != null && accuseInput != null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            // Also for scenes loaded later (unsubscribed first to avoid a double subscription).
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInstance();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureInstance();
        }

        private static void EnsureInstance()
        {
            if (FindFirstObjectByType<GameManager>() == null)
            {
                return;
            }
            if (FindFirstObjectByType<UIManager>(FindObjectsInactive.Include) != null)
            {
                return;
            }
            new GameObject("UIManager").AddComponent<UIManager>();
        }

        private void Awake()
        {
            if (!ResolveFont())
            {
                enabled = false;
                return;
            }

            gm = FindFirstObjectByType<GameManager>();
            EnsureEventSystem();
            BuildUI();
            built = true;
        }

        // If TMP resources are not imported, TMP_Settings.defaultFontAsset throws NullReference;
        // the settings file is probed first, otherwise the interface is not built at all.
        private static bool ResolveFont()
        {
            TMP_FontAsset font = null;
            TMP_Settings settings = Resources.Load<TMP_Settings>("TMP Settings");
            if (settings != null)
            {
                font = TMP_Settings.defaultFontAsset;
            }

            if (font == null)
            {
                Debug.LogError("[UIManager] TextMeshPro resources not found (no TMP Settings or default font). " +
                    "In the editor, import them with Window > TextMeshPro > Import TMP Essential Resources. The interface was not built.");
                return false;
            }

            NoirUI.Font = font;
            return true;
        }

        private static void EnsureEventSystem()
        {
            EventSystem es = EventSystem.current != null ? EventSystem.current : FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                // The project uses the old Input Manager (activeInputHandler: 0) → StandaloneInputModule.
                GameObject go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                es = go.GetComponent<EventSystem>();
            }
            // Navigation events off: Enter/arrow keys must not trigger the selected button; the input box still works.
            es.sendNavigationEvents = false;
        }

        private void OnEnable()
        {
            if (!built)
            {
                return;
            }

            if (gm == null)
            {
                gm = FindFirstObjectByType<GameManager>();
            }
            if (gm == null)
            {
                Debug.LogError("[UIManager] GameManager not found in the scene.");
                return;
            }

            Subscribe();
            SyncFromGame();
        }

        private void OnDisable()
        {
            Unsubscribe();
            AudioManager.MenuVisible = false; // interface closed: menu music goes silent too
            if (shakeRoutine != null)
            {
                StopCoroutine(shakeRoutine);
                shakeRoutine = null;
            }
            if (shakeRoot != null)
            {
                shakeRoot.anchoredPosition = Vector2.zero;
            }
        }

        private void Subscribe()
        {
            if (subscribed || gm == null)
            {
                return;
            }

            gm.StateChanged += OnStateChanged;
            gm.TimerChanged += OnTimerChanged;
            gm.PlayerMessage += OnPlayerMessage;
            gm.PlayerAccusation += OnPlayerAccusation;
            gm.SuspectReply += OnSuspectReply;
            gm.PartnerHint += OnPartnerHint;
            gm.Busy += OnBusy;
            gm.ErrorRaised += OnError;
            gm.GameOver += OnGameOver;
            gm.OfflineChanged += OnOfflineChanged;
            gm.ChoicesChanged += OnChoicesChanged;
            gm.MoodChanged += OnMoodChanged;
            gm.Notice += OnNotice;
            LocalizationManager.LanguageChanged += OnLanguageChanged;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed)
            {
                return;
            }

            LocalizationManager.LanguageChanged -= OnLanguageChanged;
            if (gm != null)
            {
                gm.StateChanged -= OnStateChanged;
                gm.TimerChanged -= OnTimerChanged;
                gm.PlayerMessage -= OnPlayerMessage;
                gm.PlayerAccusation -= OnPlayerAccusation;
                gm.SuspectReply -= OnSuspectReply;
                gm.PartnerHint -= OnPartnerHint;
                gm.Busy -= OnBusy;
                gm.ErrorRaised -= OnError;
                gm.GameOver -= OnGameOver;
                gm.OfflineChanged -= OnOfflineChanged;
                gm.ChoicesChanged -= OnChoicesChanged;
                gm.MoodChanged -= OnMoodChanged;
                gm.Notice -= OnNotice;
            }
            subscribed = false;
        }

        // When subscribing, read the current state from GameManager (GameManager.Start may have run before or after).
        private void SyncFromGame()
        {
            busy = gm.IsBusy;
            remaining = gm.RemainingSeconds;
            ApplyOffline(gm.IsOffline);
            ApplyMood(gm.CurrentMood, false); // no shake on the first read
            RebuildChoices(gm.CurrentChoices);
            UpdateTimerText(true);
            ShowState(gm.CurrentState);
        }

        // ================================================================
        // Event handlers
        // ================================================================

        private void OnStateChanged(GameState newState)
        {
            if (!CanHandleEvents()) return;
            ShowState(newState);
        }

        private void OnTimerChanged(float seconds)
        {
            if (!CanHandleEvents()) return;
            remaining = seconds;
            UpdateTimerText(false);
        }

        private void OnPlayerMessage(string text)
        {
            if (!CanHandleEvents()) return;
            // The question was really sent; the box is cleared only now (a rejected question must not be lost).
            if (questionInput != null)
            {
                questionInput.SetTextWithoutNotify("");
                UpdateCharCounter();
            }
            AddChat(ChatKind.Detective, text);
        }

        private void OnPlayerAccusation(string text)
        {
            if (!CanHandleEvents()) return;
            lastAccusation = text;
            accusationPending = true;
            dialogError = null;
            AddChat(ChatKind.Accusation, text);
            RefreshLocks();
        }

        private void OnSuspectReply(string text)
        {
            if (!CanHandleEvents()) return;
            AddChat(ChatKind.Suspect, text);
        }

        private void OnPartnerHint(string text)
        {
            if (!CanHandleEvents()) return;
            AddHint(text, gm != null && gm.LastHintWasPrepared);
        }

        private void OnBusy(bool value)
        {
            if (!CanHandleEvents()) return;
            busy = value;
            if (!value)
            {
                accusationPending = false;
                pendingFocus = true;
            }
            RefreshLocks();
        }

        private void OnError(string message)
        {
            if (!CanHandleEvents()) return;
            AddChat(ChatKind.Error, message);
            if (state == GameState.Interrogating)
            {
                // An error arriving during the interrogation means the last accusation was not decided
                // (e.g. the judge did not answer). It must not be shown as "Your call" on the result screen.
                lastAccusation = null;
            }
            if (accuseDialog != null && accuseDialog.activeSelf)
            {
                dialogError = message;
            }
            if (state != GameState.Interrogating)
            {
                // The chat is not visible on the case file / result screen; the error is shown on screen too.
                screenError = message;
                RefreshScreenErrors();
            }
            RefreshLocks();
        }

        private void OnNotice(string message)
        {
            if (!CanHandleEvents()) return;
            AddChat(ChatKind.System, message);
        }

        private void OnGameOver(bool won, GameOverReason why)
        {
            if (!CanHandleEvents()) return;
            hasReason = true;
            reason = why;
            FillResult();
            if (!won && isActiveAndEnabled) StartShake(); // Eren: the screen shakes on a loss
        }

        private void OnOfflineChanged(bool value)
        {
            if (!CanHandleEvents()) return;
            ApplyOffline(value);
        }

        private void OnChoicesChanged(IReadOnlyList<OfflineQuestion> choices)
        {
            if (!CanHandleEvents()) return;
            RebuildChoices(choices);
        }

        private void OnMoodChanged(SuspectMood mood)
        {
            if (!CanHandleEvents()) return;
            ApplyMood(mood, true);
        }

        // ================================================================
        // Screen transitions
        // ================================================================

        private void ShowState(GameState newState)
        {
            state = newState;
            stateShownTime = Time.unscaledTime;

            switch (newState)
            {
                case GameState.CaseFile:
                    ResetRoundView();
                    FillCaseFile(caseFileView, true);
                    break;
                case GameState.Interrogating:
                    CloseAllDialogs();
                    FillSuspectHeader();
                    if (chatContent.childCount == 0)
                    {
                        AddChat(ChatKind.System, InterviewStartText);
                    }
                    pendingFocus = true;
                    break;
                default:
                    CloseAllDialogs();
                    FillResult();
                    if (resultScroll != null) resultScroll.verticalNormalizedPosition = 1f;
                    break;
            }

            caseFileScreen.SetActive(newState == GameState.CaseFile);
            interrogationScreen.SetActive(newState == GameState.Interrogating);
            resultScreen.SetActive(newState == GameState.Won || newState == GameState.Lost);
            OnGameStateShownForMenus(newState);
            RefreshScreenErrors();
            RefreshLocks();
        }

        // New round: chat, hints, input and open windows are cleared.
        private void ResetRoundView()
        {
            CloseAllDialogs();
            NoirUI.DestroyChildren(chatContent);
            NoirUI.DestroyChildren(hintsContent);
            hintTexts.Clear();
            hintRaw.Clear();
            chatLines.Clear();
            hintsEmpty.gameObject.SetActive(true);
            questionInput.SetTextWithoutNotify("");
            accuseInput.SetTextWithoutNotify("");
            UpdateCharCounter();
            lastAccusation = null;
            hasReason = false;
            accusationPending = false;
            dialogError = null;
            screenError = null;
            flashAlpha = 0f;
            pendingFocus = false;
            chatScroll.verticalNormalizedPosition = 1f;
        }

        private void RefreshScreenErrors()
        {
            if (resultError != null)
            {
                resultError.text = string.IsNullOrEmpty(screenError) ? "" : screenError;
            }
            UpdateCaseFileStatus(caseFileView, true);
        }

        // ================================================================
        // Locks and focus
        // ================================================================

        private bool CanActInMain()
        {
            return gm != null && state == GameState.Interrogating && !busy && !AnyDialogOpen;
        }

        private void RefreshLocks()
        {
            if (!built || questionInput == null || askButton == null || accuseButton == null
                || caseFileButton == null || typingText == null) return;

            bool interrogating = state == GameState.Interrogating;
            bool canAct = CanActInMain();

            questionInput.interactable = canAct;
            askButton.interactable = canAct;
            for (int i = 0; i < choiceButtons.Count; i++)
            {
                if (choiceButtons[i] != null) choiceButtons[i].interactable = canAct;
            }
            RefreshAccuseButtonLabel();
            accuseButton.interactable = interrogating && !busy && !AnyDialogOpen && !AccusationLocked;
            caseFileButton.interactable = interrogating && !AnyDialogOpen;
            if (pauseButton != null) pauseButton.interactable = interrogating && !AnyDialogOpen;

            typingText.gameObject.SetActive(interrogating && busy && !accusationPending);
            shownDots = -1; // so the indicators are written right away on the next frame
            RefreshAccuseDialog();
        }

        // Have not enough questions been answered yet to accuse? (The rule and the number are in GameManager.)
        private bool AccusationLocked
        {
            get { return gm != null && gm.QuestionsUntilAccusation > 0; }
        }

        private string AccuseButtonText()
        {
            return AccusationLocked
                ? string.Format(LocalizationManager.Get("btn_accuse_locked"), gm.QuestionsUntilAccusation)
                : LocalizationManager.Get("btn_accuse");
        }

        // While locked, the remaining question count is shown and the text fades; when unlocked it returns to normal.
        private void RefreshAccuseButtonLabel()
        {
            if (accuseButtonLabel == null) return;
            accuseButtonLabel.text = AccuseButtonText();
            accuseButtonLabel.color = AccusationLocked ? NoirArt.TextDim : NoirArt.DangerSoft;
        }

        private void TryFocusInput()
        {
            if (offline || !CanActInMain() || !questionInput.gameObject.activeInHierarchy)
            {
                // The focus request is dropped outside the interrogation or in offline mode; it waits while busy/a window is open.
                if (offline || state != GameState.Interrogating) pendingFocus = false;
                return;
            }

            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(questionInput.gameObject);
            }
            questionInput.ActivateInputField();
            pendingFocus = false;
        }

        private void ReleaseMainInput()
        {
            if (questionInput != null && questionInput.isFocused)
            {
                questionInput.DeactivateInputField();
            }
            NoirUI.ClearSelection();
        }

        // ================================================================
        // Button and keyboard actions
        // ================================================================

        private void OnBeginClicked()
        {
            if (gm == null || state != GameState.CaseFile) return;
            screenError = null;
            RefreshScreenErrors();
            gm.StartInterrogation();
        }

        private void OnQuestionSubmitted(string text)
        {
            pendingFocus = true; // Enter closes the input box; it is focused again on the next frame
            if (Time.frameCount == lastSubmitFrame) return; // so the same Enter does not arrive twice
            if (offline || !CanActInMain() || string.IsNullOrWhiteSpace(text)) return;

            lastSubmitFrame = Time.frameCount;
            gm.SubmitQuestion(text);
        }

        private void OnAskClicked()
        {
            OnQuestionSubmitted(questionInput.text);
        }

        private void OnChoiceClicked(string id)
        {
            if (!offline || !CanActInMain()) return;
            gm.SubmitChoice(id);
        }

        private void OnRestartClicked()
        {
            if (gm == null) return;
            gm.RestartGame();
        }

        private static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void Update()
        {
            if (!built || gm == null)
            {
                return;
            }

            HandleKeys();

            if (pendingFocus)
            {
                TryFocusInput();
            }

            AnimateTimer();
            AnimateIndicators();
            AnimateFlash();
        }

        private void HandleKeys()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                HandleEscape();
                return;
            }

            if (MenuOpen)
            {
                HandleMenuKeys();
                return;
            }

            if (state == GameState.CaseFile && !AnyDialogOpen
                && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                && Time.unscaledTime - stateShownTime > CaseFileEnterDelay)
            {
                OnBeginClicked();
                return;
            }

            // 1–9: the first nine prepared questions in offline mode (not while a window is open or the input box is focused).
            if (offline && CanActInMain() && !AnyInputFocused())
            {
                for (int i = 0; i < 9 && i < choiceIds.Count; i++)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                    {
                        OnChoiceClicked(choiceIds[i]);
                        break;
                    }
                }
            }
        }

        private bool AnyInputFocused()
        {
            return (questionInput != null && questionInput.isFocused) || (accuseInput != null && accuseInput.isFocused);
        }

        private void LateUpdate()
        {
            if (!built) return;

            // If the suspect panel height changed (resolution, offline bottom bar), rescale the portrait.
            if (suspectPanel != null && suspectPanel.gameObject.activeInHierarchy)
            {
                float panelHeight = suspectPanel.rect.height;
                if (Mathf.Abs(panelHeight - laidOutPanelHeight) > 0.5f)
                {
                    LayoutPortrait(panelHeight);
                }
            }

            // Scroll to the bottom for two frames after a new message (layout may lag by one frame).
            // Refresh the layout of the changed content only, not of all canvases.
            if (chatScrollFrames > 0)
            {
                chatScrollFrames--;
                LayoutRebuilder.ForceRebuildLayoutImmediate(chatContent);
                chatScroll.verticalNormalizedPosition = 0f;
            }
            if (hintScrollFrames > 0)
            {
                hintScrollFrames--;
                LayoutRebuilder.ForceRebuildLayoutImmediate(hintsContent);
                hintsScroll.verticalNormalizedPosition = 0f;
            }
        }

        // ================================================================
        // Timer, mood, shake
        // ================================================================

        private void UpdateTimerText(bool force)
        {
            int total = Mathf.CeilToInt(Mathf.Max(0f, remaining));
            if (!force && total == shownSeconds) return;
            shownSeconds = total;
            timerText.text = FormatTime(total);
        }

        private static string FormatTime(int totalSeconds)
        {
            return string.Format("{0:00}:{1:00}", totalSeconds / 60, totalSeconds % 60);
        }

        private void AnimateTimer()
        {
            bool danger = state == GameState.Interrogating && remaining <= DangerSeconds;
            if (danger)
            {
                // Pulse: color and size throb using unscaled time.
                float p = Mathf.Abs(Mathf.Sin(Time.unscaledTime * Mathf.PI * 1.5f));
                timerText.color = Color.Lerp(UITheme.TimerUrgent, NoirArt.DangerSoft, p * 0.6f);
                timerText.rectTransform.localScale = Vector3.one * (1f + 0.08f * p);
            }
            else
            {
                timerText.color = UITheme.TimerNormal;
                timerText.rectTransform.localScale = Vector3.one;
            }
        }

        private void AnimateIndicators()
        {
            // Text is refreshed only when the dot count changes (no new string every frame).
            int dots = (int)(Time.unscaledTime * 3f) % 4;
            if (dots == shownDots)
            {
                return;
            }
            shownDots = dots;
            string dotText = new string('.', dots);

            if (typingText.gameObject.activeSelf)
            {
                // Eren's "Waiting for response..." state (key: status_thinking); the dots are animated.
                typingText.text = LocalizationManager.Get("status_thinking").TrimEnd('.') + dotText;
            }

            if (accuseDialog.activeSelf && accusationPending && busy)
            {
                accuseStatus.text = WeighingText + dotText;
            }
        }

        private void AnimateFlash()
        {
            if (flashAlpha <= 0f)
            {
                if (flashImage.enabled) flashImage.enabled = false;
                return;
            }

            flashAlpha = Mathf.Max(0f, flashAlpha - Time.unscaledDeltaTime * 1.4f);
            flashImage.enabled = true;
            Color c = NoirArt.Danger;
            c.a = flashAlpha;
            flashImage.color = c;
        }

        private void ApplyMood(SuspectMood mood, bool animate)
        {
            switch (mood)
            {
                case SuspectMood.Tense:
                    moodText.text = LocalizationManager.Get("ui_tense");
                    moodText.color = NoirArt.Amber;
                    portraitFrame.color = NoirArt.Amber;
                    break;
                case SuspectMood.Rattled:
                    moodText.text = LocalizationManager.Get("ui_rattled");
                    moodText.color = NoirArt.Danger;
                    portraitFrame.color = NoirArt.Danger;
                    if (animate && isActiveAndEnabled)
                    {
                        StartShake();
                        flashAlpha = FlashPeak;
                    }
                    break;
                default:
                    moodText.text = LocalizationManager.Get("ui_calm");
                    moodText.color = NoirArt.TextDim;
                    portraitFrame.color = NoirArt.FrameNeutral;
                    break;
            }
        }

        private void StartShake()
        {
            if (shakeRoutine != null) StopCoroutine(shakeRoutine);
            shakeRoutine = StartCoroutine(Shake());
        }

        // Not the Canvas but the root under it is shaken (the background stays still).
        private IEnumerator Shake()
        {
            float t = 0f;
            // Eren's values: 0.25 s, 8 units (UITheme).
            while (t < UITheme.ShakeDuration)
            {
                t += Time.unscaledDeltaTime;
                float k = 1f - Mathf.Clamp01(t / UITheme.ShakeDuration);
                shakeRoot.anchoredPosition = Random.insideUnitCircle * (UITheme.ShakeMagnitude * k);
                yield return null;
            }
            shakeRoot.anchoredPosition = Vector2.zero;
            shakeRoutine = null;
        }

        // ================================================================
        // Online / offline, prepared questions
        // ================================================================

        private void ApplyOffline(bool value)
        {
            bool changed = offline != value;
            offline = value;

            onlineGroup.SetActive(!value);
            offlineGroup.SetActive(value);
            offlineBadge.SetActive(value);
            ApplyBottomBarHeight(value ? BottomBarOffline : BottomBarOnline);

            if (value)
            {
                ReleaseMainInput();
                pendingFocus = false;
            }

            // If the mode changed while the window is open, rebuild the accusation path.
            if (changed && accuseDialog.activeSelf)
            {
                ConfigureAccuseDialog();
            }
            RefreshLocks();
        }

        private void ApplyBottomBarHeight(float height)
        {
            bottomBar.offsetMin = new Vector2(Margin, Margin);
            bottomBar.offsetMax = new Vector2(-Margin, Margin + height);

            float panelsBottom = Margin + height + Gap;
            float panelsTop = Margin + HeaderHeight + 12f;
            partnerPanel.offsetMin = new Vector2(Margin, panelsBottom);
            partnerPanel.offsetMax = new Vector2(Margin + PartnerWidth, -panelsTop);
            suspectPanel.offsetMin = new Vector2(Margin + PartnerWidth + Gap, panelsBottom);
            suspectPanel.offsetMax = new Vector2(-Margin, -panelsTop);
            LayoutPortrait(suspectPanel.rect.height); // if the canvas size is not there yet, LateUpdate fixes it
            chatScrollFrames = 2;
            hintScrollFrames = 2;
        }

        // The portrait shrinks so that at least InfoMinHeight is left for the name/role/mood column (4:5 ratio kept),
        // and is centered horizontally in the column; in a large panel it is at most PortraitWidth x PortraitHeight.
        private void LayoutPortrait(float panelHeight)
        {
            if (portraitBox == null || infoColumn == null) return;
            laidOutPanelHeight = panelHeight;

            float available = panelHeight - PortraitTop - PortraitInfoGap - InfoBottom - InfoMinHeight;
            float height = Mathf.Clamp(available, PortraitMinHeight, PortraitHeight);
            float width = height * (PortraitWidth / PortraitHeight);

            portraitBox.sizeDelta = new Vector2(width, height);
            portraitBox.anchoredPosition = new Vector2(28f + (PortraitWidth - width) * 0.5f, -PortraitTop);
            infoColumn.offsetMax = new Vector2(28f + PortraitWidth, -(PortraitTop + height + PortraitInfoGap));
        }

        private void RebuildChoices(IReadOnlyList<OfflineQuestion> choices)
        {
            if (choicesContent == null || choicesScroll == null || noChoices == null) return; // the scene is closing
            NoirUI.DestroyChildren(choicesContent);
            choiceButtons.Clear();
            choiceIds.Clear();

            int count = choices != null ? choices.Count : 0;
            for (int i = 0; i < count; i++)
            {
                OfflineQuestion q = choices[i];
                if (q == null || string.IsNullOrEmpty(q.id)) continue;

                string id = q.id;
                int number = choiceIds.Count + 1;
                string prefix = number <= 9 ? number + ".  " : "-  ";
                TextMeshProUGUI label;
                Button b = NoirUI.CreateButton("Choice_" + id, choicesContent, prefix + (q.question ?? ""), 24f,
                    NoirButtonStyle.Choice, () => OnChoiceClicked(id), out label);
                MakeAutoHeight(b.gameObject, label, 56f);
                choiceButtons.Add(b);
                choiceIds.Add(id);
            }

            noChoices.gameObject.SetActive(choiceIds.Count == 0);
            choicesScroll.verticalNormalizedPosition = 1f;
            RefreshLocks();
        }

        // Let the button height grow with the wrapped text of the label.
        private static void MakeAutoHeight(GameObject buttonGo, TextMeshProUGUI label, float minHeight)
        {
            VerticalLayoutGroup v = buttonGo.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(18, 18, 12, 12);
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            v.childAlignment = TextAnchor.MiddleLeft;
            NoirUI.AddLayout(buttonGo, minHeight);
            label.alignment = TextAlignmentOptions.MidlineLeft;
        }

        // ================================================================
        // Chat and hints
        // ================================================================

        private string SuspectDisplayName()
        {
            SuspectProfile s = gm != null ? gm.CurrentSuspect : null;
            return s != null && !string.IsNullOrWhiteSpace(s.displayName) ? s.displayName.Trim() : LocalizationManager.Get("ui_the_suspect");
        }

        private void AddChat(ChatKind kind, string text)
        {
            if (!built || chatContent == null) return;
            text = text ?? "";

            RectTransform row = NoirUI.CreateRect("Msg", chatContent);
            HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;

            if (kind == ChatKind.System || kind == ChatKind.Error)
            {
                // System / Notice / error: centered, small, italic.
                h.childAlignment = TextAnchor.UpperCenter;
                h.padding = new RectOffset(60, 60, 4, 4);
                Color c = kind == ChatKind.Error ? NoirArt.DangerSoft : NoirArt.TextDim;
                TextMeshProUGUI sysText = NoirUI.CreateText("Text", row, text, 22f, c, TextAlignmentOptions.Top, FontStyles.Italic);
                chatLines.Add(new ChatLine { kind = kind, body = sysText, text = text });
            }
            else
            {
                // Detective on the right (amber), suspect on the left (light). The bubble narrows to fit the text.
                bool detective = kind != ChatKind.Suspect;
                h.childAlignment = detective ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
                h.padding = detective ? new RectOffset(160, 0, 0, 0) : new RectOffset(0, 160, 0, 0);

                Color fill = kind == ChatKind.Accusation ? new Color(0.30f, 0.07f, 0.06f, 0.9f)
                    : detective ? NoirArt.DetectiveBubble : NoirArt.SuspectBubble;
                Image bubble = NoirUI.CreateImage("Bubble", row, fill, NoirArt.Rounded, true, false);
                VerticalLayoutGroup v = bubble.gameObject.AddComponent<VerticalLayoutGroup>();
                v.padding = new RectOffset(20, 20, 12, 14);
                v.spacing = 4f;
                v.childControlWidth = true;
                v.childControlHeight = true;
                v.childForceExpandWidth = true;
                v.childForceExpandHeight = false;

                string speaker = kind == ChatKind.Accusation ? LocalizationManager.Get("ui_your_accusation") : detective ? LocalizationManager.Get("ui_you") : SuspectDisplayName();
                Color speakerColor = kind == ChatKind.Accusation ? NoirArt.DangerSoft : detective ? NoirArt.Amber : NoirArt.TextDim;
                TextMeshProUGUI speakerText = NoirUI.CreateHeading("Speaker", bubble.transform, speaker, 20f, speakerColor, 6f,
                    detective ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft);

                Color bodyColor = detective ? NoirArt.AmberSoft : NoirArt.Text;
                TextMeshProUGUI bodyText = NoirUI.CreateText("Body", bubble.transform, text, 26f, bodyColor, TextAlignmentOptions.TopLeft);
                chatLines.Add(new ChatLine { kind = kind, speaker = speakerText, body = bodyText, text = text });
            }

            // Drop very old lines (keeps memory and layout cost bounded).
            while (chatContent.childCount > MaxChatEntries)
            {
                GameObject oldest = chatContent.GetChild(0).gameObject;
                oldest.transform.SetParent(null, false);
                Destroy(oldest);
            }

            chatScrollFrames = 2;
        }

        // prepared: the ready-made note given when the partner call fails in an online round. It is only marked with a small label on screen;
        // the label does not go into the chat record or the AI prompts (those are in GameManager/PromptManager).
        private void AddHint(string text, bool prepared = false)
        {
            if (!built || hintsContent == null || hintsEmpty == null || string.IsNullOrWhiteSpace(text)) return;

            hintsEmpty.gameObject.SetActive(false);
            for (int i = 0; i < hintTexts.Count; i++)
            {
                if (hintTexts[i] != null)
                {
                    hintTexts[i].color = NoirArt.TextFaint; // older ones faded
                }
            }

            if (prepared)
            {
                TextMeshProUGUI tag = NoirUI.CreateHeading("HintTag", hintsContent, "", 17f, NoirArt.TextDim, 5f);
                loc.Bind(tag, "ui_prepared_note");
            }

            TextMeshProUGUI t = NoirUI.CreateText("Hint", hintsContent, "“" + text.Trim() + "”", 24f, NoirArt.AmberSoft);
            hintTexts.Add(t);
            hintRaw.Add(text.Trim());
            hintScrollFrames = 2;
        }

        // ================================================================
        // Case file, suspect header, result
        // ================================================================

        private void FillCaseFile(CaseFileView view, bool isScreen)
        {
            SuspectProfile s = gm != null ? gm.CurrentSuspect : null;

            view.name.text = s != null && !string.IsNullOrWhiteSpace(s.displayName) ? s.displayName.Trim() : LocalizationManager.Get("ui_unknown_suspect");
            string role = SuspectText.Role(s);
            view.role.text = string.IsNullOrWhiteSpace(role) ? "" : role.Trim();

            string summary = SuspectText.CaseFileSummary(s);
            view.summary.text = !string.IsNullOrWhiteSpace(summary)
                ? summary.Trim()
                : LocalizationManager.Get("ui_empty_file");

            List<string> notes = new List<string>();
            string[] evidence = SuspectText.EvidenceNotes(s);
            if (evidence != null)
            {
                foreach (string note in evidence)
                {
                    if (!string.IsNullOrWhiteSpace(note)) notes.Add("•  " + note.Trim());
                }
            }
            view.evidenceHeading.gameObject.SetActive(notes.Count > 0);
            view.evidence.gameObject.SetActive(notes.Count > 0);
            view.evidence.text = string.Join("\n", notes);

            view.scroll.verticalNormalizedPosition = 1f;
            UpdateCaseFileStatus(view, isScreen);
        }

        // On the opening screen: red error if there is one, otherwise the keyless game note.
        private void UpdateCaseFileStatus(CaseFileView view, bool isScreen)
        {
            if (view == null || view.status == null) return;

            if (!isScreen)
            {
                view.status.text = ClockRunningText;
                view.status.color = NoirArt.DangerSoft;
                return;
            }

            if (!string.IsNullOrEmpty(screenError))
            {
                view.status.text = screenError;
                view.status.color = NoirArt.DangerSoft;
            }
            else if (gm != null && !gm.IsApiValid)
            {
                // A keyless round is played offline only if the suspect has an askable root prepared question.
                if (gm.HasPreparedQuestions)
                {
                    view.status.text = NoApiText;
                    view.status.color = NoirArt.AmberSoft;
                }
                else
                {
                    view.status.text = NoApiNoQuestionsText;
                    view.status.color = NoirArt.DangerSoft;
                }
            }
            else
            {
                view.status.text = "";
            }
        }

        private void FillSuspectHeader()
        {
            SuspectProfile s = gm != null ? gm.CurrentSuspect : null;
            suspectName.text = SuspectDisplayName();
            string headerRole = SuspectText.Role(s);
            suspectRole.text = !string.IsNullOrWhiteSpace(headerRole) ? headerRole.Trim() : "";

            if (s != null && s.portrait != null)
            {
                portraitImage.sprite = s.portrait;
                portraitImage.preserveAspect = true;
            }
            else
            {
                portraitImage.sprite = NoirArt.Silhouette;
                portraitImage.preserveAspect = false;
            }

            PartnerProfile p = gm != null ? gm.Partner : null;
            // Eren's panel: "PARTNER DETECTIVE" at the top; the partner's name on the line below.
            partnerTitle.text = LocalizationManager.Get("panel_partner_title");
            partnerSub.text = p != null && !string.IsNullOrWhiteSpace(p.displayName) ? p.displayName.Trim() : LocalizationManager.Get("ui_notes_wall");
        }

        private void FillResult()
        {
            if (!built) return;

            GameOverReason why = reason;
            if (!hasReason)
            {
                // If subscribed late or GameOver has not arrived yet, derive the reason from the state.
                why = state == GameState.Won ? GameOverReason.CorrectAccusation
                    : remaining <= 0.01f ? GameOverReason.LawyerArrived
                    : GameOverReason.WrongAccusation;
            }

            SuspectProfile s = gm != null ? gm.CurrentSuspect : null;

            // Closing text: winEpilogue on a correct accusation, loseEpilogue on a wrong one; hidden if time ran out or the text is empty.
            string epilogue = "";
            if (s != null)
            {
                if (why == GameOverReason.CorrectAccusation) epilogue = SuspectText.WinEpilogue(s);
                else if (why == GameOverReason.WrongAccusation) epilogue = SuspectText.LoseEpilogue(s);
            }
            bool hasEpilogue = !string.IsNullOrWhiteSpace(epilogue);
            resultEpilogue.gameObject.SetActive(hasEpilogue);
            resultEpilogue.text = hasEpilogue ? epilogue.Trim() : "";

            switch (why)
            {
                case GameOverReason.CorrectAccusation:
                    // Clara and Marcus are not killers: "CASE CLOSED" only when the killer is caught, otherwise the lie has collapsed.
                    resultTitle.text = LocalizationManager.Get(s != null && s.isKiller ? "ui_result_closed" : "ui_result_exposed");
                    resultTitle.color = NoirArt.Amber;
                    resultSubtitle.text = LocalizationManager.Get("ui_result_sub_win");
                    break;
                case GameOverReason.WrongAccusation:
                    resultTitle.text = LocalizationManager.Get("ui_result_wrong");
                    resultTitle.color = NoirArt.Danger;
                    resultSubtitle.text = LocalizationManager.Get("ui_result_sub_wrong");
                    break;
                default:
                    resultTitle.text = LocalizationManager.Get("ui_result_lawyer");
                    resultTitle.color = NoirArt.Danger;
                    resultSubtitle.text = LocalizationManager.Get("ui_result_sub_lawyer");
                    break;
            }

            string lie = SuspectText.HiddenContradiction(s);
            resultLie.text = !string.IsNullOrWhiteSpace(lie)
                ? lie.Trim()
                : LocalizationManager.Get("ui_not_on_file");

            // If the lawyer arrived there is no decided accusation; "Your call" is never shown.
            bool hasCall = why != GameOverReason.LawyerArrived && !string.IsNullOrWhiteSpace(lastAccusation);
            resultCallHeading.gameObject.SetActive(hasCall);
            resultCall.gameObject.SetActive(hasCall);
            resultCall.text = hasCall ? lastAccusation : "";

            resultTime.text = LocalizationManager.Get("ui_time_left") + "  " + FormatTime(Mathf.CeilToInt(Mathf.Max(0f, remaining)));
        }

        // ================================================================
        // Windows
        // ================================================================

        private void OpenCaseOverlay()
        {
            if (state != GameState.Interrogating || AnyDialogOpen) return;
            ReleaseMainInput();
            FillCaseFile(overlayView, false);
            caseOverlay.SetActive(true);
            RefreshLocks();
        }

        private void CloseCaseOverlay()
        {
            if (!caseOverlay.activeSelf) return;
            caseOverlay.SetActive(false);
            pendingFocus = true;
            RefreshLocks();
        }

        private void OpenAccuseDialog()
        {
            if (state != GameState.Interrogating || busy || AnyDialogOpen || AccusationLocked) return;
            ReleaseMainInput();
            dialogError = null;
            ConfigureAccuseDialog();
            accuseDialog.SetActive(true);
            RefreshLocks();

            if (!usesOptions && accuseInput.interactable)
            {
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(accuseInput.gameObject);
                accuseInput.ActivateInputField();
            }
        }

        private void CloseAccuseDialog()
        {
            if (!accuseDialog.activeSelf) return;
            if (accusationPending && busy) return; // cannot be closed while waiting for the verdict

            if (accuseInput.isFocused) accuseInput.DeactivateInputField();
            accuseDialog.SetActive(false);
            dialogError = null;
            pendingFocus = true;
            RefreshLocks();
        }

        private void CloseAllDialogs()
        {
            if (caseOverlay != null) caseOverlay.SetActive(false);
            if (accuseDialog != null)
            {
                if (accuseInput != null && accuseInput.isFocused) accuseInput.DeactivateInputField();
                accuseDialog.SetActive(false);
            }
            dialogError = null;
        }

        // Single-choice list if offline and there are options; otherwise a written accusation.
        private void ConfigureAccuseDialog()
        {
            if (accuseOptionsContent == null || accuseInput == null) return;
            IReadOnlyList<string> options = gm != null ? gm.AccusationOptions : null;
            usesOptions = offline && options != null && options.Count > 0;

            NoirUI.DestroyChildren(accuseOptionsContent);
            optionButtons.Clear();
            optionLabels.Clear();
            selectedOption = -1;

            if (usesOptions)
            {
                for (int i = 0; i < options.Count; i++)
                {
                    int index = i;
                    string letter = i < 26 ? ((char)('A' + i)).ToString() : (i + 1).ToString();
                    TextMeshProUGUI label;
                    Button b = NoirUI.CreateButton("Option_" + i, accuseOptionsContent, letter + ".  " + (options[i] ?? ""), 24f,
                        NoirButtonStyle.Choice, () => SelectOption(index), out label);
                    MakeAutoHeight(b.gameObject, label, 60f);
                    optionButtons.Add(b);
                    optionLabels.Add(label);
                }
            }

            accuseInput.gameObject.SetActive(!usesOptions);
            accuseOptionsRoot.SetActive(usesOptions);
            accusePrompt.text = usesOptions ? AccuseOptionsPromptText : AccusePromptText;
            confirmLabel.text = LocalizationManager.Get(usesOptions ? "ui_confirm" : "ui_confirm_accusation");
            if (gm != null) accuseInput.characterLimit = gm.MaxInputChars;
        }

        private void SelectOption(int index)
        {
            if (index < 0 || index >= optionButtons.Count) return;
            selectedOption = index;
            for (int i = 0; i < optionButtons.Count; i++)
            {
                bool on = i == index;
                NoirUI.ApplyButtonColors(optionButtons[i], NoirButtonStyle.Choice, on);
                optionLabels[i].color = on ? NoirArt.AmberSoft : NoirArt.Text;
            }
            RefreshAccuseDialog();
        }

        private void RefreshAccuseDialog()
        {
            if (accuseDialog == null || !accuseDialog.activeSelf) return;

            bool weighing = accusationPending && busy;
            bool canAct = gm != null && state == GameState.Interrogating && !busy;
            bool hasAnswer = usesOptions
                ? selectedOption >= 0 && selectedOption < optionButtons.Count
                : !string.IsNullOrWhiteSpace(accuseInput.text);

            confirmButton.interactable = canAct && hasAnswer;
            cancelButton.interactable = !weighing;
            accuseInput.interactable = canAct;
            for (int i = 0; i < optionButtons.Count; i++)
            {
                optionButtons[i].interactable = canAct;
            }

            if (weighing)
            {
                accuseStatus.color = NoirArt.Amber;
                accuseStatus.text = WeighingText + "...";
            }
            else if (!string.IsNullOrEmpty(dialogError))
            {
                accuseStatus.color = NoirArt.DangerSoft;
                accuseStatus.text = dialogError;
            }
            else if (busy)
            {
                accuseStatus.color = NoirArt.TextDim;
                accuseStatus.text = WaitSuspectText;
            }
            else
            {
                accuseStatus.text = "";
            }
        }

        private void OnConfirmClicked()
        {
            if (gm == null || state != GameState.Interrogating || busy) return;

            dialogError = null;
            // No interface state is written after the call: the game may have ended inside this call.
            if (usesOptions)
            {
                if (selectedOption < 0) return;
                gm.SubmitAccusationChoice(selectedOption);
            }
            else
            {
                if (string.IsNullOrWhiteSpace(accuseInput.text)) return;
                gm.SubmitAccusation(accuseInput.text);
            }
        }

        private void UpdateCharCounter()
        {
            if (charCounter == null || questionInput == null) return;
            int max = gm != null ? gm.MaxInputChars : questionInput.characterLimit;
            int len = (questionInput.text ?? "").Length;
            charCounter.text = len + " / " + max;
            charCounter.color = len >= max ? NoirArt.DangerSoft : len >= max * 0.85f ? NoirArt.AmberSoft : NoirArt.TextFaint;
        }

        // ================================================================
        // Setup
        // ================================================================

        private void BuildUI()
        {
            GameObject canvasGo = new GameObject("NoirCanvas", typeof(RectTransform));
            canvasGo.layer = 5;
            canvasGo.transform.SetParent(transform, false);
            canvasGo.SetActive(false); // activated once all the parts are wired

            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 100f;
            canvasGo.AddComponent<GraphicRaycaster>();
            Transform root = canvasGo.transform;

            UIKit.CreateBackground(root);

            shakeRoot = NoirUI.CreateRect("ShakeRoot", root);
            NoirUI.Stretch(shakeRoot);

            caseFileScreen = BuildCaseFileScreen(shakeRoot);
            interrogationScreen = BuildInterrogationScreen(shakeRoot);
            resultScreen = BuildResultScreen(shakeRoot);
            caseOverlay = BuildCaseOverlay(shakeRoot);
            accuseDialog = BuildAccuseDialog(shakeRoot);

            BuildMenus(root); // main menu, pause, how to play, credits (UIManager.Menus.cs)

            flashImage = NoirUI.CreateImage("RedFlash", root, new Color(1f, 0f, 0f, 0f), NoirArt.EdgeGlow);
            NoirUI.Stretch(flashImage.rectTransform);
            flashImage.enabled = false;

            caseFileScreen.SetActive(true);
            interrogationScreen.SetActive(false);
            resultScreen.SetActive(false);
            caseOverlay.SetActive(false);
            accuseDialog.SetActive(false);

            ApplyOffline(false);
            ApplyMood(SuspectMood.Calm, false);
            UpdateCharCounter();

            ShowMenu(MenuKind.Main); // the game opens with the main menu

            canvasGo.SetActive(true);
        }

        // A horizontal strip at y units from the top, of the given height, with gaps on both sides.
        private static void TopStrip(RectTransform rt, float y, float height, float side)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(side, -(y + height));
            rt.offsetMax = new Vector2(-side, -y);
        }

        private static void BottomStrip(RectTransform rt, float y, float height, float side)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(side, y);
            rt.offsetMax = new Vector2(-side, y + height);
        }

        private static Image FullScreenBlocker(Transform parent, float alpha)
        {
            Image blocker = NoirUI.CreateImage("Blocker", parent, new Color(0f, 0f, 0f, alpha), null, false, true);
            NoirUI.Stretch(blocker.rectTransform);
            return blocker;
        }

        // ---- Case file (opening screen or in-interrogation window) ----
        private CaseFileView BuildCaseFileView(Transform parent, bool isScreen)
        {
            CaseFileView view = new CaseFileView();
            // The in-interrogation window is opaque: the chat and buttons behind must not be readable.
            Image panel = NoirUI.CreatePanel("CaseFilePanel", parent,
                isScreen ? NoirArt.PanelFill : NoirArt.PanelFillSolid, NoirArt.AmberFrame);
            RectTransform panelRt = panel.rectTransform;
            // The size was chosen so that the longest file (five evidence items) fits on a 16:9 screen without scrolling.
            panelRt.anchorMin = new Vector2(0.5f, 0.03f);
            panelRt.anchorMax = new Vector2(0.5f, 0.97f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.anchoredPosition = Vector2.zero;
            panelRt.sizeDelta = new Vector2(1400f, 0f);

            float y = 34f;
            if (isScreen)
            {
                TextMeshProUGUI title = NoirUI.CreateHeading("Title", panelRt, GameTitle, 54f, NoirArt.Amber, 16f, TextAlignmentOptions.Top);
                TopStrip(title.rectTransform, y, 68f, 40f);
                y += 72f;
            }

            TextMeshProUGUI label = NoirUI.CreateHeading("CaseFileLabel", panelRt, "", 28f, NoirArt.TextDim, 22f, TextAlignmentOptions.Top);
            loc.Bind(label, "ui_case_file");
            TopStrip(label.rectTransform, y, 36f, 40f);
            y += 50f;

            view.name = NoirUI.CreateHeading("SuspectName", panelRt, "", 40f, NoirArt.Text, 6f, TextAlignmentOptions.Top);
            view.name.textWrappingMode = TextWrappingModes.NoWrap;
            view.name.overflowMode = TextOverflowModes.Truncate;
            TopStrip(view.name.rectTransform, y, 52f, 40f);
            y += 54f;

            view.role = NoirUI.CreateText("SuspectRole", panelRt, "", 24f, NoirArt.Amber, TextAlignmentOptions.Top, FontStyles.Italic);
            view.role.textWrappingMode = TextWrappingModes.NoWrap;
            view.role.overflowMode = TextOverflowModes.Truncate;
            TopStrip(view.role.rectTransform, y, 34f, 40f);
            y += 48f;

            Image sep = NoirUI.CreateImage("Separator", panelRt, NoirArt.AmberFrame);
            TopStrip(sep.rectTransform, y, 2f, 140f);
            y += 18f;

            float footer = isScreen ? 230f : 140f;
            RectTransform content;
            view.scroll = NoirUI.CreateScroll("Body", panelRt, 14f, new RectOffset(0, 10, 0, 12), out content);
            NoirUI.Stretch((RectTransform)view.scroll.transform, 60f, footer, 44f, y);

            view.summary = NoirUI.CreateText("Summary", content, "", 26f, NoirArt.Text);
            view.summary.lineSpacing = 6f;
            view.evidenceHeading = NoirUI.CreateHeading("EvidenceHeading", content, "", 26f, NoirArt.Amber, 12f);
            loc.Bind(view.evidenceHeading, "ui_evidence");
            view.evidenceHeading.margin = new Vector4(0f, 12f, 0f, 0f);
            view.evidence = NoirUI.CreateText("Evidence", content, "", 25f, NoirArt.Text);
            view.evidence.paragraphSpacing = 14f;

            if (isScreen)
            {
                TextMeshProUGUI rules = NoirUI.CreateText("Rules", panelRt, "", 24f, NoirArt.TextDim, TextAlignmentOptions.Center);
                loc.Bind(rules, "ui_rules");
                BottomStrip(rules.rectTransform, 150f, 66f, 80f);

                view.status = NoirUI.CreateText("Status", panelRt, "", 22f, NoirArt.AmberSoft, TextAlignmentOptions.Center, FontStyles.Italic);
                BottomStrip(view.status.rectTransform, 112f, 34f, 80f);

                TextMeshProUGUI btnLabel;
                Button begin = UIKit.CreateButton(panelRt, loc, "BeginButton", "ui_begin", 28f, NoirButtonStyle.Primary, UIKit.WithClick(OnBeginClicked), out btnLabel);
                NoirUI.Place(begin.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 28f), new Vector2(480f, 76f));
            }
            else
            {
                // In-interrogation window: the timer does not stop, the player is reminded.
                view.status = NoirUI.CreateText("ClockNote", panelRt, ClockRunningText, 22f, NoirArt.DangerSoft, TextAlignmentOptions.Center, FontStyles.Italic);
                BottomStrip(view.status.rectTransform, 104f, 32f, 80f);

                TextMeshProUGUI btnLabel;
                Button close = UIKit.CreateButton(panelRt, loc, "CloseButton", "ui_close", 26f, NoirButtonStyle.Secondary, UIKit.WithClick(CloseCaseOverlay), out btnLabel);
                NoirUI.Place(close.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 28f), new Vector2(300f, 68f));
            }

            return view;
        }

        private GameObject BuildCaseFileScreen(Transform parent)
        {
            RectTransform screen = NoirUI.CreateRect("CaseFileScreen", parent);
            NoirUI.Stretch(screen);

            caseFileView = BuildCaseFileView(screen, true);

            TextMeshProUGUI quitLabel;
            Button quit = UIKit.CreateButton(screen, loc, "QuitButton", "menu_quit", 24f, NoirButtonStyle.Secondary, UIKit.WithClick(QuitGame), out quitLabel);
            NoirUI.Place(quit.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-Margin, Margin), new Vector2(190f, 60f));
            Button mainMenu = UIKit.CreateButton(screen, loc, "MainMenuButton", "menu_main", 24f, NoirButtonStyle.Secondary, UIKit.WithClick(OnMainMenuFromScreen), out quitLabel);
            NoirUI.Place(mainMenu.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(Margin, Margin), new Vector2(228f, 60f));
            UIKit.CreateLangButton(screen, loc, new Vector2(Margin, Margin));
            return screen.gameObject;
        }

        private GameObject BuildCaseOverlay(Transform parent)
        {
            RectTransform overlay = NoirUI.CreateRect("CaseFileOverlay", parent);
            NoirUI.Stretch(overlay);
            FullScreenBlocker(overlay, 0.72f);
            overlayView = BuildCaseFileView(overlay, false);
            return overlay.gameObject;
        }

        // ---- Interrogation screen ----
        private GameObject BuildInterrogationScreen(Transform parent)
        {
            RectTransform screen = NoirUI.CreateRect("InterrogationScreen", parent);
            NoirUI.Stretch(screen);

            // Top strip: game name and offline badge
            TextMeshProUGUI title = NoirUI.CreateHeading("Title", screen, GameTitle, 26f, NoirArt.Amber, 14f, TextAlignmentOptions.MidlineLeft);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            NoirUI.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(Margin + 4f, -Margin), new Vector2(560f, HeaderHeight));
            TextMeshProUGUI room = NoirUI.CreateHeading("Room", screen, "", 22f, NoirArt.TextFaint, 10f, TextAlignmentOptions.MidlineLeft, false);
            loc.Bind(room, "panel_suspect_title"); // Eren: "INTERROGATION ROOM"
            room.textWrappingMode = TextWrappingModes.NoWrap;
            room.overflowMode = TextOverflowModes.Truncate;
            // Fills the space between the "Interrogation room" heading and the badge; ends Gap before the badge's left edge,
            // so on a narrow screen (4:3) they do not overlap, and it is cut with an ellipsis if it does not fit.
            RectTransform roomRt = room.rectTransform;
            roomRt.anchorMin = new Vector2(0f, 1f);
            roomRt.anchorMax = new Vector2(1f, 1f);
            roomRt.pivot = new Vector2(0f, 1f);
            roomRt.offsetMin = new Vector2(Margin + RoomLabelX, -(Margin + HeaderHeight));
            roomRt.offsetMax = new Vector2(-(Margin + HeaderButtonsWidth + BadgeWidth + Gap), -Margin);

            Image badge = NoirUI.CreateImage("OfflineBadge", screen, new Color(0.30f, 0.07f, 0.06f, 0.92f), NoirArt.Rounded, true);
            NoirUI.AddFrame(badge.transform, new Color(NoirArt.Danger.r, NoirArt.Danger.g, NoirArt.Danger.b, 0.8f));
            NoirUI.Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-(Margin + HeaderButtonsWidth), -Margin - 4f), new Vector2(BadgeWidth, 46f));
            TextMeshProUGUI badgeText = NoirUI.CreateHeading("Text", badge.transform, "", 22f, NoirArt.DangerSoft, 6f, TextAlignmentOptions.Center);
            loc.Bind(badgeText, "ui_offline_badge");
            badgeText.textWrappingMode = TextWrappingModes.NoWrap;
            badgeText.enableAutoSizing = true; // the badge got narrower; if the text does not fit it shrinks down to 20
            badgeText.fontSizeMin = 20f;
            badgeText.fontSizeMax = 22f;
            NoirUI.Stretch(badgeText.rectTransform, 10f, 4f, 10f, 4f);
            offlineBadge = badge.gameObject;

            // Top right: PAUSE and TR/EN buttons (Esc also pauses)
            TextMeshProUGUI pauseLabel;
            pauseButton = UIKit.CreateButton(screen, loc, "PauseButton", "menu_pause", 22f, NoirButtonStyle.Secondary, UIKit.WithClick(OpenPause), out pauseLabel);
            NoirUI.Place(pauseButton.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-(Margin + UITheme.LangButtonWidth + 12f), -Margin - 2f), new Vector2(UITheme.PauseHeaderButtonWidth, UITheme.LangButtonHeight));
            UIKit.CreateLangButton(screen, loc, new Vector2(Margin, Margin + 2f));

            BuildPartnerPanel(screen);
            BuildSuspectPanel(screen);
            BuildBottomBar(screen);
            return screen.gameObject;
        }

        private void BuildPartnerPanel(Transform parent)
        {
            Image panel = NoirUI.CreatePanel("PartnerPanel", parent, NoirArt.PanelFill, NoirArt.AmberFrame);
            partnerPanel = panel.rectTransform;
            partnerPanel.anchorMin = new Vector2(0f, 0f);
            partnerPanel.anchorMax = new Vector2(0f, 1f);
            partnerPanel.pivot = new Vector2(0f, 0.5f);

            partnerTitle = NoirUI.CreateHeading("PartnerName", partnerPanel, LocalizationManager.Get("panel_partner_title"), 30f, NoirArt.Amber, 8f);
            // The partner name (e.g. Det. Arthur "Artie" Miller) is long: it wraps to at most two lines, shrinking down to 20 pt if it does not fit.
            // (The font has no ellipsis character; the old NoWrap + Ellipsis just cut the name off.)
            partnerTitle.textWrappingMode = TextWrappingModes.Normal;
            partnerTitle.overflowMode = TextOverflowModes.Truncate;
            partnerTitle.enableAutoSizing = true;
            partnerTitle.fontSizeMin = 20f;
            partnerTitle.fontSizeMax = 30f;
            TopStrip(partnerTitle.rectTransform, 22f, PartnerNameHeight, 24f);

            // Everything below it is shifted down by the height of a two-line name (PartnerNameShift).
            TextMeshProUGUI sub = NoirUI.CreateHeading("Sub", partnerPanel, LocalizationManager.Get("ui_notes_wall"), 20f, NoirArt.TextDim, 4f, TextAlignmentOptions.TopLeft, false);
            sub.textWrappingMode = TextWrappingModes.NoWrap;
            sub.enableAutoSizing = true;
            sub.fontSizeMin = 14f;
            sub.fontSizeMax = 20f;
            partnerSub = sub;
            TopStrip(sub.rectTransform, 64f + PartnerNameShift, 28f, 24f);

            Image sep = NoirUI.CreateImage("Separator", partnerPanel, NoirArt.AmberFrame);
            TopStrip(sep.rectTransform, 100f + PartnerNameShift, 2f, 24f);

            hintsScroll = NoirUI.CreateScroll("Hints", partnerPanel, 18f, new RectOffset(0, 8, 4, 8), out hintsContent);
            NoirUI.Stretch((RectTransform)hintsScroll.transform, 24f, 20f, 12f, 116f + PartnerNameShift);

            hintsEmpty = NoirUI.CreateText("Waiting", partnerPanel, "", 22f, NoirArt.TextFaint, TextAlignmentOptions.TopLeft, FontStyles.Italic);
            NoirUI.Stretch(hintsEmpty.rectTransform, 24f, 20f, 24f, 120f + PartnerNameShift);
            loc.Bind(hintsEmpty, "ui_partner_waiting");
        }

        private void BuildSuspectPanel(Transform parent)
        {
            Image panel = NoirUI.CreatePanel("SuspectPanel", parent, NoirArt.PanelFill, NoirArt.AmberFrame);
            suspectPanel = panel.rectTransform;
            suspectPanel.anchorMin = Vector2.zero;
            suspectPanel.anchorMax = Vector2.one;
            suspectPanel.pivot = new Vector2(0.5f, 0.5f);

            // Portrait: dark backing + image + frame that changes color with the mood
            portraitBox = NoirUI.CreateRect("Portrait", suspectPanel);
            NoirUI.Place(portraitBox, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -PortraitTop), new Vector2(PortraitWidth, PortraitHeight));
            Image backing = NoirUI.CreateImage("Backing", portraitBox, NoirArt.Ink);
            NoirUI.Stretch(backing.rectTransform);
            // The 1 pixel light edge line in Eren's images is hidden by the overflowing, masked image.
            portraitImage = UIKit.CreatePicture(portraitBox, "Picture", NoirArt.Silhouette, 6f);
            portraitFrame = NoirUI.CreateImage("Frame", portraitBox, NoirArt.FrameNeutral, NoirArt.Frame, true);
            portraitFrame.pixelsPerUnitMultiplier = 0.5f; // thicker line
            NoirUI.Stretch(portraitFrame.rectTransform);

            // Below the portrait: name, role, mood (stacked)
            RectTransform info = NoirUI.CreateRect("Info", suspectPanel);
            infoColumn = info;
            info.anchorMin = new Vector2(0f, 0f);
            info.anchorMax = new Vector2(0f, 1f);
            info.pivot = new Vector2(0f, 1f);
            info.offsetMin = new Vector2(28f, InfoBottom);
            info.offsetMax = new Vector2(28f + PortraitWidth, -(PortraitTop + PortraitHeight + PortraitInfoGap));
            VerticalLayoutGroup v = info.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 6f;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            suspectName = NoirUI.CreateHeading("Name", info, "", 28f, NoirArt.Text, 4f);
            suspectRole = NoirUI.CreateText("Role", info, "", 22f, NoirArt.Amber, TextAlignmentOptions.TopLeft, FontStyles.Italic);
            TextMeshProUGUI moodLabel = NoirUI.CreateHeading("MoodLabel", info, "", 20f, NoirArt.TextFaint, 8f, TextAlignmentOptions.TopLeft, false);
            moodLabel.margin = new Vector4(0f, 8f, 0f, 0f);
            loc.Bind(moodLabel, "ui_demeanor");
            moodText = NoirUI.CreateHeading("Mood", info, "CALM", 30f, NoirArt.TextDim, 10f);

            // Chat area
            float chatLeft = 28f + PortraitWidth + 28f;
            Image chatBg = NoirUI.CreateImage("ChatBackground", suspectPanel, new Color(0f, 0f, 0f, 0.28f), NoirArt.Rounded, true);
            NoirUI.Stretch(chatBg.rectTransform, chatLeft, 62f, 24f, 24f);
            chatScroll = NoirUI.CreateScroll("Chat", chatBg.transform, 14f, new RectOffset(14, 14, 14, 14), out chatContent);
            NoirUI.Stretch((RectTransform)chatScroll.transform, 4f, 4f, 6f, 4f);

            // "Typing" indicator (only while waiting for the suspect's answer)
            typingText = NoirUI.CreateText("Typing", suspectPanel, "", 28f, NoirArt.Text, TextAlignmentOptions.MidlineLeft, FontStyles.Italic); // must be readable on a projector
            RectTransform trt = typingText.rectTransform;
            trt.anchorMin = new Vector2(0f, 0f);
            trt.anchorMax = new Vector2(1f, 0f);
            trt.pivot = new Vector2(0f, 0f);
            trt.offsetMin = new Vector2(chatLeft + 16f, 12f);
            trt.offsetMax = new Vector2(-24f, 58f);
            typingText.textWrappingMode = TextWrappingModes.NoWrap;
            typingText.gameObject.SetActive(false);
        }

        private void BuildBottomBar(Transform parent)
        {
            Image bar = NoirUI.CreatePanel("BottomBar", parent, NoirArt.PanelFillDark, NoirArt.AmberFrame);
            bottomBar = bar.rectTransform;
            bottomBar.anchorMin = new Vector2(0f, 0f);
            bottomBar.anchorMax = new Vector2(1f, 0f);
            bottomBar.pivot = new Vector2(0.5f, 0f);

            // Left: lawyer timer
            TextMeshProUGUI timerLabel = NoirUI.CreateHeading("TimerLabel", bottomBar, "", 22f, NoirArt.TextDim, 8f, TextAlignmentOptions.BottomLeft);
            timerLabel.textWrappingMode = TextWrappingModes.NoWrap;
            loc.Bind(timerLabel, "lawyer_eta_label"); // Eren: "LAWYER ETA"
            NoirUI.Place(timerLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f),
                new Vector2(28f, 20f), new Vector2(TimerBlockWidth, 32f));
            timerText = NoirUI.CreateHeading("Timer", bottomBar, "05:00", 60f, NoirArt.Text, 6f, TextAlignmentOptions.TopLeft);
            timerText.textWrappingMode = TextWrappingModes.NoWrap;
            NoirUI.Place(timerText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 1f),
                new Vector2(28f, 20f), new Vector2(TimerBlockWidth, 72f));

            // Right: case file and accusation
            accuseButton = NoirUI.CreateButton("AccuseButton", bottomBar, "", 28f, NoirButtonStyle.Danger, OpenAccuseDialog, out accuseButtonLabel);
            loc.BindDynamic(accuseButtonLabel, AccuseButtonText); // so the remaining question count is also written correctly when the language changes
            // The long "questions left" text shrinks until it fits on one line; the short text stays at 28.
            accuseButtonLabel.textWrappingMode = TextWrappingModes.NoWrap;
            accuseButtonLabel.enableAutoSizing = true;
            accuseButtonLabel.fontSizeMin = 16f;
            accuseButtonLabel.fontSizeMax = 28f;
            NoirUI.Place(accuseButton.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-28f, 0f), new Vector2(BarButtonWidth, 76f));
            TextMeshProUGUI caseLabel;
            caseFileButton = UIKit.CreateButton(bottomBar, loc, "CaseFileButton", "ui_case_file", 24f, NoirButtonStyle.Secondary, UIKit.WithClick(OpenCaseOverlay), out caseLabel);
            NoirUI.Place(caseFileButton.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-28f - BarButtonWidth - Gap, 0f), new Vector2(BarButtonWidth, 76f));

            // Middle: input area
            RectTransform middle = NoirUI.CreateRect("InputArea", bottomBar);
            middle.anchorMin = Vector2.zero;
            middle.anchorMax = Vector2.one;
            middle.offsetMin = new Vector2(28f + TimerBlockWidth + 20f, 16f);
            middle.offsetMax = new Vector2(-(28f + BarButtonWidth * 2f + Gap + 24f), -16f);

            // Online: input box + ASK + character counter
            RectTransform online = NoirUI.CreateRect("Online", middle);
            NoirUI.Stretch(online);
            onlineGroup = online.gameObject;

            int maxChars = gm != null ? gm.MaxInputChars : 300;
            questionInput = NoirUI.CreateInputField("QuestionInput", online, "", 26f, false, maxChars);
            loc.Bind((TMP_Text)questionInput.placeholder, "ui_question_ph");
            RectTransform qrt = (RectTransform)questionInput.transform;
            qrt.anchorMin = new Vector2(0f, 0.5f);
            qrt.anchorMax = new Vector2(1f, 0.5f);
            qrt.pivot = new Vector2(0.5f, 0.5f);
            qrt.offsetMin = new Vector2(0f, 10f - 34f);
            qrt.offsetMax = new Vector2(-176f, 10f + 34f);
            questionInput.onSubmit.AddListener(OnQuestionSubmitted);
            questionInput.onValueChanged.AddListener(_ => UpdateCharCounter());

            TextMeshProUGUI askLabel;
            askButton = UIKit.CreateButton(online, loc, "AskButton", "btn_ask", 26f, NoirButtonStyle.Primary, OnAskClicked, out askLabel);
            NoirUI.Place(askButton.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(0f, 10f), new Vector2(160f, 68f));

            charCounter = NoirUI.CreateText("CharCounter", online, "", 20f, NoirArt.TextFaint, TextAlignmentOptions.TopRight);
            RectTransform crt = charCounter.rectTransform;
            crt.anchorMin = new Vector2(0f, 0.5f);
            crt.anchorMax = new Vector2(1f, 0.5f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.offsetMin = new Vector2(0f, 10f - 34f - 30f);
            crt.offsetMax = new Vector2(-176f, 10f - 34f - 2f);
            charCounter.textWrappingMode = TextWrappingModes.NoWrap;

            // Offline: prepared question list
            RectTransform offlineRt = NoirUI.CreateRect("Offline", middle);
            NoirUI.Stretch(offlineRt);
            offlineGroup = offlineRt.gameObject;

            TextMeshProUGUI choicesLabel = NoirUI.CreateHeading("ChoicesLabel", offlineRt, "", 20f, NoirArt.TextDim, 6f, TextAlignmentOptions.TopLeft, false);
            TopStrip(choicesLabel.rectTransform, 0f, 28f, 0f);
            loc.Bind(choicesLabel, "ui_prepared");
            choicesScroll = NoirUI.CreateScroll("Choices", offlineRt, 8f, new RectOffset(0, 8, 0, 0), out choicesContent);
            NoirUI.Stretch((RectTransform)choicesScroll.transform, 0f, 0f, 0f, 34f);
            noChoices = NoirUI.CreateText("NoChoices", offlineRt, "", 24f, NoirArt.AmberSoft, TextAlignmentOptions.Center, FontStyles.Italic);
            NoirUI.Stretch(noChoices.rectTransform, 0f, 0f, 0f, 34f);
            loc.Bind(noChoices, "ui_no_choices");
        }

        // ---- Accusation window ----
        private GameObject BuildAccuseDialog(Transform parent)
        {
            RectTransform overlay = NoirUI.CreateRect("AccuseDialog", parent);
            NoirUI.Stretch(overlay);
            FullScreenBlocker(overlay, 0.75f);

            Image panel = NoirUI.CreatePanel("Panel", overlay, NoirArt.PanelFillSolid,
                new Color(NoirArt.Danger.r, NoirArt.Danger.g, NoirArt.Danger.b, 0.7f));
            RectTransform prt = panel.rectTransform;
            prt.anchorMin = new Vector2(0.5f, 0.1f);
            prt.anchorMax = new Vector2(0.5f, 0.9f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = Vector2.zero;
            prt.sizeDelta = new Vector2(1100f, 0f);

            TextMeshProUGUI title = NoirUI.CreateHeading("Title", prt, "", 40f, NoirArt.Danger, 16f, TextAlignmentOptions.Top);
            loc.Bind(title, "ui_accusation");
            TopStrip(title.rectTransform, 30f, 52f, 40f);

            accusePrompt = NoirUI.CreateText("Prompt", prt, AccusePromptText, 26f, NoirArt.Text, TextAlignmentOptions.Top);
            TopStrip(accusePrompt.rectTransform, 92f, 70f, 60f);

            TextMeshProUGUI warning = NoirUI.CreateText("Warning", prt, "", 22f, NoirArt.DangerSoft, TextAlignmentOptions.Top, FontStyles.Italic);
            TopStrip(warning.rectTransform, 164f, 34f, 60f);
            loc.Bind(warning, "ui_accuse_warning");

            int maxChars = gm != null ? gm.MaxInputChars : 300;
            accuseInput = NoirUI.CreateInputField("AccuseInput", prt, "", 26f, true, maxChars);
            loc.Bind((TMP_Text)accuseInput.placeholder, "ui_accuse_ph");
            NoirUI.Stretch((RectTransform)accuseInput.transform, 60f, 180f, 60f, 212f);
            accuseInput.onValueChanged.AddListener(_ => RefreshAccuseDialog());

            RectTransform optionsRoot = NoirUI.CreateRect("Options", prt);
            NoirUI.Stretch(optionsRoot, 60f, 180f, 50f, 212f);
            ScrollRect optionsScroll = NoirUI.CreateScroll("OptionsScroll", optionsRoot, 10f, new RectOffset(0, 8, 0, 0), out accuseOptionsContent);
            NoirUI.Stretch((RectTransform)optionsScroll.transform);
            accuseOptionsRoot = optionsRoot.gameObject;

            accuseStatus = NoirUI.CreateText("Status", prt, "", 24f, NoirArt.Amber, TextAlignmentOptions.Center, FontStyles.Italic);
            BottomStrip(accuseStatus.rectTransform, 116f, 50f, 60f);

            TextMeshProUGUI cancelLabel;
            cancelButton = UIKit.CreateButton(prt, loc, "CancelButton", "ui_cancel", 24f, NoirButtonStyle.Secondary, UIKit.WithClick(CloseAccuseDialog), out cancelLabel);
            NoirUI.Place(cancelButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1f, 0f),
                new Vector2(-12f, 32f), new Vector2(240f, 72f));

            confirmButton = UIKit.CreateButton(prt, loc, "ConfirmButton", "ui_confirm_accusation", 26f, NoirButtonStyle.Danger, OnConfirmClicked, out confirmLabel);
            NoirUI.Place(confirmButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f),
                new Vector2(12f, 32f), new Vector2(420f, 72f));

            return overlay.gameObject;
        }

        // ---- Result screen ----
        private GameObject BuildResultScreen(Transform parent)
        {
            RectTransform screen = NoirUI.CreateRect("ResultScreen", parent);
            NoirUI.Stretch(screen);

            Image panel = NoirUI.CreatePanel("ResultPanel", screen, NoirArt.PanelFill, NoirArt.AmberFrame);
            RectTransform prt = panel.rectTransform;
            prt.anchorMin = new Vector2(0.5f, 0.07f);
            prt.anchorMax = new Vector2(0.5f, 0.93f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = Vector2.zero;
            prt.sizeDelta = new Vector2(1120f, 0f);

            resultTitle = NoirUI.CreateHeading("Title", prt, "", 72f, NoirArt.Amber, 18f, TextAlignmentOptions.Top);
            resultTitle.textWrappingMode = TextWrappingModes.NoWrap;
            resultTitle.enableAutoSizing = true;
            resultTitle.fontSizeMin = 40f;
            resultTitle.fontSizeMax = 72f;
            TopStrip(resultTitle.rectTransform, 40f, 92f, 40f);

            resultSubtitle = NoirUI.CreateText("Subtitle", prt, "", 26f, NoirArt.TextDim, TextAlignmentOptions.Top, FontStyles.Italic);
            TopStrip(resultSubtitle.rectTransform, 142f, 72f, 80f);

            Image sep = NoirUI.CreateImage("Separator", prt, NoirArt.AmberFrame);
            TopStrip(sep.rectTransform, 226f, 2f, 160f);

            RectTransform content;
            resultScroll = NoirUI.CreateScroll("Body", prt, 10f, new RectOffset(0, 10, 0, 10), out content);
            NoirUI.Stretch((RectTransform)resultScroll.transform, 70f, 210f, 54f, 248f);

            resultEpilogue = NoirUI.CreateText("Epilogue", content, "", 26f, NoirArt.Text);
            resultEpilogue.margin = new Vector4(0f, 0f, 0f, 18f);

            loc.Bind(NoirUI.CreateHeading("LieHeading", content, "", 26f, NoirArt.Amber, 12f), "ui_the_lie");
            resultLie = NoirUI.CreateText("Lie", content, "", 26f, NoirArt.Text);
            resultCallHeading = NoirUI.CreateHeading("CallHeading", content, "", 26f, NoirArt.Amber, 12f);
            loc.Bind(resultCallHeading, "ui_your_call");
            resultCallHeading.margin = new Vector4(0f, 14f, 0f, 0f);
            resultCall = NoirUI.CreateText("Call", content, "", 24f, NoirArt.TextDim, TextAlignmentOptions.TopLeft, FontStyles.Italic);

            resultError = NoirUI.CreateText("Error", prt, "", 22f, NoirArt.DangerSoft, TextAlignmentOptions.Center, FontStyles.Italic);
            BottomStrip(resultError.rectTransform, 166f, 32f, 80f);

            resultTime = NoirUI.CreateHeading("TimeLeft", prt, "", 26f, NoirArt.TextDim, 10f, TextAlignmentOptions.Center);
            BottomStrip(resultTime.rectTransform, 124f, 38f, 80f);

            // Three buttons side by side: NEW CASE, MAIN MENU, QUIT (symmetric around the middle, pivot bottom-left)
            TextMeshProUGUI newLabel;
            Button newCase = UIKit.CreateButton(prt, loc, "NewCaseButton", "menu_new_case", 28f, NoirButtonStyle.Primary, UIKit.WithClick(OnRestartClicked), out newLabel);
            NoirUI.Place(newCase.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f),
                new Vector2(-456f, 36f), new Vector2(330f, 76f));
            TextMeshProUGUI mainLabel;
            Button mainMenu = UIKit.CreateButton(prt, loc, "MainMenuButton", "menu_main", 26f, NoirButtonStyle.Secondary, UIKit.WithClick(OnMainMenuFromScreen), out mainLabel);
            NoirUI.Place(mainMenu.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f),
                new Vector2(-110f, 36f), new Vector2(330f, 76f));
            TextMeshProUGUI quitLabel;
            Button quit = UIKit.CreateButton(prt, loc, "QuitButton", "menu_quit", 26f, NoirButtonStyle.Secondary, UIKit.WithClick(QuitGame), out quitLabel);
            NoirUI.Place(quit.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f),
                new Vector2(236f, 36f), new Vector2(220f, 76f));

            return screen.gameObject;
        }
    }
}
