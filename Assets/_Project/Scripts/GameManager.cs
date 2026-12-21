// Written with AI assistance (Claude); to be reviewed by Baha.
// The brain of the game: states (case file → interrogation → won/lost), lawyer timer,
// partner hint timer, question and accusation flow, offline mode, mood, restart.
// The UI (UIManager) listens to the events below and calls the Submit... methods.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace GameStudio
{
    public enum GameState
    {
        CaseFile,       // The player is reading the case file
        Interrogating,  // Interrogation in progress, clock running
        Won,            // Correct accusation
        Lost            // Time ran out or wrong accusation
    }

    // Why the game ended. A win happens only with CorrectAccusation.
    public enum GameOverReason
    {
        CorrectAccusation,  // Correct accusation (won)
        WrongAccusation,    // Wrong accusation (lost)
        LawyerArrived       // Time ran out, the lawyer arrived (lost)
    }

    public class GameManager : MonoBehaviour
    {
        // Accusing unlocks only after at least this many questions are answered in the round (no winning by guessing without asking).
        public const int MinQuestionsBeforeAccusation = 3;

        [Header("Connections")]
        [SerializeField] private ApiManager apiManager = null;
        [SerializeField] private PromptManager promptManager = null;

        [Header("Durations (seconds)")]
        [Tooltip("Time left until the lawyer arrives. The player loses when it reaches zero.")]
        [SerializeField] private float lawyerTimeSeconds = 300f;

        [Tooltip("How often, in seconds, the partner detective gives a hint.")]
        [SerializeField] private float hintIntervalSeconds = 90f;

        [Header("Input")]
        [Tooltip("Maximum number of characters in a question or accusation. Longer text is cut.")]
        [SerializeField] private int maxInputChars = 300;

        [Header("AI reply limit")]
        [Tooltip("Maximum number of characters in the suspect's reply. If longer, it is cut at the last full sentence (ReplyLimiter).")]
        [SerializeField] private int maxReplyChars = 600;

        [Tooltip("Maximum number of characters in an online partner hint. If longer, it is cut at the last full sentence.")]
        [SerializeField] private int maxHintChars = 350;

        [Header("Offline mode")]
        [Tooltip("Minimum wait before a prepared reply (the suspect is 'thinking').")]
        [SerializeField] private float offlineMinDelay = 0.8f;

        [Tooltip("Maximum wait before a prepared reply.")]
        [SerializeField] private float offlineMaxDelay = 2f;

        [Tooltip("Wait added for each character of the reply (seconds).")]
        [SerializeField] private float offlineDelayPerChar = 0.006f;

        // Player-facing texts: from the LocalizationManager table (gm_* keys), in the current UI language.
        // The default language is English; the English texts are the same as before.
        private static string OfflineNoticeText { get { return LocalizationManager.Get("gm_offline_notice"); } }
        private const string EmptyReplyFallback = "...";
        private static string UnansweredNoticeText { get { return LocalizationManager.Get("gm_unanswered_notice"); } }
        private static string JudgeOfflineText { get { return LocalizationManager.Get("gm_judge_offline"); } }
        private static string JudgeRetryText { get { return LocalizationManager.Get("gm_judge_retry"); } }

        // ---- Events the UI listens to ----
        public event Action<GameState> StateChanged;
        public event Action<float> TimerChanged;        // seconds remaining
        public event Action<string> PlayerMessage;      // the question the player sent
        public event Action<string> PlayerAccusation;   // the accusation taken for evaluation (trimmed text)
        public event Action<string> SuspectReply;       // the suspect's reply (mood tag removed)
        public event Action<string> PartnerHint;        // the partner's hint
        public event Action<bool> Busy;                 // true: waiting for a reply, input should be locked
        public event Action<string> ErrorRaised;        // error to show the player
        public event Action<bool, GameOverReason> GameOver; // (won?, reason); won == (reason == CorrectAccusation)

        public event Action<bool> OfflineChanged;                              // true when going offline, false on restart
        public event Action<IReadOnlyList<OfflineQuestion>> ChoicesChanged;    // the askable prepared questions changed
        public event Action<SuspectMood> MoodChanged;                          // the suspect's mood
        public event Action<string> Notice;                                    // informational message, not an error

        // ---- State info (a UI that subscribes late can read it here) ----
        public GameState CurrentState { get; private set; }
        public float RemainingSeconds { get; private set; }
        public bool IsBusy { get; private set; }
        public bool IsOffline { get; private set; }
        public SuspectMood CurrentMood { get; private set; }

        // Paused? The lawyer timer, hint timer and offline reply wait stop.
        // An incoming AI reply is not lost; the event still fires.
        public bool IsPaused { get; private set; }

        // Character limit of the input box (the UI uses this and does not copy the number).
        public int MaxInputChars => maxInputChars;

        // Is the API key valid? (false if ApiManager is not assigned)
        public bool IsApiValid
        {
            get { return apiManager != null && apiManager.IsApiValid; }
        }

        // For the credits screen: name of the model in use; null if there is no connection. Never returns the key or address.
        public string ConnectedModelName
        {
            get { return apiManager != null ? apiManager.DisplayModelName : null; }
        }

        // Was the last partner hint a PREPARED note, given because the partner call failed in an ONLINE round?
        // The UI only uses this to mark it with a small label; it does not enter the chat record or the AI prompts.
        // Stays false in a fully offline round (there is already a badge at the top).
        public bool LastHintWasPrepared { get; private set; }

        // Can an offline round be started with this suspect (is there at least one askable root prepared question)?
        // The UI uses this to choose the note for playing without a key.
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

        // Prepared questions that can be asked now: not yet asked + 'requires' satisfied.
        // Filled only when offline; an empty list when online. Never null.
        public IReadOnlyList<OfflineQuestion> CurrentChoices
        {
            get { return BuildChoices(false); }
        }

        // The suspect's accusation options (may be empty, never null).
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

        // Questions that must be answered before accusing unlocks; 0 means accusing is unlocked.
        // Offline, the requirement is dropped if no prepared questions are left (so the player is not stuck).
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

        private int answeredQuestions;    // questions answered this round (failed requests do not count)
        private float hintTimer;          // time since the last hint
        private bool hintInFlight;        // a hint request was sent, waiting for the reply
        private bool judging;             // an accusation is being evaluated (the clock stops meanwhile)

        // Round number: increases on every restart. Callbacks capture their own round;
        // if the round changed (the game restarted), a late reply is ignored.
        private int round;

        private readonly HashSet<string> askedIds = new HashSet<string>(); // ids of questions asked offline
        private int offlineHintIndex;     // next offline hint
        private Coroutine offlineReplyRoutine;
        private string pendingChoiceId;   // id of the offline question awaiting its reply (taken back on cancel)

        private bool IsGameOver
        {
            get { return CurrentState == GameState.Won || CurrentState == GameState.Lost; }
        }

        private void Start()
        {
            if (apiManager == null || promptManager == null)
            {
                Debug.LogError("[GameManager] ApiManager and PromptManager must be assigned in the Inspector.");
            }

            ResetRound();
        }

        private void Update()
        {
            if (CurrentState != GameState.Interrogating || IsPaused)
            {
                return;
            }

            // The timers stop while waiting for the suspect's reply or while an accusation is evaluated
            // (so a slow API does not eat the player's time).
            if (IsBusy || judging)
            {
                return;
            }

            // Lawyer timer
            RemainingSeconds = Mathf.Max(0f, RemainingSeconds - Time.deltaTime);
            if (TimerChanged != null) TimerChanged(RemainingSeconds);

            if (RemainingSeconds <= 0f)
            {
                EndGame(GameOverReason.LawyerArrived);
                return;
            }

            // Partner hint timer
            // The timer resets only if a hint was actually given/requested; otherwise
            // it is retried as soon as conditions allow (the hint turn is not lost).
            hintTimer += Time.deltaTime;
            if (hintTimer >= hintIntervalSeconds && TryRequestHint())
            {
                hintTimer = 0f;
            }
        }

        // true when the pause menu opens, false when it closes. Pausing is only possible during the interrogation.
        public void SetPaused(bool paused)
        {
            IsPaused = paused && CurrentState == GameState.Interrogating;
        }

        // The UI calls this from the "Begin interrogation" button.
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

            // With no key but prepared questions, the round is played offline from the start.
            // (IsOffline is set before StateChanged so the UI opens the right panel.)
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

        // The player's free-text question (online mode).
        // Ignored while offline, with a short Notice; offline uses SubmitChoice.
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
                    // Ignore a late reply if the game was restarted or has ended.
                    if (myRound != round || IsGameOver) return;

                    SuspectMood mood;
                    string cleaned;
                    bool hasMood = PromptManager.TryExtractMood(reply, out mood, out cleaned);
                    if (!hasMood) mood = CurrentMood;

                    // The length limit is enforced in code (ReplyLimiter): the text shown on screen and the text written to history are the SAME truncated text.
                    // History gets untagged text; AddSuspectExchange adds the mood tag at the start itself (the current one if there is none).
                    // If the text is empty (tag removed, or empty reply), the fallback text is written to both.
                    cleaned = ReplyLimiter.Limit(cleaned, maxReplyChars);
                    string forHistory = cleaned;
                    if (string.IsNullOrWhiteSpace(cleaned))
                    {
                        cleaned = EmptyReplyFallback;
                        forHistory = EmptyReplyFallback;
                    }

                    promptManager.AddSuspectExchange(question, forHistory, mood);
                    answeredQuestions++; // before Busy(false): the UI refreshes the ACCUSE button on that event
                    SetBusy(false);
                    if (SuspectReply != null) SuspectReply(cleaned);
                    if (hasMood) SetMood(mood);
                },
                error =>
                {
                    if (myRound != round || IsGameOver) return;

                    // ApiManager's error text is only written to the log, not shown to the player.
                    Debug.LogWarning("[GameManager] The suspect did not answer. " + error);
                    SetBusy(false);

                    // The dropped question is not added to history. If there are prepared questions, the round continues offline.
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

        // The player's prepared question choice in offline mode.
        public void SubmitChoice(string id)
        {
            if (CurrentState != GameState.Interrogating || !IsOffline || IsBusy || judging || string.IsNullOrWhiteSpace(id))
            {
                return;
            }

            // A coroutine cannot start on an inactive object; return without doing anything so the question is not lost.
            if (!isActiveAndEnabled)
            {
                Debug.LogWarning("[GameManager] GameManager is inactive, the offline question could not be sent.");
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

        // The suspect is "thinking": a short wait based on reply length, then the prepared reply.
        // Same order as the online path: Busy(false) → history → SuspectReply → mood → ChoicesChanged.
        private IEnumerator OfflineReplyRoutine(int myRound, string question, string reply, SuspectMood mood)
        {
            float delay = Mathf.Clamp(offlineMinDelay + reply.Length * offlineDelayPerChar,
                offlineMinDelay, Mathf.Max(offlineMinDelay, offlineMaxDelay));
            // The wait does not advance while paused (counted manually instead of WaitForSeconds).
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
            answeredQuestions++; // before Busy(false): the UI refreshes the ACCUSE button on that event
            SetBusy(false);
            if (promptManager != null) promptManager.AddSuspectExchange(question, reply, mood);
            if (SuspectReply != null) SuspectReply(reply);
            SetMood(mood);
            RaiseChoicesChanged();
        }

        // If the object is disabled, the pending offline reply is cancelled: Busy is released and the question can be asked again.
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

            // While the scene is closing (stopping Play, unloading the scene) no events are fired; listeners
            // must not touch objects being destroyed. Fields are reset in every case.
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

        // The player's written accusation (when they claim to have found the hidden contradiction).
        public void SubmitAccusation(string text)
        {
            if (CurrentState != GameState.Interrogating || IsBusy || judging || string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            if (QuestionsUntilAccusation > 0) return; // not enough questions answered

            // When there are prepared accusation options (evidence cards), a written accusation is not evaluated if the round is offline
            // or the API became invalid mid-round (closes the loophole of winning by keyword guessing).
            // If the round is not offline yet, it is switched first; the player picks from the cards.
            if (AccusationOptions.Count > 0 && (IsOffline || !IsApiValid))
            {
                if (!IsOffline) GoOffline();
                RaiseNotice(LocalizationManager.Get("gm_line_dead_evidence"));
                return;
            }

            string accusation = CleanInput(text);

            // The accusation was accepted and is going to evaluation; the UI can log it.
            if (PlayerAccusation != null) PlayerAccusation(accusation);

            if (!IsApiValid || IsOffline)
            {
                // If there is no API or the round is offline (and there are no prepared options), fall back to keywords.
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

                    // Unclear verdict: the player neither wins nor loses; the interrogation stays online and they can try again.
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

                    // The judge call failed. If there are prepared accusation options (evidence cards), keywords are
                    // not checked at all: a written guess does not win, the round goes offline and the player picks from the cards.
                    // Without cards the old path applies: if a keyword matches they win, otherwise the interrogation continues
                    // unchanged and the player can try again (they do not lose because of a network error).
                    Debug.LogWarning("[GameManager] The judge call failed. " + error);
                    if (AccusationOptions.Count > 0)
                    {
                        GoOffline();
                        RaiseError(JudgeOfflineText); // also visible in the open accusation panel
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

        // Accusation from prepared options (the main path offline; also works online).
        // An invalid index returns silently without making the player lose.
        public void SubmitAccusationChoice(int index)
        {
            if (CurrentState != GameState.Interrogating || IsBusy || judging)
            {
                return;
            }

            if (QuestionsUntilAccusation > 0) return; // not enough questions answered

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

        // Can be called in any state: ignores pending replies, picks a new suspect, returns to the case file.
        public void RestartGame()
        {
            Debug.Log("[GameManager] Restarting the game.");
            ResetRound();
        }

        // New round: reset all fields, then fire the events.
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

            // Pick the suspect (history is cleared too).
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

        // Permanent switch to offline within a round (while the interrogation is running).
        private void GoOffline()
        {
            if (IsOffline)
            {
                return;
            }

            IsOffline = true;
            Debug.Log("[GameManager] Switched to offline mode.");
            AnnounceOffline();

            // If the round went offline while an online hint request was in flight, that request is ignored when it returns late
            // (both success and error callbacks check IsOffline) and the timer was already reset: so this 90-second hint
            // is not lost, the next prepared hint is given once here. hintTimer is not touched.
            // A late online reply does not add a second hint.
            if (hintInFlight && !IsGameOver) TryGiveOfflineHint();
        }

        // Tells the UI about going offline (IsOffline must already be set).
        private void AnnounceOffline()
        {
            if (OfflineChanged != null) OfflineChanged(true);
            RaiseNotice(OfflineNoticeText);
            RaiseChoicesChanged();
        }

        // Can we go offline? There must be at least one ROOT question askable now (empty requires,
        // non-empty id, not yet asked); otherwise the offline round would lock with zero options.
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

        // Collects the askable prepared questions into a new list every time.
        // If ignoreOfflineFlag is false, it returns items only when offline.
        // Ids are compared trimmed; questions with empty ids are skipped, and if an id appears twice only the first is used.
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

                // If Turkish is selected, the question's visible text is a translated copy (id, requires, mood stay the same).
                if (unlocked) list.Add(SuspectText.Question(suspect, q));
            }
            return list;
        }

        private void RaiseChoicesChanged()
        {
            if (ChoicesChanged != null) ChoicesChanged(BuildChoices(false));
        }

        // Three outcomes of the judge's reply: correct, wrong, unclear.
        private enum JudgeVerdict { Yes, No, Unclear }

        // To win, the WHOLE reply must be a bare YES, or YES + a confirmation from the short allow list.
        // Any other explanation ("YES, but...") is unclear: the player could make the judge talk through the accusation text.
        private static JudgeVerdict ReadJudgeVerdict(string reply)
        {
            if (string.IsNullOrEmpty(reply)) return JudgeVerdict.Unclear;

            const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
            const string leadingMarks = @"^[^\p{L}\p{Nd}]+";

            // 1) Drop leading whitespace and punctuation, and a "Verdict:" / "Answer:" label if present.
            string text = Regex.Replace(reply, leadingMarks, "");
            text = Regex.Replace(text, @"^(verdict|answer)[^\p{L}\p{Nd}:]*:", "", options);
            text = Regex.Replace(text, leadingMarks, "");

            // 2) The first word must be exactly YES or exactly NO.
            Match first = Regex.Match(text, @"^(yes|no)(?![\p{L}\p{Nd}])", options);
            if (!first.Success) return JudgeVerdict.Unclear;

            string rest = text.Substring(first.Length);

            // 3) NO: wrong if YES does not appear later as a separate word.
            if (string.Equals(first.Value, "no", StringComparison.OrdinalIgnoreCase))
            {
                bool alsoYes = Regex.IsMatch(rest, @"(?<![\p{L}\p{Nd}])yes(?![\p{L}\p{Nd}])", options);
                return alsoYes ? JudgeVerdict.Unclear : JudgeVerdict.No;
            }

            // 4) YES: alone or with a listed confirmation; only punctuation and whitespace may remain at the end.
            if (rest.IndexOf('?') >= 0) return JudgeVerdict.Unclear;
            const string confirmations =
                @"correct|that['’]s correct|that is correct|the accusation is correct|the accusation matches";
            bool confirmed = Regex.IsMatch(rest,
                @"^([^\p{L}\p{Nd}]+(" + confirmations + @"))?[^\p{L}\p{Nd}]*\z", options);
            return confirmed ? JudgeVerdict.Yes : JudgeVerdict.Unclear;
        }

        // Trims the player's text and cuts it at the maxInputChars limit.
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

        // Gives a hint. Offline, gives the next prepared hint immediately; online, sends the partner
        // the conversation transcript and requests a hint. Returns true if a hint was given/a request was sent.
        // Not sent while an accusation is being evaluated or a previous hint is pending.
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

            // A hint request does not fire the Busy event: the player can keep asking questions meanwhile.
            apiManager.SendChat(
                promptManager.BuildPartnerMessages(),
                hint =>
                {
                    if (myRound != round) return; // so an old round's reply does not overwrite the new round's flag
                    hintInFlight = false;
                    // If the round went offline in the meantime, the online hint is neither shown nor saved.
                    if (IsGameOver || IsOffline) return;

                    // The same limit applies to hints; history and screen get the same truncated text.
                    string limitedHint = ReplyLimiter.Limit(hint, maxHintChars);
                    if (limitedHint.Length == 0) return; // an empty hint is neither shown nor saved

                    promptManager.RecordPartnerHint(limitedHint);
                    LastHintWasPrepared = false;
                    if (PartnerHint != null) PartnerHint(limitedHint);
                },
                error =>
                {
                    if (myRound != round) return;
                    hintInFlight = false;
                    // No error is shown to the player and the round does not go offline; it is only logged.
                    Debug.LogWarning("[GameManager] Could not get the partner hint. " + error);

                    // So this 90-second hint turn is not empty: the next prepared hint is given. The timer was already reset
                    // when the request was sent; offlineHintIndex advances, so the same hint never comes twice.
                    // If the round went offline in the meantime, the timer already gives prepared hints; no second hint is added.
                    if (!IsGameOver && !IsOffline) TryGiveOfflineHint();
                });

            return true;
        }

        // Offline: gives the next one from the offlineHints list. Returns false when the list is used up.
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
                LastHintWasPrepared = !IsOffline; // prepared note given because the partner call failed in an online round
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
            Debug.Log("[GameManager] Game over: " + reason + (won ? " (won)" : " (lost)"));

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
