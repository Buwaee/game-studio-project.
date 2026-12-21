// Written with AI assistance (Claude); to be reviewed by Baha.
// A small reference list so the game can access Eren's images (background, three silhouettes) at runtime.
// The file is kept as Resources/UIArtLibrary.asset; Editor/UIArtSync updates it when the image files change.
// A field left empty means the code-drawn fallback image (NoirArt) will be used.

using UnityEngine;

namespace GameStudio
{
    public class UIArtLibrary : ScriptableObject
    {
        public Sprite background;
        public Sprite[] menuSilhouettes = new Sprite[0];   // Eren's silhouettes (the files remain; the menu now shows the photos)
        public Sprite[] menuMugshots = new Sprite[0];      // the three suspect photos in the menu (Clara, Marcus, Evelyn)
    }

    // Runtime access: returns null if missing, the caller falls back.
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
