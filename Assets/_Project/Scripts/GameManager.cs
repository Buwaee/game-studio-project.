// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Oyunun beyni: durumlar (dava dosyası → sorgu → kazandı/kaybetti), avukat sayacı,
// ortak ipucu zamanlayıcısı, soru ve suçlama akışı.
// Arayüz (UIManager) aşağıdaki olayları dinler ve Submit... metotlarını çağırır.

using System;
using UnityEngine;

namespace GameStudio
{
    public enum GameState
    {
        CaseFile,       // Oyuncu dava dosyasını okuyor
        Interrogating,  // Sorgu sürüyor, sayaç akıyor
        Won,            // Doğru suçlama
        Lost            // Süre bitti ya da yanlış suçlama
    }

    // Oyunun neden bittiği. Kazanma yalnız CorrectAccusation'da olur.
    public enum GameOverReason
    {
        CorrectAccusation,  // Doğru suçlama (kazandı)
        WrongAccusation,    // Yanlış suçlama (kaybetti)
        LawyerArrived       // Süre doldu, avukat geldi (kaybetti)
    }

    public class GameManager : MonoBehaviour
    {
        [Header("Bağlantılar")]
        [SerializeField] private ApiManager apiManager = null;
        [SerializeField] private PromptManager promptManager = null;

        [Header("Süreler (saniye)")]
        [Tooltip("Avukat gelene kadar kalan süre. Sıfırlanınca oyuncu kaybeder.")]
        [SerializeField] private float lawyerTimeSeconds = 300f;

        [Tooltip("Ortak dedektifin kaç saniyede bir ipucu vereceği.")]
        [SerializeField] private float hintIntervalSeconds = 90f;

        [Header("Giriş")]
        [Tooltip("Soru ve suçlamanın en fazla kaç karakter olabileceği. Uzun metin kesilir.")]
        [SerializeField] private int maxInputChars = 300;

        // ---- Arayüzün dinleyeceği olaylar ----
        public event Action<GameState> StateChanged;
        public event Action<float> TimerChanged;        // kalan saniye
        public event Action<string> PlayerMessage;      // oyuncunun gönderdiği soru
        public event Action<string> PlayerAccusation;   // değerlendirmeye alınan suçlama (kırpılmış metin)
        public event Action<string> SuspectReply;       // şüphelinin cevabı
        public event Action<string> PartnerHint;        // ortağın ipucu
        public event Action<bool> Busy;                 // true: cevap bekleniyor, giriş kilitlenmeli
        public event Action<string> ErrorRaised;        // oyuncuya gösterilecek hata
        public event Action<bool, GameOverReason> GameOver; // (kazandı mı, sebep); kazandı == (sebep == CorrectAccusation)

        // ---- Durum bilgisi (arayüz geç abone olursa buradan okuyabilir) ----
        public GameState CurrentState { get; private set; }
        public float RemainingSeconds { get; private set; }
        public bool IsBusy { get; private set; }

        // Yazı kutusunun karakter sınırı (arayüz bunu kullanır, sayıyı kopyalamaz).
        public int MaxInputChars => maxInputChars;

        // API anahtarı geçerli mi? (ApiManager atanmamışsa false)
        public bool IsApiValid
        {
            get { return apiManager != null && apiManager.IsApiValid; }
        }

        public SuspectProfile CurrentSuspect
        {
            get { return promptManager != null ? promptManager.CurrentSuspect : null; }
        }

        private float hintTimer;          // son ipucundan beri geçen süre
        private bool hintInFlight;        // ipucu isteği gönderildi, cevap bekleniyor
        private bool judging;             // suçlama değerlendiriliyor (sayaç bu sırada durur)

        private bool IsGameOver
        {
            get { return CurrentState == GameState.Won || CurrentState == GameState.Lost; }
        }

