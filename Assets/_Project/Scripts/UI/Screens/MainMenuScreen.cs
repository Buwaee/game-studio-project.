// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Ana menü: oyun adı, üç şüphelinin fotoğrafı, START / HOW TO PLAY / CREDITS / QUIT ve TR/EN düğmesi.
// Resim: Art/Portraits/mugshot_clara|marcus|evelyn.png (UIArtLibrary üzerinden); yoksa Eren'in portrait_suspect_01..03.png siluetleri.
// Ölçüler: UITheme. Oyun mantığı yok.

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
            UIKit.PlaceTopCenter(tagline.rectTransform, 0f, 262f, 1500f, 44f); // lambanın ampulünün (y~215-245) altında

            // Üç şüphelinin fotoğrafı (Clara, Marcus, Evelyn): yan yana, ince altın çerçeveli, dikey (4:5) kart.
            // Fotoğraf yoksa Eren'in silueti, o da yoksa kodla çizilen siluet gösterilir (yedek zinciri).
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
                    // Fotoğraf taşırılmaz ve kırpılmaz: oran korunarak kartın içine sığar (4 birim iç boşluk).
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

            // Düğmeler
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

            TextMeshProUGUI footer = NoirUI.CreateText("Footer", screen, "", 28f, NoirArt.Text, TextAlignmentOptions.Center); // projeksiyonda okunsun: büyük ve Eren'in normal yazı rengi
            loc.Bind(footer, "menu_footer");
            UIKit.BottomStrip(footer.rectTransform, 24f, 44f, 100f);
        }
    }
}
