// Written with AI assistance (Claude); to be reviewed by Baha.
// The game's audio: ambience (lamp buzz + room hum), clock ticking, tension underscore and effects.
// Only listens to GameManager events; does not touch game logic. Sets itself up if the scene has a GameManager.
//
// FOR WHOEVER ADDS AUDIO FILES:
//   Put the files in Assets/_Project/Resources/Audio/ with the names below (any extension: .wav, .ogg, .mp3).
//   If a file exists it plays; otherwise the temporary code-generated sound (AudioSynth) plays. No code changes needed.
//   (Files under Assets/_Project/Audio/ are not loaded automatically; they must be under Resources/Audio/.)
//
//   ambient_room   — ambience loop: fluorescent lamp buzz + room hum (loopable, a few seconds)
//   music_tension  — tension underscore loop: low drone (interrogation only, rises as the mood gets tense)
//   sfx_tick       — a SINGLE clock tick (short). Pitch is lowered a bit for the tock; plays more often in the last 30 s
//   sfx_message    — player sent a question (typewriter click)
//   sfx_reply      — suspect replied (soft short tone)
//   sfx_hint       — partner detective gave a hint (two-note cue)
//   sfx_accuse     — accusation made (dull thud)
//   sfx_rattled    — suspect is cornered (switch to Rattled)
//   sfx_warning    — last 30 seconds warning (once per round)
//   sfx_win        — win motif
//   sfx_lose       — lose motif
//   sfx_error      — error (short flat tone)
//   music_menu     — main menu music (only if the file exists; no code-generated fallback). Plays on the main menu,
//                     credits and the "how to play" screen opened from the menu; fades out when moving to the interrogation
//   sfx_ui_click   — click for menu and back buttons (only if the file exists; UIManager calls PlayUiClick)
//
// The files currently under Resources/Audio are Raşit's sounds (source names and conversions:
// Shared/GameStudio/rasit-sesler/UYGULANAN-SESLER.md). There are NO files for sfx_reply, sfx_accuse, sfx_rattled,
// sfx_error; these play with code-generated sounds (AudioSynth).
//
// Volume: MasterVolume (0–1, stored in PlayerPrefs) and Muted (not stored, sound is on at every launch). The M key mutes/unmutes
// (not triggered while typing in a text box).

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GameStudio
{
    public class AudioManager : MonoBehaviour
    {
        // Folder under Resources (Assets/_Project/Resources/Audio/).
        private const string ResourceFolder = "Audio/";

        private const string PrefVolume = "GameStudio.Audio.MasterVolume";
        private const float DefaultVolume = 0.8f;

        // In the last how many seconds the warning plays and the ticking speeds up.
        private const float FinalPhaseSeconds = 30f;

        [SerializeField] private GameManager gameManager = null;

        // All volume levels are here (Raşit's mix plan: first rehearsal values). AudioManager is not saved
        // in the scene, it sets itself up from code; the Inspector does not override these values.
        [Header("Levels (0–1)")]
        [SerializeField] private float ambientLevel = 0.14f;     // rain; drops to half when paused
        [SerializeField] private float tensionLevel = 0.065f;    // highest level, at Rattled (filtered pulse); calm 0.029, tense 0.046
        [SerializeField] private float tickLevel = 0.075f;
        [SerializeField] private float tickLevelFinal = 0.12f;
        [SerializeField] private float menuMusicLevel = 0.13f;   // main menu music
        [SerializeField] private float sfxLevel = 0.8f;          // shared multiplier for all effects

        [Header("Effect gains (multiplied by sfxLevel)")]
        [SerializeField] private float warningGain = 0.55f;
        [SerializeField] private float messageGain = 0.26f;
        [SerializeField] private float hintGain = 0.55f;
        [SerializeField] private float resultGain = 0.48f;       // win and lose
        [SerializeField] private float replyGain = 0.35f;
        [SerializeField] private float accuseGain = 0.75f;
        [SerializeField] private float rattledGain = 0.55f;
        [SerializeField] private float errorGain = 0.4f;
        [SerializeField] private float clickGain = 0.2f;

        [Header("Ticking (seconds)")]
        [SerializeField] private float tickInterval = 1f;
        [SerializeField] private float tickIntervalFinal = 0.75f;

        [Header("Fade times (seconds)")]
        [SerializeField] private float ambientFadeIn = 2f;
        [SerializeField] private float tensionFade = 1.5f;
        [SerializeField] private float menuFadeIn = 1.5f;
        [SerializeField] private float menuFadeOut = 0.6f;       // menu music fades out over this time when moving to the interrogation

        [Header("Warning moment (30 s)")]
        [SerializeField] private float warningTensionDuck = 0.35f;   // the tension target is multiplied by this during the warning
        [SerializeField] private float warningTensionDuckSeconds = 2f;
        [SerializeField] private float hintDeferSeconds = 0.7f;      // only the SOUND of a hint that collides with the warning is delayed by this much
        [SerializeField] private float pausedAmbientFactor = 0.5f;   // rain multiplier while paused

        public static AudioManager Instance { get; private set; }

        // Is the main menu, credits or the "how to play" screen opened from the menu showing? UIManager writes, this reads
        // (it does not matter which is set up first; AudioManager checks every frame). False in the pause menu.
        public static bool MenuVisible { get; set; }

        // Click for menu and back buttons. Silently does nothing if there is no audio manager or file.
        public static void PlayUiClick()
        {
            if (Instance != null)
            {
                Instance.PlayClick();
            }
        }

        // ---- Volume (the UI can hook into this later) ----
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

        // ---- Sources and clips ----
        private AudioSource ambientSource;
        private AudioSource tensionSource;
        private AudioSource tickSource;
        private AudioSource sfxSource;
        private AudioSource menuSource;   // main menu music
        private AudioSource uiSource;     // menu clicks (separate from sfxSource: so they are not cut off when the round resets)

        private AudioClip menuClip, clickClip; // from file only; otherwise stays null and is silently skipped
        private AudioClip ambientClip, tensionClip, tickClip;
        private AudioClip messageClip, replyClip, hintClip, accuseClip, rattledClip;
        private AudioClip warningClip, winClip, loseClip, errorClip;

        // Code-generated clips (cleaned up on destroy).
        private readonly List<AudioClip> generatedClips = new List<AudioClip>();

        // ---- Round state ----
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
        private Coroutine deferredHint;        // delayed sound of a hint that collided with the warning
        private float warningTime = -10f;      // when the warning played (unscaled)
        private float tensionDuckUntil;        // tension is kept low until this moment (unscaled)
        private bool menuWasVisible;
        private Coroutine clipWarmupRoutine;
        private bool allClipsLoaded;

        // Sets itself up if the scene has a GameManager and no AudioManager.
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

            // If we subscribed late, read the current state (events may have been missed).
            mood = gameManager.CurrentMood;
            busy = gameManager.IsBusy;
            interrogating = gameManager.CurrentState == GameState.Interrogating;
            finalPhase = interrogating && gameManager.RemainingSeconds <= FinalPhaseSeconds;
            warningPlayed = finalPhase;
        }

        private void OnDisable()
        {
            StopDeferredHint();
            // Disabling only the component (enabled = false) does not stop the coroutine; stop it so re-enabling does not warm up twice.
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

            // Ambience: fades in slowly at launch, then stays steady. Drops to half when paused, comes back on resume.
            float ambientTarget = paused ? ambientLevel * pausedAmbientFactor : ambientLevel;
            ambientSource.volume = Mathf.MoveTowards(ambientSource.volume, ambientTarget,
                ambientLevel / Mathf.Max(0.01f, ambientFadeIn) * dt);

            // Tension underscore: interrogation only; level follows the mood. Target is zero while paused (bass pulse goes silent),
            // briefly ducked at the start of the 30 s warning; in both cases it recovers with the existing fade (tensionFade).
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

            // Clock: while the interrogation runs and the timer counts (the timer stops while Busy, so does the ticking).
            if (interrogating && !busy && !(gameManager != null && gameManager.IsPaused))
            {
                tickTimer += Time.deltaTime;
                float interval = finalPhase ? tickIntervalFinal : tickInterval;
                if (tickTimer >= interval)
                {
                    tickTimer -= interval;
                    if (tickTimer > interval) tickTimer = 0f; // so ticks don't pile up after a long stall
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
        // Events
        // ---------------------------------------------------------------

        private void OnStateChanged(GameState state)
        {
            switch (state)
            {
                case GameState.CaseFile:
                    // New round: everything resets (including the old round's result sound, delayed hint sound and warning duck).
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
                    // Ticking stops immediately, the tension underscore fades out smoothly in Update.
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
                tensionDuckUntil = warningTime + warningTensionDuckSeconds; // tension ducks for ~2 s, then returns with the existing fade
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

            // The third hint and the 30 s warning can arrive at the same time (270th s). The warning plays at once; the note shows
            // on screen without delay (UIManager does that), only the hint's SOUND is briefly delayed.
            if (warningPlayed && Time.unscaledTime - warningTime < hintDeferSeconds)
            {
                StopDeferredHint();
                deferredHint = StartCoroutine(PlayHintLater(clip, hintDeferSeconds));
                return;
            }

            PlaySfx(clip, hintGain);
        }

        // The countdown does not advance while paused, so the delayed sound does not play over the pause menu.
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

            // If the accusation thud has just played, don't let the result sit on top of it.
            float sinceAccuse = Time.unscaledTime - lastAccuseTime;
            float delay = sinceAccuse < 0.45f ? 0.45f - sinceAccuse : 0f;

            StopPendingResult();
            StopDeferredHint(); // don't let the delayed hint sound play over the result sound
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
        // Setup
        // ---------------------------------------------------------------

        // If the scene has no active AudioListener, adds one to the main camera (or to itself if there is none).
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
            // Only the ambience is prepared on the launch frame; the other 11 clips are generated one by one on later frames.
            ambientClip = LoadOrSynth("ambient_room", AudioSynth.AmbientRoom);

            // Menu music and button click are loaded from file only; if missing they stay null and are silently skipped.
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

        // Prepares the remaining 11 clips, at most one per frame.
        // If any is needed earlier, EnsureClip generates it then; it is not generated again here.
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

        // Loads/generates the clip on the spot if not ready; the same clip is not generated twice.
        private AudioClip EnsureClip(ref AudioClip field, string clipName, System.Func<float[]> synth)
        {
            if (field == null)
            {
                field = LoadOrSynth(clipName, synth);
            }
            return field;
        }

        // Prepares the tension clip and assigns it to the source (so it plays even if the interrogation starts early).
        private AudioClip EnsureTensionClip()
        {
            EnsureClip(ref tensionClip, "music_tension", AudioSynth.Tension);
            if (tensionSource != null && tensionSource.clip != tensionClip)
            {
                tensionSource.clip = tensionClip;
            }
            return tensionClip;
        }

        // First the Resources/Audio/<name> file; otherwise the code-generated clip.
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
        // Helpers
        // ---------------------------------------------------------------

        // Menu music: comes in and keeps playing while the menu is visible (including help and credits subpages, no restart);
        // fades out fully over menuFadeOut when moving to the interrogation/case file, then the source stops.
        private void UpdateMenuMusic(float dt)
        {
            if (menuSource == null)
            {
                return;
            }

            bool visible = MenuVisible && menuClip != null;

            // The moment we return to the menu, the old round's result/warning sounds are cut (no new-round sound in the menu).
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

        // M key: mute/unmute. Ignored while the player is in a text box.
        private void HandleMuteKey()
        {
            if (!Input.GetKeyDown(KeyCode.M))
            {
                return;
            }

            // Also ignore if an IMGUI text box (e.g. the temporary DebugChatUI) has focus.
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
            Debug.Log("[AudioManager] Sound " + (Muted ? "muted" : "unmuted") + " (M key).");
        }
    }
}
