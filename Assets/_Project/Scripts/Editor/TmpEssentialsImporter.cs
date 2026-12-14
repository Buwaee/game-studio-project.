// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// TextMeshPro'nun temel kaynakları (TMP Settings, varsayılan font, gölgelendiriciler) projede yoksa
// editör açılınca bir kez, sessizce içe aktarır. UIManager bu kaynaklar olmadan kurulamaz.
// Kaynak: com.unity.ugui paketinin içindeki "TMP Essential Resources.unitypackage" (internetten bir şey indirilmez).
// İçe aktarılan "Assets/TextMesh Pro" klasörü build için repoya commit'lenmelidir.

using System.IO;
using UnityEditor;
using UnityEngine;

namespace GameStudio.EditorTools
{
    [InitializeOnLoad]
    internal static class TmpEssentialsImporter
    {
        private const string TargetFolder = "Assets/TextMesh Pro";
        private const string PackageFile = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";
        private const string SessionKey = "GameStudio.TmpEssentialsImporter.Tried";

        static TmpEssentialsImporter()
        {
            // Toplu (batch) modda ve Play Mode'a geçerken dokunma.
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
            EditorApplication.delayCall += TryImport;
        }

        private static void TryImport()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            if (AssetDatabase.IsValidFolder(TargetFolder))
            {
                return;
            }

            // Oturumda yalnız bir kez dene (başarısız olursa her derlemede tekrar denemesin).
            if (SessionState.GetBool(SessionKey, false))
            {
                return;
            }
            SessionState.SetBool(SessionKey, true);

            // TMP'nin kendi araçları gibi: Packages/ yolu Path.GetFullPath ile paketin gerçek yerine çözülür.
            string fullPath = Path.GetFullPath(PackageFile);
            if (!File.Exists(fullPath))
            {
                Debug.LogError("[TmpEssentialsImporter] TMP Essential Resources paketi bulunamadı: " + fullPath +
                    ". Window > TextMeshPro > Import TMP Essential Resources ile elle içe aktarın.");
                return;
            }

            Debug.Log("[TmpEssentialsImporter] TextMeshPro temel kaynakları içe aktarılıyor: " + fullPath);
            AssetDatabase.ImportPackage(fullPath, false);
        }
    }
}
