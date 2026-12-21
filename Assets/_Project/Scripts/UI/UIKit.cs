// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Ekranların ortak yardımcıları: etiket-anahtar bağlayıcı (TR/EN geçişinde yazıları yeniler),
// ekran/engelleyici/panel kurucuları, dil düğmesi ve "kenar çizgisi gizlenmiş" resim kutusu.
// Oyun mantığı yok; yalnız görünüm.

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameStudio
{
    // Her etiket bir LocalizationManager anahtarına bağlanır; dil değişince Refresh hepsini yeniler.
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

        // Metni anahtardan değil, bir işlevden gelen etiket (ör. model adı satırı). Dil değişince yeniden hesaplanır.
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
            items.RemoveAll(x => x.Key == null); // yok edilmiş (eski tur) etiketleri temizle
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

        // Yatayda ortalı, dikeyde yükseklik oranlarıyla sınırlı panel.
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

        // Üstten y biriminde, verilen yükseklikte, iki yandan boşluklu yatay şerit.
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

        // Üst-orta çapalı yerleşim (menü sütunları).
        public static void PlaceTopCenter(RectTransform rt, float x, float y, float width, float height)
        {
            NoirUI.Place(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, -y), new Vector2(width, height));
        }

        // Düğme eylemini tık sesiyle sarar (yalnız sade menü ve geri düğmeleri için; soru, ipucu ve suçlama sesleri ayrı).
        public static Action WithClick(Action action)
        {
            return () =>
            {
                AudioManager.PlayUiClick();
                if (action != null) action();
            };
        }

        // Etiketi anahtara bağlı, tıklanınca eylem çağıran düğme.
        public static Button CreateButton(Transform parent, LocBinder loc, string name, string key, float fontSize,
            NoirButtonStyle style, Action onClick, out TextMeshProUGUI label)
        {
            Button b = NoirUI.CreateButton(name, parent, "", fontSize, style, onClick == null ? (UnityEngine.Events.UnityAction)null : new UnityEngine.Events.UnityAction(onClick), out label);
            loc.Bind(label, key);
            return b;
        }

        // Sağ üst köşede TR / EN düğmesi (etiket: "EN / TR" = şu an İngilizce).
        public static Button CreateLangButton(Transform parent, LocBinder loc, Vector2 anchoredPosFromTopRight)
        {
            TextMeshProUGUI label;
            Button b = CreateButton(parent, loc, "LangButton", "lang_button", 22f, NoirButtonStyle.Secondary, WithClick(LocalizationManager.ToggleLanguage), out label);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            // Etiket "TR / en" gibi karışık harfli: aktif dil büyük. Başlıkların otomatik büyütmesi kapatılır.
            label.textPreprocessor = null;
            NoirUI.Place(b.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-anchoredPosFromTopRight.x, -anchoredPosFromTopRight.y), new Vector2(UITheme.LangButtonWidth, UITheme.LangButtonHeight));
            return b;
        }

        // Resim kutusu: maskeli bir kap ve içinde her kenardan taşan resim. Eren'in PNG'lerinin üst ve sol
        // kenarındaki 1 piksellik açık çizgi böylece kutunun dışında kalır; dosya değiştirilmez.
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

        // Her ekranın arkasındaki oda resmi: Eren'in arka planı, yoksa kodla çizilen yedek.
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
