// Written with AI assistance (Claude); to be reviewed by Baha.
// The interface's SINGLE settings place (except colors: those are in NoirArt): behavior values taken from
// Eren's UIManager, image file names and the sizes of the new screens (menu, how to play, pause, credits).
// If Eren wants to change these screens, looking at this file and the relevant screen file is enough.

using UnityEngine;

namespace GameStudio
{
    public static class UITheme
    {
        // ---- Values in Eren's UIManager ----
        public const float ShakeDuration = 0.25f;   // Eren: shakeDuration (shake when an answer arrives and on a wrong accusation)
        public const float ShakeMagnitude = 8f;     // Eren: shakeMagnitude
        public const float UrgentSeconds = 30f;     // Eren: UrgentThresholdSeconds (last 30 s)
        public static readonly Color TimerNormal = new Color(0.92f, 0.88f, 0.78f, 1f); // Eren: normalTimerColor
        public static readonly Color TimerUrgent = new Color(0.88f, 0.22f, 0.20f, 1f); // Eren: urgentTimerColor

        // ---- Image files (under Assets/_Project/Art; UIArtLibrary links to them) ----
        // If Eren puts in a new image with the same name, the screen changes by itself (Editor/UIArtSync refreshes the link).
        public const string BackgroundFile = "Assets/_Project/Art/Backgrounds/bg_interrogation_room.png";
        public const string MenuSilhouetteFolder = "Assets/_Project/Art/Portraits/";
        public static readonly string[] MenuSilhouetteFiles =
        {
            "portrait_suspect_01.png", "portrait_suspect_02.png", "portrait_suspect_03.png"
        };
        // Suspect card photos (assigned to the SuspectProfile.portrait field; a silhouette appears if empty):
        public const string MugshotFolder = "Assets/_Project/Art/Portraits/";
        public static readonly string[] MugshotFiles = { "mugshot_clara.png", "mugshot_marcus.png", "mugshot_evelyn.png" };

        // Eren's PNGs have a 1 pixel light line on the top and left edges. The file is not modified;
        // the image is enlarged this much and pushed off screen, so the line is not visible.
        public const float BackgroundOverscan = 1.012f;  // background scale (~11 px from every side at 1920 px)
        public const float PictureOverscan = 4f;         // the portrait image overflows by this many units on every side (masked)

        // ---- Menu screens (1920x1080 reference units) ----
        public const float MenuButtonWidth = 560f;
        public const float MenuButtonHeight = 78f;
        public const float MenuButtonGap = 18f;
        public const float MenuSilhouetteSize = 210f;
        public const float MenuSilhouetteGap = 44f;
        // The three suspect cards in the menu are now photos (mugshot, 4:5 vertical). Ratio kept, face not cropped.
        public const float MenuMugshotWidth = 200f;
        public const float MenuMugshotHeight = 250f;
        public const float DialogPanelWidth = 1240f;     // how to play / credits panel
        public const float PauseButtonWidth = 520f;
        public const float LangButtonWidth = 110f;
        public const float LangButtonHeight = 52f;
        public const float PauseHeaderButtonWidth = 190f;
        public const float EdgeMargin = 24f;
    }
}
