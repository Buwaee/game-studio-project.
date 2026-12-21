// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Oyunun sesleri: ortam (lamba vızıltısı + oda uğultusu), saat tik takı, gergin fon ve efektler.
// Yalnız GameManager olaylarını dinler; oyun mantığına dokunmaz. Sahnede GameManager varsa kendini kurar.
//
// SES DOSYASI KOYACAKLAR İÇİN:
//   Dosyaları Assets/_Project/Resources/Audio/ klasörüne aşağıdaki adlarla koyun (uzantı serbest: .wav, .ogg, .mp3).
//   Dosya varsa o çalar; yoksa kodla üretilen geçici ses (AudioSynth) çalar. Kod değiştirmeye gerek yok.
//   (Assets/_Project/Audio/ altındaki dosyalar otomatik yüklenmez; mutlaka Resources/Audio/ altında olmalı.)
//
//   ambient_room   — ortam döngüsü: floresan lamba vızıltısı + oda uğultusu (döngüye uygun, birkaç saniye)
//   music_tension  — gergin fon döngüsü: alçak drone (yalnız sorguda, ruh hâli gerildikçe yükselir)
//   sfx_tick       — saatin TEK tıkı (kısa). Tak için perde biraz düşürülür; son 30 sn'de daha sık çalar
//   sfx_message    — oyuncu soru gönderdi (daktilo tıkı)
//   sfx_reply      — şüpheli cevap verdi (yumuşak kısa ton)
//   sfx_hint       — ortak dedektif ipucu verdi (iki notalı işaret)
//   sfx_accuse     — suçlama yapıldı (tok vuruş)
//   sfx_rattled    — şüpheli köşeye sıkıştı (Rattled'a geçiş)
//   sfx_warning    — son 30 saniye uyarısı (turda bir kez)
//   sfx_win        — kazanma motifi
//   sfx_lose       — kaybetme motifi
//   sfx_error      — hata (kısa donuk ton)
//   music_menu     — ana menü müziği (yalnız dosya varsa; kodla üretilen yedeği yok). Ana menü, yapımcılar ve
//                    menüden açılan "nasıl oynanır" ekranında çalar; sorguya geçerken söner
//   sfx_ui_click   — menü ve geri düğmelerinin tıkı (yalnız dosya varsa; UIManager PlayUiClick çağırır)
//
// Şu an Resources/Audio altındaki dosyalar Raşit'in sesleridir (kaynak adları ve dönüşümler:
// Shared/GameStudio/rasit-sesler/UYGULANAN-SESLER.md). sfx_reply, sfx_accuse, sfx_rattled, sfx_error için dosya
// YOKTUR; bunlar kodla üretilen seslerle çalar (AudioSynth).
//
// Ses düzeyi: MasterVolume (0–1, PlayerPrefs'te saklanır) ve Muted (saklanmaz, her açılışta ses açık). M tuşu sesi kapatır/açar
// (yazı kutusuna yazarken tetiklenmez).

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GameStudio
{
    public class AudioManager : MonoBehaviour
    {
        // Resources altındaki klasör (Assets/_Project/Resources/Audio/).
        private const string ResourceFolder = "Audio/";

        private const string PrefVolume = "GameStudio.Audio.MasterVolume";
        private const float DefaultVolume = 0.8f;

        // Son kaç saniyede uyarı çalar ve tik tak hızlanır.
        private const float FinalPhaseSeconds = 30f;

        [SerializeField] private GameManager gameManager = null;

        // Bütün ses düzeyleri burada (Raşit'in yerleşim planı: ilk prova değerleri). Sahnede AudioManager
        // kayıtlı değil, kendini koddan kurar; bu değerleri Inspector geçersiz kılmaz.
        [Header("Seviyeler (0–1)")]
        [SerializeField] private float ambientLevel = 0.14f;     // yağmur; duraklatmada yarıya iner
        [SerializeField] private float tensionLevel = 0.065f;    // Rattled'daki en yüksek düzey (filtreli nabız); sakin 0,029, gergin 0,046
        [SerializeField] private float tickLevel = 0.075f;
        [SerializeField] private float tickLevelFinal = 0.12f;
        [SerializeField] private float menuMusicLevel = 0.13f;   // ana menü müziği
        [SerializeField] private float sfxLevel = 0.8f;          // bütün efektlerin ortak çarpanı

        [Header("Efekt kazançları (sfxLevel ile çarpılır)")]
        [SerializeField] private float warningGain = 0.55f;
        [SerializeField] private float messageGain = 0.26f;
        [SerializeField] private float hintGain = 0.55f;
        [SerializeField] private float resultGain = 0.48f;       // kazanma ve kaybetme
        [SerializeField] private float replyGain = 0.35f;
        [SerializeField] private float accuseGain = 0.75f;
        [SerializeField] private float rattledGain = 0.55f;
        [SerializeField] private float errorGain = 0.4f;
        [SerializeField] private float clickGain = 0.2f;

        [Header("Tik tak (saniye)")]
        [SerializeField] private float tickInterval = 1f;
        [SerializeField] private float tickIntervalFinal = 0.75f;

        [Header("Geçiş süreleri (saniye)")]
        [SerializeField] private float ambientFadeIn = 2f;
        [SerializeField] private float tensionFade = 1.5f;
        [SerializeField] private float menuFadeIn = 1.5f;
        [SerializeField] private float menuFadeOut = 0.6f;       // sorguya geçerken menü müziği bu sürede söner

        [Header("Uyarı anı (30 sn)")]
        [SerializeField] private float warningTensionDuck = 0.35f;   // uyarıda gerilim hedefi bununla çarpılır
        [SerializeField] private float warningTensionDuckSeconds = 2f;
        [SerializeField] private float hintDeferSeconds = 0.7f;      // uyarıyla çakışan ipucunun yalnız SESİ bu kadar ertelenir
        [SerializeField] private float pausedAmbientFactor = 0.5f;   // duraklatmada yağmur çarpanı

        public static AudioManager Instance { get; private set; }

        // Ana menü, yapımcılar ya da menüden açılan "nasıl oynanır" ekranı açık mı? UIManager yazar, burası okur
        // (hangisinin önce kurulduğu önemli değil; AudioManager her karede bakar). Duraklatma menüsünde false'tur.
        public static bool MenuVisible { get; set; }

        // Menü ve geri düğmelerinin tıkı. Ses yöneticisi ya da dosya yoksa sessizce hiçbir şey yapmaz.
        public static void PlayUiClick()
        {
            if (Instance != null)
            {
                Instance.PlayClick();
            }
        }

        // ---- Ses düzeyi (arayüz ileride buna bağlanabilir) ----
        private float masterVolume = DefaultVolume;
        private bool muted;

        public float MasterVolume
        {
            get { return masterVolume; }
            set
            {
                masterVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(PrefVolume, masterVolume);
                ApplyVolume();
            }
        }

        public bool Muted
        {
            get { return muted; }
            set
            {
                muted = value;
                ApplyVolume();
            }
        }

        // ---- Kaynaklar ve klipler ----
        private AudioSource ambientSource;
        private AudioSource tensionSource;
        private AudioSource tickSource;
        private AudioSource sfxSource;
        private AudioSource menuSource;   // ana menü müziği
        private AudioSource uiSource;     // menü tıkları (sfxSource'tan ayrı: tur sıfırlanınca kesilmesin)

        private AudioClip menuClip, clickClip; // yalnız dosyadan; yoksa null kalır ve sessiz geçilir
        private AudioClip ambientClip, tensionClip, tickClip;
        private AudioClip messageClip, replyClip, hintClip, accuseClip, rattledClip;
        private AudioClip warningClip, winClip, loseClip, errorClip;

        // Kodla üretilen klipler (yok edilirken temizlenir).
        private readonly List<AudioClip> generatedClips = new List<AudioClip>();

        // ---- Tur durumu ----
        private bool subscribed;
        private bool interrogating;
        private bool busy;
        private bool finalPhase;
        private bool warningPlayed;
        private bool tock;
        private float tickTimer;
        private SuspectMood mood = SuspectMood.Calm;
        private float lastAccuseTime = -10f;
        private Coroutine pendingResult;
        private Coroutine deferredHint;        // uyarıyla çakışan ipucunun ertelenmiş sesi
        private float warningTime = -10f;      // uyarının çaldığı an (unscaled)
        private float tensionDuckUntil;        // gerilim bu ana kadar kısık tutulur (unscaled)
        private bool menuWasVisible;
        private Coroutine clipWarmupRoutine;
        private bool allClipsLoaded;

        // Sahnede GameManager varsa ve AudioManager yoksa kendini kurar.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<AudioManager>() != null)
            {
                return;
            }

            if (FindFirstObjectByType<GameManager>() == null)
            {
                return;
            }

            GameObject go = new GameObject("AudioManager");
            go.AddComponent<AudioManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            if (gameManager == null)
            {
                gameManager = FindFirstObjectByType<GameManager>();
            }

            masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefVolume, DefaultVolume));
            ApplyVolume();

            EnsureListener();
            LoadClips();
            CreateSources();
        }

        private void OnEnable()
        {
            if (Instance != this)
            {
                return;
            }

            StartClipWarmupIfNeeded();

            if (gameManager == null || subscribed)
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
            gameManager.MoodChanged += OnMoodChanged;
            subscribed = true;

            // Geç abone olduysak mevcut durumu oku (olaylar kaçmış olabilir).
            mood = gameManager.CurrentMood;
            busy = gameManager.IsBusy;
            interrogating = gameManager.CurrentState == GameState.Interrogating;
            finalPhase = interrogating && gameManager.RemainingSeconds <= FinalPhaseSeconds;
            warningPlayed = finalPhase;
        }

        private void OnDisable()
        {
            StopDeferredHint();
            // Yalnız bileşen kapatılınca (enabled = false) coroutine durmaz; tekrar açılınca çift hazırlık olmasın diye durdur.
            if (clipWarmupRoutine != null)
            {
                StopCoroutine(clipWarmupRoutine);
                clipWarmupRoutine = null;
            }

            if (!subscribed || gameManager == null)
            {
                subscribed = false;
                return;
            }

            gameManager.StateChanged -= OnStateChanged;
            gameManager.TimerChanged -= OnTimerChanged;
            gameManager.PlayerMessage -= OnPlayerMessage;
            gameManager.PlayerAccusation -= OnPlayerAccusation;
            gameManager.SuspectReply -= OnSuspectReply;
            gameManager.PartnerHint -= OnPartnerHint;
            gameManager.Busy -= OnBusy;
            gameManager.ErrorRaised -= OnError;
            gameManager.GameOver -= OnGameOver;
            gameManager.MoodChanged -= OnMoodChanged;
            subscribed = false;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            foreach (AudioClip clip in generatedClips)
            {
                if (clip != null) Destroy(clip);
            }
            generatedClips.Clear();
        }

        private void Update()
        {
            HandleMuteKey();

            if (ambientSource == null)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            bool paused = gameManager != null && gameManager.IsPaused;

            UpdateMenuMusic(dt);

            // Ortam: açılışta yavaşça gelir, sonra sabit. Duraklatmada yarıya iner, dönünce geri gelir.
            float ambientTarget = paused ? ambientLevel * pausedAmbientFactor : ambientLevel;
            ambientSource.volume = Mathf.MoveTowards(ambientSource.volume, ambientTarget,
                ambientLevel / Mathf.Max(0.01f, ambientFadeIn) * dt);

            // Gergin fon: yalnız sorguda; ruh hâline göre düzey. Duraklatmada hedef sıfır (bas nabzı susar),
            // 30 sn uyarısının başında kısa süre kısılır; ikisinde de mevcut geçişle (tensionFade) toparlanır.
            float tensionTarget = interrogating && !paused ? tensionLevel * MoodFactor(mood) : 0f;
            if (tensionTarget > 0f && Time.unscaledTime < tensionDuckUntil)
            {
                tensionTarget *= warningTensionDuck;
            }
            tensionSource.volume = Mathf.MoveTowards(tensionSource.volume, tensionTarget,
                tensionLevel / Mathf.Max(0.01f, tensionFade) * dt);
            if (tensionTarget > 0f)
            {
                if (tensionSource.clip == null)
                {
                    EnsureTensionClip();
                }
                if (!tensionSource.isPlaying && tensionSource.clip != null)
                {
                    tensionSource.Play();
                }
            }
            else if (tensionTarget <= 0f && tensionSource.isPlaying && tensionSource.volume <= 0.0001f)
            {
                tensionSource.Stop();
            }

            // Saat: sorgu sürerken ve sayaç akarken (Busy'de sayaç durur, tik tak da durur).
            if (interrogating && !busy && !(gameManager != null && gameManager.IsPaused))
            {
                tickTimer += Time.deltaTime;
                float interval = finalPhase ? tickIntervalFinal : tickInterval;
                if (tickTimer >= interval)
                {
                    tickTimer -= interval;
                    if (tickTimer > interval) tickTimer = 0f; // uzun takılmadan sonra üst üste çalmasın
                    AudioClip clip = EnsureClip(ref tickClip, "sfx_tick", AudioSynth.Tick);
                    if (clip != null)
                    {
                        tickSource.pitch = tock ? 0.82f : 1f;
                        tickSource.PlayOneShot(clip, finalPhase ? tickLevelFinal : tickLevel);
                        tock = !tock;
                    }
                }
            }
        }

        // ---------------------------------------------------------------
        // Olaylar
        // ---------------------------------------------------------------

        private void OnStateChanged(GameState state)
        {
            switch (state)
            {
                case GameState.CaseFile:
                    // Yeni tur: her şey başa döner (eski turun sonuç sesi, ertelenmiş ipucu sesi, uyarı kısması dahil).
                    StopPendingResult();
                    StopDeferredHint();
                    interrogating = false;
                    busy = false;
                    finalPhase = false;
                    warningPlayed = false;
                    warningTime = -10f;
                    tensionDuckUntil = 0f;
                    tock = false;
                    tickTimer = 0f;
                    if (sfxSource != null) sfxSource.Stop();
                    if (tickSource != null) tickSource.Stop();
                    break;

                case GameState.Interrogating:
                    interrogating = true;
                    tickTimer = 0f;
                    tock = false;
                    break;

                case GameState.Won:
                case GameState.Lost:
                    // Tik tak hemen durur, gergin fon Update'te yumuşakça söner.
                    interrogating = false;
                    break;
            }
        }

        private void OnTimerChanged(float remaining)
        {
            if (gameManager == null || gameManager.CurrentState != GameState.Interrogating)
            {
                return;
            }

            finalPhase = remaining <= FinalPhaseSeconds;
            if (finalPhase && remaining > 0f && !warningPlayed)
            {
                warningPlayed = true;
                warningTime = Time.unscaledTime;
                tensionDuckUntil = warningTime + warningTensionDuckSeconds; // gerilim ~2 sn kısılır, sonra mevcut geçişle döner
                PlaySfx(EnsureClip(ref warningClip, "sfx_warning", AudioSynth.Warning), warningGain);
            }
        }

        private void OnPlayerMessage(string text)
        {
            PlaySfx(EnsureClip(ref messageClip, "sfx_message", AudioSynth.Typewriter), messageGain);
        }

        private void OnPlayerAccusation(string text)
        {
            lastAccuseTime = Time.unscaledTime;
            PlaySfx(EnsureClip(ref accuseClip, "sfx_accuse", AudioSynth.Accuse), accuseGain);
        }

        private void OnSuspectReply(string text)
        {
            PlaySfx(EnsureClip(ref replyClip, "sfx_reply", AudioSynth.Reply), replyGain);
        }

        private void OnPartnerHint(string text)
        {
            AudioClip clip = EnsureClip(ref hintClip, "sfx_hint", AudioSynth.Hint);

            // Üçüncü ipucu ile 30 sn uyarısı aynı anda (270. sn) gelebilir. Uyarı hemen çalar; not ekranda
            // gecikmeden görünür (bunu UIManager yapar), yalnız ipucunun SESİ kısa süre ertelenir.
            if (warningPlayed && Time.unscaledTime - warningTime < hintDeferSeconds)
            {
                StopDeferredHint();
                deferredHint = StartCoroutine(PlayHintLater(clip, hintDeferSeconds));
                return;
            }

            PlaySfx(clip, hintGain);
        }

        // Duraklatmada geri sayım ilerlemez; böylece ertelenen ses duraklatma menüsünün üstünde çalmaz.
        private IEnumerator PlayHintLater(AudioClip clip, float delay)
        {
            float waited = 0f;
            while (waited < delay)
            {
                if (gameManager == null || !gameManager.IsPaused)
                {
                    waited += Time.unscaledDeltaTime;
                }
                yield return null;
            }
            deferredHint = null;
            PlaySfx(clip, hintGain);
        }

        private void StopDeferredHint()
        {
            if (deferredHint != null)
            {
                StopCoroutine(deferredHint);
                deferredHint = null;
            }
        }

        private void OnBusy(bool value)
        {
            busy = value;
        }

        private void OnError(string message)
        {
            PlaySfx(EnsureClip(ref errorClip, "sfx_error", AudioSynth.Error), errorGain);
        }

        private void OnMoodChanged(SuspectMood newMood)
        {
            bool becameRattled = newMood == SuspectMood.Rattled && mood != SuspectMood.Rattled;
            mood = newMood;

            if (becameRattled && gameManager != null && gameManager.CurrentState == GameState.Interrogating)
            {
                PlaySfx(EnsureClip(ref rattledClip, "sfx_rattled", AudioSynth.Rattled), rattledGain);
            }
        }

        private void OnGameOver(bool won, GameOverReason reason)
        {
            interrogating = false;

            // Suçlama vuruşu az önce çaldıysa sonuç onun üstüne binmesin.
            float sinceAccuse = Time.unscaledTime - lastAccuseTime;
            float delay = sinceAccuse < 0.45f ? 0.45f - sinceAccuse : 0f;

            StopPendingResult();
            StopDeferredHint(); // sonuç sesinin üstüne ertelenmiş ipucu sesi binmesin
            pendingResult = StartCoroutine(PlayResult(won, delay));
        }

        private IEnumerator PlayResult(bool won, float delay)
        {
            if (delay > 0f)
            {
                yield return new WaitForSecondsRealtime(delay);
            }
            pendingResult = null;
            AudioClip clip = won
                ? EnsureClip(ref winClip, "sfx_win", AudioSynth.Win)
                : EnsureClip(ref loseClip, "sfx_lose", AudioSynth.Lose);
            PlaySfx(clip, resultGain);
        }

        private void StopPendingResult()
        {
            if (pendingResult != null)
            {
                StopCoroutine(pendingResult);
                pendingResult = null;
            }
        }

        // ---------------------------------------------------------------
        // Kurulum
        // ---------------------------------------------------------------

        // Sahnede etkin bir AudioListener yoksa ana kameraya (o da yoksa kendine) ekler.
        private void EnsureListener()
        {
            if (FindAnyObjectByType<AudioListener>() != null)
            {
                return;
            }

            Camera cam = Camera.main;
            if (cam != null && cam.GetComponent<AudioListener>() == null)
            {
                cam.gameObject.AddComponent<AudioListener>();
                return;
            }

            if (GetComponent<AudioListener>() == null)
            {
                gameObject.AddComponent<AudioListener>();
            }
        }

        private void LoadClips()
        {
            // Açılış karesinde yalnız ortam sesi hazırlanır; kalan 11 klip sonraki karelerde tek tek üretilir.
            ambientClip = LoadOrSynth("ambient_room", AudioSynth.AmbientRoom);

            // Menü müziği ve düğme tıkı yalnız dosyadan yüklenir; dosya yoksa null kalır ve sessiz geçilir.
            menuClip = Resources.Load<AudioClip>(ResourceFolder + "music_menu");
            clickClip = Resources.Load<AudioClip>(ResourceFolder + "sfx_ui_click");
        }

        private void StartClipWarmupIfNeeded()
        {
            if (allClipsLoaded || clipWarmupRoutine != null || !isActiveAndEnabled)
            {
                return;
            }
            clipWarmupRoutine = StartCoroutine(WarmupClipsRoutine());
        }

        // Kalan 11 klibi kare başına en çok bir tane olacak şekilde hazırlar.
        // Herhangi biri daha erken gerekirse EnsureClip o anda üretir; burada tekrar üretilmez.
        private IEnumerator WarmupClipsRoutine()
        {
            yield return null;

            if (tickClip == null) { EnsureClip(ref tickClip, "sfx_tick", AudioSynth.Tick); yield return null; }
            if (tensionClip == null) { EnsureTensionClip(); yield return null; }
            if (messageClip == null) { EnsureClip(ref messageClip, "sfx_message", AudioSynth.Typewriter); yield return null; }
            if (replyClip == null) { EnsureClip(ref replyClip, "sfx_reply", AudioSynth.Reply); yield return null; }
            if (hintClip == null) { EnsureClip(ref hintClip, "sfx_hint", AudioSynth.Hint); yield return null; }
            if (accuseClip == null) { EnsureClip(ref accuseClip, "sfx_accuse", AudioSynth.Accuse); yield return null; }
            if (rattledClip == null) { EnsureClip(ref rattledClip, "sfx_rattled", AudioSynth.Rattled); yield return null; }
            if (warningClip == null) { EnsureClip(ref warningClip, "sfx_warning", AudioSynth.Warning); yield return null; }
            if (errorClip == null) { EnsureClip(ref errorClip, "sfx_error", AudioSynth.Error); yield return null; }
            if (winClip == null) { EnsureClip(ref winClip, "sfx_win", AudioSynth.Win); yield return null; }
            if (loseClip == null) { EnsureClip(ref loseClip, "sfx_lose", AudioSynth.Lose); }

            allClipsLoaded = true;
            clipWarmupRoutine = null;
        }

        // Klip henüz hazır değilse o anda yükler/üretir; aynı klip iki kez üretilmez.
        private AudioClip EnsureClip(ref AudioClip field, string clipName, System.Func<float[]> synth)
        {
            if (field == null)
            {
                field = LoadOrSynth(clipName, synth);
            }
            return field;
        }

        // Gergin fon klibini hazırlar ve kaynağa bağlar (sorgu erken başlasa da çalsın diye).
        private AudioClip EnsureTensionClip()
        {
            EnsureClip(ref tensionClip, "music_tension", AudioSynth.Tension);
            if (tensionSource != null && tensionSource.clip != tensionClip)
            {
                tensionSource.clip = tensionClip;
            }
            return tensionClip;
        }

        // Önce Resources/Audio/<ad> dosyası; yoksa kodla üretilen klip.
        private AudioClip LoadOrSynth(string clipName, System.Func<float[]> synth)
        {
            AudioClip file = Resources.Load<AudioClip>(ResourceFolder + clipName);
            if (file != null)
            {
                return file;
            }

            float[] data = synth();
            AudioClip clip = AudioClip.Create(clipName + "_synth", data.Length, 1, AudioSynth.SampleRate, false);
            clip.SetData(data, 0);
            generatedClips.Add(clip);
            return clip;
        }

        private void CreateSources()
        {
            ambientSource = NewSource("Ambient", ambientClip, true);
            ambientSource.volume = 0f;
            if (ambientClip != null) ambientSource.Play();

            tensionSource = NewSource("Tension", tensionClip, true);
            tensionSource.volume = 0f;

            tickSource = NewSource("Tick", null, false);
            sfxSource = NewSource("Sfx", null, false);
            uiSource = NewSource("Ui", null, false);
            menuSource = NewSource("Menu", menuClip, true);
            menuSource.volume = 0f;
        }

        private AudioSource NewSource(string label, AudioClip clip, bool loop)
        {
            GameObject child = new GameObject("Audio_" + label);
            child.transform.SetParent(transform, false);
            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.clip = clip;
            source.spatialBlend = 0f; // 2D
            source.volume = 1f;
            return source;
        }

        // ---------------------------------------------------------------
        // Yardımcılar
        // ---------------------------------------------------------------

        // Menü müziği: menü görünürken gelir ve sürer (yardım ve yapımcılar alt sayfaları dahil, başa sarmaz);
        // sorguya/dava dosyasına geçerken menuFadeOut sürede tamamen söner, sonra kaynak durur.
        private void UpdateMenuMusic(float dt)
        {
            if (menuSource == null)
            {
                return;
            }

            bool visible = MenuVisible && menuClip != null;

            // Menüye dönüldüğü an eski turun sonuç/uyarı sesleri kesilir (yeni turun sesi menüde kalmasın).
            if (MenuVisible && !menuWasVisible)
            {
                StopPendingResult();
                StopDeferredHint();
                if (sfxSource != null) sfxSource.Stop();
            }
            menuWasVisible = MenuVisible;

            float target = visible ? menuMusicLevel : 0f;
            float fade = target > menuSource.volume ? menuFadeIn : menuFadeOut;
            menuSource.volume = Mathf.MoveTowards(menuSource.volume, target,
                menuMusicLevel / Mathf.Max(0.01f, fade) * dt);

            if (target > 0f)
            {
                if (menuSource.clip != menuClip)
                {
                    menuSource.clip = menuClip;
                }
                if (!menuSource.isPlaying)
                {
                    menuSource.Play();
                }
            }
            else if (menuSource.isPlaying && menuSource.volume <= 0.0001f)
            {
                menuSource.Stop();
            }
        }

        private void PlayClick()
        {
            if (clickClip == null || uiSource == null)
            {
                return;
            }
            uiSource.PlayOneShot(clickClip, Mathf.Clamp01(clickGain * sfxLevel));
        }

        private void PlaySfx(AudioClip clip, float level)
        {
            if (clip == null || sfxSource == null)
            {
                return;
            }
            sfxSource.PlayOneShot(clip, Mathf.Clamp01(level * sfxLevel));
        }

        private static float MoodFactor(SuspectMood m)
        {
            switch (m)
            {
                case SuspectMood.Tense: return 0.7f;
                case SuspectMood.Rattled: return 1f;
                default: return 0.45f;
            }
        }

        private void ApplyVolume()
        {
            AudioListener.volume = muted ? 0f : masterVolume;
        }

        // M tuşu: sesi kapat/aç. Oyuncu bir yazı kutusundayken yok sayılır.
        private void HandleMuteKey()
        {
            if (!Input.GetKeyDown(KeyCode.M))
            {
                return;
            }

            // IMGUI yazı kutusu (ör. geçici DebugChatUI) odaktaysa da yok say.
            if (GUIUtility.keyboardControl != 0)
            {
                return;
            }

            EventSystem es = EventSystem.current;
            GameObject selected = es != null ? es.currentSelectedGameObject : null;
            if (selected != null &&
                (selected.GetComponent<TMP_InputField>() != null ||
                 selected.GetComponent<UnityEngine.UI.InputField>() != null))
            {
                return;
            }

            Muted = !Muted;
            Debug.Log("[AudioManager] Ses " + (Muted ? "kapatıldı" : "açıldı") + " (M tuşu).");
        }
    }
}
