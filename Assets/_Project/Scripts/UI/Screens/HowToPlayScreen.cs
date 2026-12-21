// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Nasıl oynanır: iki sütunlu kısa bölümler (amaç, soru, dava dosyası, suçlama, ipucu, sayaç, şüpheli,
// kazanma/kaybetme, tuşlar). Metinler LocalizationManager tablosunda (howto_*). Ölçüler: UITheme.

using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameStudio
{
    internal sealed class HowToPlayScreen
    {
        public readonly GameObject Root;

        private static readonly string[] LeftColumn = { "howto_goal", "howto_ask", "howto_file", "howto_accuse", "howto_hint" };
        private static readonly string[] RightColumn = { "howto_clock", "howto_ai", "howto_win", "howto_keys" };

        public HowToPlayScreen(Transform parent, LocBinder loc, Action onBack)
        {
            RectTransform screen = UIKit.CreateScreen("HowToPlayScreen", parent);
            Root = screen.gameObject;
            UIKit.CreateBlocker(screen, 0.55f);

            RectTransform panel = UIKit.CreateCenteredPanel(screen, "Panel", 1560f, 0.04f, 0.96f, NoirArt.PanelFill, NoirArt.AmberFrame);

            TextMeshProUGUI title = NoirUI.CreateHeading("Title", panel, "", 52f, NoirArt.Amber, 14f, TextAlignmentOptions.Top);
            loc.Bind(title, "howto_title");
            UIKit.TopStrip(title.rectTransform, 30f, 66f, 40f);
            Image rule = NoirUI.CreateImage("Rule", panel, NoirArt.AmberFrame);
            UIKit.TopStrip(rule.rectTransform, 106f, 2f, 160f);

            RectTransform content;
            ScrollRect scroll = NoirUI.CreateScroll("Body", panel, 0f, new RectOffset(0, 8, 0, 12), out content);
            NoirUI.Stretch((RectTransform)scroll.transform, 56f, 130f, 40f, 126f);

            RectTransform row = NoirUI.CreateRect("Columns", content);
            HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 56f;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = false;
            h.childAlignment = TextAnchor.UpperLeft;

            BuildColumn(row, loc, LeftColumn);
            BuildColumn(row, loc, RightColumn);

            TextMeshProUGUI label;
            Button back = UIKit.CreateButton(panel, loc, "BackButton", "menu_back", 28f, NoirButtonStyle.Primary, onBack, out label);
            NoirUI.Place(back.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 30f), new Vector2(360f, 72f));
        }

        private static void BuildColumn(RectTransform row, LocBinder loc, string[] keys)
        {
            RectTransform col = NoirUI.CreateRect("Column", row);
            VerticalLayoutGroup v = col.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 6f;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            v.childAlignment = TextAnchor.UpperLeft;
            NoirUI.AddLayout(col.gameObject, -1f, -1f, 1f);

            for (int i = 0; i < keys.Length; i++)
            {
                TextMeshProUGUI head = NoirUI.CreateHeading("Head", col, "", 24f, NoirArt.Amber, 8f);
                loc.Bind(head, keys[i] + "_h");
                if (i > 0) head.margin = new Vector4(0f, 16f, 0f, 0f);
                TextMeshProUGUI body = NoirUI.CreateText("Body", col, "", 25f, NoirArt.Text);
                body.lineSpacing = 4f;
                loc.Bind(body, keys[i]);
            }
        }
    }
}
