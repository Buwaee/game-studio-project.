// Written with AI assistance (Claude); to be reviewed by Baha.
// Small uGUI + TextMeshPro factory used by UIManager: rect, image, text, button,
// scroll area and input box are built from code. No game logic here; only appearance.

using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameStudio
{
    internal enum NoirButtonStyle { Primary, Secondary, Danger, Choice }

    internal static class NoirUI
    {
        // All text is built with this font (UIManager assigns it from TMP_Settings on start).
        public static TMP_FontAsset Font;

        public static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI layer
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        // Fills the parent with margins (left, bottom, right, top).
        public static void Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        // Anchor + position + size in one line.
        public static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
        }

        public static Image CreateImage(string name, Transform parent, Color color, Sprite sprite = null, bool sliced = false, bool raycast = false)
        {
            RectTransform rt = CreateRect(name, parent);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        // Semi-transparent dark panel + thin amber frame. The frame is exempt from layout groups.
        public static Image CreatePanel(string name, Transform parent, Color fill, Color frameColor)
        {
            Image panel = CreateImage(name, parent, fill, NoirArt.Rounded, true, true);
            AddFrame(panel.transform, frameColor);
            return panel;
        }

        public static Image AddFrame(Transform parent, Color color)
        {
            Image frame = CreateImage("Frame", parent, color, NoirArt.Frame, true, false);
            Stretch(frame.rectTransform);
            frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return frame;
        }

        public static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft, FontStyles style = FontStyles.Normal, float spacing = 0f)
        {
            RectTransform rt = CreateRect(name, parent);
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (Font != null) t.font = Font;
            t.richText = false; // LLM and player text must not be read as tags
            t.text = text ?? "";
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.characterSpacing = spacing;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        // Uppercase, widely spaced heading (typewriter feel).
        public static TextMeshProUGUI CreateHeading(string name, Transform parent, string text, float size, Color color,
            float spacing, TextAlignmentOptions align = TextAlignmentOptions.TopLeft, bool bold = true)
        {
            FontStyles style = bold ? FontStyles.Bold : FontStyles.Normal;
            TextMeshProUGUI heading = CreateText(name, parent, "", size, color, align, style, spacing);
            heading.textPreprocessor = InvariantUpperCase.Instance; // text assigned to .text later is uppercased too
            heading.text = text ?? "";
            return heading;
        }

        // TMP's UpperCase style uses the operating system's language: on Turkish Windows "i" → "İ".
        // So headings are uppercased here, independently of the language.
        private sealed class InvariantUpperCase : ITextPreprocessor
        {
            public static readonly InvariantUpperCase Instance = new InvariantUpperCase();

            // English names containing "i" that may appear in headings. If a new suspect name has an "i", add it here
            // (Clara Vane, Marcus Thorne, Evelyn Cross and Vance have no "i", so there is no need).
            private static readonly string[] EnglishNames = { "Artie", "Miller", "Silver", "Orchid" };

            public string PreprocessText(string text)
            {
                if (text == null) return "";
                // In Turkish lowercase i → İ and ı → I (ŞÜPHELİ); in English i → I stays.
                if (SuspectText.IsTurkish)
                {
                    // English proper names keep the dotless I (ARTIE MILLER); they are uppercased first.
                    for (int n = 0; n < EnglishNames.Length; n++)
                    {
                        text = text.Replace(EnglishNames[n], EnglishNames[n].ToUpperInvariant());
                    }
                    text = text.Replace('i', 'İ');
                }
                return text.Replace('ı', 'I').ToUpperInvariant();
            }
        }

        // Headings that are uppercased are rebuilt when the language changes. TMP does not reprocess the text if the raw text
        // is the same (e.g. the partner's name); the old language's uppercase (ARTİE) would remain. Clearing and rewriting it runs the preprocessing again.
        public static void RefreshUpperCase(Transform root)
        {
            if (root == null) return;
            TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text t = texts[i];
                if (t == null || !(t.textPreprocessor is InvariantUpperCase)) continue;
                string raw = t.text;
                t.text = "";
                t.text = raw;
            }
        }

        public static Button CreateButton(string name, Transform parent, string label, float fontSize, NoirButtonStyle style,
            UnityAction onClick, out TextMeshProUGUI labelText)
        {
            Image bg = CreateImage(name, parent, Color.white, NoirArt.Rounded, true, true);
            Button button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.None; // arrow keys/Enter must not move focus between buttons
            button.navigation = nav;
            ApplyButtonColors(button, style, false);

            Color frameColor = style == NoirButtonStyle.Danger ? new Color(NoirArt.Danger.r, NoirArt.Danger.g, NoirArt.Danger.b, 0.8f)
                : style == NoirButtonStyle.Choice ? new Color(NoirArt.Amber.r, NoirArt.Amber.g, NoirArt.Amber.b, 0.3f)
                : NoirArt.AmberFrame;
            AddFrame(bg.transform, frameColor);

            bool choice = style == NoirButtonStyle.Choice;
            labelText = choice
                ? CreateText("Label", bg.transform, label, fontSize, NoirArt.Text, TextAlignmentOptions.MidlineLeft)
                : CreateHeading("Label", bg.transform, label, fontSize, style == NoirButtonStyle.Secondary ? NoirArt.TextDim : NoirArt.AmberSoft,
                    6f, TextAlignmentOptions.Center);
            if (style == NoirButtonStyle.Danger) labelText.color = NoirArt.DangerSoft;
            Stretch(labelText.rectTransform, choice ? 18f : 10f, 6f, choice ? 18f : 10f, 6f);

            if (onClick != null)
            {
                button.onClick.AddListener(onClick);
            }
            // The clicked button must not stay selected (Enter must not trigger it again, the color must not stick).
            button.onClick.AddListener(ClearSelection);
            return button;
        }

        public static void ApplyButtonColors(Button button, NoirButtonStyle style, bool selected)
        {
            Color normal;
            Color hover;
            switch (style)
            {
                case NoirButtonStyle.Danger:
                    normal = new Color(0.26f, 0.065f, 0.055f, 0.94f);
                    hover = new Color(0.44f, 0.10f, 0.085f, 0.96f);
                    break;
                case NoirButtonStyle.Secondary:
                    normal = new Color(0.075f, 0.070f, 0.075f, 0.92f);
                    hover = new Color(0.17f, 0.145f, 0.12f, 0.96f);
                    break;
                case NoirButtonStyle.Choice:
                    normal = selected ? new Color(0.33f, 0.24f, 0.13f, 0.96f) : new Color(0.075f, 0.072f, 0.082f, 0.92f);
                    hover = selected ? new Color(0.42f, 0.30f, 0.16f, 0.98f) : new Color(0.17f, 0.14f, 0.10f, 0.96f);
                    break;
                default:
                    normal = new Color(0.20f, 0.145f, 0.095f, 0.94f);
                    hover = new Color(0.34f, 0.25f, 0.15f, 0.97f);
                    break;
            }

            ColorBlock cb = button.colors;
            cb.normalColor = normal;
            cb.highlightedColor = hover;
            cb.selectedColor = normal;
            cb.pressedColor = new Color(hover.r * 1.25f, hover.g * 1.25f, hover.b * 1.25f, 1f);
            cb.disabledColor = new Color(normal.r * 0.6f, normal.g * 0.6f, normal.b * 0.6f, 0.55f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            button.colors = cb;
        }

        public static void ClearSelection()
        {
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        // Vertical scroll area: mask, content (VerticalLayoutGroup + ContentSizeFitter) and a thin scrollbar.
        public static ScrollRect CreateScroll(string name, Transform parent, float spacing, RectOffset padding, out RectTransform content)
        {
            RectTransform root = CreateRect(name, parent);
            ScrollRect scroll = root.gameObject.AddComponent<ScrollRect>();

            // Transparent but raycast-receiving backing so the mouse wheel works over the whole area.
            Image hit = root.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;

            RectTransform viewport = CreateRect("Viewport", root);
            Stretch(viewport, 0f, 0f, 14f, 0f);
            viewport.gameObject.AddComponent<RectMask2D>();

            content = CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            VerticalLayoutGroup vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.padding = padding ?? new RectOffset(0, 0, 0, 0);
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Thin vertical scrollbar (right edge).
            Image track = CreateImage("Scrollbar", root, new Color(1f, 1f, 1f, 0.05f), NoirArt.Rounded, true, true);
            RectTransform trackRt = track.rectTransform;
            trackRt.anchorMin = new Vector2(1f, 0f);
            trackRt.anchorMax = new Vector2(1f, 1f);
            trackRt.pivot = new Vector2(1f, 0.5f);
            trackRt.anchoredPosition = Vector2.zero;
            trackRt.sizeDelta = new Vector2(8f, 0f);
            RectTransform sliding = CreateRect("Sliding Area", trackRt);
            Stretch(sliding);
            Image handle = CreateImage("Handle", sliding, new Color(NoirArt.Amber.r, NoirArt.Amber.g, NoirArt.Amber.b, 0.45f), NoirArt.Rounded, true, true);
            Stretch(handle.rectTransform);
            Scrollbar bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            Navigation nav = bar.navigation;
            nav.mode = Navigation.Mode.None;
            bar.navigation = nav;

            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            scroll.inertia = true;
            scroll.decelerationRate = 0.12f;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return scroll;
        }

        // TMP input box. Components are built on an inactive object and activated once the references are assigned
        // (TMP_InputField needs textComponent in OnEnable).
        public static TMP_InputField CreateInputField(string name, Transform parent, string placeholderText, float fontSize, bool multiLine, int characterLimit)
        {
            RectTransform root = CreateRect(name, parent);
            root.gameObject.SetActive(false);

            Image bg = root.gameObject.AddComponent<Image>();
            bg.sprite = NoirArt.Rounded;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
            bg.raycastTarget = true;
            AddFrame(root, NoirArt.AmberFrame);

            RectTransform area = CreateRect("Text Area", root);
            Stretch(area, 18f, 10f, 18f, 10f);
            area.gameObject.AddComponent<RectMask2D>();

            TextAlignmentOptions align = multiLine ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft;
            TextMeshProUGUI placeholder = CreateText("Placeholder", area, placeholderText, fontSize, NoirArt.TextFaint, align, FontStyles.Italic);
            Stretch(placeholder.rectTransform);
            placeholder.textWrappingMode = multiLine ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            placeholder.overflowMode = multiLine ? TextOverflowModes.Overflow : TextOverflowModes.Truncate;

            TextMeshProUGUI text = CreateText("Text", area, "", fontSize, NoirArt.Text, align);
            Stretch(text.rectTransform);
            text.textWrappingMode = multiLine ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;

            TMP_InputField input = root.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            if (Font != null) input.fontAsset = Font;
            input.pointSize = fontSize;
            input.lineType = multiLine ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
            input.characterLimit = Math.Max(0, characterLimit);
            input.richText = false;
            input.restoreOriginalTextOnEscape = false;
            input.onFocusSelectAll = false;
            input.caretWidth = 2;
            input.caretBlinkRate = 0.9f;
            input.customCaretColor = true;
            input.caretColor = NoirArt.Amber;
            input.selectionColor = new Color(NoirArt.Amber.r, NoirArt.Amber.g, NoirArt.Amber.b, 0.35f);
            Navigation nav = input.navigation;
            nav.mode = Navigation.Mode.None;
            input.navigation = nav;

            ColorBlock cb = input.colors;
            cb.normalColor = new Color(0.035f, 0.035f, 0.045f, 0.96f);
            cb.highlightedColor = new Color(0.065f, 0.060f, 0.065f, 0.97f);
            cb.selectedColor = new Color(0.075f, 0.068f, 0.068f, 0.98f);
            cb.pressedColor = cb.selectedColor;
            cb.disabledColor = new Color(0.035f, 0.035f, 0.045f, 0.6f);
            cb.colorMultiplier = 1f;
            input.colors = cb;

            root.gameObject.SetActive(true);
            return input;
        }

        public static LayoutElement AddLayout(GameObject go, float minHeight = -1f, float preferredHeight = -1f, float flexibleWidth = -1f)
        {
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.minHeight = minHeight;
            le.preferredHeight = preferredHeight;
            le.flexibleWidth = flexibleWidth;
            return le;
        }

        public static void DestroyChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false); // so it does not enter the layout calculation in the same frame
                UnityEngine.Object.Destroy(child);
            }
        }
    }
}
