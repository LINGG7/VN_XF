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
    internal static class MemoryBlurPrefabBuilder
    {
        private const string Target = "Assets/Resources/VNovelizerRes/VNPrefabs/UI/VNGamePlay/MemoryBlur.prefab";
        private const string Work = ".codex-temp/memory-blur/";
        private const string ShaderPath = "Packages/com.fakecorps.vnovelizer/Runtime/Shaders/GalleryPageBlur.shader";
        private const string PreviewSource = "TmpBG/自白（上）/自白（上）_44.png";

        [InitializeOnLoadMethod]
        private static void Schedule()
        {
            EditorApplication.delayCall += BuildRequestedPrefab;
        }

        private static void BuildRequestedPrefab()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += BuildRequestedPrefab;
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string request = CheckedPath(Work + "build.request");
            if (!File.Exists(request) || File.ReadAllText(request).Trim() != Target) return;
            string report = CheckedPath(Work + "build-result.txt");
            if (File.Exists(report)) return;

            try
            {
                GameObject prefab = Build();
                File.WriteAllText(report, "Verified " + Target);
                RenderPreviews(prefab);
                File.AppendAllText(report, "\nVerified sharp source, composited blur, and restored background component.");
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
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null) throw new InvalidOperationException("未找到现有高斯模糊 Shader。");

            var root = new GameObject("MemoryBlur", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(MemoryBlurOverlay));
            try
            {
                Stretch((RectTransform)root.transform);
                Image image = root.GetComponent<Image>();
                image.raycastTarget = false;
                image.maskable = false;
                var overlay = new SerializedObject(root.GetComponent<MemoryBlurOverlay>());
                overlay.FindProperty("blurShader").objectReferenceValue = shader;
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
                !prefab.TryGetComponent(out Image graphic) || graphic.raycastTarget ||
                !prefab.TryGetComponent(out MemoryBlurOverlay effect) ||
                new SerializedObject(effect).FindProperty("blurShader").objectReferenceValue != shader)
                throw new InvalidOperationException("滤镜预制体引用或布局验证失败。");
            return prefab;
        }

        private static void RenderPreviews(GameObject prefab)
        {
            const int width = 1280;
            const int height = 576;
            const int previewLayer = 31;
            Scene scene = EditorSceneManager.NewPreviewScene();
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = null;
            Texture2D source = null;
            Texture2D pixels = null;
            Sprite sprite = null;
            try
            {
                // Read the approved workspace preview in memory, without making a resource asset.
                source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!source.LoadImage(File.ReadAllBytes(CheckedPath(PreviewSource))))
                    throw new IOException("预览图读取失败。");
                sprite = Sprite.Create(source, new Rect(0, 0, source.width, source.height), new Vector2(0.5f, 0.5f));
                target = new RenderTexture(width, height, 24);
                target.Create();

                var cameraObject = new GameObject("BlurPreviewCamera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                Camera camera = cameraObject.GetComponent<Camera>();
                camera.scene = scene;
                camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
                camera.targetTexture = target;
                camera.orthographic = true;
                camera.orthographicSize = height * 0.5f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.magenta;
                camera.cullingMask = 1 << previewLayer;
                camera.transform.position = new Vector3(0, 0, -10);

                var canvasObject = new GameObject("BlurPreviewCanvas", typeof(RectTransform), typeof(Canvas));
                SceneManager.MoveGameObjectToScene(canvasObject, scene);
                Canvas canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = camera;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(width, height);

                var backgroundObject = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                backgroundObject.transform.SetParent(canvasObject.transform, false);
                Stretch((RectTransform)backgroundObject.transform);
                Image background = backgroundObject.GetComponent<Image>();
                background.sprite = sprite;
                GameObject instance = Object.Instantiate(prefab, background.rectTransform, false);
                foreach (Transform item in canvasObject.GetComponentsInChildren<Transform>(true))
                    item.gameObject.layer = previewLayer;

                MemoryBlurOverlay overlay = instance.GetComponent<MemoryBlurOverlay>();
                pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
                overlay.Hide();
                Capture(camera, target, pixels, "preview-source.png");
                if (!overlay.Show(background, 8f) || background.enabled)
                    throw new InvalidOperationException("滤镜层未正确接管背景绘制。");
                Capture(camera, target, pixels, "preview-blurred.png");
                overlay.Hide();
                if (!background.enabled || instance.activeSelf)
                    throw new InvalidOperationException("退出滤镜后背景未恢复。");
            }
            finally
            {
                RenderTexture.active = previous;
                EditorSceneManager.ClosePreviewScene(scene);
                if (sprite != null) Object.DestroyImmediate(sprite);
                if (source != null) Object.DestroyImmediate(source);
                if (pixels != null) Object.DestroyImmediate(pixels);
                if (target != null)
                {
                    target.Release();
                    Object.DestroyImmediate(target);
                }
            }
        }

        private static void Capture(Camera camera, RenderTexture target, Texture2D pixels, string filename)
        {
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, pixels.width, pixels.height), 0, 0);
            pixels.Apply();
            if (pixels.GetPixel(pixels.width / 2, pixels.height / 2) == Color.magenta)
                throw new InvalidOperationException("预览未绘制背景。");
            File.WriteAllBytes(CheckedPath(Work + filename), pixels.EncodeToPNG());
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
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