        private void Start()
        {
            if (apiManager == null || promptManager == null)
            {
                Debug.LogError("[GameManager] ApiManager ve PromptManager Inspector'dan atanmalı.");
            }

            RemainingSeconds = lawyerTimeSeconds;
            hintTimer = 0f;

            // Init: şüpheliyi seç, dava dosyası ekranına geç.
            SuspectProfile suspect = promptManager != null ? promptManager.SelectRandomSuspect() : null;
            if (suspect == null)
            {
                RaiseError("Şüpheli bulunamadı. PromptManager'a bir SuspectProfile atayın.");
            }

            SetState(GameState.CaseFile);
            if (TimerChanged != null) TimerChanged(RemainingSeconds);
        }

        private void Update()
        {
            if (CurrentState != GameState.Interrogating)
            {
                return;
            }

            // Suçlama değerlendirilirken sayaç durur (oyuncu cevabı beklerken süre yemesin).
            if (judging)
            {
                return;
            }

            // Avukat sayacı
            RemainingSeconds = Mathf.Max(0f, RemainingSeconds - Time.deltaTime);
            if (TimerChanged != null) TimerChanged(RemainingSeconds);

            if (RemainingSeconds <= 0f)
            {
                EndGame(GameOverReason.LawyerArrived);
                return;
            }

            // Ortak ipucu zamanlayıcısı
            // Sayaç yalnız istek gerçekten gönderildiyse sıfırlanır; gönderilemezse
            // şartlar uygun olduğu ilk anda tekrar denenir (ipucu turu kaybolmaz).
            hintTimer += Time.deltaTime;
            if (hintTimer >= hintIntervalSeconds && TryRequestHint())
            {
                hintTimer = 0f;
            }
        }

        // Arayüz "Sorguya başla" butonunda bunu çağırır.
        public void StartInterrogation()
        {
            if (CurrentState != GameState.CaseFile)
            {
                return;
            }

            if (CurrentSuspect == null)
            {
                RaiseError("Şüpheli seçilmediği için sorgu başlatılamıyor.");
                return;
            }

            RemainingSeconds = lawyerTimeSeconds;
            hintTimer = 0f;
            SetState(GameState.Interrogating);
            if (TimerChanged != null) TimerChanged(RemainingSeconds);
        }

