// Written with AI assistance (Antigravity); to be reviewed by Eren.
// Additions (Claude, to be reviewed by Baha): default language changed to English; labels of the new screens (main menu, how to play, pause, credits) and of the existing UI were added to the table.
// Simple localization class that manages the Turkish and English UI texts.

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
                // General / Language
                { "lang_button", ("TR / en", "tr / EN") }, // the active language is highlighted in uppercase (Eren's update)
                { "lang_code", ("TR", "EN") },

                // Case File Screen
                { "case_title", ("DAVA DOSYASI", "CASE FILE") },
                { "case_suspect_label", ("ŞÜPHELİ:", "SUSPECT:") },
                { "case_unknown_suspect", ("Bilinmeyen Şüpheli", "Unknown Suspect") },
                { "case_no_summary", ("Dava dosyası özeti bulunamadı.", "No case file summary available.") },
                { "btn_start_interrogation", ("SORGUYA BAŞLA", "START INTERROGATION") },

                // Interrogation Screen - Panels
                { "panel_partner_title", ("ORTAK DEDEKTİF", "PARTNER DETECTIVE") },
                { "partner_waiting", ("Ortağın ifadeyi dinliyor... (90 saniyede bir ipucu verir)", "Your partner is listening... (gives a hint every 90s)") },
                { "panel_suspect_title", ("SORGU ODASI", "INTERROGATION ROOM") },
                { "lawyer_eta_label", ("AVUKATIN GELİŞİ", "LAWYER ETA") },

                // Input and Buttons
                { "input_placeholder", ("Sorunu veya suçlamanı yaz (en fazla 300 karakter)...", "Type your question or accusation (max 300 chars)...") },
                { "btn_ask", ("SOR", "ASK") },
                { "btn_accuse", ("SUÇLA", "ACCUSE") },
                { "btn_accuse_locked", ("SUÇLA ({0} SORU)", "ACCUSE ({0} MORE)") }, // {0}: questions still to be answered before accusing unlocks
                { "status_thinking", ("Yanıt bekleniyor...", "Waiting for response...") },

                // Chat Labels
                { "sender_player", ("Sen", "You") },
                { "sender_partner", ("Ortak", "Partner") },

                // Win / Lose Screens
                { "result_won_title", ("ÇELİŞKİ YAKALANDI", "CONTRADICTION CAUGHT") },
                { "result_won_desc", ("Şüphelinin yalanını ortaya çıkardın. Dava çözüldü!", "You exposed the suspect's lie. Case closed!") },
                { "result_lost_title", ("SORGU BAŞARISIZ", "INTERROGATION FAILED") },
                { "result_lost_lawyer", ("Avukat geldi ve müvekkilini susturdu. Zamanın doldu.", "The lawyer arrived and shut down the interrogation. Time's up.") },
                { "result_lost_wrong", ("Yanlış suçlama! Şüpheli masumiyetini savundu.", "Wrong accusation! The suspect held their ground.") },
                { "btn_play_again", ("YENİDEN DENE", "PLAY AGAIN") },

                // ---- Added (Claude): new screens and labels of the existing UI ----
                // The Turkish case text is in Resources/Localization/tr/*.json (SuspectText); in TR mode the AI is asked to reply in Turkish with a language rule.
                { "menu_tagline", ("Beş dakika. Tek bir yalan. Avukat gelmeden bul.", "Five minutes. One lie. Find it before the lawyer does.") },
                { "menu_start", ("BAŞLA", "START") },
                { "menu_howto", ("NASIL OYNANIR", "HOW TO PLAY") },
                { "menu_credits", ("YAPIMCILAR", "CREDITS") },
                { "menu_quit", ("ÇIKIŞ", "QUIT") },
                { "menu_back", ("GERİ", "BACK") },
                { "menu_main", ("ANA MENÜ", "MAIN MENU") },
                { "menu_resume", ("DEVAM ET", "RESUME") },
                { "menu_pause", ("DURAKLAT", "PAUSE") },
                { "menu_paused", ("DURAKLATILDI", "PAUSED") },
                { "menu_pause_note", ("Sayaç durdu. Esc ile devam edebilirsin.", "The clock is stopped. Press Esc to resume.") },
                { "menu_new_case", ("YENİ DAVA", "NEW CASE") },
                { "menu_footer", ("Esc: duraklat   Enter: başla   M: ses aç/kapat", "Esc: pause   Enter: start   M: sound on/off") },

                { "howto_title", ("NASIL OYNANIR", "HOW TO PLAY") },
                { "howto_goal_h", ("AMAÇ", "YOUR JOB") },
                { "howto_goal", ("Avukat gelmeden önce beş dakikan var. Şüphelinin söylediklerinden biri yalan. Onu bul ve yüzüne vur.", "You have five minutes before the lawyer arrives. One thing the suspect says is a lie. Find it and call it out.") },
                { "howto_ask_h", ("SORU SORMAK", "ASKING QUESTIONS") },
                { "howto_ask", ("Sorunu yaz, Enter'a bas ya da SOR düğmesine tıkla. Çevrim dışıyken yazı kutusu yerine hazır sorulardan birini seç (1-9 tuşları).", "Type a question, then press Enter or click ASK. When offline, pick one of the prepared questions instead (keys 1-9).") },
                { "howto_file_h", ("DAVA DOSYASI", "CASE FILE") },
                { "howto_file", ("DAVA DOSYASI düğmesi şüphelinin dosyasını ve kanıtları gösterir. Dosya açıkken sayaç durmaz.", "The CASE FILE button shows the suspect's file and the evidence. The clock keeps running while it is open.") },
                { "howto_accuse_h", ("SUÇLAMAK", "ACCUSING") },
                { "howto_accuse", ("SUÇLA, üç soru cevaplanınca açılır. Emin olunca bas ve yalanı anlat. Yanlış suçlama sorguyu bitirir.", "ACCUSE unlocks after three answered questions. When you are sure, press it and state the lie. A wrong accusation ends the interview.") },
                { "howto_hint_h", ("ORTAK DEDEKTİF", "PARTNER DETECTIVE") },
                { "howto_hint", ("Ortağın soldaki panele kendiliğinden not düşer. İpuçlarını sen istemezsin, zamanı gelince gelir.", "Your partner drops notes into the left panel on their own. You cannot ask for hints; they arrive when they arrive.") },
                { "howto_clock_h", ("SAYAÇ", "THE CLOCK") },
                { "howto_clock", ("AVUKATIN GELİŞİ geriye sayar. Şüpheli cevap verirken sayaç durur. Son 30 saniyede kırmızıya döner.", "LAWYER ETA counts down. It stops while the suspect is answering and turns red in the last 30 seconds.") },
                { "howto_ai_h", ("ŞÜPHELİ", "THE SUSPECT") },
                { "howto_ai", ("Bağlantı varken şüpheliyi bir yapay zekâ oynar: kendi sözleriyle cevap verir, lafı dolandırabilir, blöf yapabilir. Bağlantı yokken önceden yazılmış cevaplar kullanılır.", "With a connection, an AI plays the suspect: it answers in its own words and may dodge or bluff. Without one, prewritten answers are used.") },
                { "howto_win_h", ("KAZANMAK VE KAYBETMEK", "WINNING AND LOSING") },
                { "howto_win", ("Yalanı doğru yakalarsan kazanırsın. Süre dolarsa ya da yanlış suçlarsan dava kaybedilir.", "Expose the lie to win. Running out of time or accusing the wrong thing loses the case.") },
                { "howto_keys_h", ("TUŞLAR", "KEYS") },
                { "howto_keys", ("Enter: gönder / başla\n1-9: hazır soru (çevrim dışı)\nEsc: pencereyi kapat, pencere yoksa duraklat\nM: sesi aç / kapat", "Enter: send / start\n1-9: prepared question (offline)\nEsc: close a window, or pause if none is open\nM: sound on / off") },

                { "credits_title", ("YAPIMCILAR", "CREDITS") },
                { "credits_team_h", ("EKİP", "TEAM") },
                { "credits_role_efe", ("Oyun ve Anlatı Tasarımı", "Game and Narrative Design") },
                { "credits_role_baha", ("Geliştirme ve Yapım", "Development and Production") },
                { "credits_role_eren", ("Sanat ve Arayüz", "Art and UI") },
                { "credits_role_rasit", ("Ses ve Kalite Testi", "Audio and QA") },
                { "credits_ui_h", ("ARAYÜZ TASARIMI VE GÖRSELLER", "UI DESIGN AND VISUALS") },
                { "credits_ui", ("Eren: sorgu odası arka planı, arayüz yerleşimi ve renkleri.", "Eren: interrogation room background, interface layout and colors.") },
                { "credits_sound_h", ("SES", "SOUND") },
                { "credits_sound", ("Raşit: yağmur ortamı, menü ve gerilim müziği, saat tiki, daktilo, ortak notu, uyarı, kazanma, kaybetme ve düğme tıkı sesleri.\nŞüphelinin cevabı, suçlama, sarsılma ve hata sesleri oyun koduyla üretilir.", "Raşit: rain ambience, menu and tension music, clock tick, typewriter, partner note, warning, win, lose and button click sounds.\nThe suspect reply, accusation, rattled and error sounds are generated by the game code.") },
                { "credits_ai_h",("KULLANILAN YAPAY ZEKÂ ARAÇLARI", "AI TOOLS USED") },
                { "credits_ai", ("Claude (Anthropic): oyun ve arayüz kodunun büyük kısmı; ayrıca hazır çevrim dışı sorular, cevaplar, ipuçları ve sonlar, bazı ek istem kuralları ve notlar ile vakanın Türkçe çevirisi. Hikâye, karakterler ve kanıtlar Efe'nindir.\nAntigravity: yerelleştirme kodu ve arayüz taslağı.", "Claude (Anthropic): most of the game and interface code, plus the prepared offline questions, answers, hints and endings, some extra prompt rules and notes, and the Turkish translation of the case. The story, characters and evidence are Efe's.\nAntigravity: localization code and interface draft.") },
                { "credits_ai_game", ("Bağlantı varken bir yapay zekâ modeli oyun sırasında şüpheliyi, ortak dedektifi ve hakemi oynar; bağlantı yokken önceden yazılmış cevaplar kullanılır.", "When a connection is available, an AI model plays the suspect, the partner detective and the judge; without one, prewritten answers are used.") },
                { "credits_model", ("Model: {0}", "Model: {0}") },
                { "credits_model_none", ("Model: bağlı değil", "Model: not connected") },
                { "credits_ai_img", ("Üç şüpheli fotoğrafı yapay zekâyla üretilmiş görsellerdir.", "The three suspect mugshots are AI-generated images.") },
                { "ui_prepared_note", ("HAZIR NOT", "PREPARED NOTE") },
                { "credits_assets_h", ("ÜÇÜNCÜ TARAF VARLIKLAR VE LİSANSLAR", "THIRD-PARTY ASSETS AND LICENCES") },
                { "credits_assets", ("Unity 6 oyun motoru ve TextMeshPro: Unity Technologies.\nLiberation Sans yazı tipi (TextMeshPro ile gelir): SIL Open Font License 1.1.", "Unity 6 game engine and TextMeshPro: Unity Technologies.\nLiberation Sans font (bundled with TextMeshPro): SIL Open Font License 1.1.") },
                { "credits_footer", ("Ders bitirme projesi. Unity ile yapıldı.", "Course final project. Built with Unity.") },

                // Case file, interrogation screen and windows
                { "ui_rules", ("Avukat gelmeden önce 5 dakikan var. Tek yalanı bul ve yüzüne vur. Yanlış suçlama sorguyu bitirir.", "You have 5 minutes before the lawyer arrives. Find the one lie and call it out. A wrong accusation ends the interview.") },
                { "ui_no_api", ("Merkezle bağlantı yok: bu sorgu hazır sorularla oynanacak.", "No line to headquarters: this interrogation will be played with prepared questions.") },
                { "ui_no_api_no_q", ("Bağlantı yok ve bu şüpheli için hazır soru yok. Oynamak için API anahtarı ekle.", "No connection and no prepared questions for this suspect. Add an API key to play.") },
                { "ui_partner_waiting", ("Ortağın duvara yaslanmış, şüpheliyi izliyor. Sorgu ilerledikçe notlar gelecek.", "Your partner leans against the wall, watching the suspect. Notes will come in as the interview goes on.") },
                { "ui_no_choices", ("Soru kalmadı. Suçlamanı yap.", "No more questions. Make your accusation.") },
                { "ui_accuse_prompt", ("Yalanı anlat: şüpheli ne dedi ve onu ne çürütüyor?", "State the lie: what did the suspect claim, and what proves it false?") },
                { "ui_accuse_options_prompt", ("Şüphelinin hikâyesini çürüten kanıtı seç.", "Pick the evidence that breaks the suspect's story.") },
                { "ui_accuse_warning", ("İyi düşün. Yanlış suçlama sorguyu bitirir.", "Think it through. A wrong accusation ends the interview.") },
                { "ui_weighing", ("Komiser suçlamanı tartıyor", "The captain is weighing your accusation") },
                { "ui_wait_suspect", ("Şüphelinin cevabını bitirmesini bekle.", "Wait for the suspect to finish answering.") },
                { "ui_clock_running", ("Sayaç işlemeye devam ediyor.", "The clock is still running.") },
                { "ui_interview_start", ("Şüpheli yerine oturdu. Avukat yolda.", "The suspect is seated. The lawyer is on the way.") },
                { "ui_case_file", ("DAVA DOSYASI", "CASE FILE") },
                { "ui_evidence", ("Kanıtlar", "Evidence") },
                { "ui_begin", ("Sorguyu başlat", "Begin interrogation") },
                { "ui_close", ("Kapat", "Close") },
                { "ui_room", ("Sorgu odası", "Interrogation room") },
                { "ui_offline_badge", ("ÇEVRİM DIŞI — HAZIR SORULU SORGU", "OFFLINE — SCRIPTED INTERROGATION") },
                { "ui_notes_wall", ("Duvardan notlar", "Notes from the wall") },
                { "ui_partner", ("Ortak", "Partner") },
                { "ui_demeanor", ("Tavır", "Demeanor") },
                { "ui_calm", ("SAKİN", "CALM") },
                { "ui_tense", ("GERGİN", "TENSE") },
                { "ui_rattled", ("SARSILDI", "RATTLED") },
                { "ui_prepared", ("Hazır sorular  (1-9 tuşları)", "Prepared questions  (keys 1-9)") },
                { "ui_question_ph", ("Şüpheliye bir soru sor...", "Ask the suspect a question...") },
                { "ui_accuse_ph", ("Şüpheli ... dedi ama kanıt ... gösteriyor...", "The suspect said... but the evidence shows...") },
                { "ui_accusation", ("Suçlama", "Accusation") },
                { "ui_cancel", ("Vazgeç", "Cancel") },
                { "ui_confirm_accusation", ("Suçlamayı onayla", "Confirm accusation") },
                { "ui_confirm", ("Onayla", "Confirm") },
                { "ui_unknown_suspect", ("Bilinmeyen şüpheli", "Unknown suspect") },
                { "ui_empty_file", ("Dosya boş.", "The file is empty.") },
                { "ui_not_on_file", ("Dosyada yok.", "Not on file.") },
                { "ui_time_left", ("KALAN SÜRE", "TIME LEFT") },
                { "ui_the_lie", ("Yalan:", "The lie:") },
                { "ui_your_call", ("Senin suçlaman:", "Your call:") },
                { "ui_result_exposed", ("YALAN ORTAYA ÇIKTI", "LIE EXPOSED") },
                { "ui_result_closed", ("DAVA KAPANDI", "CASE CLOSED") },
                { "ui_result_wrong", ("YANLIŞ KARAR", "WRONG CALL") },
                { "ui_result_lawyer", ("AVUKAT GELDİ", "THE LAWYER ARRIVED") },
                { "ui_result_sub_win", ("Yalanı yakaladın ve kanıtladın.", "You caught the lie and made it stick.") },
                { "ui_result_sub_wrong", ("Yanlış şeyi suçladın. Şüpheli gülümsüyor, sorgu bitti.", "You called out the wrong thing. The suspect smiles, and the interview is over.") },
                { "ui_result_sub_lawyer", ("Kapı açılıyor ve avukat içeri giriyor. Süre doldu, yalan şüpheliyle birlikte çıkıp gidiyor.", "The door opens and the lawyer walks in. Time's up, and the lie walks out with the suspect.") },
                { "ui_the_suspect", ("Şüpheli", "The suspect") },
                { "ui_you", ("Sen", "You") },
                { "ui_your_accusation", ("Suçlaman", "Your accusation") },
                { "ui_lawyer_eta", ("AVUKATIN GELİŞİ", "LAWYER ETA") },

                // System notices and error warnings GameManager shows to the player (gm_* keys).
                // The English texts are the same as before; Turkish appears only when the UI language is TR.
                { "gm_offline_notice", ("Merkezle bağlantı koptu. Hazır sorularla devam etmen gerekecek.", "The line to headquarters has gone dead. You'll have to work from your prepared questions.") },
                { "gm_unanswered_notice", ("Son sorun cevapsız kaldı. Aşağıdaki hazır sorularla devam et.", "Your last question went unanswered. Carry on with the prepared questions below.") },
                { "gm_judge_offline", ("Komisere ulaşılamıyor. Kanıt kartlarından birini seç.", "The judge can't be reached. Choose one of the evidence cards.") },
                { "gm_judge_retry", ("Komiser şu an karar veremiyor. Tekrar dene.", "The judge can't rule right now. Try again.") },
                { "gm_no_suspect_begin", ("Dosyada şüpheli yok. Sorgu başlayamaz.", "No suspect on file. The interrogation can't begin.") },
                { "gm_no_suspect_assign", ("Dosyada şüpheli yok. PromptManager'a bir SuspectProfile ata.", "No suspect on file. Assign a SuspectProfile to the PromptManager.") },
                { "gm_line_dead_question", ("Hat kesik. Hazır sorularından birini seç.", "The line is dead. Pick one of your prepared questions.") },
                { "gm_line_dead_evidence", ("Hat kesik. Kanıt kartlarından birini seç.", "The line is dead. Choose one of the evidence cards.") },
                { "gm_no_key", ("Şüpheliyle bağlantı yok: API anahtarı eksik. openai_config.json dosyasını proje klasörüne koy ya da OPENAI_API_KEY ortam değişkenini ayarla.", "No connection to the suspect: the API key is missing. Put openai_config.json in the project folder or set the OPENAI_API_KEY environment variable.") },
                { "gm_suspect_silent", ("Şüpheli cevap vermedi. Tekrar sormayı dene.", "The suspect didn't answer. Try asking again.") }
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

            int saved = PlayerPrefs.GetInt(PrefKey, (int)GameLanguage.English);
            currentLanguage = Enum.IsDefined(typeof(GameLanguage), saved)
                ? (GameLanguage)saved
                : GameLanguage.English;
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

        // Translates a fixed message (e.g. an error) previously shown in another language into the active language.
        // Text not in the table (e.g. an error from the server) is returned as is.
        public static string Retranslate(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            EnsureInitialized();

            foreach (KeyValuePair<string, (string tr, string en)> pair in Table)
            {
                if (pair.Value.tr == text || pair.Value.en == text)
                {
                    return currentLanguage == GameLanguage.Turkish ? pair.Value.tr : pair.Value.en;
                }
            }

            return text;
        }
    }
}
