// Written with AI assistance (Claude); to be reviewed by Baha.
// All the data of one suspect. Efe creates and fills one asset per suspect:
// right-click in the Project window > Create > Truth or Lies Noir > Suspect Profile

using UnityEngine;

namespace GameStudio
{
    // The suspect's mood: how cornered they are. The UI shows it with shake and color.
    public enum SuspectMood { Calm = 0, Tense = 1, Rattled = 2 }

    // Prepared question the player can pick in offline mode, and the suspect's prepared reply.
    [System.Serializable]
    public class OfflineQuestion
    {
        [Tooltip("Unique short id, e.g. \"alibi\". Other questions link to it with 'requires'.")]
        public string id;

        [Tooltip("The question the player sees on the button.")]
        public string question;

        [Tooltip("The suspect's prepared reply.")]
        [TextArea(2, 6)] public string reply;

        [Tooltip("All of these ids must have been asked; if empty, the question is open from the start.")]
        public string[] requires;

        [Tooltip("The suspect's mood after this reply.")]
        public SuspectMood mood;
    }

    [CreateAssetMenu(fileName = "NewSuspect", menuName = "Truth or Lies Noir/Suspect Profile")]
    public class SuspectProfile : ScriptableObject
    {
        [Tooltip("The suspect's name as shown on screen.")]
        public string displayName;

        [Tooltip("Case file summary the player reads at the start of the game.")]
        [TextArea(4, 12)]
        public string caseFileSummary;

        [Tooltip("System prompt given to the AI playing the suspect (character, story, protection rules).")]
        [TextArea(6, 20)]
        public string systemPrompt;

        [Tooltip("The suspect's single hidden contradiction. The judge call compares the player's accusation with it. Never shown to the player.")]
        [TextArea(3, 8)]
        public string hiddenContradiction;

        [Tooltip("Topic the partner detective can steer the player toward when giving hints (e.g. 'watch what they say about the times'). If empty, the hidden contradiction is used. The partner never says it directly.")]
        [TextArea(2, 6)]
        public string partnerHintNotes;

        [Tooltip("Fallback check used without internet/API: the accusation counts as correct if it contains one of these words.")]
        public string[] acceptedKeywords;

        [Tooltip("Suspect portrait to show in the right panel.")]
        public Sprite portrait;

        // ---- New fields (old ones keep their names and order, new ones are added at the end) ----

        [Tooltip("Short description, e.g. 'Victim's business partner'.")]
        public string role;

        [Tooltip("Evidence notes the player sees in the case file. The contradiction rests on one of them.")]
        [TextArea(2, 6)]
        public string[] evidenceNotes;

        [Tooltip("Prepared questions the player can pick in offline mode.")]
        public OfflineQuestion[] offlineQuestions;

        [Tooltip("Hints the partner gives in order in offline mode.")]
        [TextArea(2, 4)]
        public string[] offlineHints;

        [Tooltip("Accusation options (required offline, optional online).")]
        [TextArea(2, 4)]
        public string[] accusationOptions;

        [Tooltip("Index of the correct option in accusationOptions (starts at 0).")]
        public int correctAccusationIndex;

        [Tooltip("Is this suspect the real killer? Only decides the result screen title: CASE CLOSED if the killer, otherwise LIE EXPOSED.")]
        public bool isKiller;

        [Tooltip("Closing text shown at the top of the result screen body after a correct accusation (max 60 words). Not shown if empty.")]
        [TextArea(2, 6)]
        public string winEpilogue;

        [Tooltip("Closing text shown at the top of the result screen body after a wrong accusation (max 45 words). Not shown if empty. No closing text is shown when time runs out.")]
        [TextArea(2, 6)]
        public string loseEpilogue;

#if UNITY_EDITOR
        // Editor only: when the asset is saved/changed, writes data errors to the Console as warnings.
        private void OnValidate()
        {
            string who = "[SuspectProfile] " + name + ": ";

            // Accusation options
            int optionCount = accusationOptions != null ? accusationOptions.Length : 0;
            if (optionCount > 0 && (correctAccusationIndex < 0 || correctAccusationIndex >= optionCount))
            {
                Debug.LogWarning(who + "correctAccusationIndex (" + correctAccusationIndex + ") is outside the accusationOptions range (0.." + (optionCount - 1) + ").", this);
            }
            if (optionCount == 1)
            {
                Debug.LogWarning(who + "accusationOptions has only one option; accusing requires no guessing.", this);
            }

            // Offline question tree
            if (offlineQuestions == null || offlineQuestions.Length == 0)
            {
                return;
            }

            System.Collections.Generic.HashSet<string> ids = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < offlineQuestions.Length; i++)
            {
                OfflineQuestion q = offlineQuestions[i];
                if (q == null) continue;

                if (string.IsNullOrWhiteSpace(q.id))
                {
                    Debug.LogWarning(who + "offlineQuestions[" + i + "] has an empty id; this question will not appear in the game.", this);
                }
                else if (!ids.Add(q.id.Trim()))
                {
                    Debug.LogWarning(who + "offlineQuestions[" + i + "] has a duplicate id: '" + q.id.Trim() + "'. Only the first is used.", this);
                }
            }

            bool hasRoot = false;
            for (int i = 0; i < offlineQuestions.Length; i++)
            {
                OfflineQuestion q = offlineQuestions[i];
                if (q == null || string.IsNullOrWhiteSpace(q.id)) continue;

                bool hasRequirement = false;
                if (q.requires != null)
                {
                    foreach (string req in q.requires)
                    {
                        if (string.IsNullOrWhiteSpace(req)) continue;
                        hasRequirement = true;
                        if (!ids.Contains(req.Trim()))
                        {
                            Debug.LogWarning(who + "'" + q.id.Trim() + "' question points to a non-existent id: '" + req.Trim() + "'. This question will never unlock.", this);
                        }
                    }
                }
                if (!hasRequirement) hasRoot = true;
            }

            if (!hasRoot)
            {
                Debug.LogWarning(who + "offlineQuestions has no root question (empty requires); offline mode will not start.", this);
            }
        }
#endif
    }
}
