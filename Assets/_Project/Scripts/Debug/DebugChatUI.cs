// Written with AI assistance (Claude); to be reviewed by Baha.
// TEMPORARY developer test UI (IMGUI / OnGUI). Exists so the team can play the interrogation in the editor
// before Eren's real UI arrives. Uses no prefab, Canvas or TextMeshPro, so it does not
// clash with Eren's UIManager. Once Eren's UIManager is in the scene, disable the "DebugUI"
// object or delete this file and the object. Disables itself in non-development builds.
// Contract (Docs/TASKS.md "UI connection"): subscribes to GameManager events in OnEnable,
// unsubscribes in OnDisable; sends text only via StartInterrogation / SubmitQuestion / SubmitAccusation.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameStudio
{
    public class DebugChatUI : MonoBehaviour
    {
        [Header("References (searched in the scene if empty)")]
        [SerializeField] private GameManager gameManager = null;

        [Header("Appearance")]
        [Tooltip("Show the UI? Toggled with F1 during play.")]
        [SerializeField] private bool showUI = true;

        private const float ReferenceHeight = 1080f;
        private const float AccuseConfirmSeconds = 3f;
        private const float AccuseConfirmMinDelay = 0.4f; // prevents accidental accusation by double-click
        private const int MaxLogEntries = 200;
        private const string InputControlName = "DebugChatInput";

        private enum Speaker { Player, Suspect, Partner, System }

        private struct LogEntry
        {
            public Speaker speaker;
            public string display; // "Speaker: text" — built once in AddLog
        }

        // State from events (also read from GameManager on subscribe).
        private GameState state = GameState.CaseFile;
        private float remainingSeconds;
        private bool busy;
        private bool hasResult;
        private bool resultWon;
        private GameOverReason resultReason;
        private string lastError = "";

        private readonly List<LogEntry> log = new List<LogEntry>();
        private Vector2 scrollPos;
        private bool scrollToBottom;
        private string inputText = "";
        private bool refocusInput;

        // Accusation confirm: after the first click a second click is needed within 0.4–3 s.
        private float accuseFirstClickTime = -100f;
        private string accuseConfirmText = "";

        // Game state is not changed inside OnGUI (to avoid IMGUI layout errors);
        // buttons leave a request, which runs in Update.
        private enum PendingAction { None, Start, Question, Accuse, Restart }
        private PendingAction pending = PendingAction.None;
        private string pendingText = "";

        // Styles are created once (not recreated every frame).
        private bool stylesReady;
        private GUIStyle labelStyle, titleStyle, bigStyle, boxStyle, buttonStyle, fieldStyle, warnStyle;
        private GUIStyle footerStyle, counterStyle;
        private GUIStyle playerStyle, suspectStyle, partnerStyle, systemStyle, timerStyle, timerRedStyle;

        private bool subscribed;

        private void Awake()
        {
            // This temporary UI does not run in non-development builds (the editor counts as debug).
            if (!UnityEngine.Debug.isDebugBuild)
            {
                enabled = false;
                return;
            }
        }

        private void OnEnable()
        {
            if (!UnityEngine.Debug.isDebugBuild)
            {
                enabled = false;
                return;
            }

            ResolveRefs();
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        // If the real UI (UIManager) is in the scene, this temporary UI disables itself (no double UI).
        // UIManager is created in AfterSceneLoad, so the check is done in Start and the first Update,
        // not in Awake/OnEnable. If UIManager stayed disabled because of TMP resources, this UI stays on.
        private bool checkedForRealUI;

        private void Start()
        {
            DisableIfRealUI();
        }

        private bool DisableIfRealUI()
        {
            checkedForRealUI = true;
            UIManager realUI = FindFirstObjectByType<UIManager>();
            if (realUI != null && realUI.isActiveAndEnabled)
            {
                enabled = false;
                return true;
            }
            return false;
        }

        private void ResolveRefs()
        {
            if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        }

        private void Subscribe()
        {
            if (subscribed || gameManager == null)
            {
                return;
            }

            gameManager.StateChanged += OnStateChanged;
            gameManager.TimerChanged += OnTimerChanged;
            gameManager.PlayerMessage += OnPlayerMessage;
            gameManager.PlayerAccusation += OnPlayerAccusation;
            gameManager.SuspectReply += OnSuspectReply;
            gameManager.PartnerHint += OnPartnerHint;
            gameManager.Busy += OnBusy;
            gameManager.ErrorRaised += OnError;
            gameManager.GameOver += OnGameOver;
            subscribed = true;

            // If we subscribed late, read the current values here.
            state = gameManager.CurrentState;
            remainingSeconds = gameManager.RemainingSeconds;
            busy = gameManager.IsBusy;
        }

        private void Unsubscribe()
        {
            if (!subscribed)
            {
                return;
            }

            if (gameManager != null)
            {
                gameManager.StateChanged -= OnStateChanged;
                gameManager.TimerChanged -= OnTimerChanged;
                gameManager.PlayerMessage -= OnPlayerMessage;
                gameManager.PlayerAccusation -= OnPlayerAccusation;
                gameManager.SuspectReply -= OnSuspectReply;
                gameManager.PartnerHint -= OnPartnerHint;
                gameManager.Busy -= OnBusy;
                gameManager.ErrorRaised -= OnError;
                gameManager.GameOver -= OnGameOver;
            }
            subscribed = false;
        }

        // ---- Event handlers (harmless even if they arrive after disabling) ----

        private void OnStateChanged(GameState newState)
        {
            if (this == null) return;
            state = newState;
            if (newState == GameState.Interrogating)
            {
                scrollToBottom = true;
                refocusInput = true;
            }
        }

        private void OnTimerChanged(float seconds)
        {
            if (this == null) return;
            remainingSeconds = seconds;
        }

        private void OnPlayerMessage(string text)
        {
            if (this == null) return;
            AddLog(Speaker.Player, text);
            inputText = ""; // The question was actually sent, clear the box.
            ResetAccuseConfirm();
        }

        private void OnPlayerAccusation(string text)
        {
            if (this == null) return;
            AddLog(Speaker.Player, "Accusation: " + text);
        }

        private void OnSuspectReply(string text)
        {
            if (this == null) return;
            AddLog(Speaker.Suspect, text);
        }

        private void OnPartnerHint(string text)
        {
            if (this == null) return;
            AddLog(Speaker.Partner, text);
        }

        private void OnBusy(bool value)
        {
            if (this == null) return;
            busy = value;
            if (!value) refocusInput = true;
        }

        private void OnError(string message)
        {
            if (this == null) return;
            lastError = message ?? "";
            AddLog(Speaker.System, message);
        }

        private void OnGameOver(bool won, GameOverReason reason)
        {
            if (this == null) return;
            hasResult = true;
            resultWon = won;
            resultReason = reason;
            scrollToBottom = true;
        }

        private void AddLog(Speaker speaker, string text)
        {
            AddLogRaw(speaker, Prefix(speaker) + (text ?? ""));
        }

        private void AddLogRaw(Speaker speaker, string display)
        {
            LogEntry entry;
            entry.speaker = speaker;
            entry.display = display;
            log.Add(entry);
            if (log.Count > MaxLogEntries) log.RemoveAt(0);
            scrollToBottom = true;
        }

        private void ResetAccuseConfirm()
        {
            accuseFirstClickTime = -100f;
            accuseConfirmText = "";
        }

        // ---- Update: F1 and pending button requests ----

        private void Update()
        {
            if (!checkedForRealUI && DisableIfRealUI())
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.F1))
            {
                showUI = !showUI;
            }

            if (pending == PendingAction.None)
            {
                return;
            }

            PendingAction action = pending;
            string text = pendingText;
            pending = PendingAction.None;
            pendingText = "";

            if (action == PendingAction.Restart)
            {
                ReloadScene();
                return;
            }

            if (gameManager == null)
            {
                return;
            }

            switch (action)
            {
                case PendingAction.Start:
                    gameManager.StartInterrogation();
                    break;
                case PendingAction.Question:
                    ResetAccuseConfirm();
                    gameManager.SubmitQuestion(text);
                    break;
                case PendingAction.Accuse:
                    // Logging happens in the PlayerAccusation event (only if the accusation is accepted).
                    gameManager.SubmitAccusation(text);
                    break;
            }
        }

        private static void ReloadScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.buildIndex >= 0)
            {
                SceneManager.LoadScene(active.buildIndex);
            }
            else
            {
                SceneManager.LoadScene(active.name);
            }
        }

        // ---- Drawing ----

        private void OnGUI()
        {
            if (!showUI)
            {
                return;
            }

            EnsureStyles();

            // Scale by a height of 1080: looks the same at 1920x1080 and 1280x720.
            float scale = Mathf.Max(0.1f, Screen.height / ReferenceHeight);
            Matrix4x4 oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            float h = ReferenceHeight;

            if (gameManager == null)
            {
                GUI.Label(new Rect(20f, 20f, w - 40f, 40f), "[DebugChatUI] No GameManager found in the scene.", warnStyle);
                GUI.matrix = oldMatrix;
                return;
            }

            float top = 10f;
            if (!gameManager.IsApiValid)
            {
                GUI.Label(new Rect(20f, top, w - 40f, 34f),
                    "No API key: put a key in the openai_config.json file in the project root.", warnStyle);
                top += 40f;
            }

            Rect area = new Rect(20f, top, w - 40f, h - top - 50f);

            switch (state)
            {
                case GameState.CaseFile:
                    DrawCaseFile(area);
                    break;
                case GameState.Interrogating:
                    DrawInterrogation(area);
                    break;
                default:
                    DrawResult(area);
                    break;
            }

            GUI.Label(new Rect(20f, h - 30f, w - 40f, 24f), "Temporary debug UI — F1: hide/show", footerStyle);
            GUI.matrix = oldMatrix;
        }

        // Outside the interrogation screen the last error shows as a yellow line. Returns the height used.
        private float DrawLastError(Rect area)
        {
            if (string.IsNullOrEmpty(lastError))
            {
                return 0f;
            }
            GUI.Label(new Rect(area.x, area.y, area.width, 34f), "System: " + lastError, warnStyle);
            return 40f;
        }

        private void DrawCaseFile(Rect area)
        {
            float errH = DrawLastError(area);

            SuspectProfile suspect = gameManager.CurrentSuspect;
            string name = SuspectName(suspect);
            string summary = suspect != null && !string.IsNullOrEmpty(suspect.caseFileSummary)
                ? suspect.caseFileSummary
                : "Case file (summary not found).";

            float panelW = Mathf.Min(1100f, area.width);
            Rect panel = new Rect(area.x + (area.width - panelW) * 0.5f, area.y + 40f + errH, panelW, area.height - 120f - errH);
            GUI.Box(panel, GUIContent.none, boxStyle);

            GUILayout.BeginArea(new Rect(panel.x + 20f, panel.y + 20f, panel.width - 40f, panel.height - 40f));
            GUILayout.Label("Case file", titleStyle);
            GUILayout.Label("Suspect: " + name, labelStyle);
            GUILayout.Space(12f);
            GUILayout.Label(summary, labelStyle);
            GUILayout.EndArea();

            Rect btn = new Rect(area.x + (area.width - 320f) * 0.5f, panel.yMax + 16f, 320f, 56f);
            if (GUI.Button(btn, "Start Interrogation", buttonStyle))
            {
                pending = PendingAction.Start;
            }
        }

        private void DrawInterrogation(Rect area)
        {
            string suspectName = SuspectName(gameManager.CurrentSuspect);

            // Top bar: timer + suspect name
            Rect bar = new Rect(area.x, area.y, area.width, 50f);
            GUI.Box(bar, GUIContent.none, boxStyle);
            int total = Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds));
            string timer = string.Format("Lawyer: {0:00}:{1:00}", total / 60, total % 60);
            GUI.Label(new Rect(bar.x + 16f, bar.y + 8f, 300f, 34f), timer, remainingSeconds < 30f ? timerRedStyle : timerStyle);
            GUI.Label(new Rect(bar.x + 330f, bar.y + 10f, bar.width - 346f, 30f), "Suspect: " + suspectName, labelStyle);

            // Bottom bar: text box + buttons
            float bottomH = 60f;
            Rect bottom = new Rect(area.x, area.yMax - bottomH, area.width, bottomH);

            // Chat log
            float busyH = 30f;
            Rect logRect = new Rect(area.x, bar.yMax + 10f, area.width, bottom.y - bar.yMax - 20f - busyH);
            DrawLog(logRect);

            if (busy)
            {
                GUI.Label(new Rect(area.x + 8f, logRect.yMax + 2f, 400f, busyH), "Waiting for reply...", warnStyle);
            }

            bool canType = !busy && state == GameState.Interrogating;
            float btnW = 140f;
            float accuseW = 230f;
            Rect fieldRect = new Rect(bottom.x, bottom.y + 6f, bottom.width - btnW - accuseW - 20f, 48f);
            Rect askRect = new Rect(fieldRect.xMax + 10f, bottom.y + 6f, btnW, 48f);
            Rect accuseRect = new Rect(askRect.xMax + 10f, bottom.y + 6f, accuseW, 48f);

            // Enter: caught before the TextField is drawn.
            Event e = Event.current;
            bool enterPressed = e.type == EventType.KeyDown
                && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.character == '\n')
                && GUI.GetNameOfFocusedControl() == InputControlName;
            if (enterPressed)
            {
                if (canType) QueueQuestion();
                e.Use();
            }

            bool oldEnabled = GUI.enabled;
            GUI.enabled = canType;

            GUI.SetNextControlName(InputControlName);
            string newText = GUI.TextField(fieldRect, inputText ?? "", gameManager.MaxInputChars, fieldStyle);
            if (newText != inputText)
            {
                inputText = newText;
                ResetAccuseConfirm(); // confirmation resets when the text changes
            }

            // When the reply arrives, give focus back to the text box (focus is lost while it is locked).
            if (refocusInput && canType)
            {
                GUI.FocusControl(InputControlName);
                refocusInput = false;
            }

            if (GUI.Button(askRect, "Ask", buttonStyle))
            {
                QueueQuestion();
            }

            float sinceFirst = Time.unscaledTime - accuseFirstClickTime;
            bool confirming = sinceFirst <= AccuseConfirmSeconds && accuseConfirmText == inputText;
            if (GUI.Button(accuseRect, confirming ? "Are you sure? Accuse" : "Accuse", buttonStyle))
            {
                if (string.IsNullOrWhiteSpace(inputText))
                {
                    ResetAccuseConfirm();
                }
                else if (!confirming)
                {
                    accuseFirstClickTime = Time.unscaledTime;
                    accuseConfirmText = inputText;
                }
                else if (sinceFirst >= AccuseConfirmMinDelay)
                {
                    ResetAccuseConfirm();
                    pending = PendingAction.Accuse;
                    pendingText = inputText;
                }
                // A second click before 0.4 s is ignored (confirmation stays active).
            }

            GUI.enabled = oldEnabled;

            // Character counter: on the right so it does not overlap the "Waiting for reply..." text.
            GUI.Label(new Rect(area.xMax - 200f, logRect.yMax + 2f, 200f, busyH),
                (inputText ?? "").Length + " / " + gameManager.MaxInputChars, counterStyle);
        }

        private void QueueQuestion()
        {
            if (string.IsNullOrWhiteSpace(inputText))
            {
                return;
            }
            pending = PendingAction.Question;
            pendingText = inputText;
        }

        private void DrawLog(Rect rect)
        {
            GUI.Box(rect, GUIContent.none, boxStyle);

            // Auto scroll to bottom: applied on the Layout event so that Layout and Repaint in the same frame
            // use the same scroll value (the scroll view clamps it to the content height).
            if (scrollToBottom && Event.current.type == EventType.Layout)
            {
                scrollPos.y = float.MaxValue;
                scrollToBottom = false;
            }

            GUILayout.BeginArea(new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f, rect.height - 16f));
            scrollPos = GUILayout.BeginScrollView(scrollPos);
            for (int i = 0; i < log.Count; i++)
            {
                LogEntry entry = log[i];
                GUILayout.Label(entry.display, StyleFor(entry.speaker));
                GUILayout.Space(6f);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawResult(Rect area)
        {
            float errH = DrawLastError(area);

            bool won = hasResult ? resultWon : state == GameState.Won;
            string text = hasResult ? TranslateReason(resultReason) : (won ? "You won" : "You lost");

            Color old = GUI.contentColor;
            GUI.contentColor = won ? new Color(0.5f, 1f, 0.5f) : new Color(1f, 0.45f, 0.45f);
            Rect titleRect = new Rect(area.x, area.y + errH + 10f, area.width, 80f);
            GUI.Label(titleRect, text, bigStyle);
            GUI.contentColor = old;

            Rect btn = new Rect(area.x + (area.width - 320f) * 0.5f, titleRect.yMax + 10f, 320f, 56f);
            if (GUI.Button(btn, "Restart", buttonStyle))
            {
                pending = PendingAction.Restart;
            }

            // Chat log (read-only, scrollable).
            Rect logRect = new Rect(area.x, btn.yMax + 20f, area.width, area.yMax - btn.yMax - 20f);
            if (logRect.height > 60f)
            {
                DrawLog(logRect);
            }
        }

        private static string TranslateReason(GameOverReason reason)
        {
            switch (reason)
            {
                case GameOverReason.CorrectAccusation: return "Correct accusation — you won";
                case GameOverReason.WrongAccusation: return "Wrong accusation — you lost";
                case GameOverReason.LawyerArrived: return "The lawyer arrived — time is up, you lost";
                default: return reason.ToString();
            }
        }

        private static string SuspectName(SuspectProfile suspect)
        {
            return suspect != null && !string.IsNullOrEmpty(suspect.displayName) ? suspect.displayName : "Suspect";
        }

        private string Prefix(Speaker speaker)
        {
            switch (speaker)
            {
                case Speaker.Player: return "You: ";
                case Speaker.Suspect: return SuspectName(gameManager != null ? gameManager.CurrentSuspect : null) + ": ";
                case Speaker.Partner: return "Partner: ";
                default: return "System: ";
            }
        }

        private GUIStyle StyleFor(Speaker speaker)
        {
            switch (speaker)
            {
                case Speaker.Player: return playerStyle;
                case Speaker.Suspect: return suspectStyle;
                case Speaker.Partner: return partnerStyle;
                default: return systemStyle;
            }
        }

        // GUI.skin can only be used inside OnGUI, so styles are set up once on the first draw.
        private void EnsureStyles()
        {
            if (stylesReady)
            {
                return;
            }

            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, wordWrap = true, richText = false };
            titleStyle = new GUIStyle(labelStyle) { fontSize = 30, fontStyle = FontStyle.Bold };
            bigStyle = new GUIStyle(labelStyle) { fontSize = 48, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            boxStyle = new GUIStyle(GUI.skin.box);
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 20 };
            fieldStyle = new GUIStyle(GUI.skin.textField) { fontSize = 20, wordWrap = false, alignment = TextAnchor.MiddleLeft };

            warnStyle = ColoredLabel(new Color(1f, 0.9f, 0.3f));
            playerStyle = ColoredLabel(new Color(0.85f, 0.85f, 0.85f));
            suspectStyle = ColoredLabel(new Color(0.55f, 0.8f, 1f));
            partnerStyle = ColoredLabel(new Color(0.6f, 1f, 0.6f));
            systemStyle = ColoredLabel(new Color(1f, 0.9f, 0.3f));
            timerStyle = ColoredLabel(Color.white);
            timerStyle.fontSize = 26;
            timerStyle.fontStyle = FontStyle.Bold;
            timerRedStyle = new GUIStyle(timerStyle);
            timerRedStyle.normal.textColor = new Color(1f, 0.3f, 0.3f);

            footerStyle = new GUIStyle(labelStyle) { fontSize = 15, wordWrap = false };
            footerStyle.normal.textColor = new Color(0.7f, 0.7f, 0.7f);
            counterStyle = new GUIStyle(labelStyle) { fontSize = 16, wordWrap = false, alignment = TextAnchor.MiddleRight };

            stylesReady = true;
        }

        private GUIStyle ColoredLabel(Color color)
        {
            GUIStyle s = new GUIStyle(labelStyle);
            s.normal.textColor = color;
            return s;
        }
    }
}
