// Written with AI assistance (Claude); to be reviewed by Baha.
// If TextMeshPro's essential resources (TMP Settings, default font, shaders) are missing from the project,
// imports them once, silently, when the editor opens. UIManager cannot be set up without them.
// Source: "TMP Essential Resources.unitypackage" inside the com.unity.ugui package (nothing is downloaded from the internet).
// The imported "Assets/TextMesh Pro" folder must be committed to the repo for builds.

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
            // Do nothing in batch mode or when entering Play Mode.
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

            // Try only once per session (so a failure is not retried on every compile).
            if (SessionState.GetBool(SessionKey, false))
            {
                return;
            }
            SessionState.SetBool(SessionKey, true);

            // Like TMP's own tools: the Packages/ path is resolved to the package's real location with Path.GetFullPath.
            string fullPath = Path.GetFullPath(PackageFile);
            if (!File.Exists(fullPath))
            {
                Debug.LogError("[TmpEssentialsImporter] TMP Essential Resources package not found: " + fullPath +
                    ". Import it manually via Window > TextMeshPro > Import TMP Essential Resources.");
                return;
            }

            Debug.Log("[TmpEssentialsImporter] Importing TextMeshPro essential resources: " + fullPath);
            AssetDatabase.ImportPackage(fullPath, false);
        }
    }
}
