using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VNovelizer.Core.UI;
using Object = UnityEngine.Object;

namespace VNovelizer.Editor
{
    internal static class BlinkFocusPrefabBuilder
    {
        public const string Target = "Assets/Resources/VNovelizerRes/VNPrefabs/UI/VNGamePlay/BlinkFocus.prefab";
        private const string ShaderPath = "Packages/com.fakecorps.vnovelizer/Runtime/Shaders/BlinkFocus.shader";
        private const string WorkDirectory = ".codex-temp/blink-focus/";
        private const string PreviewImage = "TmpBG/自白（上）/自白（上）_40.png";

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
            if (File.Exists(report))
            {
                RefreshPreview();
                return;
            }
            try
            {
                GameObject prefab = Build();
                File.WriteAllText(report, "Verified " + Target);
                RenderPreview(prefab);
                File.AppendAllText(report, "\nPreview: closed / first opening / second opening / clear");
            }
            catch (Exception exception)
            {
                File.AppendAllText(report, "\n" + exception);
                Debug.LogException(exception);
            }
        }

        private static void RefreshPreview()
        {
            string request = CheckedPath(WorkDirectory + "preview-refresh.request");
            string report = CheckedPath(WorkDirectory + "preview-refresh-result.txt");
            if (!File.Exists(request) || File.Exists(report)) return;
            try
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Target);
                RenderPreview(prefab);
                File.WriteAllText(report, "Verified updated blink preview");
            }
            catch (Exception exception)
            {
                File.WriteAllText(report, exception.ToString());
                Debug.LogException(exception);
            }
        }

        private static GameObject Build()
        {
            string target = CheckedPath(Target);
            if (File.Exists(target) || File.Exists(CheckedPath(Target + ".meta")))
                throw new IOException("已有同名预制体或 .meta，取消创建: " + Target);
            if (!AssetDatabase.IsValidFolder(Path.GetDirectoryName(Target).Replace('\\', '/')))
                throw new DirectoryNotFoundException(Target);

            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null) throw new IOException("未找到眨眼 Shader: " + ShaderPath);
            var root = new GameObject("BlinkFocus", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(BlinkFocusOverlay));
            try
            {
                var rect = (RectTransform)root.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                Image image = root.GetComponent<Image>();
                image.raycastTarget = false;
                image.maskable = false;
                var overlay = new SerializedObject(root.GetComponent<BlinkFocusOverlay>());
                overlay.FindProperty("effectShader").objectReferenceValue = shader;
                overlay.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, Target, out bool saved);
                if (!saved) throw new IOException("预制体写入失败: " + Target);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Target);
            if (prefab == null || !(prefab.transform is RectTransform prefabRect) ||
                prefabRect.anchorMin != Vector2.zero || prefabRect.anchorMax != Vector2.one ||
                !prefab.TryGetComponent<CanvasRenderer>(out _) ||
                !prefab.TryGetComponent(out Image graphic) || graphic.raycastTarget ||
                !prefab.TryGetComponent(out BlinkFocusOverlay effect) ||
                new SerializedObject(effect).FindProperty("effectShader").objectReferenceValue != shader)
                throw new InvalidOperationException("预制体引用验证失败: " + Target);
            return prefab;
        }

        private static void RenderPreview(GameObject prefab)
        {
            const int width = 960;
            const int height = 432;
            const int layer = 31;
            Scene scene = EditorSceneManager.NewPreviewScene();
            RenderTexture target = null;
            RenderTexture previous = RenderTexture.active;
            Texture2D texture = null;
            Texture2D pixels = null;
            Sprite sprite = null;
            try
            {
                // Load the planning PNG as an in-memory texture for verification.
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!texture.LoadImage(File.ReadAllBytes(CheckedPath(PreviewImage))))
                    throw new IOException("预览图片读取失败");
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f));
                target = new RenderTexture(width, height, 24);
                target.Create();
                var cameraObject = new GameObject("BlinkPreviewCamera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                Camera camera = cameraObject.GetComponent<Camera>();
                camera.scene = scene;
                camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
                camera.targetTexture = target;
                camera.orthographic = true;
                camera.orthographicSize = height * 0.5f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << layer;
                camera.transform.position = new Vector3(0, 0, -10);

                var canvasObject = new GameObject("BlinkPreviewCanvas", typeof(RectTransform), typeof(Canvas));
                SceneManager.MoveGameObjectToScene(canvasObject, scene);
                Canvas canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = camera;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(width, height);

                var backgroundObject = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer),
                    typeof(Image));
                backgroundObject.transform.SetParent(canvasObject.transform, false);
                var backgroundRect = (RectTransform)backgroundObject.transform;
                backgroundRect.anchorMin = Vector2.zero;
                backgroundRect.anchorMax = Vector2.one;
                backgroundRect.offsetMin = backgroundRect.offsetMax = Vector2.zero;
                Image background = backgroundObject.GetComponent<Image>();
                background.sprite = sprite;

                GameObject instance = Object.Instantiate(prefab, backgroundRect, false);
                foreach (Transform item in canvasObject.GetComponentsInChildren<Transform>(true))
                    item.gameObject.layer = layer;
                BlinkFocusOverlay overlay = instance.GetComponent<BlinkFocusOverlay>();
                if (!overlay.Begin()) throw new InvalidOperationException("眨眼画面初始化失败");
                overlay.ShowBackground(background);

                pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
                var states = new[] { Vector2.zero, new Vector2(0.66f, 18f), new Vector2(0.83f, 11f),
                    new Vector2(1f, 0f) };
                for (int i = 0; i < states.Length; i++)
                {
                    overlay.SetState(states[i].x, states[i].y);
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    pixels.Apply();
                    Color center = pixels.GetPixel(width / 2, height / 2);
                    if (i == 0 ? center.maxColorComponent > 0.01f : center.maxColorComponent < 0.04f)
                        throw new InvalidOperationException("眨眼预览像素检查失败: " + i);
                    File.WriteAllBytes(CheckedPath(WorkDirectory + "preview-" + i + ".png"), pixels.EncodeToPNG());
                }
            }
            finally
            {
                RenderTexture.active = previous;
                EditorSceneManager.ClosePreviewScene(scene);
                if (sprite != null) Object.DestroyImmediate(sprite);
                if (pixels != null) Object.DestroyImmediate(pixels);
                if (texture != null) Object.DestroyImmediate(texture);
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
