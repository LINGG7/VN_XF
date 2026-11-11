#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VNovelizer.Core.UI;
using Object = UnityEngine.Object;

namespace VNovelizer.Editor
{
    /// <summary>Only builds one new, explicitly approved prefab inside the original project.</summary>
    [InitializeOnLoad]
    public static class SummerNightTransitionBuilder
    {
        public const string Target = "Assets/Resources/VNovelizerRes/VNPrefabs/Transitions/SummerNightTransition.prefab";
        public const string ArtDirectory = "Assets/ArtResources/UI/SummerNightTransition";
        private const string TitlePath = "Assets/Resources/VNovelizerRes/Backgrounds/致永不重启的夏夜.png";
        private const string SourceDirectory = "GeneratedGameArt/SummerNightTransition";
        private const string RequestPath = ".codex-temp/summer-night-transition/approved-build.json";
        private const string ReportPath = ".codex-temp/summer-night-transition/build-result.json";
        private static double nextCheck;

        [Serializable] private class Request { public string token, approvedTarget, approvedArtDirectory, approval, mode; }
        [Serializable] private class Report { public string token, status, target, detail, titleSha256; public int images, cabins, particles; }
        [Serializable] private class Layer { public string name; public float x, y, w, h, alpha; }
        [Serializable] private class Layout { public Layer[] layers; }
        private static string Project => Directory.GetParent(Application.dataPath).FullName;

        static SummerNightTransitionBuilder() { EditorApplication.update += Tick; }

        private static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup < nextCheck) return;
            nextCheck = EditorApplication.timeSinceStartup + 1.5;
            if (!File.Exists(Full(RequestPath))) return;
            try
            {
                Request request = JsonUtility.FromJson<Request>(File.ReadAllText(Full(RequestPath)));
                if (request == null || string.IsNullOrWhiteSpace(request.token)) return;
                if (File.Exists(Full(ReportPath)) &&
                    JsonUtility.FromJson<Report>(File.ReadAllText(Full(ReportPath)))?.token == request.token) return;
                if (request.approval != "user-approved" || request.approvedTarget != Target ||
                    request.approvedArtDirectory != ArtDirectory)
                    throw new InvalidOperationException("Exact prefab/art destinations have not been approved.");
                if (request.mode == "preview")
                {
                    // Reimport only the edited background and prefab, so the preview cannot use stale cached data.
                    string background = ArtDirectory + "/ReferenceLake20261109.png";
                    if (File.Exists(Full(background)))
                        AssetDatabase.ImportAsset(background, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                    AssetDatabase.ImportAsset(Target, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Target);
                    Validate(prefab);
                    RenderPreview(prefab, 0f, "unity-preview.png");
                    RenderPreview(prefab, 3f, "unity-preview-t3.png");
                    WriteReport(new Report { token = request.token, status = "complete", target = Target,
                        images = prefab.GetComponentsInChildren<Image>(true).Length, cabins = 12, particles = 18,
                        titleSha256 = Hash(Full(TitlePath)), detail = "Existing saved prefab validated and rendered without authoring changes." });
                }
                else Build(request);
            }
            catch (Exception exception)
            {
                Request request = null;
                try { request = JsonUtility.FromJson<Request>(File.ReadAllText(Full(RequestPath))); } catch { }
                WriteReport(new Report { token = request?.token, status = "failed", target = Target, detail = exception.ToString() });
                Debug.LogError("[SummerNightTransitionBuilder] " + exception.Message);
            }
        }

        [MenuItem("Tools/VNovelizer/Transitions/Build approved Summer Night prefab")]
        private static void BuildApproved()
        {
            nextCheck = 0;
            Tick();
            if (!File.Exists(Full(RequestPath)))
                Debug.Log("[SummerNightTransitionBuilder] Waiting for exact destination approval; no assets written.");
        }

