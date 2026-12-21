// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Eren'in resimlerine (arka plan, üç siluet) oyunun çalışma anında erişmesi için küçük bir bağ listesi.
// Dosya Resources/UIArtLibrary.asset olarak durur; Editor/UIArtSync resim dosyaları değişince onu günceller.
// Boş kalan alan, kodla çizilen yedek görselin (NoirArt) kullanılacağı anlamına gelir.

using UnityEngine;

namespace GameStudio
{
    public class UIArtLibrary : ScriptableObject
    {
        public Sprite background;
        public Sprite[] menuSilhouettes = new Sprite[0];   // Eren'in silüetleri (dosyalar durur; menü artık fotoğrafları gösterir)
        public Sprite[] menuMugshots = new Sprite[0];      // menüdeki üç şüpheli fotoğrafı (Clara, Marcus, Evelyn)
    }

    // Çalışma anında erişim: yoksa null döner, çağıran yedeğe geçer.
    internal static class UIArt
    {
        private static UIArtLibrary library;
        private static bool tried;

        private static UIArtLibrary Library
        {
            get
            {
                if (library == null && !tried)
                {
                    tried = true;
                    library = Resources.Load<UIArtLibrary>("UIArtLibrary");
                }
                return library;
            }
        }

        public static void Reset()
        {
            library = null;
            tried = false;
        }

        public static Sprite Background
        {
            get { UIArtLibrary l = Library; return l != null ? l.background : null; }
        }

        public static int MenuSilhouetteCount
        {
            get { UIArtLibrary l = Library; return l != null && l.menuSilhouettes != null ? l.menuSilhouettes.Length : 0; }
        }

        public static Sprite MenuSilhouette(int index)
        {
            UIArtLibrary l = Library;
            if (l == null || l.menuSilhouettes == null || index < 0 || index >= l.menuSilhouettes.Length) return null;
            return l.menuSilhouettes[index];
        }

        public static Sprite MenuMugshot(int index)
        {
            UIArtLibrary l = Library;
            if (l == null || l.menuMugshots == null || index < 0 || index >= l.menuMugshots.Length) return null;
            return l.menuMugshots[index];
        }
    }
}
