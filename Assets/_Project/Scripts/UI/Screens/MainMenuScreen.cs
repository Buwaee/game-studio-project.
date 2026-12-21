// Written with AI assistance (Claude); to be reviewed by Baha.
// Main menu: game name, photos of the three suspects, START / HOW TO PLAY / CREDITS / QUIT and the TR/EN button.
// Image: Art/Portraits/mugshot_clara|marcus|evelyn.png (via UIArtLibrary); otherwise Eren's portrait_suspect_01..03.png silhouettes.
// Sizes: UITheme. No game logic.

using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameStudio
{
    internal sealed class MainMenuScreen
    {
        public readonly GameObject Root;

        public MainMenuScreen(Transform parent, LocBinder loc, Action onStart, Action onHowTo, Action onCredits, Action onQuit)
        {
            RectTransform screen = UIKit.CreateScreen("MainMenuScreen", parent);
            Root = screen.gameObject;

            TextMeshProUGUI title = NoirUI.CreateHeading("Title", screen, "TRUTH OR LIES NOIR", 92f, NoirArt.Amber, 18f, TextAlignmentOptions.Top);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.PlaceTopCenter(title.rectTransform, 0f, 60f, 1700f, 120f);

            Image rule = NoirUI.CreateImage("TitleRule", screen, NoirArt.AmberFrame);
            UIKit.PlaceTopCenter(rule.rectTransform, 0f, 188f, 560f, 2f);

            TextMeshProUGUI tagline = NoirUI.CreateText("Tagline", screen, "", 30f, NoirArt.TextDim, TextAlignmentOptions.Top, FontStyles.Italic);
            loc.Bind(tagline, "menu_tagline");
            UIKit.PlaceTopCenter(tagline.rectTransform, 0f, 262f, 1500f, 44f); // below the lamp bulb (y~215-245)

            // Photos of the three suspects (Clara, Marcus, Evelyn): side by side, thin gold frame, vertical (4:5) cards.
            // If there is no photo, Eren's silhouette is shown, and if that is missing too, the code-drawn silhouette (fallback chain).
            float cardW = UITheme.MenuMugshotWidth;
            float cardH = UITheme.MenuMugshotHeight;
            float step = cardW + UITheme.MenuSilhouetteGap;
            for (int i = 0; i < 3; i++)
            {
                Sprite photo = UIArt.MenuMugshot(i);
                Sprite art = photo != null ? photo : UIArt.MenuSilhouette(i);
                RectTransform card = NoirUI.CreateRect("Suspect" + (i + 1), screen);
                UIKit.PlaceTopCenter(card, (i - 1) * step, 322f, cardW, cardH);
                Image backing = NoirUI.CreateImage("Backing", card, NoirArt.Ink);
                NoirUI.Stretch(backing.rectTransform);
                Image pic;
                if (photo != null)
                {
                    // The photo is not overflowed or cropped: it fits inside the card keeping its ratio (4 units inner padding).
                    RectTransform holder = NoirUI.CreateRect("PictureMask", card);
                    NoirUI.Stretch(holder, 4f, 4f, 4f, 4f);
                    pic = NoirUI.CreateImage("Picture", holder, Color.white, photo);
                    NoirUI.Stretch(pic.rectTransform);
                    pic.preserveAspect = true;
                }
                else
                {
                    pic = UIKit.CreatePicture(card, "Picture", art != null ? art : NoirArt.Silhouette, 4f);
                    pic.preserveAspect = art != null;
                }
                Image frame = NoirUI.CreateImage("Frame", card, NoirArt.AmberFrame, NoirArt.Frame, true);
                frame.pixelsPerUnitMultiplier = 0.5f;
                NoirUI.Stretch(frame.rectTransform);
            }

            // Buttons
            float y = 322f + cardH + 36f;
            float w = UITheme.MenuButtonWidth;
            float h = UITheme.MenuButtonHeight;
            float stepY = h + UITheme.MenuButtonGap;
            TextMeshProUGUI label;
            Button start = UIKit.CreateButton(screen, loc, "StartButton", "menu_start", 34f, NoirButtonStyle.Primary, onStart, out label);
            UIKit.PlaceTopCenter(start.GetComponent<RectTransform>(), 0f, y, w, h);
            Button howTo = UIKit.CreateButton(screen, loc, "HowToButton", "menu_howto", 28f, NoirButtonStyle.Secondary, onHowTo, out label);
            UIKit.PlaceTopCenter(howTo.GetComponent<RectTransform>(), 0f, y + stepY, w, h);
            Button credits = UIKit.CreateButton(screen, loc, "CreditsButton", "menu_credits", 28f, NoirButtonStyle.Secondary, onCredits, out label);
            UIKit.PlaceTopCenter(credits.GetComponent<RectTransform>(), 0f, y + stepY * 2f, w, h);
            Button quit = UIKit.CreateButton(screen, loc, "QuitButton", "menu_quit", 28f, NoirButtonStyle.Secondary, onQuit, out label);
            UIKit.PlaceTopCenter(quit.GetComponent<RectTransform>(), 0f, y + stepY * 3f, w, h);

            UIKit.CreateLangButton(screen, loc, new Vector2(UITheme.EdgeMargin, UITheme.EdgeMargin));

            TextMeshProUGUI footer = NoirUI.CreateText("Footer", screen, "", 28f, NoirArt.Text, TextAlignmentOptions.Center); // readable on a projector: large and in Eren's normal text color
            loc.Bind(footer, "menu_footer");
            UIKit.BottomStrip(footer.rectTransform, 24f, 44f, 100f);
        }
    }
}
