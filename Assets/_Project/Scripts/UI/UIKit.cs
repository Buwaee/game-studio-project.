// Written with AI assistance (Claude); to be reviewed by Baha.
// Shared helpers of the screens: label-key binder (refreshes texts on TR/EN switch),
// screen/blocker/panel builders, language button and the "edge line hidden" picture box.
// No game logic; only appearance.

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameStudio
{
    // Each label is bound to a LocalizationManager key; Refresh updates all of them when the language changes.
    internal sealed class LocBinder
    {
        private readonly List<KeyValuePair<TMP_Text, string>> items = new List<KeyValuePair<TMP_Text, string>>();

        public T Bind<T>(T label, string key) where T : TMP_Text
        {
            if (label == null) return label;
            items.Add(new KeyValuePair<TMP_Text, string>(label, key));
            label.text = LocalizationManager.Get(key);
            return label;
        }

        // A label whose text comes from a function rather than a key (e.g. the model name line). Recomputed when the language changes.
        private readonly List<KeyValuePair<TMP_Text, Func<string>>> dynamicItems = new List<KeyValuePair<TMP_Text, Func<string>>>();

        public T BindDynamic<T>(T label, Func<string> compose) where T : TMP_Text
        {
            if (label == null) return label;
            dynamicItems.Add(new KeyValuePair<TMP_Text, Func<string>>(label, compose));
            label.text = compose();
            return label;
        }

        public void Refresh()
        {
            items.RemoveAll(x => x.Key == null); // remove destroyed labels (from the old round)
            for (int i = 0; i < items.Count; i++)
            {
                items[i].Key.text = LocalizationManager.Get(items[i].Value);
            }
            for (int i = 0; i < dynamicItems.Count; i++)
            {
                if (dynamicItems[i].Key != null)
                {
                    dynamicItems[i].Key.text = dynamicItems[i].Value();
                }
            }
        }
    }

    internal static class UIKit
    {
        public static RectTransform CreateScreen(string name, Transform parent)
        {
            RectTransform screen = NoirUI.CreateRect(name, parent);
            NoirUI.Stretch(screen);
            return screen;
        }

        public static Image CreateBlocker(Transform parent, float alpha)
        {
            Image blocker = NoirUI.CreateImage("Blocker", parent, new Color(0f, 0f, 0f, alpha), null, false, true);
            NoirUI.Stretch(blocker.rectTransform);
            return blocker;
        }

        // Panel centered horizontally, limited by height ratios vertically.
        public static RectTransform CreateCenteredPanel(Transform parent, string name, float width, float yMin, float yMax, Color fill, Color frame)
        {
            Image panel = NoirUI.CreatePanel(name, parent, fill, frame);
            RectTransform rt = panel.rectTransform;
            rt.anchorMin = new Vector2(0.5f, yMin);
            rt.anchorMax = new Vector2(0.5f, yMax);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(width, 0f);
            return rt;
        }

        // A horizontal strip at y units from the top, of the given height, with gaps on both sides.
        public static void TopStrip(RectTransform rt, float y, float height, float side)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(side, -(y + height));
            rt.offsetMax = new Vector2(-side, -y);
        }

        public static void BottomStrip(RectTransform rt, float y, float height, float side)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(side, y);
            rt.offsetMax = new Vector2(-side, y + height);
        }

        // Top-center anchored placement (menu columns).
        public static void PlaceTopCenter(RectTransform rt, float x, float y, float width, float height)
        {
            NoirUI.Place(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, -y), new Vector2(width, height));
        }

        // Wraps a button action with a click sound (only for plain menu and back buttons; question, hint and accusation sounds are separate).
        public static Action WithClick(Action action)
        {
            return () =>
            {
                AudioManager.PlayUiClick();
                if (action != null) action();
            };
        }

        // A button with a key-bound label that calls an action when clicked.
        public static Button CreateButton(Transform parent, LocBinder loc, string name, string key, float fontSize,
            NoirButtonStyle style, Action onClick, out TextMeshProUGUI label)
        {
            Button b = NoirUI.CreateButton(name, parent, "", fontSize, style, onClick == null ? (UnityEngine.Events.UnityAction)null : new UnityEngine.Events.UnityAction(onClick), out label);
            loc.Bind(label, key);
            return b;
        }

        // TR / EN button in the top right corner (label: "EN / TR" = currently English).
        public static Button CreateLangButton(Transform parent, LocBinder loc, Vector2 anchoredPosFromTopRight)
        {
            TextMeshProUGUI label;
            Button b = CreateButton(parent, loc, "LangButton", "lang_button", 22f, NoirButtonStyle.Secondary, WithClick(LocalizationManager.ToggleLanguage), out label);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            // The label is mixed case like "TR / en": the active language is uppercase. The automatic uppercasing of headings is turned off.
            label.textPreprocessor = null;
            NoirUI.Place(b.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-anchoredPosFromTopRight.x, -anchoredPosFromTopRight.y), new Vector2(UITheme.LangButtonWidth, UITheme.LangButtonHeight));
            return b;
        }

        // Picture box: a masked container with an image overflowing it on every side. The 1 pixel light line on the top and left
        // edges of Eren's PNGs thus stays outside the box; the file is not modified.
        public static Image CreatePicture(Transform parent, string name, Sprite sprite, float inset)
        {
            RectTransform holder = NoirUI.CreateRect(name + "Mask", parent);
            NoirUI.Stretch(holder, inset, inset, inset, inset);
            holder.gameObject.AddComponent<RectMask2D>();
            Image pic = NoirUI.CreateImage(name, holder, Color.white, sprite);
            float o = UITheme.PictureOverscan;
            NoirUI.Stretch(pic.rectTransform, -o, -o, -o, -o);
            return pic;
        }

        // The room picture behind every screen: Eren's background, otherwise the code-drawn fallback.
        public static void CreateBackground(Transform root)
        {
            Sprite art = UIArt.Background;
            Sprite sprite = art != null ? art : NoirArt.Background;

            Image fill = NoirUI.CreateImage("BackgroundFill", root, NoirArt.Ink);
            NoirUI.Stretch(fill.rectTransform);

            Image bg = NoirUI.CreateImage("Background", root, Color.white, sprite);
            AspectRatioFitter fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = sprite.rect.width / Mathf.Max(1f, sprite.rect.height);
            if (art != null)
            {
                bg.rectTransform.localScale = new Vector3(UITheme.BackgroundOverscan, UITheme.BackgroundOverscan, 1f);
            }
        }
    }
}