        // Oyuncunun sorusu.
        public void SubmitQuestion(string text)
        {
            if (CurrentState != GameState.Interrogating || IsBusy || judging || string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            string question = CleanInput(text);

            if (!IsApiValid)
            {
                // TODO (Faz 3): API yokken Efe'nin dallanan diyalog ağaçlarına geç.
                RaiseError("Yapay zekâ bağlantısı yok: API anahtarı bulunamadı. Proje köküne openai_config.json koyun ya da OPENAI_API_KEY ortam değişkenini ayarlayın.");
                return;
            }

            if (PlayerMessage != null) PlayerMessage(question);
            SetBusy(true);

            apiManager.SendChat(
                promptManager.BuildSuspectMessages(question),
                reply =>
                {
                    // Oyun bitmişse geç gelen cevabı yok say.
                    if (IsGameOver) return;

                    SetBusy(false);
                    promptManager.AddExchange(question, reply);
                    if (SuspectReply != null) SuspectReply(reply);
                },
                error =>
                {
                    if (IsGameOver) return;

                    SetBusy(false);
                    RaiseError("Şüpheli cevap vermedi. " + error);
                });
        }

        // Oyuncunun suçlaması (gizli çelişkiyi bulduğunu iddia ettiği an).
        public void SubmitAccusation(string text)
        {
            if (CurrentState != GameState.Interrogating || IsBusy || judging || string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            string accusation = CleanInput(text);

            // Suçlama kabul edildi, değerlendirmeye gidiyor; arayüz bunu kayda yazabilir.
            if (PlayerAccusation != null) PlayerAccusation(accusation);

            if (!IsApiValid)
            {
                // API yoksa doğrudan anahtar kelime yedeğine geç.
                FinishAccusation(promptManager.KeywordMatch(accusation));
                return;
            }

            judging = true;
            SetBusy(true);

            apiManager.SendChat(
                promptManager.BuildJudgeMessages(accusation),
                reply =>
                {
                    if (IsGameOver) return;

                    judging = false;
                    SetBusy(false);
                    FinishAccusation(IsJudgeYes(reply));
                },
                error =>
                {
                    if (IsGameOver) return;

                    judging = false;
                    SetBusy(false);

                    // Hakem çağrısı başarısız: anahtar kelime eşleşirse kazanır.
                    // Eşleşmezse oyuncu ağ hatası yüzünden kaybetmesin; sorgu sürer, tekrar deneyebilir.
                    Debug.LogWarning("[GameManager] Hakem çağrısı başarısız. " + error);
                    if (promptManager.KeywordMatch(accusation))
                    {
                        FinishAccusation(true);
                    }
                    else
                    {
                        RaiseError("Hakem şu an cevap veremiyor, tekrar dene.");
                    }
                });
        }

        // Hakemin cevabı tam olarak "YES" mi? Baştaki/sondaki boşluk, *, ", ., ! temizlenir.
        private static bool IsJudgeYes(string reply)
        {
            if (string.IsNullOrEmpty(reply)) return false;

            string cleaned = reply.Trim().Trim('*', '"', '.', '!', ' ', '\t', '\r', '\n');
            return cleaned.Equals("YES", StringComparison.OrdinalIgnoreCase);
        }

        // Oyuncu metnini kırpar ve maxInputChars sınırına göre keser.
        private string CleanInput(string text)
        {
            string cleaned = text.Trim();
            int limit = Mathf.Max(1, maxInputChars);
            if (cleaned.Length > limit)
            {
                cleaned = cleaned.Substring(0, limit).TrimEnd();
            }
            return cleaned;
        }

        private void FinishAccusation(bool correct)
        {
            EndGame(correct ? GameOverReason.CorrectAccusation : GameOverReason.WrongAccusation);
        }

        // Ortağa konuşma dökümünü gönderip ipucu ister. İstek gönderildiyse true döner.
        // Şüpheliye soru sorulurken de çalışabilir (paralel istek); yalnız suçlama değerlendirilirken
        // ya da önceki ipucu beklenirken gönderilmez.
        private bool TryRequestHint()
        {
            if (promptManager == null || !promptManager.HasPartner || !IsApiValid || judging || hintInFlight)
            {
                return false;
            }

            hintInFlight = true;

            // İpucu isteği Busy olayını tetiklemez: oyuncu bu sırada soru sormaya devam edebilir.
            apiManager.SendChat(
                promptManager.BuildPartnerMessages(),
                hint =>
                {
                    hintInFlight = false;
                    if (IsGameOver) return;

                    if (PartnerHint != null) PartnerHint(hint);
                },
                error =>
                {
                    hintInFlight = false;
                    // İpucu gelmezse oyuncuyu rahatsız etmiyoruz, sadece logluyoruz.
                    Debug.LogWarning("[GameManager] Ortak ipucu alınamadı. " + error);
                });

            return true;
        }

        private void EndGame(GameOverReason reason)
        {
            if (IsGameOver)
            {
                return;
            }

            bool won = reason == GameOverReason.CorrectAccusation;
            Debug.Log("[GameManager] Oyun bitti: " + reason + (won ? " (kazandı)" : " (kaybetti)"));

            judging = false;
            SetBusy(false);
            SetState(won ? GameState.Won : GameState.Lost);
            if (GameOver != null) GameOver(won, reason);
        }

        private void SetState(GameState newState)
        {
            CurrentState = newState;
            if (StateChanged != null) StateChanged(newState);
        }

        private void SetBusy(bool value)
        {
            if (IsBusy == value)
            {
                return;
            }

            IsBusy = value;
            if (Busy != null) Busy(value);
        }

        private void RaiseError(string message)
        {
            Debug.LogWarning("[GameManager] " + message);
            if (ErrorRaised != null) ErrorRaised(message);
        }
    }
}
