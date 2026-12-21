// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Arayüz resimlerini hazırlar:
//  1) Art/Backgrounds ve Art/Portraits altındaki PNG'ler otomatik Sprite olarak içe aktarılır.
//  2) Resources/UIArtLibrary.asset, Eren'in arka planına ve üç silüetine bağlanır (resim dosyası aynı adla
//     değiştirilince ya da yeniden içe aktarılınca kendiliğinden yenilenir).
//  3) Menü "Tools > Truth or Lies Noir > Şüpheli fotoğraflarını ata": mugshot_*.png dosyalarını üç
//     SuspectProfile varlığının "portrait" alanına yazar (tek alan; boşaltılırsa siluet çıkar).
// Komut satırı: -executeMethod GameStudio.UIArtSync.RunBatch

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

        // (SuspectProfile varlık adı, mugshot dosyası)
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
            importer.mipmapEnabled = mugshot; // büyük fotoğraf küçük kartta daha yumuşak görünsün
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

        [MenuItem("Tools/Truth or Lies Noir/Arayüz resim bağını yenile")]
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
            if (background == null && silhouettes.Count == 0 && mugshots.Count == 0) return; // resimler henüz içe aktarılmadı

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

        [MenuItem("Tools/Truth or Lies Noir/Şüpheli fotoğraflarını ata")]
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
                    Debug.LogWarning("[UIArtSync] Atlandı: " + pair[0] + " (varlık ya da " + pair[1] + " bulunamadı).");
                    continue;
                }

                SerializedObject so = new SerializedObject(profile);
                SerializedProperty prop = so.FindProperty("portrait");
                if (prop == null)
                {
                    Debug.LogWarning("[UIArtSync] SuspectProfile.portrait alanı bulunamadı.");
                    continue;
                }
                prop.objectReferenceValue = mugshot;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(profile);
                done++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[UIArtSync] Şüpheli fotoğrafı atanan: " + done + " / " + MugshotMap.Length);
        }

        // Komut satırından: resimleri içe aktar, bağı kur, fotoğrafları ata, kapan.
        public static void RunBatch()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            SyncLibrary();
            AssignMugshots();
            AssetDatabase.SaveAssets();
            Debug.Log("[UIArtSync] Toplu işlem bitti.");
        }
    }
}
