using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VNovelizer.Core.UI;
using Object = UnityEngine.Object;

namespace VNovelizer.Editor
{
    internal static class WhiteSystemLogPrefabBuilder
    {
        private const string DirectoryName = "Assets/Resources/VNovelizerRes/VNPrefabs/UI/VNGamePlay/";
        private const string Target = DirectoryName + "WhiteSystemLog.prefab";
        private const string WorkDirectory = ".codex-temp/white-system-log/";
        private const string Sample = "[情感日志 #001]\n16:43。检测到未知情感模块。来源：CUPID。\n建议：隔离。\n执行：未隔离。";

        [InitializeOnLoadMethod]
        private static void ScheduleBuild()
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
            string request = CheckedPath(WorkDirectory + "build.request");
            if (!File.Exists(request) || File.ReadAllText(request).Trim() != Target) return;
            string report = CheckedPath(WorkDirectory + "build-result.txt");
            if (File.Exists(report)) return;

            try
            {
                GameObject prefab = Build();
                File.WriteAllText(report, "Verified " + Target);
                RenderPreview(prefab);
                File.AppendAllText(report, "\nPreview: blank white, first line, two lines, and complete.");
            }
            catch (Exception exception)
            {
                File.AppendAllText(report, "\n" + exception);
                Debug.LogException(exception);
            }
        }

        private static GameObject Build()
        {
            if (File.Exists(CheckedPath(Target)) || File.Exists(CheckedPath(Target + ".meta")))
                throw new IOException("已有同名预制体或 .meta: " + Target);
            if (!AssetDatabase.IsValidFolder(DirectoryName.TrimEnd('/')))
                throw new DirectoryNotFoundException(DirectoryName);

            GameObject dialoguePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DirectoryName + "DialougeBox.prefab");
            TMP_FontAsset font = dialoguePrefab?.GetComponentInChildren<TMP_Text>(true)?.font;
            if (font == null) throw new InvalidOperationException("未找到现有对白字体。");

            var root = new GameObject("WhiteSystemLog", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(WhiteSystemLogOverlay));
            try
            {
                SetAnchors((RectTransform)root.transform, Vector2.zero, Vector2.one);
                Image background = root.GetComponent<Image>();
                background.color = Color.white;
                background.raycastTarget = false;
                background.maskable = false;

                var textObject = new GameObject("Caption", typeof(RectTransform), typeof(CanvasRenderer),
                    typeof(TextMeshProUGUI));
                textObject.transform.SetParent(root.transform, false);
                SetAnchors((RectTransform)textObject.transform, new Vector2(0.15f, 0.14f), new Vector2(0.85f, 0.86f));
                TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
                text.font = font;
                text.color = Color.black;
                text.alignment = TextAlignmentOptions.Left;
                text.fontSize = 46f;
                text.enableAutoSizing = true;
                text.fontSizeMin = 24f;
                text.fontSizeMax = 46f;
                text.lineSpacing = 16f;
                text.richText = false;
                text.raycastTarget = false;
                var overlay = new SerializedObject(root.GetComponent<WhiteSystemLogOverlay>());
                overlay.FindProperty("caption").objectReferenceValue = text;
                overlay.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, Target, out bool saved);
                if (!saved) throw new IOException("预制体写入失败: " + Target);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Target);
            if (prefab == null || !(prefab.transform is RectTransform rect) ||
                rect.anchorMin != Vector2.zero || rect.anchorMax != Vector2.one ||
                !prefab.TryGetComponent<CanvasRenderer>(out _) ||
                !prefab.TryGetComponent(out Image image) || image.color != Color.white || image.raycastTarget ||
                !prefab.TryGetComponent(out WhiteSystemLogOverlay effect))
                throw new InvalidOperationException("系统日志预制体根节点验证失败。");
            var caption = new SerializedObject(effect).FindProperty("caption").objectReferenceValue as TextMeshProUGUI;
            if (caption == null || caption.font != font || caption.color != Color.black || caption.raycastTarget ||
                !caption.TryGetComponent<CanvasRenderer>(out _))
                throw new InvalidOperationException("系统日志文字引用验证失败。");
            return prefab;
        }

        private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void RenderPreview(GameObject prefab)
        {
            const int width = 1280;
            const int height = 576;
            const int previewLayer = 31;
            Scene scene = EditorSceneManager.NewPreviewScene();
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = null;
            Texture2D pixels = null;
            try
            {
                target = new RenderTexture(width, height, 24);
                target.Create();
                var cameraObject = new GameObject("LogPreviewCamera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                Camera camera = cameraObject.GetComponent<Camera>();
                camera.scene = scene;
                camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
                camera.targetTexture = target;
                camera.orthographic = true;
                camera.orthographicSize = 432f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.magenta;
                camera.cullingMask = 1 << previewLayer;
                camera.transform.position = new Vector3(0, 0, -10);

                var canvasObject = new GameObject("LogPreviewCanvas", typeof(RectTransform), typeof(Canvas));
                SceneManager.MoveGameObjectToScene(canvasObject, scene);
                Canvas canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = camera;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(1920, 864);

                WhiteSystemLogOverlay effect = Object.Instantiate(prefab, canvasObject.transform, false)
                    .GetComponent<WhiteSystemLogOverlay>();
                foreach (Transform item in canvasObject.GetComponentsInChildren<Transform>(true))
                    item.gameObject.layer = previewLayer;
                TMP_Text text = effect.GetComponentInChildren<TMP_Text>();
                if (!effect.Prepare(Sample, text.font) || effect.LineCount != 4)
                    throw new InvalidOperationException("原文换行识别失败。");

                pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
                int darkPixels = 0;
                foreach (int shown in new[] { 0, 1, 2, 4 })
                {
                    effect.RevealLines(shown);
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    pixels.Apply();
                    Color32[] data = pixels.GetPixels32();
                    Color32 corner = data[width * 12 + 12];
                    if (corner.r != 255 || corner.g != 255 || corner.b != 255)
                        throw new InvalidOperationException("预览背景非纯白。");
                    int count = Array.FindAll(data, p => p.r < 16 && p.g < 16 && p.b < 16).Length;
                    if (shown == 0 ? count != 0 : count <= darkPixels)
                        throw new InvalidOperationException("系统日志行未按顺序显现。");
                    darkPixels = count;
                    File.WriteAllBytes(CheckedPath(WorkDirectory + "preview-" + shown + ".png"), pixels.EncodeToPNG());
                }
            }
            finally
            {
                RenderTexture.active = previous;
                EditorSceneManager.ClosePreviewScene(scene);
                if (pixels != null) Object.DestroyImmediate(pixels);
                if (target != null)
                {
                    target.Release();
                    Object.DestroyImmediate(target);
                }
            }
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
