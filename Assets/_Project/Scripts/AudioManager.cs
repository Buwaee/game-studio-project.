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

        [Header("Seviyeler (0–1)")]
        [SerializeField] private float ambientLevel = 0.14f;
        [SerializeField] private float tensionLevel = 0.22f;     // Rattled'daki en yüksek düzey
        [SerializeField] private float tickLevel = 0.2f;
        [SerializeField] private float tickLevelFinal = 0.3f;
        [SerializeField] private float sfxLevel = 0.8f;          // bütün efektlerin ortak çarpanı

        [Header("Tik tak (saniye)")]
        [SerializeField] private float tickInterval = 1f;
        [SerializeField] private float tickIntervalFinal = 0.75f;

        [Header("Geçiş süreleri (saniye)")]
        [SerializeField] private float ambientFadeIn = 2f;
        [SerializeField] private float tensionFade = 1.5f;

        public static AudioManager Instance { get; private set; }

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

            // Ortam: açılışta yavaşça gelir, sonra sabit.
            ambientSource.volume = Mathf.MoveTowards(ambientSource.volume, ambientLevel,
                ambientLevel / Mathf.Max(0.01f, ambientFadeIn) * dt);

            // Gergin fon: yalnız sorguda; ruh hâline göre düzey.
            float tensionTarget = interrogating ? tensionLevel * MoodFactor(mood) : 0f;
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
            if (interrogating && !busy)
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
                    // Yeni tur: her şey başa döner.
                    StopPendingResult();
                    interrogating = false;
                    busy = false;
                    finalPhase = false;
                    warningPlayed = false;
                    tock = false;
                    tickTimer = 0f;
                    if (sfxSource != null) sfxSource.Stop();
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
                PlaySfx(EnsureClip(ref warningClip, "sfx_warning", AudioSynth.Warning), 0.6f);
            }
        }

        private void OnPlayerMessage(string text)
        {
            PlaySfx(EnsureClip(ref messageClip, "sfx_message", AudioSynth.Typewriter), 0.45f);
        }

        private void OnPlayerAccusation(string text)
        {
            lastAccuseTime = Time.unscaledTime;
            PlaySfx(EnsureClip(ref accuseClip, "sfx_accuse", AudioSynth.Accuse), 0.75f);
        }

        private void OnSuspectReply(string text)
        {
            PlaySfx(EnsureClip(ref replyClip, "sfx_reply", AudioSynth.Reply), 0.35f);
        }

        private void OnPartnerHint(string text)
        {
            PlaySfx(EnsureClip(ref hintClip, "sfx_hint", AudioSynth.Hint), 0.5f);
        }

        private void OnBusy(bool value)
        {
            busy = value;
        }

        private void OnError(string message)
        {
            PlaySfx(EnsureClip(ref errorClip, "sfx_error", AudioSynth.Error), 0.4f);
        }

        private void OnMoodChanged(SuspectMood newMood)
        {
            bool becameRattled = newMood == SuspectMood.Rattled && mood != SuspectMood.Rattled;
            mood = newMood;

            if (becameRattled && gameManager != null && gameManager.CurrentState == GameState.Interrogating)
            {
                PlaySfx(EnsureClip(ref rattledClip, "sfx_rattled", AudioSynth.Rattled), 0.55f);
            }
        }

        private void OnGameOver(bool won, GameOverReason reason)
        {
            interrogating = false;

            // Suçlama vuruşu az önce çaldıysa sonuç onun üstüne binmesin.
            float sinceAccuse = Time.unscaledTime - lastAccuseTime;
            float delay = sinceAccuse < 0.45f ? 0.45f - sinceAccuse : 0f;

            StopPendingResult();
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
            PlaySfx(clip, 0.65f);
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
