// Yapay zekâ desteğiyle yazıldı (Antigravity), Eren tarafından gözden geçirilecek.
// Noir arayüz yöneticisi: GameManager olaylarına abone olur, panelleri, sohbet balonlarını,
// avukat sayacını, TR/EN dil geçişini ve gerilim ekran sarsıntısını yönetir.

using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GameStudio
{
    public class UIManager : MonoBehaviour
    {
        [Header("Oyun Yöneticisi")]
        [SerializeField] private GameManager gameManager = null;

        [Header("Paneller")]
        [SerializeField] private GameObject caseFilePanel = null;
        [SerializeField] private GameObject interrogationPanel = null;
        [SerializeField] private GameObject resultPanel = null;

        [Header("Dava Dosyası Ekranı")]
        [SerializeField] private TMP_Text caseTitleText = null;
        [SerializeField] private TMP_Text caseSuspectLabelText = null;
        [SerializeField] private TMP_Text caseSuspectNameText = null;
        [SerializeField] private TMP_Text caseSummaryText = null;
        [SerializeField] private Image caseSuspectPortrait = null;
        [SerializeField] private Button startInterrogationButton = null;
        [SerializeField] private TMP_Text startInterrogationButtonText = null;

        [Header("Sol Panel (Ortak Dedektif)")]
        [SerializeField] private TMP_Text partnerTitleText = null;
        [SerializeField] private TMP_Text partnerHintText = null;

        [Header("Sağ Panel (Şüpheli ve Sohbet)")]
        [SerializeField] private TMP_Text suspectTitleText = null;
        [SerializeField] private TMP_Text suspectNameText = null;
        [SerializeField] private Image suspectPortraitImage = null;
        [SerializeField] private Transform chatContentRoot = null;
        [SerializeField] private ScrollRect chatScrollRect = null;
        [SerializeField] private GameObject chatBubblePrefab = null;

        [Header("Alt Bar (Giriş ve Sayaç)")]
        [SerializeField] private TMP_InputField playerInputField = null;
        [SerializeField] private TMP_Text inputPlaceholderText = null;
        [SerializeField] private Button askButton = null;
        [SerializeField] private TMP_Text askButtonText = null;
        [SerializeField] private Button accuseButton = null;
        [SerializeField] private TMP_Text accuseButtonText = null;
        [SerializeField] private TMP_Text lawyerEtaLabelText = null;
        [SerializeField] private TMP_Text timerText = null;
        [SerializeField] private TMP_Text statusOrErrorText = null;

        [Header("Dil Seçeneği")]
        [SerializeField] private Button languageToggleButton = null;
        [SerializeField] private TMP_Text languageToggleButtonText = null;

        [Header("Sonuç Ekranı (Kazan / Kaybet)")]
        [SerializeField] private TMP_Text resultTitleText = null;
        [SerializeField] private TMP_Text resultDescriptionText = null;
        [SerializeField] private Button playAgainButton = null;
        [SerializeField] private TMP_Text playAgainButtonText = null;

        [Header("Görsel Geri Bildirim (Faz 3)")]
        [SerializeField] private RectTransform shakeTarget = null;
        [SerializeField] private float shakeDuration = 0.25f;
        [SerializeField] private float shakeMagnitude = 8f;
        [SerializeField] private Color normalTimerColor = new Color(0.92f, 0.88f, 0.78f, 1f);
        [SerializeField] private Color urgentTimerColor = new Color(0.88f, 0.22f, 0.20f, 1f);

        private const int MaxInputChars = 300;
        private const float UrgentThresholdSeconds = 30f;

        private Coroutine shakeCoroutine;
        private Vector2 shakeOriginPos;
        private bool hasShakeOrigin;
        private bool hasReceivedPartnerHint;
        private bool isCurrentlyBusy;
        private string lastRawError;
        private bool lastWon;
        private string lastGameOverReason;

        private void Awake()
        {
            if (playerInputField != null)
            {
                playerInputField.characterLimit = MaxInputChars;
            }

            if (shakeTarget != null)
            {
                shakeOriginPos = shakeTarget.anchoredPosition;
                hasShakeOrigin = true;
            }

            BindButtons();
        }

        private void OnEnable()
        {
            LocalizationManager.LanguageChanged += HandleLanguageChanged;

            if (gameManager != null)
            {
                gameManager.StateChanged += HandleStateChanged;
                gameManager.TimerChanged += HandleTimerChanged;
                gameManager.PlayerMessage += HandlePlayerMessage;
                gameManager.SuspectReply += HandleSuspectReply;
                gameManager.PartnerHint += HandlePartnerHint;
                gameManager.Busy += HandleBusy;
                gameManager.ErrorRaised += HandleErrorRaised;
                gameManager.GameOver += HandleGameOver;

                // Geç abone olma ihtimaline karşı mevcut durumu hemen oku.
                HandleStateChanged(gameManager.CurrentState);
                HandleTimerChanged(gameManager.RemainingSeconds);
                HandleBusy(gameManager.IsBusy);
            }

            ApplyLocalization();
        }

        private void OnDisable()
        {
            LocalizationManager.LanguageChanged -= HandleLanguageChanged;

            if (gameManager != null)
            {
                gameManager.StateChanged -= HandleStateChanged;
                gameManager.TimerChanged -= HandleTimerChanged;
                gameManager.PlayerMessage -= HandlePlayerMessage;
                gameManager.SuspectReply -= HandleSuspectReply;
                gameManager.PartnerHint -= HandlePartnerHint;
                gameManager.Busy -= HandleBusy;
                gameManager.ErrorRaised -= HandleErrorRaised;
                gameManager.GameOver -= HandleGameOver;
            }
        }

        private void BindButtons()
        {
            if (startInterrogationButton != null)
            {
                startInterrogationButton.onClick.AddListener(() =>
                {
                    if (gameManager != null) gameManager.StartInterrogation();
                });
            }

            if (askButton != null)
            {
                askButton.onClick.AddListener(OnAskClicked);
            }

            if (accuseButton != null)
            {
                accuseButton.onClick.AddListener(OnAccuseClicked);
            }

            if (languageToggleButton != null)
            {
                languageToggleButton.onClick.AddListener(LocalizationManager.ToggleLanguage);
            }

            if (playAgainButton != null)
            {
                playAgainButton.onClick.AddListener(() =>
                {
                    SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                });
            }
        }

        private void OnAskClicked()
        {
            if (gameManager == null || playerInputField == null) return;
            string text = playerInputField.text;
            if (string.IsNullOrWhiteSpace(text)) return;

            ClearStatusText();
            gameManager.SubmitQuestion(text);
            playerInputField.text = string.Empty;
        }

        private void OnAccuseClicked()
        {
            if (gameManager == null || playerInputField == null) return;
            string text = playerInputField.text;
            if (string.IsNullOrWhiteSpace(text)) return;

            ClearStatusText();
            gameManager.SubmitAccusation(text);
            playerInputField.text = string.Empty;
        }

        private void HandleStateChanged(GameState state)
        {
            if (caseFilePanel != null) caseFilePanel.SetActive(state == GameState.CaseFile);
            if (interrogationPanel != null) interrogationPanel.SetActive(state == GameState.Interrogating);
            if (resultPanel != null) resultPanel.SetActive(state == GameState.Won || state == GameState.Lost);

            RefreshSuspectInfo();
            RefreshInputInteractable();
        }

        private void HandleTimerChanged(float remainingSeconds)
        {
            if (timerText == null) return;

            int total = Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds));
            int minutes = total / 60;
            int seconds = total % 60;
            timerText.text = string.Format("{0:00}:{1:00}", minutes, seconds);
            timerText.color = remainingSeconds <= UrgentThresholdSeconds ? urgentTimerColor : normalTimerColor;
        }

        private void HandlePlayerMessage(string message)
        {
            SpawnChatBubble(LocalizationManager.Get("sender_player"), message, true);
        }

        private void HandleSuspectReply(string reply)
        {
            string sender = gameManager != null && gameManager.CurrentSuspect != null && !string.IsNullOrWhiteSpace(gameManager.CurrentSuspect.displayName)
                ? gameManager.CurrentSuspect.displayName
                : LocalizationManager.Get("case_unknown_suspect");

            SpawnChatBubble(sender, reply, false);
            TriggerScreenShake();
        }

        private void HandlePartnerHint(string hint)
        {
            hasReceivedPartnerHint = true;
            if (partnerHintText != null)
            {
                partnerHintText.text = hint;
            }
        }

        private void HandleBusy(bool isBusy)
        {
            isCurrentlyBusy = isBusy;
            RefreshInputInteractable();

            if (statusOrErrorText == null) return;

            if (isBusy)
            {
                lastRawError = null;
                statusOrErrorText.text = LocalizationManager.Get("status_thinking");
            }
            else if (string.IsNullOrEmpty(lastRawError))
            {
                statusOrErrorText.text = string.Empty;
            }
        }

        private void HandleErrorRaised(string error)
        {
            lastRawError = error;
            if (statusOrErrorText != null)
            {
                statusOrErrorText.text = LocalizationManager.LocalizeError(error);
            }
        }

        private void HandleGameOver(bool won, string reason)
        {
            lastWon = won;
            lastGameOverReason = reason;
            ApplyResultTexts();

            if (!won)
            {
                TriggerScreenShake();
            }
        }

        private void HandleLanguageChanged(GameLanguage _)
        {
            ApplyLocalization();
        }

        private void ApplyLocalization()
        {
            SetText(caseTitleText, LocalizationManager.Get("case_title"));
            SetText(caseSuspectLabelText, LocalizationManager.Get("case_suspect_label"));
            SetText(startInterrogationButtonText, LocalizationManager.Get("btn_start_interrogation"));

            SetText(partnerTitleText, LocalizationManager.Get("panel_partner_title"));
            if (!hasReceivedPartnerHint)
            {
                SetText(partnerHintText, LocalizationManager.Get("partner_waiting"));
            }

            SetText(suspectTitleText, LocalizationManager.Get("panel_suspect_title"));
            SetText(lawyerEtaLabelText, LocalizationManager.Get("lawyer_eta_label"));
            SetText(inputPlaceholderText, LocalizationManager.Get("input_placeholder"));
            SetText(askButtonText, LocalizationManager.Get("btn_ask"));
            SetText(accuseButtonText, LocalizationManager.Get("btn_accuse"));
            SetText(languageToggleButtonText, LocalizationManager.Get("lang_button"));
            SetText(playAgainButtonText, LocalizationManager.Get("btn_play_again"));

            if (isCurrentlyBusy)
            {
                SetText(statusOrErrorText, LocalizationManager.Get("status_thinking"));
            }
            else if (!string.IsNullOrEmpty(lastRawError))
            {
                SetText(statusOrErrorText, LocalizationManager.LocalizeError(lastRawError));
            }

            RefreshSuspectInfo();

            if (gameManager != null && (gameManager.CurrentState == GameState.Won || gameManager.CurrentState == GameState.Lost))
            {
                ApplyResultTexts();
            }
        }

        private void ApplyResultTexts()
        {
            if (lastWon)
            {
                SetText(resultTitleText, LocalizationManager.Get("result_won_title"));
                SetText(resultDescriptionText, LocalizationManager.Get("result_won_desc"));
            }
            else
            {
                SetText(resultTitleText, LocalizationManager.Get("result_lost_title"));
                string descKey = lastGameOverReason == "lawyer arrived"
                    ? "result_lost_lawyer"
                    : "result_lost_wrong";
                SetText(resultDescriptionText, LocalizationManager.Get(descKey));
            }
        }

        private void RefreshSuspectInfo()
        {
            SuspectProfile suspect = gameManager != null ? gameManager.CurrentSuspect : null;
            string suspectName = suspect != null && !string.IsNullOrWhiteSpace(suspect.displayName)
                ? suspect.displayName
                : LocalizationManager.Get("case_unknown_suspect");

            string summary = suspect != null && !string.IsNullOrWhiteSpace(suspect.caseFileSummary)
                ? suspect.caseFileSummary
                : LocalizationManager.Get("case_no_summary");

            SetText(caseSuspectNameText, suspectName);
            SetText(caseSummaryText, summary);
            SetText(suspectNameText, suspectName);

            if (suspect != null && suspect.portrait != null)
            {
                if (caseSuspectPortrait != null) caseSuspectPortrait.sprite = suspect.portrait;
                if (suspectPortraitImage != null) suspectPortraitImage.sprite = suspect.portrait;
            }
        }

        private void RefreshInputInteractable()
        {
            bool canType = gameManager != null
                && !gameManager.IsBusy
                && gameManager.CurrentState == GameState.Interrogating;

            if (playerInputField != null) playerInputField.interactable = canType;
            if (askButton != null) askButton.interactable = canType;
            if (accuseButton != null) accuseButton.interactable = canType;
        }

        private void SpawnChatBubble(string sender, string message, bool isPlayer)
        {
            if (chatBubblePrefab == null || chatContentRoot == null) return;

            GameObject bubble = Instantiate(chatBubblePrefab, chatContentRoot);
            TMP_Text textComponent = bubble.GetComponentInChildren<TMP_Text>();
            if (textComponent != null)
            {
                textComponent.text = string.Format("<b>{0}:</b> {1}", sender, message);
                textComponent.alignment = isPlayer ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
            }

            if (chatScrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                chatScrollRect.verticalNormalizedPosition = 0f;
            }
        }

        private void TriggerScreenShake()
        {
            if (shakeTarget == null || !gameObject.activeInHierarchy) return;

            if (shakeCoroutine != null)
            {
                StopCoroutine(shakeCoroutine);
            }
            shakeCoroutine = StartCoroutine(ScreenShakeRoutine());
        }

        private IEnumerator ScreenShakeRoutine()
        {
            if (!hasShakeOrigin)
            {
                shakeOriginPos = shakeTarget.anchoredPosition;
                hasShakeOrigin = true;
            }

            float elapsed = 0f;
            while (elapsed < shakeDuration)
            {
                float x = Random.Range(-shakeMagnitude, shakeMagnitude);
                float y = Random.Range(-shakeMagnitude, shakeMagnitude);
                shakeTarget.anchoredPosition = shakeOriginPos + new Vector2(x, y);
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            shakeTarget.anchoredPosition = shakeOriginPos;
            shakeCoroutine = null;
        }

        private void ClearStatusText()
        {
            lastRawError = null;
            if (statusOrErrorText != null)
            {
                statusOrErrorText.text = string.Empty;
            }
        }

        private static void SetText(TMP_Text target, string value)
        {
            if (target != null)
            {
                target.text = value;
            }
        }
    }
}