        private static string Full(string relative)
        {
            string path = Path.GetFullPath(Path.Combine(Project, relative));
            if (!path.StartsWith(Project + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Outside original project: " + path);
            for (string cursor = path; !string.IsNullOrEmpty(cursor); cursor = Path.GetDirectoryName(cursor))
                if ((File.Exists(cursor) || Directory.Exists(cursor)) &&
                    (File.GetAttributes(cursor) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("Linked paths are forbidden: " + cursor);
            return path;
        }

        private static void EnsureFolder(string assetDirectory)
        {
            Full(assetDirectory);
            if (AssetDatabase.IsValidFolder(assetDirectory)) return;
            string parent = Path.GetDirectoryName(assetDirectory).Replace('\\', '/');
            EnsureFolder(parent);
            string guid = AssetDatabase.CreateFolder(parent, Path.GetFileName(assetDirectory));
            if (string.IsNullOrEmpty(guid)) throw new IOException("Cannot create folder: " + assetDirectory);
        }

        private static void WriteReport(Report report)
        {
            string path = Full(ReportPath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(report, true));
        }

        private static string Hash(string file)
        {
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(file))).Replace("-", "").ToLowerInvariant();
        }

        private static void Build(Request request)
        {
            // Preflight every exact output before creating or importing anything.
            if (File.Exists(Full(Target)) || File.Exists(Full(Target + ".meta")))
                throw new IOException("Existing prefab/meta will never be overwritten: " + Target);
            string[] artNames = { "Sunset", "Glow", "Horizon", "Cloud", "WheelRotor", "WheelSupport", "Cabin", "Dust" };
            foreach (string name in artNames)
            {
                string source = Full(SourceDirectory + "/png/" + name + ".png");
                string destination = Full(ArtDirectory + "/" + name + ".png");
                if (!File.Exists(source)) throw new FileNotFoundException(source);
                if (File.Exists(destination) || File.Exists(destination + ".meta"))
                    throw new IOException("Existing art/meta will never be overwritten: " + destination);
            }
            string titleHash = Hash(Full(TitlePath));
            Sprite title = AssetDatabase.LoadAssetAtPath<Sprite>(TitlePath);
            if (title == null) throw new InvalidOperationException("Existing title is not an imported sprite.");
            Layout layout = JsonUtility.FromJson<Layout>(File.ReadAllText(Full(SourceDirectory + "/layout.json")));
            if (layout?.layers == null || layout.layers.Length != 7) throw new InvalidOperationException("Invalid reviewed layout.");
            EnsureFolder(ArtDirectory);
            EnsureFolder(Path.GetDirectoryName(Target).Replace('\\', '/'));
            var sprites = new System.Collections.Generic.Dictionary<string, Sprite> { ["Title"] = title };
            foreach (string name in artNames)
            {
                string destination = ArtDirectory + "/" + name + ".png";
                File.Copy(Full(SourceDirectory + "/png/" + name + ".png"), Full(destination), false);
                AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(destination) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("Missing importer: " + destination);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
                sprites[name] = AssetDatabase.LoadAssetAtPath<Sprite>(destination);
                if (sprites[name] == null) throw new InvalidOperationException("Sprite import failed: " + destination);
            }
            GameObject root = new GameObject("SummerNightTransition", typeof(RectTransform), typeof(CanvasGroup),
                typeof(TransitionContent), typeof(SummerNightTransitionMotion));
            try
            {
                RectTransform rootRect = (RectTransform)root.transform;
                rootRect.anchorMin = rootRect.anchorMax = rootRect.pivot = new Vector2(0.5f, 0.5f);
                rootRect.sizeDelta = new Vector2(1920f, 1080f);
                CanvasGroup group = root.GetComponent<CanvasGroup>();
                group.alpha = 1f;
                group.interactable = false;
                group.blocksRaycasts = false;
                SummerNightTransitionMotion motion = root.GetComponent<SummerNightTransitionMotion>();
                Image titleImage = null;
                foreach (Layer layer in layout.layers)
                {
                    Image image = AddImage(root.transform, layer.name, sprites[layer.name],
                        new Vector2(layer.x - 960f, 540f - layer.y), new Vector2(layer.w, layer.h), layer.alpha);
                    if (layer.name == "Glow") motion.glow = image.gameObject.AddComponent<CanvasGroup>();
                    if (layer.name == "Cloud") { motion.cloud = image.rectTransform; motion.cloudOrigin = image.rectTransform.anchoredPosition; }
                    if (layer.name == "WheelRotor") motion.rotor = image.rectTransform;
                    if (layer.name == "Title") titleImage = image;
                }
                motion.cabins = new RectTransform[12];
                for (int i = 0; i < motion.cabins.Length; i++)
                {
                    float angle = i * Mathf.PI * 2f / motion.cabins.Length;
                    Image cabin = AddImage(motion.rotor, "Cabin" + i.ToString("00"), sprites["Cabin"],
                        new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 260f, new Vector2(50f, 65f), 0.85f);
                    cabin.rectTransform.pivot = new Vector2(0.5f, 1f);
                    motion.cabins[i] = cabin.rectTransform;
                }
                RectTransform particles = Node(root.transform, "Particles", Vector2.zero, new Vector2(1920f, 1080f));
                motion.particles = new RectTransform[18];
                for (int i = 0; i < motion.particles.Length; i++)
                {
                    float size = 10f + (i % 3) * 3f;
                    Image particle = AddImage(particles, "Particle" + i.ToString("00"), sprites["Dust"], Vector2.zero, new Vector2(size, size), 1f);
                    particle.gameObject.AddComponent<CanvasGroup>();
                    motion.particles[i] = particle.rectTransform;
                }
                titleImage.transform.SetAsLastSibling();
                motion.Evaluate(0f);
                Validate(root);
                // Save exactly the approved new asset; no global SaveAssets, scene save or asset cleanup.
                PrefabUtility.SaveAsPrefabAsset(root, Target, out bool saved);
                if (!saved) throw new IOException("PrefabUtility save failed.");
            }
            finally
            {
                if (root != null && !AssetDatabase.Contains(root)) Object.DestroyImmediate(root);
            }
            AssetDatabase.ImportAsset(Target, ImportAssetOptions.ForceSynchronousImport);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Target);
            Validate(prefab);
            RenderPreview(prefab, 0f, "unity-preview.png");
            RenderPreview(prefab, 3f, "unity-preview-t3.png");
            if (Hash(Full(TitlePath)) != titleHash) throw new IOException("Title changed while building; review required.");
            WriteReport(new Report { token = request.token, status = "complete", target = Target, titleSha256 = titleHash,
                images = prefab.GetComponentsInChildren<Image>(true).Length, cabins = 12, particles = 18,
                detail = "Saved with PrefabUtility in original project; reloaded prefab, sprite/script references, upright cabins and two Unity renders verified." });
        }

        private static RectTransform Node(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var node = new GameObject(name, typeof(RectTransform));
            node.transform.SetParent(parent, false);
            var rect = (RectTransform)node.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image AddImage(Transform parent, string name, Sprite sprite, Vector2 position, Vector2 size, float alpha)
        {
            RectTransform rect = Node(parent, name, position, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = new Color(1f, 1f, 1f, alpha);
            image.raycastTarget = false;
            return image;
        }

        private static void Validate(GameObject root)
        {
            if (root == null || root.GetComponent<TransitionContent>() == null) throw new InvalidOperationException("Missing transition controller.");
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) != 0)
                    throw new InvalidOperationException("Missing script on " + child.name);
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
                if (image.sprite == null || image.raycastTarget) throw new InvalidOperationException("Invalid sprite/click target: " + image.name);
            SummerNightTransitionMotion motion = root.GetComponent<SummerNightTransitionMotion>();
            if (motion == null || motion.rotor == null || motion.glow == null || motion.cloud == null ||
                motion.cabins.Length != 12 || motion.cabins.Any(cabin => cabin == null) ||
                motion.particles.Length != 18 || motion.particles.Any(particle => particle == null))
                throw new InvalidOperationException("Animation references are incomplete.");
        }

        private static void RenderPreview(GameObject prefab, float time, string filename)
        {
            // The background may extend beyond the 16:9 foreground design area to cover 20:9 screens.
            RectTransform backgroundRect = prefab.transform.Find("Horizon") as RectTransform;
            int previewWidth = Mathf.RoundToInt(Mathf.Max(1920f, backgroundRect != null ? backgroundRect.rect.width : 1920f));
            const int previewHeight = 1080;
            Scene scene = EditorSceneManager.NewPreviewScene();
            RenderTexture render = null;
            Texture2D pixels = null;
            RenderTexture previous = RenderTexture.active;
            try
            {
                var cameraObject = new GameObject("PreviewCamera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                Camera camera = cameraObject.GetComponent<Camera>();
                camera.scene = scene;
                camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.orthographic = true;
                camera.orthographicSize = 540f;
                camera.cullingMask = 1 << 31;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                render = new RenderTexture(previewWidth, previewHeight, 24);
                render.Create();
                camera.targetTexture = render;
                var canvasObject = new GameObject("PreviewCanvas", typeof(RectTransform), typeof(Canvas));
                SceneManager.MoveGameObjectToScene(canvasObject, scene);
                Canvas canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = camera;
                RectTransform canvasRect = (RectTransform)canvasObject.transform;
                canvasRect.sizeDelta = new Vector2(previewWidth, previewHeight);
                canvasRect.position = Vector3.zero;
                canvasRect.localScale = Vector3.one;
                GameObject instance = Object.Instantiate(prefab, canvasObject.transform, false);
                foreach (Transform child in canvasObject.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 31;
                SummerNightTransitionMotion motion = instance.GetComponent<SummerNightTransitionMotion>();
                motion.Evaluate(time);
                foreach (RectTransform cabin in motion.cabins)
                    if (Quaternion.Angle(cabin.rotation, instance.transform.rotation) > 0.1f)
                        throw new InvalidOperationException("Cabin tilted during preview.");
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = render;
                pixels = new Texture2D(previewWidth, previewHeight, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0f, 0f, previewWidth, previewHeight), 0, 0);
                pixels.Apply();
                if (pixels.GetPixels32().Count(pixel => pixel.r > 12 || pixel.g > 12 || pixel.b > 12) < 1000)
                    throw new InvalidOperationException("Preview rendered blank; visual validation must be retried.");
                File.WriteAllBytes(Full(SourceDirectory + "/" + filename), pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                EditorSceneManager.ClosePreviewScene(scene);
                if (pixels != null) Object.DestroyImmediate(pixels);
                if (render != null) { render.Release(); Object.DestroyImmediate(render); }
            }
        }
    }
}
#endif
