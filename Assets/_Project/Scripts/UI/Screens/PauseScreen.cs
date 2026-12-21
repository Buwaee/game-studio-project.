// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Duraklatma penceresi: RESUME, HOW TO PLAY, MAIN MENU, QUIT. Sayaç ve ses davranışı GameManager.SetPaused'da;
// burası yalnız görünüm ve düğmeler. Ölçüler: UITheme.

using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameStudio
{
    internal sealed class PauseScreen
    {
        public readonly GameObject Root;

        public PauseScreen(Transform parent, LocBinder loc, Action onResume, Action onHowTo, Action onMainMenu, Action onQuit)
        {
            RectTransform screen = UIKit.CreateScreen("PauseScreen", parent);
            Root = screen.gameObject;
            UIKit.CreateBlocker(screen, 0.8f);

            float w = UITheme.PauseButtonWidth;
            float h = 72f;
            float gap = 16f;
            float panelHeight = 190f + 4f * h + 3f * gap + 44f;
            Image panelImage = NoirUI.CreatePanel("Panel", screen, NoirArt.PanelFillSolid, NoirArt.AmberFrame);
            RectTransform panel = panelImage.rectTransform;
            NoirUI.Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(w + 140f, panelHeight));

            TextMeshProUGUI title = NoirUI.CreateHeading("Title", panel, "", 56f, NoirArt.Amber, 14f, TextAlignmentOptions.Top);
            loc.Bind(title, "menu_paused");
            UIKit.TopStrip(title.rectTransform, 34f, 70f, 30f);
            TextMeshProUGUI note = NoirUI.CreateText("Note", panel, "", 22f, NoirArt.TextDim, TextAlignmentOptions.Top, FontStyles.Italic);
            loc.Bind(note, "menu_pause_note");
            UIKit.TopStrip(note.rectTransform, 112f, 56f, 40f);

            float y = 190f;
            TextMeshProUGUI label;
            Button resume = UIKit.CreateButton(panel, loc, "ResumeButton", "menu_resume", 30f, NoirButtonStyle.Primary, onResume, out label);
            UIKit.PlaceTopCenter(resume.GetComponent<RectTransform>(), 0f, y, w, h);
            Button howTo = UIKit.CreateButton(panel, loc, "HowToButton", "menu_howto", 26f, NoirButtonStyle.Secondary, onHowTo, out label);
            UIKit.PlaceTopCenter(howTo.GetComponent<RectTransform>(), 0f, y + (h + gap), w, h);
            Button main = UIKit.CreateButton(panel, loc, "MainMenuButton", "menu_main", 26f, NoirButtonStyle.Secondary, onMainMenu, out label);
            UIKit.PlaceTopCenter(main.GetComponent<RectTransform>(), 0f, y + (h + gap) * 2f, w, h);
            Button quit = UIKit.CreateButton(panel, loc, "QuitButton", "menu_quit", 26f, NoirButtonStyle.Secondary, onQuit, out label);
            UIKit.PlaceTopCenter(quit.GetComponent<RectTransform>(), 0f, y + (h + gap) * 3f, w, h);

            UIKit.CreateLangButton(screen, loc, new Vector2(UITheme.EdgeMargin, UITheme.EdgeMargin));
        }
    }
}
