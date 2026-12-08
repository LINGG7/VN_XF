using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using VNovelizer.Core.UI;

namespace VNovelizer.Editor
{
    internal static class RedFloatLightsPrefabBuilder
    {
        public const string Target = "Assets/Resources/VNovelizerRes/VNPrefabs/UI/VNGamePlay/RedFloatLights.prefab";
        private const string Request = ".codex-temp/red-float-lights/build.request";
        private const string Result = ".codex-temp/red-float-lights/build-result.txt";

        [InitializeOnLoadMethod]
        private static void CheckBuildRequestOnReload()
        {
            EditorApplication.delayCall += CheckBuildRequest;
        }

        private static void CheckBuildRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += CheckBuildRequest;
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string request = CheckedPath(Request);
            if (!File.Exists(request) || File.ReadAllText(request).Trim() != Target) return;
            string result = CheckedPath(Result);
            if (File.Exists(result)) return;
            try
            {
                Build();
                File.WriteAllText(result, "Verified " + Target);
            }
            catch (Exception exception)
            {
                File.WriteAllText(result, exception.ToString());
                Debug.LogException(exception);
            }
        }

        [MenuItem("Tools/VNovelizer/Build Red Float Lights Prefab")]
        public static void Build()
        {
            string output = CheckedPath(Target);
            if (File.Exists(output) || File.Exists(CheckedPath(Target + ".meta")))
                throw new IOException("已有同名预制体或 .meta，取消创建: " + Target);
            if (!AssetDatabase.IsValidFolder(Path.GetDirectoryName(Target).Replace('\\', '/')))
                throw new DirectoryNotFoundException(Target);

            var root = new GameObject("RedFloatLights", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(RedFloatLights));
            try
            {
                var rect = (RectTransform)root.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                root.GetComponent<RedFloatLights>().raycastTarget = false;
                PrefabUtility.SaveAsPrefabAsset(root, Target, out bool saved);
                if (!saved) throw new IOException("预制体写入失败: " + Target);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Target);
            if (prefab == null || !(prefab.transform is RectTransform prefabRect) ||
                prefabRect.anchorMin != Vector2.zero || prefabRect.anchorMax != Vector2.one ||
                !prefab.TryGetComponent<CanvasRenderer>(out _) ||
                !prefab.TryGetComponent(out RedFloatLights lights) || lights.raycastTarget)
                throw new InvalidOperationException("预制体验证失败: " + Target);
        }

        private static string CheckedPath(string relativePath)
        {
            string project = Path.GetDirectoryName(Application.dataPath);
            string path = Path.GetFullPath(Path.Combine(project, relativePath));
            if (!path.StartsWith(project + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("路径不在当前项目内: " + path);
            for (string cursor = path; !string.IsNullOrEmpty(cursor); cursor = Path.GetDirectoryName(cursor))
            {
                if ((File.Exists(cursor) || Directory.Exists(cursor)) &&
                    (File.GetAttributes(cursor) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("路径经过链接: " + cursor);
            }
            return path;
        }
    }
}
