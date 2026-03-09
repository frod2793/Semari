using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine.Rendering;

namespace DecalCollider.Editor
{
    [InitializeOnLoad]
    public class PipelineImporter
    {
        private const string PackageRootPath = "Assets/DecalCollider/Renderers";
        
        private const string TrackingFilePath = "Assets/DecalCollider/Renderers/.installed.txt";

        static PipelineImporter()
        {
            EditorApplication.update += OnUpdate;
        }

        private static void OnUpdate()
        {
            if (EditorApplication.isUpdating || EditorApplication.isCompiling)
                return;

            EditorApplication.update -= OnUpdate;
            CheckAndImportPipelinePackage();
        }

        private static void CheckAndImportPipelinePackage()
        {
            if (File.Exists(TrackingFilePath))
            {
                return;
            }

            string packageToImport = "";

            if (GraphicsSettings.currentRenderPipeline == null)
            {
                packageToImport = "Built-In.unitypackage";
            }
            else if (GraphicsSettings.currentRenderPipeline.GetType().ToString().Contains("Universal"))
            {
                packageToImport = "URP.unitypackage";
            }
            else if (GraphicsSettings.currentRenderPipeline.GetType().ToString().Contains("HighDefinition"))
            {
                packageToImport = "HDRP.unitypackage";
            }

            if (string.IsNullOrEmpty(packageToImport)) return;
            string fullPath = Path.Combine(PackageRootPath, packageToImport);

            if (!File.Exists(fullPath)) return;
            AssetDatabase.ImportPackage(fullPath, false);
                    
            CreateTrackingFile();
        }

        private static void CreateTrackingFile()
        {
            string directory = Path.GetDirectoryName(TrackingFilePath);
            if (!Directory.Exists(directory))
            {
                if (directory != null) Directory.CreateDirectory(directory);
            }

            File.WriteAllText(TrackingFilePath, "Installed on: " + System.DateTime.Now.ToString(CultureInfo.InvariantCulture));
            AssetDatabase.ImportAsset(TrackingFilePath);
            AssetDatabase.Refresh();
        }
    }
}