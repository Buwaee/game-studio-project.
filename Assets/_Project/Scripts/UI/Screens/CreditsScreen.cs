// Written with AI assistance (Claude); to be reviewed by Baha.
// Credits: team and roles, interface design (Eren), AI tools used, third-party assets
// and licenses. Only verified information is written; texts are in the LocalizationManager table (credits_*).
// Surname, e-mail and student number are NOT written on screen (the repository is public).

using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameStudio
{
    internal sealed class CreditsScreen
    {
        public readonly GameObject Root;
        private readonly TextMeshProUGUI modelLabel;
        private readonly Func<string> modelName;

        // Called when the credits open: the model name is read from the current configuration.
        public void RefreshModel()
        {
            if (modelLabel != null) modelLabel.text = ComposeModel();
        }

        private string ComposeModel()
        {
            string name = modelName != null ? modelName() : null;
            return string.IsNullOrEmpty(name)
                ? LocalizationManager.Get("credits_model_none")
                : string.Format(LocalizationManager.Get("credits_model"), name);
        }

        // modelName: gives the model name the game is currently using (null if there is no connection). Name only; the key and address are never passed.
        public CreditsScreen(Transform parent, LocBinder loc, Action onBack, Func<string> modelName)
        {
            RectTransform screen = UIKit.CreateScreen("CreditsScreen", parent);
            Root = screen.gameObject;
            UIKit.CreateBlocker(screen, 0.55f);

            RectTransform panel = UIKit.CreateCenteredPanel(screen, "Panel", UITheme.DialogPanelWidth, 0.04f, 0.96f, NoirArt.PanelFill, NoirArt.AmberFrame);

            TextMeshProUGUI title = NoirUI.CreateHeading("Title", panel, "", 52f, NoirArt.Amber, 14f, TextAlignmentOptions.Top);
            loc.Bind(title, "credits_title");
            UIKit.TopStrip(title.rectTransform, 30f, 66f, 40f);
            Image rule = NoirUI.CreateImage("Rule", panel, NoirArt.AmberFrame);
            UIKit.TopStrip(rule.rectTransform, 106f, 2f, 160f);

            RectTransform content;
            ScrollRect scroll = NoirUI.CreateScroll("Body", panel, 6f, new RectOffset(0, 8, 0, 12), out content);
            NoirUI.Stretch((RectTransform)scroll.transform, 70f, 130f, 50f, 126f);

            Heading(content, loc, "credits_team_h", false);
            TeamRow(content, loc, "Efe", "credits_role_efe");
            TeamRow(content, loc, "Baha", "credits_role_baha");
            TeamRow(content, loc, "Eren", "credits_role_eren");
            TeamRow(content, loc, "RAŞİT", "credits_role_rasit"); // written in uppercase so the correct "İ" shows in English mode too (automatic uppercasing turns "i" into "I")

            Heading(content, loc, "credits_ui_h", true);
            Body(content, loc, "credits_ui");
            Heading(content, loc, "credits_sound_h", true);
            Body(content, loc, "credits_sound");
            Heading(content, loc, "credits_ai_h", true);
            Body(content, loc, "credits_ai");
            Body(content, loc, "credits_ai_game");
            modelLabel = NoirUI.CreateText("Model", content, "", 25f, NoirArt.Text);
            modelLabel.lineSpacing = 4f;
            modelLabel.paragraphSpacing = 8f;
            this.modelName = modelName;
            loc.BindDynamic(modelLabel, ComposeModel);
            Body(content, loc, "credits_ai_img");
            Heading(content, loc, "credits_assets_h", true);
            Body(content, loc, "credits_assets");

            TextMeshProUGUI footer = NoirUI.CreateText("Footer", content, "", 22f, NoirArt.TextFaint, TextAlignmentOptions.Center, FontStyles.Italic);
            footer.margin = new Vector4(0f, 22f, 0f, 0f);
            loc.Bind(footer, "credits_footer");

            TextMeshProUGUI label;
            Button back = UIKit.CreateButton(panel, loc, "BackButton", "menu_back", 28f, NoirButtonStyle.Primary, onBack, out label);
            NoirUI.Place(back.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 30f), new Vector2(360f, 72f));
        }

        private static void Heading(RectTransform content, LocBinder loc, string key, bool gap)
        {
            TextMeshProUGUI head = NoirUI.CreateHeading("Head", content, "", 26f, NoirArt.Amber, 10f);
            if (gap) head.margin = new Vector4(0f, 22f, 0f, 0f);
            loc.Bind(head, key);
        }

        private static void Body(RectTransform content, LocBinder loc, string key)
        {
            TextMeshProUGUI body = NoirUI.CreateText("Body", content, "", 25f, NoirArt.Text);
            body.lineSpacing = 4f;
            body.paragraphSpacing = 8f;
            loc.Bind(body, key);
        }

        private static void TeamRow(RectTransform content, LocBinder loc, string person, string roleKey)
        {
            RectTransform row = NoirUI.CreateRect("TeamRow", content);
            HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 24f;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            h.childAlignment = TextAnchor.UpperLeft;

            TextMeshProUGUI name = NoirUI.CreateHeading("Name", row, person, 28f, NoirArt.AmberSoft, 6f);
            LayoutElement le = name.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 190f;
            le.preferredWidth = 190f;
            TextMeshProUGUI role = NoirUI.CreateText("Role", row, "", 28f, NoirArt.Text);
            loc.Bind(role, roleKey);
        }
    }
}
