// Written with AI assistance (Claude); to be reviewed by Baha.
// Prepares the UI images:
//  1) PNGs under Art/Backgrounds and Art/Portraits are imported automatically as Sprites.
//  2) Resources/UIArtLibrary.asset is linked to Eren's background and three silhouettes (refreshes itself when an
//     image file is replaced under the same name or reimported).
//  3) Menu "Tools > Truth or Lies Noir > Assign suspect photos": writes the mugshot_*.png files into the "portrait"
//     field of the three SuspectProfile assets (single field; if cleared, the silhouette is shown).
// Command line: -executeMethod GameStudio.UIArtSync.RunBatch

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GameStudio
{
    public class UIArtSync : AssetPostprocessor
    {
        private const string LibraryFolder = "Assets/_Project/Resources";
        private const string LibraryPath = LibraryFolder + "/UIArtLibrary.asset";
        private const string SuspectFolder = "Assets/_Project/Data/Suspects";

        // (SuspectProfile asset name, mugshot file)
        private static readonly string[][] MugshotMap =
        {
            new[] { "Suspect_01_ClaraVane", "mugshot_clara.png" },
            new[] { "Suspect_02_MarcusThorne", "mugshot_marcus.png" },
            new[] { "Suspect_03_EvelynCross", "mugshot_evelyn.png" },
        };

        private static bool IsUiArt(string path)
        {
            return path.StartsWith("Assets/_Project/Art/Backgrounds/") || path.StartsWith("Assets/_Project/Art/Portraits/");
        }

        private void OnPreprocessTexture()
        {
            if (!IsUiArt(assetPath) || !assetPath.EndsWith(".png")) return;

            TextureImporter importer = (TextureImporter)assetImporter;
            bool mugshot = Path.GetFileName(assetPath).StartsWith("mugshot_");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = mugshot; // so the large photo looks smoother on the small card
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = mugshot ? 1024 : 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spritePixelsPerUnit = 100f;
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (string path in imported)
            {
                if (IsUiArt(path))
                {
                    EditorApplication.delayCall += SyncLibrary;
                    return;
                }
            }
        }

        [MenuItem("Tools/Truth or Lies Noir/Refresh UI image links")]
        public static void SyncLibrary()
        {
            Sprite background = AssetDatabase.LoadAssetAtPath<Sprite>(UITheme.BackgroundFile);
            List<Sprite> silhouettes = new List<Sprite>();
            foreach (string file in UITheme.MenuSilhouetteFiles)
            {
                Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(UITheme.MenuSilhouetteFolder + file);
                if (s != null) silhouettes.Add(s);
            }
            List<Sprite> mugshots = new List<Sprite>();
            foreach (string file in UITheme.MugshotFiles)
            {
                Sprite m = AssetDatabase.LoadAssetAtPath<Sprite>(UITheme.MugshotFolder + file);
                if (m != null) mugshots.Add(m);
            }
            if (background == null && silhouettes.Count == 0 && mugshots.Count == 0) return; // images not imported yet

            UIArtLibrary lib = AssetDatabase.LoadAssetAtPath<UIArtLibrary>(LibraryPath);
            if (lib == null)
            {
                if (!AssetDatabase.IsValidFolder(LibraryFolder))
                {
                    AssetDatabase.CreateFolder("Assets/_Project", "Resources");
                }
                lib = ScriptableObject.CreateInstance<UIArtLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }

            bool same = lib.background == background && lib.menuSilhouettes != null && lib.menuSilhouettes.Length == silhouettes.Count;
            for (int i = 0; same && i < silhouettes.Count; i++)
            {
                same = lib.menuSilhouettes[i] == silhouettes[i];
            }
            same = same && lib.menuMugshots != null && lib.menuMugshots.Length == mugshots.Count;
            for (int i = 0; same && i < mugshots.Count; i++)
            {
                same = lib.menuMugshots[i] == mugshots[i];
            }
            if (same) return;

            lib.background = background;
            lib.menuSilhouettes = silhouettes.ToArray();
            lib.menuMugshots = mugshots.ToArray();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Truth or Lies Noir/Assign suspect photos")]
        public static void AssignMugshots()
        {
            int done = 0;
            foreach (string[] pair in MugshotMap)
            {
                string assetPath = SuspectFolder + "/" + pair[0] + ".asset";
                SuspectProfile profile = AssetDatabase.LoadAssetAtPath<SuspectProfile>(assetPath);
                Sprite mugshot = AssetDatabase.LoadAssetAtPath<Sprite>(UITheme.MugshotFolder + pair[1]);
                if (profile == null || mugshot == null)
                {
                    Debug.LogWarning("[UIArtSync] Skipped: " + pair[0] + " (asset or " + pair[1] + " not found).");
                    continue;
                }

                SerializedObject so = new SerializedObject(profile);
                SerializedProperty prop = so.FindProperty("portrait");
                if (prop == null)
                {
                    Debug.LogWarning("[UIArtSync] SuspectProfile.portrait field not found.");
                    continue;
                }
                prop.objectReferenceValue = mugshot;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(profile);
                done++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[UIArtSync] Suspect photos assigned: " + done + " / " + MugshotMap.Length);
        }

        // From the command line: import images, link them, assign photos, quit.
        public static void RunBatch()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            SyncLibrary();
            AssignMugshots();
            AssetDatabase.SaveAssets();
            Debug.Log("[UIArtSync] Batch run finished.");
        }
    }
}
