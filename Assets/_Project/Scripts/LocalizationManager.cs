// Yapay zekâ desteğiyle yazıldı (Antigravity), Eren tarafından gözden geçirilecek.
// Türkçe ve İngilizce arayüz metinlerini yöneten yerelleştirme sınıfı.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameStudio
{
    public enum GameLanguage
    {
        Turkish = 0,
        English = 1
    }

    public static class LocalizationManager
    {
        private const string PrefKey = "TruthOrLiesNoir_Language";

        public static event Action<GameLanguage> LanguageChanged;

        private static GameLanguage currentLanguage;
        private static bool initialized;

        private static readonly Dictionary<string, (string tr, string en)> Table =
            new Dictionary<string, (string tr, string en)>
            {
                // Dil butonu (aktif dil büyük harfle vurgulanır)
                { "lang_button", ("TR / en", "tr / EN") },
                { "lang_code", ("TR", "EN") },

                // Dava Dosyası Ekranı
                { "case_title", ("DAVA DOSYASI", "CASE FILE") },
                { "case_suspect_label", ("ŞÜPHELİ:", "SUSPECT:") },
                { "case_unknown_suspect", ("Bilinmeyen Şüpheli", "Unknown Suspect") },
                { "case_no_summary", ("Dava dosyası özeti bulunamadı.", "No case file summary available.") },
                { "btn_start_interrogation", ("SORGUYA BAŞLA", "START INTERROGATION") },

                // Sorgu Ekranı - Paneller
                { "panel_partner_title", ("ORTAK DEDEKTİF", "PARTNER DETECTIVE") },
                { "partner_waiting", ("Ortağın ifadeyi dinliyor... (90 sn'de bir ipucu verir)", "Your partner is listening... (gives a hint every 90s)") },
                { "panel_suspect_title", ("SORGU ODASI", "INTERROGATION ROOM") },
                { "lawyer_eta_label", ("AVUKATIN GELİŞİ", "LAWYER ETA") },

                // Giriş ve Butonlar
                { "input_placeholder", ("Sorunu veya suçlamanı yaz (en fazla 300 karakter)...", "Type your question or accusation (max 300 chars)...") },
                { "btn_ask", ("SOR", "ASK") },
                { "btn_accuse", ("SUÇLA", "ACCUSE") },
                { "status_thinking", ("Yanıt bekleniyor...", "Waiting for response...") },

                // Sohbet Etiketleri
                { "sender_player", ("Sen", "You") },
                { "sender_partner", ("Ortak", "Partner") },

                // Kazanma / Kaybetme Ekranları
                { "result_won_title", ("ÇELİŞKİ YAKALANDI", "CONTRADICTION CAUGHT") },
                { "result_won_desc", ("Şüphelinin yalanını ortaya çıkardın. Dava çözüldü!", "You exposed the suspect's lie. Case closed!") },
                { "result_lost_title", ("SORGU BAŞARISIZ", "INTERROGATION FAILED") },
                { "result_lost_lawyer", ("Avukat geldi ve müvekkilini susturdu. Zamanın doldu.", "The lawyer arrived and shut down the interrogation. Time's up.") },
                { "result_lost_wrong", ("Yanlış suçlama! Şüpheli masumiyetini savundu.", "Wrong accusation! The suspect held their ground.") },
                { "btn_play_again", ("YENİDEN DENE", "PLAY AGAIN") },

                // Bilinen sistem/hata mesajları
                { "err_no_api", ("Yapay zekâ bağlantısı yok: API anahtarı bulunamadı.", "No AI connection: API key not found.") },
                { "err_no_suspect", ("Şüpheli bulunamadı. PromptManager'a bir SuspectProfile atayın.", "No suspect found. Assign a SuspectProfile to PromptManager.") },
                { "err_suspect_timeout", ("Şüpheli cevap vermedi. Tekrar dene.", "Suspect did not respond. Try again.") },
                { "err_judge_retry", ("Hakem şu an cevap veremiyor, tekrar dene.", "The judge is unavailable right now, try again.") }
            };

        public static GameLanguage CurrentLanguage
        {
            get
            {
                EnsureInitialized();
                return currentLanguage;
            }
        }

        private static void EnsureInitialized()
        {
            if (initialized) return;

            int saved = PlayerPrefs.GetInt(PrefKey, (int)GameLanguage.Turkish);
            currentLanguage = Enum.IsDefined(typeof(GameLanguage), saved)
                ? (GameLanguage)saved
                : GameLanguage.Turkish;
            initialized = true;
        }

        public static void SetLanguage(GameLanguage language)
        {
            EnsureInitialized();
            if (currentLanguage == language) return;

            currentLanguage = language;
            PlayerPrefs.SetInt(PrefKey, (int)currentLanguage);
            PlayerPrefs.Save();

            if (LanguageChanged != null)
            {
                LanguageChanged(currentLanguage);
            }
        }

        public static void ToggleLanguage()
        {
            GameLanguage next = CurrentLanguage == GameLanguage.Turkish
                ? GameLanguage.English
                : GameLanguage.Turkish;
            SetLanguage(next);
        }

        public static string Get(string key)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(key)) return string.Empty;

            if (Table.TryGetValue(key, out var entry))
            {
                return currentLanguage == GameLanguage.Turkish ? entry.tr : entry.en;
            }

            return key;
        }

        // GameManager'dan gelen sabit Türkçe hata mesajlarını aktif dile çevirir.
        public static string LocalizeError(string rawError)
        {
            if (string.IsNullOrEmpty(rawError)) return string.Empty;

            if (rawError.Contains("API anahtarı bulunamadı") || rawError.Contains("openai_config.json"))
                return Get("err_no_api");
            if (rawError.Contains("Şüpheli bulunamadı") || rawError.Contains("Şüpheli seçilmediği"))
                return Get("err_no_suspect");
            if (rawError.Contains("Şüpheli cevap vermedi"))
                return Get("err_suspect_timeout");
            if (rawError.Contains("Hakem şu an cevap veremiyor"))
                return Get("err_judge_retry");

            return rawError;
        }
    }
}
