// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Şüphelinin DAVA METNİNİN Türkçesi. Asset'lerdeki (SuspectProfile) İngilizce metin hiç değişmez;
// Türkçe metin Resources/Localization/tr/<asset adı>.json dosyasından okunur (ör. Suspect_01_ClaraVane.json).
// Dosya yoksa, bozuksa, bir alan eksikse ya da dizi sayısı asset ile uyuşmuyorsa o alan İngilizceye düşer; oyun bozulmaz.
// Yalnız GÖRÜNEN metin çevrilir. requires, mood, correctAccusationIndex, isKiller ve yapay zekâya giden istemler asset'ten gelir.
//
// JSON biçimi (JsonUtility): {role, caseFileSummary, hiddenContradiction, evidenceNotes[], offlineQuestions[{id,question,reply}],
// offlineHints[], accusationOptions[], acceptedKeywords[], winEpilogue, loseEpilogue}. Diziler asset ile aynı sırada olmalı;
// hazır sorular id ile eşlenir (sıra ve sayı önemsiz).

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

        // Yalnız testler için: dosya adı (ör. "Suspect_01_ClaraVane") verilince JSON metnini ya da null döndürür.
        // null atanırsa Resources'tan okunur.
        internal static Func<string, string> JsonLoader;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            JsonLoader = null;
            ClearCache();
        }

        // Dosyalar yeniden okunsun (testler ve dil değişimi sonrası gerekirse).
        public static void ClearCache()
        {
            cache.Clear();
            warned.Clear();
        }

        public static bool IsTurkish
        {
            get { return LocalizationManager.CurrentLanguage == GameLanguage.Turkish; }
        }

        // ---------------- Tek metinli alanlar ----------------

        public static string Role(SuspectProfile s)
        {
            return s == null ? null : One(Active(s) != null ? Active(s).role : null, s.role);
        }

        public static string CaseFileSummary(SuspectProfile s)
        {
            return s == null ? null : One(Active(s) != null ? Active(s).caseFileSummary : null, s.caseFileSummary);
        }

        // Yalnız sonuç ekranında oyuncuya gösterilen "yalan" metni. Hakem istemi her zaman asset'teki İngilizceyi kullanır.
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

        // ---------------- Dizi alanları ----------------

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

        // index: asset'teki offlineHints sırası.
        public static string OfflineHint(SuspectProfile s, int index)
        {
            if (s == null || s.offlineHints == null || index < 0 || index >= s.offlineHints.Length) return null;
            TrData d = Active(s);
            if (d == null) return s.offlineHints[index];
            string[] all = Many(s, "offlineHints", d.offlineHints, s.offlineHints);
            return all != null && index < all.Length ? all[index] : s.offlineHints[index];
        }

        // Hazır sorunun görünen metinleri o anki dilde. İngilizcede asset'in kendisi döner.
        public static OfflineQuestion Question(SuspectProfile s, OfflineQuestion q)
        {
            if (s == null || q == null) return q;
            TrData d = Active(s);
            return d == null ? q : Localized(s, q, d);
        }

        // Çevrim dışı yedek kontrol için anahtar kelimeler: asset'teki (İngilizce) ve JSON'daki (Türkçe) birlikte.
        public static List<string> Keywords(SuspectProfile s)
        {
            List<string> list = new List<string>();
            if (s == null) return list;
            AddAll(list, s.acceptedKeywords);
            TrData d = Load(s);
            if (d != null) AddAll(list, d.acceptedKeywords);
            return list;
        }

        // Eşleştirme için harfleri sadeleştirir: büyük/küçük harf, Türkçe İ/ı ve ğ ş ç ö ü ayırt edilmez.
        // Uzunluk korunur (birleştirici nokta U+0307 atılır), böylece \b kelime sınırları aynı kalır.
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

        // Sohbette ya da ipucu panelinde daha önce gösterilmiş bir HAZIR metni (hazır soru, cevap, ipucu, suçlama seçeneği)
        // o anki dile çevirir. Hazır metin değilse (yapay zekâ cevabı, oyuncunun yazdığı metin) olduğu gibi döner.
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

        // ---------------- İç yardımcılar ----------------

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

        // Türkçe seçiliyse veri, değilse null.
        private static TrData Active(SuspectProfile s)
        {
            return IsTurkish ? Load(s) : null;
        }

        private static string One(string tr, string en)
        {
            return string.IsNullOrWhiteSpace(tr) ? en : tr;
        }

        // Dizi: Türkçe dizi yoksa ya da sayısı asset ile uyuşmuyorsa tümü İngilizce; boş öğe İngilizce öğeyle doldurulur.
        private static string[] Many(SuspectProfile s, string field, string[] tr, string[] en)
        {
            if (tr == null || tr.Length == 0) return en;
            if (en == null || tr.Length != en.Length)
            {
                Warn(s, field + ": Türkçe öğe sayısı (" + tr.Length + ") asset ile (" + (en == null ? 0 : en.Length) + ") uyuşmuyor; bu alan İngilizce gösterilecek.");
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
                    Warn(s, "offlineQuestions: '" + (q.id ?? "") + "' için Türkçe çeviri yok; bu soru İngilizce gösterilecek.");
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
                Warn(s, "Türkçe dosya okunamadı: " + e.Message);
            }

            data = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                Warn(s, "Türkçe dosya yok (" + ResourcePrefix + key + "); dava metni İngilizce gösterilecek.");
            }
            else
            {
                try
                {
                    data = JsonUtility.FromJson<TrData>(json.TrimStart('\uFEFF'));
                }
                catch (Exception e)
                {
                    Warn(s, "Türkçe dosya bozuk, İngilizce kullanılacak: " + e.Message);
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
