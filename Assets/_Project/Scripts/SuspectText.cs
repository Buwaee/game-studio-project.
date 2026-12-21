// Written with AI assistance (Claude); to be reviewed by Baha.
// Turkish version of the suspect's CASE TEXT. The English text in the assets (SuspectProfile) never changes;
// the Turkish text is read from Resources/Localization/tr/<asset name>.json (e.g. Suspect_01_ClaraVane.json).
// If the file is missing or broken, a field is missing, or an array's count does not match the asset, that field falls back to English; the game does not break.
// Only DISPLAYED text is translated. requires, mood, correctAccusationIndex, isKiller and the prompts sent to the AI come from the asset.
//
// JSON format (JsonUtility): {role, caseFileSummary, hiddenContradiction, evidenceNotes[], offlineQuestions[{id,question,reply}],
// offlineHints[], accusationOptions[], acceptedKeywords[], winEpilogue, loseEpilogue}. Arrays must be in the same order as the asset;
// prepared questions are matched by id (order and count do not matter).

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GameStudio
{
    public static class SuspectText
    {
        private const string ResourcePrefix = "Localization/tr/";

        [Serializable]
        private class TrQuestion
        {
            public string id;
            public string question;
            public string reply;
        }

        [Serializable]
        private class TrData
        {
            public string role;
            public string caseFileSummary;
            public string hiddenContradiction;
            public string[] evidenceNotes;
            public TrQuestion[] offlineQuestions;
            public string[] offlineHints;
            public string[] accusationOptions;
            public string[] acceptedKeywords;
            public string winEpilogue;
            public string loseEpilogue;
        }

        private static readonly Dictionary<string, TrData> cache = new Dictionary<string, TrData>();
        private static readonly HashSet<string> warned = new HashSet<string>();

        // For tests only: given a file name (e.g. "Suspect_01_ClaraVane"), returns the JSON text or null.
        // When set to null, it is read from Resources.
        internal static Func<string, string> JsonLoader;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            JsonLoader = null;
            ClearCache();
        }

        // Re-read the files (for tests and after a language change if needed).
        public static void ClearCache()
        {
            cache.Clear();
            warned.Clear();
        }

        public static bool IsTurkish
        {
            get { return LocalizationManager.CurrentLanguage == GameLanguage.Turkish; }
        }

        // ---------------- Single-text fields ----------------

        public static string Role(SuspectProfile s)
        {
            return s == null ? null : One(Active(s) != null ? Active(s).role : null, s.role);
        }

        public static string CaseFileSummary(SuspectProfile s)
        {
            return s == null ? null : One(Active(s) != null ? Active(s).caseFileSummary : null, s.caseFileSummary);
        }

        // The "lie" text shown to the player only on the result screen. The judge prompt always uses the English in the asset.
        public static string HiddenContradiction(SuspectProfile s)
        {
            return s == null ? null : One(Active(s) != null ? Active(s).hiddenContradiction : null, s.hiddenContradiction);
        }

        public static string WinEpilogue(SuspectProfile s)
        {
            return s == null ? null : One(Active(s) != null ? Active(s).winEpilogue : null, s.winEpilogue);
        }

        public static string LoseEpilogue(SuspectProfile s)
        {
            return s == null ? null : One(Active(s) != null ? Active(s).loseEpilogue : null, s.loseEpilogue);
        }

        // ---------------- Array fields ----------------

        public static string[] EvidenceNotes(SuspectProfile s)
        {
            if (s == null) return null;
            TrData d = Active(s);
            return d == null ? s.evidenceNotes : Many(s, "evidenceNotes", d.evidenceNotes, s.evidenceNotes);
        }

        public static string[] AccusationOptions(SuspectProfile s)
        {
            if (s == null) return null;
            TrData d = Active(s);
            return d == null ? s.accusationOptions : Many(s, "accusationOptions", d.accusationOptions, s.accusationOptions);
        }

        // index: order of offlineHints in the asset.
        public static string OfflineHint(SuspectProfile s, int index)
        {
            if (s == null || s.offlineHints == null || index < 0 || index >= s.offlineHints.Length) return null;
            TrData d = Active(s);
            if (d == null) return s.offlineHints[index];
            string[] all = Many(s, "offlineHints", d.offlineHints, s.offlineHints);
            return all != null && index < all.Length ? all[index] : s.offlineHints[index];
        }

        // Displayed texts of a prepared question in the current language. In English the asset itself is returned.
        public static OfflineQuestion Question(SuspectProfile s, OfflineQuestion q)
        {
            if (s == null || q == null) return q;
            TrData d = Active(s);
            return d == null ? q : Localized(s, q, d);
        }

        // Keywords for the offline fallback check: those in the asset (English) and in the JSON (Turkish) together.
        public static List<string> Keywords(SuspectProfile s)
        {
            List<string> list = new List<string>();
            if (s == null) return list;
            AddAll(list, s.acceptedKeywords);
            TrData d = Load(s);
            if (d != null) AddAll(list, d.acceptedKeywords);
            return list;
        }

        // Simplifies letters for matching: case, Turkish İ/ı and ğ ş ç ö ü are not distinguished.
        // Length is preserved (the combining dot U+0307 is dropped), so \b word boundaries stay the same.
        public static string Fold(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            StringBuilder sb = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                switch (c)
                {
                    case 'İ': case 'I': case 'ı': case 'i': sb.Append('i'); break;
                    case 'Ğ': case 'ğ': sb.Append('g'); break;
                    case 'Ş': case 'ş': sb.Append('s'); break;
                    case 'Ç': case 'ç': sb.Append('c'); break;
                    case 'Ö': case 'ö': sb.Append('o'); break;
                    case 'Ü': case 'ü': sb.Append('u'); break;
                    case '\u0307': break;
                    default: sb.Append(char.ToLowerInvariant(c)); break;
                }
            }
            return sb.ToString();
        }

        // Translates a PREPARED text already shown in the chat or hint panel (prepared question, reply, hint, accusation option)
        // into the current language. If it is not prepared text (AI reply, player's own text), it is returned as is.
        public static string Retranslate(SuspectProfile s, string text)
        {
            if (s == null || string.IsNullOrWhiteSpace(text)) return text;
            string wanted = text.Trim();
            bool turkish = IsTurkish;
            TrData d = Load(s);

            if (s.offlineQuestions != null)
            {
                foreach (OfflineQuestion q in s.offlineQuestions)
                {
                    if (q == null) continue;
                    OfflineQuestion tr = d != null ? Localized(s, q, d) : q;
                    string r = Match(wanted, q.question, tr.question, turkish);
                    if (r != null) return r;
                    r = Match(wanted, q.reply, tr.reply, turkish);
                    if (r != null) return r;
                }
            }

            if (s.offlineHints != null)
            {
                string[] trHints = d != null ? Many(s, "offlineHints", d.offlineHints, s.offlineHints) : s.offlineHints;
                for (int i = 0; i < s.offlineHints.Length; i++)
                {
                    string r = Match(wanted, s.offlineHints[i], trHints != null && i < trHints.Length ? trHints[i] : null, turkish);
                    if (r != null) return r;
                }
            }

            if (s.accusationOptions != null)
            {
                string[] trOptions = d != null ? Many(s, "accusationOptions", d.accusationOptions, s.accusationOptions) : s.accusationOptions;
                for (int i = 0; i < s.accusationOptions.Length; i++)
                {
                    string r = Match(wanted, s.accusationOptions[i], trOptions != null && i < trOptions.Length ? trOptions[i] : null, turkish);
                    if (r != null) return r;
                }
            }

            return text;
        }

        // ---------------- Internal helpers ----------------

        private static string Match(string wanted, string en, string tr, bool turkish)
        {
            if (string.IsNullOrWhiteSpace(en) && string.IsNullOrWhiteSpace(tr)) return null;
            string e = en != null ? en.Trim() : "";
            string t = string.IsNullOrWhiteSpace(tr) ? e : tr.Trim();
            if (wanted != e && wanted != t) return null;
            return turkish ? t : e;
        }

        private static void AddAll(List<string> list, string[] items)
        {
            if (items == null) return;
            foreach (string item in items)
            {
                if (!string.IsNullOrWhiteSpace(item)) list.Add(item.Trim());
            }
        }

        // The data if Turkish is selected, otherwise null.
        private static TrData Active(SuspectProfile s)
        {
            return IsTurkish ? Load(s) : null;
        }

        private static string One(string tr, string en)
        {
            return string.IsNullOrWhiteSpace(tr) ? en : tr;
        }

        // Array: all English if the Turkish array is missing or its count does not match the asset; an empty item is filled with the English one.
        private static string[] Many(SuspectProfile s, string field, string[] tr, string[] en)
        {
            if (tr == null || tr.Length == 0) return en;
            if (en == null || tr.Length != en.Length)
            {
                Warn(s, field + ": Turkish item count (" + tr.Length + ") does not match the asset (" + (en == null ? 0 : en.Length) + "); this field will be shown in English.");
                return en;
            }

            string[] result = new string[en.Length];
            for (int i = 0; i < en.Length; i++)
            {
                result[i] = string.IsNullOrWhiteSpace(tr[i]) ? en[i] : tr[i];
            }
            return result;
        }

        private static OfflineQuestion Localized(SuspectProfile s, OfflineQuestion q, TrData d)
        {
            TrQuestion match = null;
            if (d.offlineQuestions != null && !string.IsNullOrWhiteSpace(q.id))
            {
                string id = q.id.Trim();
                foreach (TrQuestion t in d.offlineQuestions)
                {
                    if (t != null && !string.IsNullOrWhiteSpace(t.id) && t.id.Trim() == id)
                    {
                        match = t;
                        break;
                    }
                }
            }

            if (match == null)
            {
                if (d.offlineQuestions != null && d.offlineQuestions.Length > 0)
                {
                    Warn(s, "offlineQuestions: '" + (q.id ?? "") + "' has no Turkish translation; this question will be shown in English.");
                }
                return q;
            }

            OfflineQuestion copy = new OfflineQuestion();
            copy.id = q.id;
            copy.requires = q.requires;
            copy.mood = q.mood;
            copy.question = One(match.question, q.question);
            copy.reply = One(match.reply, q.reply);
            return copy;
        }

        private static TrData Load(SuspectProfile s)
        {
            if (s == null) return null;
            string key = s.name;
            TrData data;
            if (cache.TryGetValue(key, out data)) return data;

            string json = null;
            try
            {
                if (JsonLoader != null)
                {
                    json = JsonLoader(key);
                }
                else
                {
                    TextAsset asset = Resources.Load<TextAsset>(ResourcePrefix + key);
                    if (asset != null) json = asset.text;
                }
            }
            catch (Exception e)
            {
                Warn(s, "Could not read the Turkish file: " + e.Message);
            }

            data = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                Warn(s, "Turkish file missing (" + ResourcePrefix + key + "); the case text will be shown in English.");
            }
            else
            {
                try
                {
                    data = JsonUtility.FromJson<TrData>(json.TrimStart('\uFEFF'));
                }
                catch (Exception e)
                {
                    Warn(s, "Turkish file is broken, English will be used: " + e.Message);
                }
            }

            cache[key] = data;
            return data;
        }

        private static void Warn(SuspectProfile s, string message)
        {
            string text = "[SuspectText] " + (s != null ? s.name : "?") + ": " + message;
            if (warned.Add(text)) Debug.LogWarning(text);
        }
    }
}
