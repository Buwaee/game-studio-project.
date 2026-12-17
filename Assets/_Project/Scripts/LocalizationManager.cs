// Yapay zekâ desteğiyle yazıldı (Antigravity), Eren tarafından gözden geçirilecek.
// Türkçe ve İngilizce arayüz metinlerini yöneten basit yerelleştirme sınıfı.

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
                // Genel / Dil
                { "lang_button", ("TR / EN", "EN / TR") },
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
                { "btn_play_again", ("YENİDEN DENE", "PLAY AGAIN") }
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
    }
}
