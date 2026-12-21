// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Arayüzün TEK ayar yeri (renkler hariç: onlar NoirArt'ta): Eren'in UIManager'ından alınan davranış
// değerleri, resim dosya adları ve yeni ekranların (menü, nasıl oynanır, duraklatma, yapımcılar) ölçüleri.
// Eren bu ekranları değiştirecekse yalnız bu dosyaya ve ilgili ekran dosyasına bakması yeter.

using UnityEngine;

namespace GameStudio
{
    public static class UITheme
    {
        // ---- Eren'in UIManager'ındaki değerler ----
        public const float ShakeDuration = 0.25f;   // Eren: shakeDuration (cevap gelince ve yanlış suçlamada sarsıntı)
        public const float ShakeMagnitude = 8f;     // Eren: shakeMagnitude
        public const float UrgentSeconds = 30f;     // Eren: UrgentThresholdSeconds (son 30 sn)
        public static readonly Color TimerNormal = new Color(0.92f, 0.88f, 0.78f, 1f); // Eren: normalTimerColor
        public static readonly Color TimerUrgent = new Color(0.88f, 0.22f, 0.20f, 1f); // Eren: urgentTimerColor

        // ---- Resim dosyaları (Assets/_Project/Art altında; UIArtLibrary bunlara bağlanır) ----
        // Eren aynı adla yeni resim koyarsa ekran kendiliğinden değişir (Editor/UIArtSync bağı yeniler).
        public const string BackgroundFile = "Assets/_Project/Art/Backgrounds/bg_interrogation_room.png";
        public const string MenuSilhouetteFolder = "Assets/_Project/Art/Portraits/";
        public static readonly string[] MenuSilhouetteFiles =
        {
            "portrait_suspect_01.png", "portrait_suspect_02.png", "portrait_suspect_03.png"
        };
        // Şüpheli kartı fotoğrafları (SuspectProfile.portrait alanına atanır; boşsa siluet çıkar):
        public const string MugshotFolder = "Assets/_Project/Art/Portraits/";
        public static readonly string[] MugshotFiles = { "mugshot_clara.png", "mugshot_marcus.png", "mugshot_evelyn.png" };

        // Eren'in PNG'lerinin üst ve sol kenarında 1 piksellik açık çizgi var. Dosya değiştirilmez;
        // resim bu kadar büyütülüp ekran dışına taşınır, çizgi görünmez.
        public const float BackgroundOverscan = 1.012f;  // arka plan ölçeği (1920 px'te her kenardan ~11 px)
        public const float PictureOverscan = 4f;         // portre resmi her kenardan bu kadar birim taşar (maskelenir)

        // ---- Menü ekranları (1920x1080 referans birimleri) ----
        public const float MenuButtonWidth = 560f;
        public const float MenuButtonHeight = 78f;
        public const float MenuButtonGap = 18f;
        public const float MenuSilhouetteSize = 210f;
        public const float MenuSilhouetteGap = 44f;
        // Menüdeki üç şüpheli kartı artık fotoğraf (mugshot, 4:5 dikey). Oran korunur, yüz kırpılmaz.
        public const float MenuMugshotWidth = 200f;
        public const float MenuMugshotHeight = 250f;
        public const float DialogPanelWidth = 1240f;     // nasıl oynanır / yapımcılar paneli
        public const float PauseButtonWidth = 520f;
        public const float LangButtonWidth = 110f;
        public const float LangButtonHeight = 52f;
        public const float PauseHeaderButtonWidth = 190f;
        public const float EdgeMargin = 24f;
    }
}
