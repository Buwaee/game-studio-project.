// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Oyunun beyni: durumlar (dava dosyası → sorgu → kazandı/kaybetti), avukat sayacı,
// ortak ipucu zamanlayıcısı, soru ve suçlama akışı, çevrim dışı mod, ruh hâli, yeniden başlatma.
// Arayüz (UIManager) aşağıdaki olayları dinler ve Submit... metotlarını çağırır.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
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
        // Suçlama, turda en az bu kadar soru cevaplandıktan sonra açılır (soru sormadan tahminle kazanılmasın).
        public const int MinQuestionsBeforeAccusation = 3;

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

        [Header("Yapay zekâ cevabı sınırı")]
        [Tooltip("Şüphelinin cevabının en fazla kaç karakter olabileceği. Aşarsa son tam cümlede kesilir (ReplyLimiter).")]
        [SerializeField] private int maxReplyChars = 600;

        [Tooltip("Çevrim içi ortak ipucunun en fazla kaç karakter olabileceği. Aşarsa son tam cümlede kesilir.")]
        [SerializeField] private int maxHintChars = 350;

        [Header("Çevrim dışı mod")]
        [Tooltip("Hazır cevaptan önce en az bekleme (şüpheli 'düşünüyor').")]
        [SerializeField] private float offlineMinDelay = 0.8f;

        [Tooltip("Hazır cevaptan önce en fazla bekleme.")]
        [SerializeField] private float offlineMaxDelay = 2f;

        [Tooltip("Cevabın her karakteri için eklenen bekleme (saniye).")]
        [SerializeField] private float offlineDelayPerChar = 0.006f;

        // Oyuncuya gösterilen metinler: LocalizationManager tablosundan (anahtarlar gm_*), o anki arayüz dilinde.
        // Varsayılan dil İngilizce; İngilizce metinler eskisiyle aynıdır.
        private static string OfflineNoticeText { get { return LocalizationManager.Get("gm_offline_notice"); } }
        private const string EmptyReplyFallback = "...";
        private static string UnansweredNoticeText { get { return LocalizationManager.Get("gm_unanswered_notice"); } }
        private static string JudgeOfflineText { get { return LocalizationManager.Get("gm_judge_offline"); } }
        private static string JudgeRetryText { get { return LocalizationManager.Get("gm_judge_retry"); } }

        // ---- Arayüzün dinleyeceği olaylar ----
        public event Action<GameState> StateChanged;
        public event Action<float> TimerChanged;        // kalan saniye
        public event Action<string> PlayerMessage;      // oyuncunun gönderdiği soru
        public event Action<string> PlayerAccusation;   // değerlendirmeye alınan suçlama (kırpılmış metin)
        public event Action<string> SuspectReply;       // şüphelinin cevabı (ruh hâli etiketi silinmiş)
        public event Action<string> PartnerHint;        // ortağın ipucu
        public event Action<bool> Busy;                 // true: cevap bekleniyor, giriş kilitlenmeli
        public event Action<string> ErrorRaised;        // oyuncuya gösterilecek hata
        public event Action<bool, GameOverReason> GameOver; // (kazandı mı, sebep); kazandı == (sebep == CorrectAccusation)

        public event Action<bool> OfflineChanged;                              // çevrim dışına geçince true, yeniden başlatmada false
        public event Action<IReadOnlyList<OfflineQuestion>> ChoicesChanged;    // sorulabilecek hazır sorular değişti
        public event Action<SuspectMood> MoodChanged;                          // şüphelinin ruh hâli
        public event Action<string> Notice;                                    // hata olmayan bilgi mesajı

        // ---- Durum bilgisi (arayüz geç abone olursa buradan okuyabilir) ----
        public GameState CurrentState { get; private set; }
        public float RemainingSeconds { get; private set; }
        public bool IsBusy { get; private set; }
        public bool IsOffline { get; private set; }
        public SuspectMood CurrentMood { get; private set; }

        // Duraklatıldı mı? Avukat sayacı, ipucu sayacı ve çevrim dışı cevap beklemesi durur.
        // Gelmekte olan yapay zekâ cevabı kaybolmaz; olay yine tetiklenir.
        public bool IsPaused { get; private set; }

        // Yazı kutusunun karakter sınırı (arayüz bunu kullanır, sayıyı kopyalamaz).
        public int MaxInputChars => maxInputChars;

        // API anahtarı geçerli mi? (ApiManager atanmamışsa false)
        public bool IsApiValid
        {
            get { return apiManager != null && apiManager.IsApiValid; }
        }

        // Yapımcılar ekranı için: kullanılan modelin adı; bağlantı yoksa null. Anahtar ve adres dönmez.
        public string ConnectedModelName
        {
            get { return apiManager != null ? apiManager.DisplayModelName : null; }
        }

        // Son verilen ortak ipucu, ÇEVRİM İÇİ turda ortak çağrısı düşünce verilen HAZIR bir not muydu?
        // Arayüz yalnız bunu küçük bir etiketle ayırır; sohbet kaydına ve yapay zekâ istemlerine girmez.
        // Tam çevrim dışı turda false kalır (üstte zaten rozet var).
        public bool LastHintWasPrepared { get; private set; }

        // Bu şüpheliyle çevrim dışı tur başlatılabilir mi (sorulabilir en az bir kök hazır soru var mı)?
        // Arayüz anahtarsız oyun notunu buna göre seçer.
        public bool HasPreparedQuestions
        {
            get { return HasOfflineQuestions(); }
        }

        public SuspectProfile CurrentSuspect
        {
            get { return promptManager != null ? promptManager.CurrentSuspect : null; }
        }

        public PartnerProfile Partner
        {
            get { return promptManager != null ? promptManager.Partner : null; }
        }

        // Şu an sorulabilecek hazır sorular: sorulmamış + 'requires' sağlanmış.
        // Yalnız çevrim dışındayken dolu; çevrim içinde boş liste. Asla null değil.
        public IReadOnlyList<OfflineQuestion> CurrentChoices
        {
            get { return BuildChoices(false); }
        }

        // Şüphelinin suçlama seçenekleri (boş olabilir, asla null değil).
        public IReadOnlyList<string> AccusationOptions
        {
            get
            {
                SuspectProfile suspect = CurrentSuspect;
                if (suspect == null || suspect.accusationOptions == null)
                {
                    return Array.Empty<string>();
                }
                return SuspectText.AccusationOptions(suspect);
            }
        }

        // Suçlamanın açılması için cevaplanması gereken soru sayısı; 0 ise suçlama açık.
        // Çevrim dışında sorulacak hazır soru kalmadıysa şart düşer (oyuncu kilitlenmesin).
        public int QuestionsUntilAccusation
        {
            get
            {
                int left = MinQuestionsBeforeAccusation - answeredQuestions;
                if (left <= 0) return 0;
                if (IsOffline && !IsBusy && BuildChoices(false).Count == 0) return 0;
                return left;
            }
        }

        private int answeredQuestions;    // bu turda cevaplanan soru sayısı (başarısız istek sayılmaz)
        private float hintTimer;          // son ipucundan beri geçen süre
        private bool hintInFlight;        // ipucu isteği gönderildi, cevap bekleniyor
        private bool judging;             // suçlama değerlendiriliyor (sayaç bu sırada durur)

        // Tur numarası: her yeniden başlatmada artar. Geri çağrılar kendi turlarını yakalar;
        // tur değiştiyse (oyun yeniden başladıysa) geç gelen cevap yok sayılır.
        private int round;

        private readonly HashSet<string> askedIds = new HashSet<string>(); // çevrim dışında sorulmuş soru id'leri
        private int offlineHintIndex;     // sıradaki çevrim dışı ipucu
        private Coroutine offlineReplyRoutine;
        private string pendingChoiceId;   // cevabı beklenen çevrim dışı sorunun id'si (iptalde geri alınır)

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

            ResetRound();
        }

        private void Update()
        {
            if (CurrentState != GameState.Interrogating || IsPaused)
            {
                return;
            }

            // Şüphelinin cevabı beklenirken ya da suçlama değerlendirilirken sayaçlar durur
            // (yavaş API oyuncunun süresini yemesin).
            if (IsBusy || judging)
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
            // Sayaç yalnız ipucu gerçekten verildiyse/istendiyse sıfırlanır; olmazsa
            // şartlar uygun olduğu ilk anda tekrar denenir (ipucu turu kaybolmaz).
            hintTimer += Time.deltaTime;
            if (hintTimer >= hintIntervalSeconds && TryRequestHint())
            {
                hintTimer = 0f;
            }
        }

        // Duraklatma menüsü açılınca true, kapanınca false. Yalnız sorgu sırasında duraklatılabilir.
        public void SetPaused(bool paused)
        {
            IsPaused = paused && CurrentState == GameState.Interrogating;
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
                RaiseError(LocalizationManager.Get("gm_no_suspect_begin"));
                return;
            }

            RemainingSeconds = lawyerTimeSeconds;
            hintTimer = 0f;

            // Anahtar yoksa ve hazır sorular varsa tur baştan çevrim dışı oynanır.
            // (IsOffline, StateChanged'den önce atanır ki arayüz doğru paneli açsın.)
            bool goOffline = !IsApiValid && HasOfflineQuestions();
            if (goOffline)
            {
                IsOffline = true;
            }

            SetState(GameState.Interrogating);
            if (TimerChanged != null) TimerChanged(RemainingSeconds);

            if (goOffline)
            {
                AnnounceOffline();
            }
        }

        // Oyuncunun serbest yazılı sorusu (çevrim içi mod).
        // Çevrim dışındayken yok sayılır ve kısa bir Notice verilir; çevrim dışında SubmitChoice kullanılır.
        public void SubmitQuestion(string text)
        {
            if (CurrentState != GameState.Interrogating || IsBusy || judging || string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            if (IsOffline)
            {
                RaiseNotice(LocalizationManager.Get("gm_line_dead_question"));
                return;
            }

            string question = CleanInput(text);

            if (!IsApiValid)
            {
                if (HasOfflineQuestions())
                {
                    GoOffline();
                    return;
                }

                RaiseError(LocalizationManager.Get("gm_no_key"));
                return;
            }

            if (PlayerMessage != null) PlayerMessage(question);
            SetBusy(true);

            int myRound = round;
            apiManager.SendChat(
                promptManager.BuildSuspectMessages(question),
                reply =>
                {
                    // Oyun yeniden başladıysa ya da bittiyse geç gelen cevabı yok say.
                    if (myRound != round || IsGameOver) return;

                    SuspectMood mood;
                    string cleaned;
                    bool hasMood = PromptManager.TryExtractMood(reply, out mood, out cleaned);
                    if (!hasMood) mood = CurrentMood;

                    // Uzunluk sınırı kodla uygulanır (ReplyLimiter): ekrana giden ve geçmişe yazılan metin AYNI kesilmiş metindir.
                    // Geçmişe etiketsiz metin verilir; AddSuspectExchange başına ruh hâli etiketini (yoksa o anki) kendisi koyar.
                    // Metin boşsa (etiket silinince ya da cevap boşsa) yedek metin her ikisine de yazılır.
                    cleaned = ReplyLimiter.Limit(cleaned, maxReplyChars);
                    string forHistory = cleaned;
                    if (string.IsNullOrWhiteSpace(cleaned))
                    {
                        cleaned = EmptyReplyFallback;
                        forHistory = EmptyReplyFallback;
                    }

                    promptManager.AddSuspectExchange(question, forHistory, mood);
                    answeredQuestions++; // Busy(false)'tan önce: arayüz SUÇLA düğmesini o olayda yeniler
                    SetBusy(false);
                    if (SuspectReply != null) SuspectReply(cleaned);
                    if (hasMood) SetMood(mood);
                },
                error =>
                {
                    if (myRound != round || IsGameOver) return;

                    // ApiManager'ın hata metni Türkçe; oyuncuya değil yalnız loga yazılır.
                    Debug.LogWarning("[GameManager] Şüpheli cevap vermedi. " + error);
                    SetBusy(false);

                    // Düşen soru geçmişe eklenmez. Hazır sorular varsa tur çevrim dışında sürer.
                    if (HasOfflineQuestions())
                    {
                        GoOffline();
                        RaiseNotice(UnansweredNoticeText);
                    }
                    else
                    {
                        RaiseError(LocalizationManager.Get("gm_suspect_silent"));
                    }
                },
                playerWaiting: true);
        }

        // Çevrim dışı modda oyuncunun hazır soru seçimi.
        public void SubmitChoice(string id)
        {
            if (CurrentState != GameState.Interrogating || !IsOffline || IsBusy || judging || string.IsNullOrWhiteSpace(id))
            {
                return;
            }

            // Pasif nesnede coroutine başlatılamaz; soru kaybolmasın diye hiçbir şey yapmadan dön.
            if (!isActiveAndEnabled)
            {
                Debug.LogWarning("[GameManager] GameManager pasif, çevrim dışı soru gönderilemedi.");
                return;
            }

            string wanted = id.Trim();
            OfflineQuestion choice = null;
            foreach (OfflineQuestion q in BuildChoices(false))
            {
                if (q.id.Trim() == wanted)
                {
                    choice = q;
                    break;
                }
            }

            if (choice == null)
            {
                return;
            }

            pendingChoiceId = choice.id.Trim();
            askedIds.Add(pendingChoiceId);

            string question = choice.question ?? "";
            string reply = string.IsNullOrWhiteSpace(choice.reply) ? EmptyReplyFallback : choice.reply.Trim();

            if (PlayerMessage != null) PlayerMessage(question);
            SetBusy(true);

            if (offlineReplyRoutine != null) StopCoroutine(offlineReplyRoutine);
            offlineReplyRoutine = StartCoroutine(OfflineReplyRoutine(round, question, reply, choice.mood));
        }

        // Şüpheli "düşünüyor": cevap uzunluğuna göre kısa bekleme, sonra hazır cevap.
        // Sıra çevrim içi yolla aynı: Busy(false) → geçmiş → SuspectReply → ruh hâli → ChoicesChanged.
        private IEnumerator OfflineReplyRoutine(int myRound, string question, string reply, SuspectMood mood)
        {
            float delay = Mathf.Clamp(offlineMinDelay + reply.Length * offlineDelayPerChar,
                offlineMinDelay, Mathf.Max(offlineMinDelay, offlineMaxDelay));
            // Bekleme duraklatılınca ilerlemez (WaitForSeconds yerine elle sayılır).
            float waited = 0f;
            while (waited < delay)
            {
                if (!IsPaused) waited += Time.deltaTime;
                yield return null;
            }

            if (myRound != round || IsGameOver)
            {
                yield break;
            }

            offlineReplyRoutine = null;
            pendingChoiceId = null;
            answeredQuestions++; // Busy(false)'tan önce: arayüz SUÇLA düğmesini o olayda yeniler
            SetBusy(false);
            if (promptManager != null) promptManager.AddSuspectExchange(question, reply, mood);
            if (SuspectReply != null) SuspectReply(reply);
            SetMood(mood);
            RaiseChoicesChanged();
        }

        // Nesne kapanırsa askıdaki çevrim dışı cevap iptal edilir: Busy bırakılır, soru yeniden sorulabilir olur.
        private void OnDisable()
        {
            if (offlineReplyRoutine == null)
            {
                return;
            }

            StopCoroutine(offlineReplyRoutine);
            offlineReplyRoutine = null;
            if (!string.IsNullOrEmpty(pendingChoiceId))
            {
                askedIds.Remove(pendingChoiceId);
                pendingChoiceId = null;
            }

            // Sahne kapanırken (Play durdurma, sahne boşaltma) olay tetiklenmez; dinleyiciler
            // yok edilmekte olan nesnelere dokunmasın. Alan sıfırlaması her durumda yapılır.
            if (gameObject.scene.isLoaded)
            {
                SetBusy(false);
                RaiseChoicesChanged();
            }
            else
            {
                IsBusy = false;
            }
        }

        // Oyuncunun yazılı suçlaması (gizli çelişkiyi bulduğunu iddia ettiği an).
        public void SubmitAccusation(string text)
        {
            if (CurrentState != GameState.Interrogating || IsBusy || judging || string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            if (QuestionsUntilAccusation > 0) return; // yeterli soru cevaplanmadı

            // Hazır suçlama seçenekleri (kanıt kartları) varken tur çevrim dışındaysa ya da API turun ortasında
            // geçersizleştiyse yazılı suçlama değerlendirilmez (anahtar kelime tahminiyle kazanma açığı kapansın).
            // Tur henüz çevrim dışına geçmediyse önce geçirilir; oyuncu kartlardan seçer.
            if (AccusationOptions.Count > 0 && (IsOffline || !IsApiValid))
            {
                if (!IsOffline) GoOffline();
                RaiseNotice(LocalizationManager.Get("gm_line_dead_evidence"));
                return;
            }

            string accusation = CleanInput(text);

            // Suçlama kabul edildi, değerlendirmeye gidiyor; arayüz bunu kayda yazabilir.
            if (PlayerAccusation != null) PlayerAccusation(accusation);

            if (!IsApiValid || IsOffline)
            {
                // API yoksa ya da tur çevrim dışındaysa (ve hazır seçenek yoksa) anahtar kelime yedeğine geç.
                FinishAccusation(promptManager != null && promptManager.KeywordMatch(accusation));
                return;
            }

            judging = true;
            SetBusy(true);

            int myRound = round;
            apiManager.SendChat(
                promptManager.BuildJudgeMessages(accusation),
                reply =>
                {
                    if (myRound != round || IsGameOver) return;

                    judging = false;
                    SetBusy(false);

                    // Belirsiz karar: oyuncu ne kazanır ne kaybeder; sorgu çevrim içi sürer, tekrar deneyebilir.
                    JudgeVerdict verdict = ReadJudgeVerdict(reply);
                    if (verdict == JudgeVerdict.Unclear)
                    {
                        RaiseError(JudgeRetryText);
                        return;
                    }
                    FinishAccusation(verdict == JudgeVerdict.Yes);
                },
                error =>
                {
                    if (myRound != round || IsGameOver) return;

                    judging = false;
                    SetBusy(false);

                    // Hakem çağrısı başarısız. Hazır suçlama seçenekleri (kanıt kartları) varsa anahtar kelimeye
                    // hiç bakılmaz: yazılı tahmin kazandırmaz, tur çevrim dışına geçer ve oyuncu kartlardan seçer.
                    // Kart yoksa eski yol sürer: anahtar kelime eşleşirse kazanır, eşleşmezse sorgu aynen
                    // sürer ve oyuncu tekrar deneyebilir (ağ hatası yüzünden kaybetmez).
                    Debug.LogWarning("[GameManager] Hakem çağrısı başarısız. " + error);
                    if (AccusationOptions.Count > 0)
                    {
                        GoOffline();
                        RaiseError(JudgeOfflineText); // açık suçlama panelinde de görünür
                    }
                    else if (promptManager.KeywordMatch(accusation))
                    {
                        FinishAccusation(true);
                    }
                    else
                    {
                        RaiseError(JudgeRetryText);
                    }
                },
                playerWaiting: true);
        }

        // Hazır seçeneklerden suçlama (çevrim dışında asıl yol; çevrim içinde de çalışır).
        // Geçersiz sıra numarasında sessizce döner, oyuncuyu kaybettirmez.
        public void SubmitAccusationChoice(int index)
        {
            if (CurrentState != GameState.Interrogating || IsBusy || judging)
            {
                return;
            }

            if (QuestionsUntilAccusation > 0) return; // yeterli soru cevaplanmadı

            IReadOnlyList<string> options = AccusationOptions;
            if (index < 0 || index >= options.Count)
            {
                return;
            }

            string text = options[index] ?? "";
            if (PlayerAccusation != null) PlayerAccusation(text);

            SuspectProfile suspect = CurrentSuspect;
            FinishAccusation(suspect != null && index == suspect.correctAccusationIndex);
        }

        // Her durumda çağrılabilir: bekleyen cevapları yok sayar, yeni şüpheli seçer, dava dosyasına döner.
        public void RestartGame()
        {
            Debug.Log("[GameManager] Oyun yeniden başlatılıyor.");
            ResetRound();
        }

        // Yeni tur: bütün alanları sıfırlar, sonra olayları tetikler.
        private void ResetRound()
        {
            round++;
            IsPaused = false;

            if (offlineReplyRoutine != null)
            {
                StopCoroutine(offlineReplyRoutine);
                offlineReplyRoutine = null;
            }
            pendingChoiceId = null;

            hintInFlight = false;
            judging = false;
            hintTimer = 0f;
            offlineHintIndex = 0;
            answeredQuestions = 0;
            askedIds.Clear();
            IsOffline = false;
            CurrentMood = SuspectMood.Calm;
            RemainingSeconds = lawyerTimeSeconds;

            // Şüpheliyi seç (geçmiş de temizlenir).
            SuspectProfile suspect = promptManager != null ? promptManager.SelectRandomSuspect() : null;

            SetBusy(false);
            if (OfflineChanged != null) OfflineChanged(false);
            if (MoodChanged != null) MoodChanged(CurrentMood);
            RaiseChoicesChanged();
            if (TimerChanged != null) TimerChanged(RemainingSeconds);
            SetState(GameState.CaseFile);

            if (suspect == null)
            {
                RaiseError(LocalizationManager.Get("gm_no_suspect_assign"));
            }
        }

        // Tur içinde çevrim dışına kalıcı geçiş (sorgu sürerken).
        private void GoOffline()
        {
            if (IsOffline)
            {
                return;
            }

            IsOffline = true;
            Debug.Log("[GameManager] Çevrim dışı moda geçildi.");
            AnnounceOffline();

            // Çevrim içi ipucu isteği yoldayken tur çevrim dışına geçtiyse o istek geç dönünce yok sayılır
            // (başarı ve hata dönüşü IsOffline'a bakar) ve sayaç zaten sıfırlandı: bu 90 saniyelik ipucu
            // kaybolmasın diye sıradaki hazır ipucu burada bir kez verilir. hintTimer'a dokunulmaz.
            // Geç dönen çevrim içi cevap ikinci bir ipucu eklemez.
            if (hintInFlight && !IsGameOver) TryGiveOfflineHint();
        }

        // Çevrim dışına geçişi arayüze bildirir (IsOffline önceden atanmış olmalı).
        private void AnnounceOffline()
        {
            if (OfflineChanged != null) OfflineChanged(true);
            RaiseNotice(OfflineNoticeText);
            RaiseChoicesChanged();
        }

        // Çevrim dışına geçilebilir mi? Şu an sorulabilecek en az bir KÖK soru (requires'ı boş,
        // id'si dolu, henüz sorulmamış) olmalı; yoksa çevrim dışı tur sıfır seçenekle kilitlenirdi.
        private bool HasOfflineQuestions()
        {
            foreach (OfflineQuestion q in BuildChoices(true))
            {
                if (!HasRequirements(q)) return true;
            }
            return false;
        }

        private static bool HasRequirements(OfflineQuestion q)
        {
            if (q.requires == null) return false;
            foreach (string req in q.requires)
            {
                if (!string.IsNullOrWhiteSpace(req)) return true;
            }
            return false;
        }

        // Sorulabilecek hazır soruları her seferinde yeni bir listeye toplar.
        // ignoreOfflineFlag false ise yalnız çevrim dışındayken dolu döner.
        // Id'ler Trim edilerek karşılaştırılır; boş id'li sorular atlanır, aynı id iki kez varsa yalnız ilki kullanılır.
        private List<OfflineQuestion> BuildChoices(bool ignoreOfflineFlag = false)
        {
            List<OfflineQuestion> list = new List<OfflineQuestion>();
            SuspectProfile suspect = CurrentSuspect;
            if ((!IsOffline && !ignoreOfflineFlag) || suspect == null || suspect.offlineQuestions == null)
            {
                return list;
            }

            HashSet<string> seen = new HashSet<string>();
            foreach (OfflineQuestion q in suspect.offlineQuestions)
            {
                if (q == null || string.IsNullOrWhiteSpace(q.id))
                {
                    continue;
                }

                string qid = q.id.Trim();
                if (!seen.Add(qid) || askedIds.Contains(qid))
                {
                    continue;
                }

                bool unlocked = true;
                if (q.requires != null)
                {
                    foreach (string req in q.requires)
                    {
                        if (string.IsNullOrWhiteSpace(req)) continue;
                        if (!askedIds.Contains(req.Trim()))
                        {
                            unlocked = false;
                            break;
                        }
                    }
                }

                // Türkçe seçiliyse sorunun görünen metni çevrilmiş kopya olur (id, requires, mood aynı kalır).
                if (unlocked) list.Add(SuspectText.Question(suspect, q));
            }
            return list;
        }

        private void RaiseChoicesChanged()
        {
            if (ChoicesChanged != null) ChoicesChanged(BuildChoices(false));
        }

        // Hakem cevabının üç sonucu: doğru, yanlış, belirsiz.
        private enum JudgeVerdict { Yes, No, Unclear }

        // Kazandırmak için cevabın TAMAMI yalın YES ya da YES + kısa izin listesindeki bir onay olmalı.
        // Başka her açıklama ("YES, but...") belirsizdir: oyuncu, suçlama metniyle hakemi konuşturabilir.
        private static JudgeVerdict ReadJudgeVerdict(string reply)
        {
            if (string.IsNullOrEmpty(reply)) return JudgeVerdict.Unclear;

            const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
            const string leadingMarks = @"^[^\p{L}\p{Nd}]+";

            // 1) Baştaki boşluk ve işaretleri, varsa "Verdict:" / "Answer:" etiketini at.
            string text = Regex.Replace(reply, leadingMarks, "");
            text = Regex.Replace(text, @"^(verdict|answer)[^\p{L}\p{Nd}:]*:", "", options);
            text = Regex.Replace(text, leadingMarks, "");

            // 2) İlk kelime tam YES ya da tam NO olmalı.
            Match first = Regex.Match(text, @"^(yes|no)(?![\p{L}\p{Nd}])", options);
            if (!first.Success) return JudgeVerdict.Unclear;

            string rest = text.Substring(first.Length);

            // 3) NO: devamında ayrı bir kelime olarak YES geçmiyorsa yanlış.
            if (string.Equals(first.Value, "no", StringComparison.OrdinalIgnoreCase))
            {
                bool alsoYes = Regex.IsMatch(rest, @"(?<![\p{L}\p{Nd}])yes(?![\p{L}\p{Nd}])", options);
                return alsoYes ? JudgeVerdict.Unclear : JudgeVerdict.No;
            }

            // 4) YES: yalnız başına ya da listedeki bir onayla; sonda yalnız işaret ve boşluk kalabilir.
            if (rest.IndexOf('?') >= 0) return JudgeVerdict.Unclear;
            const string confirmations =
                @"correct|that['’]s correct|that is correct|the accusation is correct|the accusation matches";
            bool confirmed = Regex.IsMatch(rest,
                @"^([^\p{L}\p{Nd}]+(" + confirmations + @"))?[^\p{L}\p{Nd}]*\z", options);
            return confirmed ? JudgeVerdict.Yes : JudgeVerdict.Unclear;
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

        // İpucu verir. Çevrim dışında sıradaki hazır ipucunu hemen verir; çevrim içinde ortağa
        // konuşma dökümünü gönderip ipucu ister. İpucu verildiyse/istek gönderildiyse true döner.
        // Suçlama değerlendirilirken ya da önceki ipucu beklenirken gönderilmez.
        private bool TryRequestHint()
        {
            if (IsOffline)
            {
                return TryGiveOfflineHint();
            }

            if (promptManager == null || !promptManager.HasPartner || !IsApiValid || judging || hintInFlight)
            {
                return false;
            }

            hintInFlight = true;
            int myRound = round;

            // İpucu isteği Busy olayını tetiklemez: oyuncu bu sırada soru sormaya devam edebilir.
            apiManager.SendChat(
                promptManager.BuildPartnerMessages(),
                hint =>
                {
                    if (myRound != round) return; // eski turun cevabı yeni turun bayrağını ezmesin
                    hintInFlight = false;
                    // Tur bu arada çevrim dışına geçtiyse çevrim içi ipucu gösterilmez ve kaydedilmez.
                    if (IsGameOver || IsOffline) return;

                    // Aynı sınır ipucuna da uygulanır; geçmişe ve ekrana aynı kesilmiş metin gider.
                    string limitedHint = ReplyLimiter.Limit(hint, maxHintChars);
                    if (limitedHint.Length == 0) return; // boş ipucu ne gösterilir ne kaydedilir

                    promptManager.RecordPartnerHint(limitedHint);
                    LastHintWasPrepared = false;
                    if (PartnerHint != null) PartnerHint(limitedHint);
                },
                error =>
                {
                    if (myRound != round) return;
                    hintInFlight = false;
                    // Oyuncuya hata gösterilmez, tur çevrim dışına geçmez; yalnız loglanır.
                    Debug.LogWarning("[GameManager] Ortak ipucu alınamadı. " + error);

                    // Bu 90 saniyelik ipucu turu boş geçmesin: sıradaki hazır ipucu verilir. Sayaç istek
                    // gönderilirken zaten sıfırlandı; offlineHintIndex ilerlediği için aynı ipucu iki kez gelmez.
                    // Tur bu arada çevrim dışına geçtiyse sayaç hazır ipucunu zaten verir; ikinci bir ipucu eklenmez.
                    if (!IsGameOver && !IsOffline) TryGiveOfflineHint();
                });

            return true;
        }

        // Çevrim dışı: offlineHints listesinden sıradakini verir. Liste bitince false döner.
        private bool TryGiveOfflineHint()
        {
            SuspectProfile suspect = CurrentSuspect;
            if (suspect == null || suspect.offlineHints == null)
            {
                return false;
            }

            while (offlineHintIndex < suspect.offlineHints.Length)
            {
                string hint = SuspectText.OfflineHint(suspect, offlineHintIndex);
                offlineHintIndex++;
                if (string.IsNullOrWhiteSpace(hint)) continue;

                if (promptManager != null) promptManager.RecordPartnerHint(hint);
                LastHintWasPrepared = !IsOffline; // çevrim içi turda ortak çağrısı düşünce verilen hazır not
                if (PartnerHint != null) PartnerHint(hint.Trim());
                return true;
            }
            return false;
        }

        private void EndGame(GameOverReason reason)
        {
            if (IsGameOver)
            {
                return;
            }

            bool won = reason == GameOverReason.CorrectAccusation;
            Debug.Log("[GameManager] Oyun bitti: " + reason + (won ? " (kazandı)" : " (kaybetti)"));

            if (offlineReplyRoutine != null)
            {
                StopCoroutine(offlineReplyRoutine);
                offlineReplyRoutine = null;
                pendingChoiceId = null;
            }

            judging = false;
            IsPaused = false;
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

        private void SetMood(SuspectMood mood)
        {
            if (CurrentMood == mood)
            {
                return;
            }

            CurrentMood = mood;
            if (MoodChanged != null) MoodChanged(mood);
        }

        private void RaiseError(string message)
        {
            Debug.LogWarning("[GameManager] " + message);
            if (ErrorRaised != null) ErrorRaised(message);
        }

        private void RaiseNotice(string message)
        {
            Debug.Log("[GameManager] " + message);
            if (Notice != null) Notice(message);
        }
    }
}
