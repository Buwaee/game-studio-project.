// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Oyunun asıl arayüzü (uGUI + TextMeshPro), tamamen kodla ve çalışma anında kurulur; sahneye ya da
// prefab'a bir şey dizilmez. Sahnede GameManager varsa kendini oluşturur (RuntimeInitializeOnLoadMethod).
// Ekranlar: dava dosyası → sorgu (ortak paneli, şüpheli paneli, alt çubuk) → sonuç.
// Sözleşme: oyun mantığı burada değil. Arayüz yalnız GameManager olaylarını dinler ve public
// metotlarını (StartInterrogation, SubmitQuestion, SubmitChoice, SubmitAccusation,
// SubmitAccusationChoice, RestartGame) çağırır. OnEnable'da abone olur, OnDisable'da bırakır.

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GameStudio
{
    public class UIManager : MonoBehaviour
    {
        // ---- Yerleşim (1920x1080 referans birimleri) ----
        private const float Margin = 24f;
        private const float HeaderHeight = 56f;
        private const float BottomBarOnline = 150f;
        private const float BottomBarOffline = 330f;
        private const float PartnerWidth = 430f;
        private const float PartnerNameHeight = 76f;                 // ortak adı: en çok iki satır
        private const float PartnerNameShift = PartnerNameHeight - 40f; // eski tek satırlık ada göre aşağı kayma
        private const float Gap = 16f;
        private const float PortraitWidth = 256f;   // portre sütununun genişliği (en büyük portre)
        private const float PortraitHeight = 320f;  // en büyük portre yüksekliği (4:5)
        private const float PortraitMinHeight = 120f;
        private const float PortraitTop = 28f;
        private const float PortraitInfoGap = 16f;
        private const float InfoBottom = 16f;
        private const float InfoMinHeight = 230f;   // ad (2 satır) + rol (3 satır) + ruh hâli için garanti alan
        private const float RoomLabelX = 580f;
        private const float BadgeWidth = 520f;
        private const float TimerBlockWidth = 270f;
        private const float BarButtonWidth = 230f;

        // ---- Davranış ----
        private const float DangerSeconds = 30f;
        private const float ShakeDuration = 0.35f;
        private const float ShakeStrength = 14f;
        private const float FlashPeak = 0.55f;
        private const int MaxChatEntries = 200;
        private const float CaseFileEnterDelay = 0.4f; // dava dosyası açılır açılmaz Enter yanlışlıkla başlatmasın

        // ---- Oyuncuya görünen metinler (İngilizce) ----
        private const string GameTitle = "TRUTH OR LIES NOIR";
        private const string RulesText = "You have 5 minutes before the lawyer arrives. Find the one lie and call it out. A wrong accusation ends the interview.";
        private const string NoApiText = "No line to headquarters: this interrogation will be played with prepared questions.";
        private const string NoApiNoQuestionsText = "No connection and no prepared questions for this suspect. Add an API key to play.";
        private const string PartnerWaitingText = "Your partner leans against the wall, watching the suspect. Notes will come in as the interview goes on.";
        private const string NoChoicesText = "No more questions. Make your accusation.";
        private const string AccusePromptText = "State the lie: what did the suspect claim, and what proves it false?";
        private const string AccuseOptionsPromptText = "Pick the evidence that breaks the suspect's story.";
        private const string AccuseWarningText = "Think it through. A wrong accusation ends the interview.";
        private const string WeighingText = "The captain is weighing your accusation";
        private const string WaitSuspectText = "Wait for the suspect to finish answering.";
        private const string ClockRunningText = "The clock is still running.";
        private const string InterviewStartText = "The suspect is seated. The lawyer is on the way.";

        private enum ChatKind { Detective, Suspect, Accusation, System, Error }

        // Dava dosyası görünümü iki yerde kurulur: açılış ekranı ve sorgu sırasında açılan pencere.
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

        // Olaylardan gelen durum
        private GameState state = GameState.CaseFile;
        private float remaining;
        private bool busy;
        private bool offline;
        private bool accusationPending; // suçlama kabul edildi, karar bekleniyor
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

        // ---- Kök ----
        private RectTransform shakeRoot;
        private Image flashImage;
        private GameObject caseFileScreen;
        private GameObject interrogationScreen;
        private GameObject resultScreen;
        private CaseFileView caseFileView;

        // ---- Sorgu ekranı ----
        private GameObject offlineBadge;
        private RectTransform partnerPanel;
        private RectTransform suspectPanel;
        private RectTransform bottomBar;
        private TextMeshProUGUI partnerTitle;
        private ScrollRect hintsScroll;
        private RectTransform hintsContent;
        private TextMeshProUGUI hintsEmpty;
        private readonly List<TextMeshProUGUI> hintTexts = new List<TextMeshProUGUI>();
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

        // ---- Pencereler ----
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

        // ---- Sonuç ekranı ----
        private TextMeshProUGUI resultTitle;
        private TextMeshProUGUI resultSubtitle;
        private TextMeshProUGUI resultEpilogue; // gövdenin en üstü; boşsa ya da süre bittiyse gizli
        private TextMeshProUGUI resultLie;
        private TextMeshProUGUI resultCallHeading;
        private TextMeshProUGUI resultCall;
        private TextMeshProUGUI resultTime;
        private TextMeshProUGUI resultError;
        private ScrollRect resultScroll;

        private bool AnyDialogOpen
        {
            get { return (caseOverlay != null && caseOverlay.activeSelf) || (accuseDialog != null && accuseDialog.activeSelf); }
        }

        // ================================================================
        // Kendini başlatma
        // ================================================================

        // Uygulama kapanıyor mu (editörde Play'den çıkış dahil)? Kapanırken gelen olaylar yok sayılır.
        private static bool appQuitting;

        // Alan yeniden yüklenmesi kapalıyken de her Play'in başında statik durum sıfırlanır.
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
            // Editörde kodla üretilen dokular Play'den çıkışta bırakılır (her Play'de birikmesin).
            NoirArt.ReleaseAll();
#endif
        }

        // Olay işleyicileri yalnız arayüz canlıyken çalışır: uygulama kapanırken, sahne boşaltılırken
        // ya da arayüz nesneleri yok edilmişse erken dönülür.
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
            // Sonradan yüklenen sahneler için de (çift abonelik olmasın diye önce bırakılır).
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

        // TMP kaynakları içe aktarılmamışsa TMP_Settings.defaultFontAsset NullReference atar;
        // önce ayar dosyası yoklanır, yoksa arayüz hiç kurulmaz.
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
                Debug.LogError("[UIManager] TextMeshPro kaynakları bulunamadı (TMP Settings ya da varsayılan font yok). " +
                    "Editörde Window > TextMeshPro > Import TMP Essential Resources ile içe aktarın. Arayüz kurulmadı.");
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
                // Proje eski Input Manager kullanıyor (activeInputHandler: 0) → StandaloneInputModule.
                GameObject go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                es = go.GetComponent<EventSystem>();
            }
            // Gezinme olayları kapalı: Enter/ok tuşları seçili düğmeyi tetiklemesin; yazı kutusu yine çalışır.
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
                Debug.LogError("[UIManager] Sahnede GameManager bulunamadı.");
                return;
            }

            Subscribe();
            SyncFromGame();
        }

        private void OnDisable()
        {
            Unsubscribe();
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
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed)
            {
                return;
            }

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

        // Abone olunca güncel durumu GameManager'dan oku (GameManager.Start önce ya da sonra çalışmış olabilir).
        private void SyncFromGame()
        {
            busy = gm.IsBusy;
            remaining = gm.RemainingSeconds;
            ApplyOffline(gm.IsOffline);
            ApplyMood(gm.CurrentMood, false); // ilk okumada sarsıntı yok
            RebuildChoices(gm.CurrentChoices);
            UpdateTimerText(true);
            ShowState(gm.CurrentState);
        }

        // ================================================================
        // Olay işleyicileri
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
            // Soru gerçekten gönderildi; kutu ancak şimdi temizlenir (reddedilen soru kaybolmasın).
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
            AddHint(text);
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
                // Sorgu sürerken gelen hata, son suçlamanın karara bağlanmadığı anlamına gelir
                // (ör. hakem cevap vermedi). Sonuç ekranında "Your call" olarak gösterilmesin.
                lastAccusation = null;
            }
            if (accuseDialog != null && accuseDialog.activeSelf)
            {
                dialogError = message;
            }
            if (state != GameState.Interrogating)
            {
                // Dava dosyası / sonuç ekranında sohbet görünmez; hata ekranda da gösterilir.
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
        // Ekran geçişleri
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
            RefreshScreenErrors();
            RefreshLocks();
        }

        // Yeni tur: sohbet, ipuçları, giriş ve açık pencereler temizlenir.
        private void ResetRoundView()
        {
            CloseAllDialogs();
            NoirUI.DestroyChildren(chatContent);
            NoirUI.DestroyChildren(hintsContent);
            hintTexts.Clear();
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
        // Kilitler ve odak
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
            accuseButton.interactable = interrogating && !busy && !AnyDialogOpen;
            caseFileButton.interactable = interrogating && !AnyDialogOpen;

            typingText.gameObject.SetActive(interrogating && busy && !accusationPending);
            shownDots = -1; // göstergeler bir sonraki karede hemen yazılsın
            RefreshAccuseDialog();
        }

        private void TryFocusInput()
        {
            if (offline || !CanActInMain() || !questionInput.gameObject.activeInHierarchy)
            {
                // Sorgu dışında ya da çevrim dışında odak isteği düşer; meşgulken/pencere açıkken bekler.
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
        // Düğme ve klavye işlemleri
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
            pendingFocus = true; // Enter yazı kutusunu kapatır; bir sonraki karede yeniden odaklanır
            if (Time.frameCount == lastSubmitFrame) return; // aynı Enter iki kez gelmesin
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
                if (accuseDialog.activeSelf)
                {
                    CloseAccuseDialog();
                }
                else if (caseOverlay.activeSelf)
                {
                    CloseCaseOverlay();
                }
                return;
            }

            if (state == GameState.CaseFile && !AnyDialogOpen
                && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                && Time.unscaledTime - stateShownTime > CaseFileEnterDelay)
            {
                OnBeginClicked();
                return;
            }

            // 1–9: çevrim dışında ilk dokuz hazır soru (pencere açıkken ya da yazı kutusu odaktayken değil).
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

            // Şüpheli paneli yüksekliği değiştiyse (çözünürlük, çevrim dışı alt çubuk) portreyi yeniden ölçekle.
            if (suspectPanel != null && suspectPanel.gameObject.activeInHierarchy)
            {
                float panelHeight = suspectPanel.rect.height;
                if (Mathf.Abs(panelHeight - laidOutPanelHeight) > 0.5f)
                {
                    LayoutPortrait(panelHeight);
                }
            }

            // Yeni mesajdan sonra iki kare boyunca en alta kaydır (düzen bir kare gecikebilir).
            // Tüm tuvalleri değil yalnızca değişen içeriğin düzenini yenile.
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
        // Sayaç, ruh hâli, sarsıntı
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
                // Nabız: renk ve boyut unscaled zamanla atar.
                float p = Mathf.Abs(Mathf.Sin(Time.unscaledTime * Mathf.PI * 1.5f));
                timerText.color = Color.Lerp(NoirArt.Danger, NoirArt.DangerSoft, p);
                timerText.rectTransform.localScale = Vector3.one * (1f + 0.08f * p);
            }
            else
            {
                timerText.color = NoirArt.Text;
                timerText.rectTransform.localScale = Vector3.one;
            }
        }

        private void AnimateIndicators()
        {
            // Metin yalnız nokta sayısı değişince yenilenir (her karede yeni string üretilmesin).
            int dots = (int)(Time.unscaledTime * 3f) % 4;
            if (dots == shownDots)
            {
                return;
            }
            shownDots = dots;
            string dotText = new string('.', dots);

            if (typingText.gameObject.activeSelf)
            {
                typingText.text = SuspectDisplayName() + " is answering" + dotText;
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
                    moodText.text = "TENSE";
                    moodText.color = NoirArt.Amber;
                    portraitFrame.color = NoirArt.Amber;
                    break;
                case SuspectMood.Rattled:
                    moodText.text = "RATTLED";
                    moodText.color = NoirArt.Danger;
                    portraitFrame.color = NoirArt.Danger;
                    if (animate && isActiveAndEnabled)
                    {
                        if (shakeRoutine != null) StopCoroutine(shakeRoutine);
                        shakeRoutine = StartCoroutine(Shake());
                        flashAlpha = FlashPeak;
                    }
                    break;
                default:
                    moodText.text = "CALM";
                    moodText.color = NoirArt.TextDim;
                    portraitFrame.color = NoirArt.FrameNeutral;
                    break;
            }
        }

        // Canvas değil, altındaki kök titretilir (arka plan sabit kalır).
        private IEnumerator Shake()
        {
            float t = 0f;
            while (t < ShakeDuration)
            {
                t += Time.unscaledDeltaTime;
                float k = 1f - Mathf.Clamp01(t / ShakeDuration);
                shakeRoot.anchoredPosition = Random.insideUnitCircle * (ShakeStrength * k);
                yield return null;
            }
            shakeRoot.anchoredPosition = Vector2.zero;
            shakeRoutine = null;
        }

        // ================================================================
        // Çevrim içi / dışı, hazır sorular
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

            // Pencere açıkken mod değiştiyse suçlama yolunu yeniden kur.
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
            LayoutPortrait(suspectPanel.rect.height); // tuval boyutu henüz yoksa LateUpdate düzeltir
            chatScrollFrames = 2;
            hintScrollFrames = 2;
        }

        // Portre, ad/rol/ruh hâli sütununa en az InfoMinHeight bırakacak şekilde küçülür (4:5 oran korunur),
        // sütun içinde yatayda ortalanır; büyük panelde en fazla PortraitWidth x PortraitHeight olur.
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
            if (choicesContent == null || choicesScroll == null || noChoices == null) return; // sahne kapanıyor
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

        // Düğmenin yüksekliği etiketin sarılmış metnine göre büyüsün.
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
        // Sohbet ve ipuçları
        // ================================================================

        private string SuspectDisplayName()
        {
            SuspectProfile s = gm != null ? gm.CurrentSuspect : null;
            return s != null && !string.IsNullOrWhiteSpace(s.displayName) ? s.displayName.Trim() : "The suspect";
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
                // Sistem / Notice / hata: ortada, küçük, italik.
                h.childAlignment = TextAnchor.UpperCenter;
                h.padding = new RectOffset(60, 60, 4, 4);
                Color c = kind == ChatKind.Error ? NoirArt.DangerSoft : NoirArt.TextDim;
                NoirUI.CreateText("Text", row, text, 22f, c, TextAlignmentOptions.Top, FontStyles.Italic);
            }
            else
            {
                // Dedektif sağda (kehribar), şüpheli solda (açık renk). Balon metne göre daralır.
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

                string speaker = kind == ChatKind.Accusation ? "Your accusation" : detective ? "You" : SuspectDisplayName();
                Color speakerColor = kind == ChatKind.Accusation ? NoirArt.DangerSoft : detective ? NoirArt.Amber : NoirArt.TextDim;
                NoirUI.CreateHeading("Speaker", bubble.transform, speaker, 20f, speakerColor, 6f,
                    detective ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft);

                Color bodyColor = detective ? NoirArt.AmberSoft : NoirArt.Text;
                NoirUI.CreateText("Body", bubble.transform, text, 26f, bodyColor, TextAlignmentOptions.TopLeft);
            }

            // Çok eski satırları at (bellek ve düzen maliyeti sınırlı kalsın).
            while (chatContent.childCount > MaxChatEntries)
            {
                GameObject oldest = chatContent.GetChild(0).gameObject;
                oldest.transform.SetParent(null, false);
                Destroy(oldest);
            }

            chatScrollFrames = 2;
        }

        private void AddHint(string text)
        {
            if (!built || hintsContent == null || hintsEmpty == null || string.IsNullOrWhiteSpace(text)) return;

            hintsEmpty.gameObject.SetActive(false);
            for (int i = 0; i < hintTexts.Count; i++)
            {
                if (hintTexts[i] != null)
                {
                    hintTexts[i].color = NoirArt.TextFaint; // eskiler soluk
                }
            }

            TextMeshProUGUI t = NoirUI.CreateText("Hint", hintsContent, "“" + text.Trim() + "”", 24f, NoirArt.AmberSoft);
            hintTexts.Add(t);
            hintScrollFrames = 2;
        }

        // ================================================================
        // Dava dosyası, şüpheli başlığı, sonuç
        // ================================================================

        private void FillCaseFile(CaseFileView view, bool isScreen)
        {
            SuspectProfile s = gm != null ? gm.CurrentSuspect : null;

            view.name.text = s != null && !string.IsNullOrWhiteSpace(s.displayName) ? s.displayName.Trim() : "Unknown suspect";
            string role = s != null ? s.role : null;
            view.role.text = string.IsNullOrWhiteSpace(role) ? "" : role.Trim();

            view.summary.text = s != null && !string.IsNullOrWhiteSpace(s.caseFileSummary)
                ? s.caseFileSummary.Trim()
                : "The file is empty.";

            List<string> notes = new List<string>();
            if (s != null && s.evidenceNotes != null)
            {
                foreach (string note in s.evidenceNotes)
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

        // Açılış ekranında: hata varsa kırmızı hata, yoksa anahtarsız oyun notu.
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
                // Anahtarsız tur ancak şüphelinin sorulabilir kök hazır sorusu varsa çevrim dışı oynanır.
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
            suspectRole.text = s != null && !string.IsNullOrWhiteSpace(s.role) ? s.role.Trim() : "";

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
            partnerTitle.text = p != null && !string.IsNullOrWhiteSpace(p.displayName) ? p.displayName.Trim() : "Partner";
        }

        private void FillResult()
        {
            if (!built) return;

            GameOverReason why = reason;
            if (!hasReason)
            {
                // Geç abone olunduysa ya da GameOver henüz gelmediyse sebebi durumdan çıkar.
                why = state == GameState.Won ? GameOverReason.CorrectAccusation
                    : remaining <= 0.01f ? GameOverReason.LawyerArrived
                    : GameOverReason.WrongAccusation;
            }

            SuspectProfile s = gm != null ? gm.CurrentSuspect : null;

            // Kapanış metni: doğru suçlamada winEpilogue, yanlışta loseEpilogue; süre bittiyse ya da metin boşsa gizli.
            string epilogue = "";
            if (s != null)
            {
                if (why == GameOverReason.CorrectAccusation) epilogue = s.winEpilogue;
                else if (why == GameOverReason.WrongAccusation) epilogue = s.loseEpilogue;
            }
            bool hasEpilogue = !string.IsNullOrWhiteSpace(epilogue);
            resultEpilogue.gameObject.SetActive(hasEpilogue);
            resultEpilogue.text = hasEpilogue ? epilogue.Trim() : "";

            switch (why)
            {
                case GameOverReason.CorrectAccusation:
                    // Clara ve Marcus katil değil: yalnız katil yakalanınca "CASE CLOSED", yoksa yalan çökmüştür.
                    resultTitle.text = s != null && s.isKiller ? "CASE CLOSED" : "LIE EXPOSED";
                    resultTitle.color = NoirArt.Amber;
                    resultSubtitle.text = "You caught the lie and made it stick.";
                    break;
                case GameOverReason.WrongAccusation:
                    resultTitle.text = "WRONG CALL";
                    resultTitle.color = NoirArt.Danger;
                    resultSubtitle.text = "You called out the wrong thing. The suspect smiles, and the interview is over.";
                    break;
                default:
                    resultTitle.text = "THE LAWYER ARRIVED";
                    resultTitle.color = NoirArt.Danger;
                    resultSubtitle.text = "The door opens and the lawyer walks in. Time's up, and the lie walks out with the suspect.";
                    break;
            }

            resultLie.text = s != null && !string.IsNullOrWhiteSpace(s.hiddenContradiction)
                ? s.hiddenContradiction.Trim()
                : "Not on file.";

            // Avukat geldiyse karara bağlanmış bir suçlama yoktur; "Your call" hiç gösterilmez.
            bool hasCall = why != GameOverReason.LawyerArrived && !string.IsNullOrWhiteSpace(lastAccusation);
            resultCallHeading.gameObject.SetActive(hasCall);
            resultCall.gameObject.SetActive(hasCall);
            resultCall.text = hasCall ? lastAccusation : "";

            resultTime.text = "TIME LEFT  " + FormatTime(Mathf.CeilToInt(Mathf.Max(0f, remaining)));
        }

        // ================================================================
        // Pencereler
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
            if (state != GameState.Interrogating || busy || AnyDialogOpen) return;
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
            if (accusationPending && busy) return; // karar beklenirken kapatılamaz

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

        // Çevrim dışı ve seçenek varsa tek seçimli liste; yoksa yazılı suçlama.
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
            confirmLabel.text = usesOptions ? "CONFIRM" : "CONFIRM ACCUSATION";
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
            // Çağrıdan sonra arayüz durumu yazılmaz: oyun bu çağrının içinde bitmiş olabilir.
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
        // Kurulum
        // ================================================================

        private void BuildUI()
        {
            GameObject canvasGo = new GameObject("NoirCanvas", typeof(RectTransform));
            canvasGo.layer = 5;
            canvasGo.transform.SetParent(transform, false);
            canvasGo.SetActive(false); // bütün parçalar bağlanınca etkinleşir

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

            BuildBackground(root);

            shakeRoot = NoirUI.CreateRect("ShakeRoot", root);
            NoirUI.Stretch(shakeRoot);

            caseFileScreen = BuildCaseFileScreen(shakeRoot);
            interrogationScreen = BuildInterrogationScreen(shakeRoot);
            resultScreen = BuildResultScreen(shakeRoot);
            caseOverlay = BuildCaseOverlay(shakeRoot);
            accuseDialog = BuildAccuseDialog(shakeRoot);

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

            canvasGo.SetActive(true);
        }

        private void BuildBackground(Transform root)
        {
            Sprite art = Resources.Load<Sprite>("Art/Background_Room");
            Sprite sprite = art != null ? art : NoirArt.Background;

            Image fill = NoirUI.CreateImage("BackgroundFill", root, NoirArt.Ink);
            NoirUI.Stretch(fill.rectTransform);

            // Ekranı en-boy oranını bozmadan kaplar (taşan kısım kırpılır).
            Image bg = NoirUI.CreateImage("Background", root, Color.white, sprite);
            AspectRatioFitter fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = sprite.rect.width / Mathf.Max(1f, sprite.rect.height);
        }

        // Üstten y biriminde, verilen yükseklikte, iki yandan boşluklu yatay şerit.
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

        // ---- Dava dosyası (açılış ekranı ya da sorgu içi pencere) ----
        private CaseFileView BuildCaseFileView(Transform parent, bool isScreen)
        {
            CaseFileView view = new CaseFileView();
            // Sorgu içi pencere opak: arkadaki sohbet ve düğmeler okunmasın.
            Image panel = NoirUI.CreatePanel("CaseFilePanel", parent,
                isScreen ? NoirArt.PanelFill : NoirArt.PanelFillSolid, NoirArt.AmberFrame);
            RectTransform panelRt = panel.rectTransform;
            // Boyut, en uzun dosyanın (beş kanıt) 16:9 ekranda kaydırmadan sığmasına göre seçildi.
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

            TextMeshProUGUI label = NoirUI.CreateHeading("CaseFileLabel", panelRt, "CASE FILE", 28f, NoirArt.TextDim, 22f, TextAlignmentOptions.Top);
            TopStrip(label.rectTransform, y, 36f, 40f);
            y += 50f;

            view.name = NoirUI.CreateHeading("SuspectName", panelRt, "", 40f, NoirArt.Text, 6f, TextAlignmentOptions.Top);
            view.name.textWrappingMode = TextWrappingModes.NoWrap;
            view.name.overflowMode = TextOverflowModes.Ellipsis;
            TopStrip(view.name.rectTransform, y, 52f, 40f);
            y += 54f;

            view.role = NoirUI.CreateText("SuspectRole", panelRt, "", 24f, NoirArt.Amber, TextAlignmentOptions.Top, FontStyles.Italic);
            view.role.textWrappingMode = TextWrappingModes.NoWrap;
            view.role.overflowMode = TextOverflowModes.Ellipsis;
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
            view.evidenceHeading = NoirUI.CreateHeading("EvidenceHeading", content, "Evidence", 26f, NoirArt.Amber, 12f);
            view.evidenceHeading.margin = new Vector4(0f, 12f, 0f, 0f);
            view.evidence = NoirUI.CreateText("Evidence", content, "", 25f, NoirArt.Text);
            view.evidence.paragraphSpacing = 14f;

            if (isScreen)
            {
                TextMeshProUGUI rules = NoirUI.CreateText("Rules", panelRt, RulesText, 24f, NoirArt.TextDim, TextAlignmentOptions.Center);
                BottomStrip(rules.rectTransform, 150f, 66f, 80f);

                view.status = NoirUI.CreateText("Status", panelRt, "", 22f, NoirArt.AmberSoft, TextAlignmentOptions.Center, FontStyles.Italic);
                BottomStrip(view.status.rectTransform, 112f, 34f, 80f);

                TextMeshProUGUI btnLabel;
                Button begin = NoirUI.CreateButton("BeginButton", panelRt, "Begin interrogation", 28f, NoirButtonStyle.Primary, OnBeginClicked, out btnLabel);
                NoirUI.Place(begin.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 28f), new Vector2(480f, 76f));
            }
            else
            {
                // Sorgu içi pencere: sayaç durmaz, oyuncuya hatırlatılır.
                view.status = NoirUI.CreateText("ClockNote", panelRt, ClockRunningText, 22f, NoirArt.DangerSoft, TextAlignmentOptions.Center, FontStyles.Italic);
                BottomStrip(view.status.rectTransform, 104f, 32f, 80f);

                TextMeshProUGUI btnLabel;
                Button close = NoirUI.CreateButton("CloseButton", panelRt, "Close", 26f, NoirButtonStyle.Secondary, CloseCaseOverlay, out btnLabel);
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
            Button quit = NoirUI.CreateButton("QuitButton", screen, "Quit", 24f, NoirButtonStyle.Secondary, QuitGame, out quitLabel);
            NoirUI.Place(quit.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-Margin, Margin), new Vector2(170f, 60f));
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

        // ---- Sorgu ekranı ----
        private GameObject BuildInterrogationScreen(Transform parent)
        {
            RectTransform screen = NoirUI.CreateRect("InterrogationScreen", parent);
            NoirUI.Stretch(screen);

            // Üst şerit: oyun adı ve çevrim dışı rozeti
            TextMeshProUGUI title = NoirUI.CreateHeading("Title", screen, GameTitle, 26f, NoirArt.Amber, 14f, TextAlignmentOptions.MidlineLeft);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            NoirUI.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(Margin + 4f, -Margin), new Vector2(560f, HeaderHeight));
            TextMeshProUGUI room = NoirUI.CreateHeading("Room", screen, "Interrogation room", 22f, NoirArt.TextFaint, 10f, TextAlignmentOptions.MidlineLeft, false);
            room.textWrappingMode = TextWrappingModes.NoWrap;
            room.overflowMode = TextOverflowModes.Ellipsis;
            // "Interrogation room" başlığı ile rozetin arasını doldurur; rozetin sol kenarından Gap kadar önce biter,
            // böylece dar ekranda (4:3) üst üste binmez, sığmazsa üç noktayla kısalır.
            RectTransform roomRt = room.rectTransform;
            roomRt.anchorMin = new Vector2(0f, 1f);
            roomRt.anchorMax = new Vector2(1f, 1f);
            roomRt.pivot = new Vector2(0f, 1f);
            roomRt.offsetMin = new Vector2(Margin + RoomLabelX, -(Margin + HeaderHeight));
            roomRt.offsetMax = new Vector2(-(Margin + BadgeWidth + Gap), -Margin);

            Image badge = NoirUI.CreateImage("OfflineBadge", screen, new Color(0.30f, 0.07f, 0.06f, 0.92f), NoirArt.Rounded, true);
            NoirUI.AddFrame(badge.transform, new Color(NoirArt.Danger.r, NoirArt.Danger.g, NoirArt.Danger.b, 0.8f));
            NoirUI.Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-Margin, -Margin - 4f), new Vector2(BadgeWidth, 46f));
            TextMeshProUGUI badgeText = NoirUI.CreateHeading("Text", badge.transform, "OFFLINE — SCRIPTED INTERROGATION", 22f, NoirArt.DangerSoft, 6f, TextAlignmentOptions.Center);
            badgeText.textWrappingMode = TextWrappingModes.NoWrap;
            badgeText.enableAutoSizing = true; // rozet daraldı; metin sığmazsa 20'ye kadar küçülür
            badgeText.fontSizeMin = 20f;
            badgeText.fontSizeMax = 22f;
            NoirUI.Stretch(badgeText.rectTransform, 10f, 4f, 10f, 4f);
            offlineBadge = badge.gameObject;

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

            partnerTitle = NoirUI.CreateHeading("PartnerName", partnerPanel, "Partner", 30f, NoirArt.Amber, 8f);
            // Ortak adı (ör. Det. Arthur "Artie" Miller) uzun: en fazla iki satıra sarılır, sığmazsa 20 puntoya kadar küçülür.
            // (Yazı tipinde üç nokta karakteri yok; eski NoWrap + Ellipsis adı düz kesiyordu.)
            partnerTitle.textWrappingMode = TextWrappingModes.Normal;
            partnerTitle.overflowMode = TextOverflowModes.Truncate;
            partnerTitle.enableAutoSizing = true;
            partnerTitle.fontSizeMin = 20f;
            partnerTitle.fontSizeMax = 30f;
            TopStrip(partnerTitle.rectTransform, 22f, PartnerNameHeight, 24f);

            // Altındaki her şey iki satırlık ad yüksekliği kadar (PartnerNameShift) aşağıdadır.
            TextMeshProUGUI sub = NoirUI.CreateHeading("Sub", partnerPanel, "Notes from the wall", 20f, NoirArt.TextDim, 4f, TextAlignmentOptions.TopLeft, false);
            TopStrip(sub.rectTransform, 64f + PartnerNameShift, 28f, 24f);

            Image sep = NoirUI.CreateImage("Separator", partnerPanel, NoirArt.AmberFrame);
            TopStrip(sep.rectTransform, 100f + PartnerNameShift, 2f, 24f);

            hintsScroll = NoirUI.CreateScroll("Hints", partnerPanel, 18f, new RectOffset(0, 8, 4, 8), out hintsContent);
            NoirUI.Stretch((RectTransform)hintsScroll.transform, 24f, 20f, 12f, 116f + PartnerNameShift);

            hintsEmpty = NoirUI.CreateText("Waiting", partnerPanel, PartnerWaitingText, 22f, NoirArt.TextFaint, TextAlignmentOptions.TopLeft, FontStyles.Italic);
            NoirUI.Stretch(hintsEmpty.rectTransform, 24f, 20f, 24f, 120f + PartnerNameShift);
        }

        private void BuildSuspectPanel(Transform parent)
        {
            Image panel = NoirUI.CreatePanel("SuspectPanel", parent, NoirArt.PanelFill, NoirArt.AmberFrame);
            suspectPanel = panel.rectTransform;
            suspectPanel.anchorMin = Vector2.zero;
            suspectPanel.anchorMax = Vector2.one;
            suspectPanel.pivot = new Vector2(0.5f, 0.5f);

            // Portre: koyu zemin + resim + ruh hâline göre renk değiştiren çerçeve
            portraitBox = NoirUI.CreateRect("Portrait", suspectPanel);
            NoirUI.Place(portraitBox, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -PortraitTop), new Vector2(PortraitWidth, PortraitHeight));
            Image backing = NoirUI.CreateImage("Backing", portraitBox, NoirArt.Ink);
            NoirUI.Stretch(backing.rectTransform);
            portraitImage = NoirUI.CreateImage("Picture", portraitBox, Color.white, NoirArt.Silhouette);
            NoirUI.Stretch(portraitImage.rectTransform, 6f, 6f, 6f, 6f);
            portraitFrame = NoirUI.CreateImage("Frame", portraitBox, NoirArt.FrameNeutral, NoirArt.Frame, true);
            portraitFrame.pixelsPerUnitMultiplier = 0.5f; // daha kalın çizgi
            NoirUI.Stretch(portraitFrame.rectTransform);

            // Portre altı: ad, rol, ruh hâli (alt alta akar)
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
            TextMeshProUGUI moodLabel = NoirUI.CreateHeading("MoodLabel", info, "Demeanor", 20f, NoirArt.TextFaint, 8f, TextAlignmentOptions.TopLeft, false);
            moodLabel.margin = new Vector4(0f, 8f, 0f, 0f);
            moodText = NoirUI.CreateHeading("Mood", info, "CALM", 30f, NoirArt.TextDim, 10f);

            // Sohbet alanı
            float chatLeft = 28f + PortraitWidth + 28f;
            Image chatBg = NoirUI.CreateImage("ChatBackground", suspectPanel, new Color(0f, 0f, 0f, 0.28f), NoirArt.Rounded, true);
            NoirUI.Stretch(chatBg.rectTransform, chatLeft, 62f, 24f, 24f);
            chatScroll = NoirUI.CreateScroll("Chat", chatBg.transform, 14f, new RectOffset(14, 14, 14, 14), out chatContent);
            NoirUI.Stretch((RectTransform)chatScroll.transform, 4f, 4f, 6f, 4f);

            // "Yazıyor" göstergesi (yalnız şüphelinin cevabı beklenirken)
            typingText = NoirUI.CreateText("Typing", suspectPanel, "", 22f, NoirArt.TextDim, TextAlignmentOptions.MidlineLeft, FontStyles.Italic);
            RectTransform trt = typingText.rectTransform;
            trt.anchorMin = new Vector2(0f, 0f);
            trt.anchorMax = new Vector2(1f, 0f);
            trt.pivot = new Vector2(0f, 0f);
            trt.offsetMin = new Vector2(chatLeft + 16f, 16f);
            trt.offsetMax = new Vector2(-24f, 56f);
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

            // Sol: avukat sayacı
            TextMeshProUGUI timerLabel = NoirUI.CreateHeading("TimerLabel", bottomBar, "Lawyer ETA", 22f, NoirArt.TextDim, 8f, TextAlignmentOptions.BottomLeft);
            timerLabel.textWrappingMode = TextWrappingModes.NoWrap;
            NoirUI.Place(timerLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f),
                new Vector2(28f, 20f), new Vector2(TimerBlockWidth, 32f));
            timerText = NoirUI.CreateHeading("Timer", bottomBar, "05:00", 60f, NoirArt.Text, 6f, TextAlignmentOptions.TopLeft);
            timerText.textWrappingMode = TextWrappingModes.NoWrap;
            NoirUI.Place(timerText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 1f),
                new Vector2(28f, 20f), new Vector2(TimerBlockWidth, 72f));

            // Sağ: dava dosyası ve suçlama
            TextMeshProUGUI accuseLabel;
            accuseButton = NoirUI.CreateButton("AccuseButton", bottomBar, "Accuse", 28f, NoirButtonStyle.Danger, OpenAccuseDialog, out accuseLabel);
            NoirUI.Place(accuseButton.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-28f, 0f), new Vector2(BarButtonWidth, 76f));
            TextMeshProUGUI caseLabel;
            caseFileButton = NoirUI.CreateButton("CaseFileButton", bottomBar, "Case file", 24f, NoirButtonStyle.Secondary, OpenCaseOverlay, out caseLabel);
            NoirUI.Place(caseFileButton.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-28f - BarButtonWidth - Gap, 0f), new Vector2(BarButtonWidth, 76f));

            // Orta: giriş alanı
            RectTransform middle = NoirUI.CreateRect("InputArea", bottomBar);
            middle.anchorMin = Vector2.zero;
            middle.anchorMax = Vector2.one;
            middle.offsetMin = new Vector2(28f + TimerBlockWidth + 20f, 16f);
            middle.offsetMax = new Vector2(-(28f + BarButtonWidth * 2f + Gap + 24f), -16f);

            // Çevrim içi: yazı kutusu + ASK + karakter sayacı
            RectTransform online = NoirUI.CreateRect("Online", middle);
            NoirUI.Stretch(online);
            onlineGroup = online.gameObject;

            int maxChars = gm != null ? gm.MaxInputChars : 300;
            questionInput = NoirUI.CreateInputField("QuestionInput", online, "Ask the suspect a question...", 26f, false, maxChars);
            RectTransform qrt = (RectTransform)questionInput.transform;
            qrt.anchorMin = new Vector2(0f, 0.5f);
            qrt.anchorMax = new Vector2(1f, 0.5f);
            qrt.pivot = new Vector2(0.5f, 0.5f);
            qrt.offsetMin = new Vector2(0f, 10f - 34f);
            qrt.offsetMax = new Vector2(-176f, 10f + 34f);
            questionInput.onSubmit.AddListener(OnQuestionSubmitted);
            questionInput.onValueChanged.AddListener(_ => UpdateCharCounter());

            TextMeshProUGUI askLabel;
            askButton = NoirUI.CreateButton("AskButton", online, "Ask", 26f, NoirButtonStyle.Primary, OnAskClicked, out askLabel);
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

            // Çevrim dışı: hazır soru listesi
            RectTransform offlineRt = NoirUI.CreateRect("Offline", middle);
            NoirUI.Stretch(offlineRt);
            offlineGroup = offlineRt.gameObject;

            TextMeshProUGUI choicesLabel = NoirUI.CreateHeading("ChoicesLabel", offlineRt, "Prepared questions  (keys 1-9)", 20f, NoirArt.TextDim, 6f, TextAlignmentOptions.TopLeft, false);
            TopStrip(choicesLabel.rectTransform, 0f, 28f, 0f);
            choicesScroll = NoirUI.CreateScroll("Choices", offlineRt, 8f, new RectOffset(0, 8, 0, 0), out choicesContent);
            NoirUI.Stretch((RectTransform)choicesScroll.transform, 0f, 0f, 0f, 34f);
            noChoices = NoirUI.CreateText("NoChoices", offlineRt, NoChoicesText, 24f, NoirArt.AmberSoft, TextAlignmentOptions.Center, FontStyles.Italic);
            NoirUI.Stretch(noChoices.rectTransform, 0f, 0f, 0f, 34f);
        }

        // ---- Suçlama penceresi ----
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

            TextMeshProUGUI title = NoirUI.CreateHeading("Title", prt, "Accusation", 40f, NoirArt.Danger, 16f, TextAlignmentOptions.Top);
            TopStrip(title.rectTransform, 30f, 52f, 40f);

            accusePrompt = NoirUI.CreateText("Prompt", prt, AccusePromptText, 26f, NoirArt.Text, TextAlignmentOptions.Top);
            TopStrip(accusePrompt.rectTransform, 92f, 70f, 60f);

            TextMeshProUGUI warning = NoirUI.CreateText("Warning", prt, AccuseWarningText, 22f, NoirArt.DangerSoft, TextAlignmentOptions.Top, FontStyles.Italic);
            TopStrip(warning.rectTransform, 164f, 34f, 60f);

            int maxChars = gm != null ? gm.MaxInputChars : 300;
            accuseInput = NoirUI.CreateInputField("AccuseInput", prt, "The suspect said... but the evidence shows...", 26f, true, maxChars);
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
            cancelButton = NoirUI.CreateButton("CancelButton", prt, "Cancel", 24f, NoirButtonStyle.Secondary, CloseAccuseDialog, out cancelLabel);
            NoirUI.Place(cancelButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1f, 0f),
                new Vector2(-12f, 32f), new Vector2(240f, 72f));

            confirmButton = NoirUI.CreateButton("ConfirmButton", prt, "Confirm accusation", 26f, NoirButtonStyle.Danger, OnConfirmClicked, out confirmLabel);
            NoirUI.Place(confirmButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f),
                new Vector2(12f, 32f), new Vector2(420f, 72f));

            return overlay.gameObject;
        }

        // ---- Sonuç ekranı ----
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

            NoirUI.CreateHeading("LieHeading", content, "The lie:", 26f, NoirArt.Amber, 12f);
            resultLie = NoirUI.CreateText("Lie", content, "", 26f, NoirArt.Text);
            resultCallHeading = NoirUI.CreateHeading("CallHeading", content, "Your call:", 26f, NoirArt.Amber, 12f);
            resultCallHeading.margin = new Vector4(0f, 14f, 0f, 0f);
            resultCall = NoirUI.CreateText("Call", content, "", 24f, NoirArt.TextDim, TextAlignmentOptions.TopLeft, FontStyles.Italic);

            resultError = NoirUI.CreateText("Error", prt, "", 22f, NoirArt.DangerSoft, TextAlignmentOptions.Center, FontStyles.Italic);
            BottomStrip(resultError.rectTransform, 166f, 32f, 80f);

            resultTime = NoirUI.CreateHeading("TimeLeft", prt, "", 26f, NoirArt.TextDim, 10f, TextAlignmentOptions.Center);
            BottomStrip(resultTime.rectTransform, 124f, 38f, 80f);

            TextMeshProUGUI newLabel;
            Button newCase = NoirUI.CreateButton("NewCaseButton", prt, "New case", 28f, NoirButtonStyle.Primary, OnRestartClicked, out newLabel);
            NoirUI.Place(newCase.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1f, 0f),
                new Vector2(-12f, 36f), new Vector2(340f, 76f));
            TextMeshProUGUI quitLabel;
            Button quit = NoirUI.CreateButton("QuitButton", prt, "Quit", 26f, NoirButtonStyle.Secondary, QuitGame, out quitLabel);
            NoirUI.Place(quit.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f),
                new Vector2(12f, 36f), new Vector2(240f, 76f));

            return screen.gameObject;
        }
    }
}
