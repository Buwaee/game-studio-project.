// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// GEÇİCİ geliştirici test arayüzü (IMGUI / OnGUI). Ekip, Eren'in asıl arayüzü gelmeden
// sorguyu editörde oynayabilsin diye var. Prefab, Canvas, TextMeshPro kullanmaz; böylece
// Eren'in UIManager'ı ile çakışmaz. Eren'in UIManager'ı sahneye girince "DebugUI" nesnesini
// kapatın ya da bu dosyayı ve nesneyi silin. Geliştirme dışı build'lerde kendini kapatır.
// Sözleşme (Docs/GOREVLER.md "Arayüz bağlantısı"): GameManager olaylarına OnEnable'da abone olur,
// OnDisable'da bırakır; metni yalnız StartInterrogation / SubmitQuestion / SubmitAccusation ile gönderir.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameStudio
{
    public class DebugChatUI : MonoBehaviour
    {
        [Header("Bağlantılar (boşsa sahnede aranır)")]
        [SerializeField] private GameManager gameManager = null;

        [Header("Görünüm")]
        [Tooltip("Arayüz görünsün mü? Oyun sırasında F1 ile açılıp kapanır.")]
        [SerializeField] private bool showUI = true;

        private const float ReferenceHeight = 1080f;
        private const float AccuseConfirmSeconds = 3f;
        private const float AccuseConfirmMinDelay = 0.4f; // çift tıklamayla yanlışlıkla suçlamayı önler
        private const int MaxLogEntries = 200;
        private const string InputControlName = "DebugChatInput";

        private enum Speaker { Player, Suspect, Partner, System }

        private struct LogEntry
        {
            public Speaker speaker;
            public string display; // "Konuşan: metin" — AddLog'da bir kez hazırlanır
        }

        // Olaylardan gelen durum (abone olunca GameManager'dan da okunur).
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

        // Suçlama onayı: ilk tıklamadan sonra 0,4–3 sn içinde ikinci tıklama gerekir.
        private float accuseFirstClickTime = -100f;
        private string accuseConfirmText = "";

        // OnGUI içinde oyun durumu değiştirilmez (IMGUI düzen hatası olmasın diye);
        // butonlar bir istek bırakır, Update'te çalıştırılır.
        private enum PendingAction { None, Start, Question, Accuse, Restart }
        private PendingAction pending = PendingAction.None;
        private string pendingText = "";

        // Stiller bir kez oluşturulur (her karede yeniden yaratılmaz).
        private bool stylesReady;
        private GUIStyle labelStyle, titleStyle, bigStyle, boxStyle, buttonStyle, fieldStyle, warnStyle;
        private GUIStyle footerStyle, counterStyle;
        private GUIStyle playerStyle, suspectStyle, partnerStyle, systemStyle, timerStyle, timerRedStyle;

        private bool subscribed;

        private void Awake()
        {
            // Geliştirme dışı build'de bu geçici arayüz çalışmaz (editör debug sayılır).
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

        // Asıl arayüz (UIManager) sahnedeyse bu geçici arayüz kendini kapatır (çift arayüz olmasın).
        // UIManager AfterSceneLoad'da oluşturulduğu için denetim Awake/OnEnable'da değil, Start'ta
        // ve ilk Update'te yapılır. UIManager TMP kaynakları yüzünden kapalı kaldıysa bu arayüz açık kalır.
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

            // Geç abone olduysak güncel değerleri buradan oku.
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

        // ---- Olay işleyicileri (kapatıldıktan sonra gelse de sorun çıkarmaz) ----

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
            inputText = ""; // Soru gerçekten gönderildi, kutuyu temizle.
            ResetAccuseConfirm();
        }

        private void OnPlayerAccusation(string text)
        {
            if (this == null) return;
            AddLog(Speaker.Player, "Suçlama: " + text);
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

        // ---- Update: F1 ve bekleyen buton istekleri ----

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
                    // Kayda yazma PlayerAccusation olayında yapılır (yalnız suçlama kabul edilirse).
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

        // ---- Çizim ----

        private void OnGUI()
        {
            if (!showUI)
            {
                return;
            }

            EnsureStyles();

            // 1080 yüksekliğe göre ölçekle: 1920x1080 ve 1280x720'de aynı oranda görünür.
            float scale = Mathf.Max(0.1f, Screen.height / ReferenceHeight);
            Matrix4x4 oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            float h = ReferenceHeight;

            if (gameManager == null)
            {
                GUI.Label(new Rect(20f, 20f, w - 40f, 40f), "[DebugChatUI] Sahnede GameManager bulunamadı.", warnStyle);
                GUI.matrix = oldMatrix;
                return;
            }

            float top = 10f;
            if (!gameManager.IsApiValid)
            {
                GUI.Label(new Rect(20f, top, w - 40f, 34f),
                    "API anahtarı yok: proje kökündeki openai_config.json dosyasına anahtar koy.", warnStyle);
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

            GUI.Label(new Rect(20f, h - 30f, w - 40f, 24f), "Geçici debug arayüzü — F1: gizle/göster", footerStyle);
            GUI.matrix = oldMatrix;
        }

        // Sorgu dışındaki ekranlarda son hata sarı satır olarak gösterilir. Kullanılan yüksekliği döner.
        private float DrawLastError(Rect area)
        {
            if (string.IsNullOrEmpty(lastError))
            {
                return 0f;
            }
            GUI.Label(new Rect(area.x, area.y, area.width, 34f), "Sistem: " + lastError, warnStyle);
            return 40f;
        }

        private void DrawCaseFile(Rect area)
        {
            float errH = DrawLastError(area);

            SuspectProfile suspect = gameManager.CurrentSuspect;
            string name = SuspectName(suspect);
            string summary = suspect != null && !string.IsNullOrEmpty(suspect.caseFileSummary)
                ? suspect.caseFileSummary
                : "Dava dosyası (özet bulunamadı).";

            float panelW = Mathf.Min(1100f, area.width);
            Rect panel = new Rect(area.x + (area.width - panelW) * 0.5f, area.y + 40f + errH, panelW, area.height - 120f - errH);
            GUI.Box(panel, GUIContent.none, boxStyle);

            GUILayout.BeginArea(new Rect(panel.x + 20f, panel.y + 20f, panel.width - 40f, panel.height - 40f));
            GUILayout.Label("Dava dosyası", titleStyle);
            GUILayout.Label("Şüpheli: " + name, labelStyle);
            GUILayout.Space(12f);
            GUILayout.Label(summary, labelStyle);
            GUILayout.EndArea();

            Rect btn = new Rect(area.x + (area.width - 320f) * 0.5f, panel.yMax + 16f, 320f, 56f);
            if (GUI.Button(btn, "Sorguyu Başlat", buttonStyle))
            {
                pending = PendingAction.Start;
            }
        }

        private void DrawInterrogation(Rect area)
        {
            string suspectName = SuspectName(gameManager.CurrentSuspect);

            // Üst bar: sayaç + şüpheli adı
            Rect bar = new Rect(area.x, area.y, area.width, 50f);
            GUI.Box(bar, GUIContent.none, boxStyle);
            int total = Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds));
            string timer = string.Format("Avukat: {0:00}:{1:00}", total / 60, total % 60);
            GUI.Label(new Rect(bar.x + 16f, bar.y + 8f, 300f, 34f), timer, remainingSeconds < 30f ? timerRedStyle : timerStyle);
            GUI.Label(new Rect(bar.x + 330f, bar.y + 10f, bar.width - 346f, 30f), "Şüpheli: " + suspectName, labelStyle);

            // Alt bar: yazı kutusu + butonlar
            float bottomH = 60f;
            Rect bottom = new Rect(area.x, area.yMax - bottomH, area.width, bottomH);

            // Sohbet kaydı
            float busyH = 30f;
            Rect logRect = new Rect(area.x, bar.yMax + 10f, area.width, bottom.y - bar.yMax - 20f - busyH);
            DrawLog(logRect);

            if (busy)
            {
                GUI.Label(new Rect(area.x + 8f, logRect.yMax + 2f, 400f, busyH), "Cevap bekleniyor...", warnStyle);
            }

            bool canType = !busy && state == GameState.Interrogating;
            float btnW = 140f;
            float accuseW = 230f;
            Rect fieldRect = new Rect(bottom.x, bottom.y + 6f, bottom.width - btnW - accuseW - 20f, 48f);
            Rect askRect = new Rect(fieldRect.xMax + 10f, bottom.y + 6f, btnW, 48f);
            Rect accuseRect = new Rect(askRect.xMax + 10f, bottom.y + 6f, accuseW, 48f);

            // Enter: TextField çizilmeden önce yakalanır.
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
                ResetAccuseConfirm(); // metin değişince onay sıfırlanır
            }

            // Cevap gelince (kutu kilitliyken odak kaybolur) odağı yazı kutusuna geri ver.
            if (refocusInput && canType)
            {
                GUI.FocusControl(InputControlName);
                refocusInput = false;
            }

            if (GUI.Button(askRect, "Sor", buttonStyle))
            {
                QueueQuestion();
            }

            float sinceFirst = Time.unscaledTime - accuseFirstClickTime;
            bool confirming = sinceFirst <= AccuseConfirmSeconds && accuseConfirmText == inputText;
            if (GUI.Button(accuseRect, confirming ? "Emin misin? Suçla" : "Suçla", buttonStyle))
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
                // 0,4 sn'den önceki ikinci tıklama yok sayılır (onay sürer).
            }

            GUI.enabled = oldEnabled;

            // Karakter sayacı: "Cevap bekleniyor..." yazısıyla çakışmasın diye sağda.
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

            // Otomatik aşağı kaydırma: Layout olayında uygulanır, böylece aynı karedeki Layout ve
            // Repaint aynı kaydırma değerini kullanır (scroll view değeri içerik boyuna sıkıştırır).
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
            string text = hasResult ? TranslateReason(resultReason) : (won ? "Kazandın" : "Kaybettin");

            Color old = GUI.contentColor;
            GUI.contentColor = won ? new Color(0.5f, 1f, 0.5f) : new Color(1f, 0.45f, 0.45f);
            Rect titleRect = new Rect(area.x, area.y + errH + 10f, area.width, 80f);
            GUI.Label(titleRect, text, bigStyle);
            GUI.contentColor = old;

            Rect btn = new Rect(area.x + (area.width - 320f) * 0.5f, titleRect.yMax + 10f, 320f, 56f);
            if (GUI.Button(btn, "Yeniden Başla", buttonStyle))
            {
                pending = PendingAction.Restart;
            }

            // Sohbet kaydı (salt okunur, kaydırılabilir).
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
                case GameOverReason.CorrectAccusation: return "Doğru suçlama — kazandın";
                case GameOverReason.WrongAccusation: return "Yanlış suçlama — kaybettin";
                case GameOverReason.LawyerArrived: return "Avukat geldi — süre doldu, kaybettin";
                default: return reason.ToString();
            }
        }

        private static string SuspectName(SuspectProfile suspect)
        {
            return suspect != null && !string.IsNullOrEmpty(suspect.displayName) ? suspect.displayName : "Şüpheli";
        }

        private string Prefix(Speaker speaker)
        {
            switch (speaker)
            {
                case Speaker.Player: return "Sen: ";
                case Speaker.Suspect: return SuspectName(gameManager != null ? gameManager.CurrentSuspect : null) + ": ";
                case Speaker.Partner: return "Ortak: ";
                default: return "Sistem: ";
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

        // GUI.skin yalnız OnGUI içinde kullanılabildiği için stiller ilk çizimde bir kez kurulur.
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
