using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VNovelizer.Core.UI;
using VNovelizer.Core.Utils;

namespace VNovelizer.Core.Commands
{
    /// <summary>
    /// 确认本行文字后播放顶层黑场，可选图片淡入、停留两秒、淡出，再撤去黑场。
    /// </summary>
    public class BlackTransitionCommand : VNCommand
    {
        private const float FadeDuration = 1f;
        private const float ImageHoldDuration = 2f;
        private static readonly HashSet<BlackTransitionCommand> activeTransitions = new HashSet<BlackTransitionCommand>();
        private readonly List<BaseInputModule> disabledInputModules = new List<BaseInputModule>();
        private GameObject overlay;
        private Image blackImage;
        private Image pictureImage;
        private Sprite generatedSprite;
        private bool running;
        private bool inputLocked;
        private GameState previousState;
        private bool pendingReveal;
        private bool interrupted;
        private Coroutine revealCoroutine;
        private MusicManager.SFXPlayback transitionSound;
        private GameObject prefabContent;
        private TransitionContent prefabSettings;
        private CanvasGroup contentGroup;
        private float contentFadeDuration = FadeDuration;
        private float contentHoldDuration = ImageHoldDuration;
        private BlackTimings blackTimings;

        public static bool IsActive => activeTransitions.Count > 0;

        private struct PictureLayout
        {
            public float Width, Height, OffsetX, OffsetY;
            public Vector2 Anchor;
        }

        private struct BlackTimings
        {
            public float FadeIn, Hold, FadeOut;
        }

        public override string CommandName => "blacktransition";

        public override bool Execute(string args)
        {
            Debug.LogWarning($"{CommandName} 需要异步执行，请放在剧本 Command 列中。");
            return false;
        }

        public override IEnumerator ExecuteAsync(string args)
        {
            PictureLayout layout = ParseArgs(args, out string pictureName, out string soundName, out BlackTimings timings);
            return PlayTransition(layout, pictureName, soundName, timings);
        }

        protected IEnumerator PlayTextTransition(float fadeIn, float fadeOut, float textFade, float textHold)
        {
            contentFadeDuration = textFade;
            contentHoldDuration = textHold;
            return PlayTransition(default, "", "", new BlackTimings { FadeIn = fadeIn, FadeOut = fadeOut });
        }

        protected virtual CanvasGroup CreateCustomContent(Transform parent) => null;
        protected virtual void UpdateCustomContent() { }
        protected virtual void OnBlackFrame() { }

        private IEnumerator PlayTransition(PictureLayout layout, string pictureName, string soundName, BlackTimings timings)
        {
            // 上一句仍在撤去黑幕时，不叠加第二个输入锁。
            interrupted = false;
            RevealPendingTransitions();
            while (IsActive && !interrupted) yield return null;
            if (interrupted) yield break;
            running = true;
            activeTransitions.Add(this);
            try
            {
                blackTimings = timings;
                LockInput();
                CreateOverlay();
                contentGroup = CreateCustomContent(overlay.transform);

                // Resources 路径不带扩展名，也兼容填写完整图片文件名。
                if (pictureName.StartsWith("prefab:", System.StringComparison.OrdinalIgnoreCase))
                {
                    yield return LoadPrefabContent(pictureName.Substring(7).Trim());
                    if (prefabSettings != null)
                    {
                        contentFadeDuration = prefabSettings.FadeDuration;
                        contentHoldDuration = prefabSettings.HoldDuration;
                        if (string.IsNullOrEmpty(soundName)) soundName = prefabSettings.defaultSoundName;
                    }
                }
                else
                {
                    int extension = pictureName.LastIndexOf('.');
                    if (extension > pictureName.LastIndexOf('/'))
                        pictureName = pictureName.Substring(0, extension);
                    if (!string.IsNullOrEmpty(pictureName)) yield return LoadPicture(pictureName);
                }

                if (!CanContinue) yield break;
                if (pictureImage.sprite != null) ApplyPictureLayout(layout);
                if (prefabContent != null) ApplyPrefabLayout(layout);
                // 纯黑场沿用黑幕开始时播放；有图片则延迟到图片开始淡入。
                if (!HasContent) PlayTransitionSound(soundName);
                yield return Fade(blackImage, 0f, 1f, blackTimings.FadeIn);
                // 至少渲染一帧完全黑场，再交接纯黑保持或播放内容。
                yield return null;
                if (CanContinue) OnBlackFrame();

                if (CanContinue && HasContent)
                {
                    yield return HoldBlack();
                    if (!CanContinue) yield break;
                    if (prefabContent != null) prefabContent.SetActive(true);
                    PlayTransitionSound(soundName);
                    yield return FadeContent(0f, 1f);
                    float elapsed = 0f;
                    while (CanContinue && elapsed < contentHoldDuration)
                    {
                        UpdateCustomContent();
                        yield return null;
                        elapsed += Time.unscaledDeltaTime;
                    }
                }

                if (CanContinue)
                {
                    // 剧情交接后，纯黑场开始保持，带内容的过渡开始内容渐出。
                    pendingReveal = true;
                    VNCommandBridge.AdvanceAfterCommands();
                }
            }
            finally
            {
                if (!pendingReveal) Cleanup();
            }
        }

        private bool CanContinue => running && overlay != null;
        private bool HasContent => contentGroup != null || pictureImage.sprite != null;

        private IEnumerator HoldBlack()
        {
            float elapsed = 0f;
            while (CanContinue && elapsed < blackTimings.Hold)
            {
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
        }

        private void PlayTransitionSound(string soundName)
        {
            if (!string.IsNullOrEmpty(soundName) && transitionSound == null)
                transitionSound = MusicManager.GetInstance().PlaySFXTracked(soundName, false);
        }

        public static void RevealPendingTransitions()
        {
            foreach (BlackTransitionCommand transition in new List<BlackTransitionCommand>(activeTransitions))
            {
                if (!transition.pendingReveal) continue;
                transition.pendingReveal = false;
                transition.revealCoroutine = MonoManager.GetInstance().StartCoroutine(transition.Reveal());
                if (transition.revealCoroutine == null) transition.Cleanup();
            }
        }

        private IEnumerator Reveal()
        {
            bool completed = false;
            try
            {
                if (CanContinue && HasContent)
                    yield return FadeContent(1f, 0f);
                else if (CanContinue)
                    yield return HoldBlack();
                yield return Fade(blackImage, 1f, 0f, blackTimings.FadeOut);
                completed = CanContinue;
            }
            finally
            {
                Cleanup(completed);
            }
            // 下一句可能已打完文字，输入解锁后重新检查自动播放。
            if (completed) VNManager.GetInstance().CheckAutoPlay();
        }

        public static void InterruptActiveTransitions()
        {
            foreach (BlackTransitionCommand transition in new List<BlackTransitionCommand>(activeTransitions))
                transition.Interrupt();
        }

        // blacktransition(picture,width,height,alignment,offsetX,offsetY,sound,fadeIn,hold,fadeOut)
        private static PictureLayout ParseArgs(string args, out string pictureName, out string soundName, out BlackTimings timings)
        {
            string[] parts = (args ?? "").Split(',');
            float fadeIn = ParseNumber(parts, 7, "黑场渐入时间", true, FadeDuration);
            timings = new BlackTimings
            {
                FadeIn = fadeIn,
                Hold = ParseNumber(parts, 8, "全黑保持时间", true),
                // 只填写第八个参数的旧写法继续对两个渐变使用同一时长。
                FadeOut = ParseNumber(parts, 9, "黑场渐出时间", true, fadeIn)
            };
            pictureName = parts[0].Trim().Trim('"', '\'').Replace('\\', '/');
            soundName = parts.Length > 6 ? parts[6].Trim().Trim('"', '\'').Replace('\\', '/') : "";
            // 与音效库的不带扩展名地址一致，也接受常见音频文件名。
            int extension = soundName.LastIndexOf('.');
            if (extension > soundName.LastIndexOf('/'))
            {
                switch (soundName.Substring(extension).ToLowerInvariant())
                {
                    case ".wav": case ".mp3": case ".ogg": case ".aif": case ".aiff": case ".flac":
                        soundName = soundName.Substring(0, extension);
                        break;
                }
            }
            if (parts.Length > 10)
                Debug.LogWarning("[BlackTransition] 最多支持十个参数：图片、宽、高、对齐、X偏移、Y偏移、音效、渐入、保持、渐出；多余参数已忽略。");
            return new PictureLayout
            {
                Width = ParseNumber(parts, 1, "宽", true),
                Height = ParseNumber(parts, 2, "高", true),
                Anchor = ParseAlignment(parts.Length > 3 ? parts[3].Trim() : ""),
                OffsetX = ParseNumber(parts, 4, "X偏移", false),
                OffsetY = ParseNumber(parts, 5, "Y偏移", false)
            };
        }

        protected static float ParseNumber(string[] parts, int index, string label, bool nonNegative, float defaultValue = 0f)
        {
            if (index >= parts.Length || string.IsNullOrWhiteSpace(parts[index])) return defaultValue;
            if (float.TryParse(parts[index].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture,
                    out float value) && !float.IsNaN(value) && !float.IsInfinity(value) &&
                (!nonNegative || value >= 0f))
                return value;
            Debug.LogWarning($"[BlackTransition] {label}参数无效，使用默认值 {defaultValue}: {parts[index]}");
            return defaultValue;
        }

        private static Vector2 ParseAlignment(string alignment)
        {
            switch (alignment.ToLowerInvariant())
            {
                case "topleft": case "upperleft": case "左上": return new Vector2(0f, 1f);
                case "top": case "topcenter": case "uppercenter": case "上": return new Vector2(0.5f, 1f);
                case "topright": case "upperright": case "右上": return new Vector2(1f, 1f);
                case "left": case "middleleft": case "左": return new Vector2(0f, 0.5f);
                case "": case "center": case "middlecenter": case "中": case "居中": return new Vector2(0.5f, 0.5f);
                case "right": case "middleright": case "右": return new Vector2(1f, 0.5f);
                case "bottomleft": case "lowerleft": case "左下": return new Vector2(0f, 0f);
                case "bottom": case "bottomcenter": case "lowercenter": case "下": return new Vector2(0.5f, 0f);
                case "bottomright": case "lowerright": case "右下": return new Vector2(1f, 0f);
                default:
                    Debug.LogWarning($"[BlackTransition] 对齐方式无效，使用居中: {alignment}");
                    return new Vector2(0.5f, 0.5f);
            }
        }

        private void ApplyPictureLayout(PictureLayout layout)
        {
            // 使用实际缩放后的 Canvas 范围，兼容不同分辨率与宽高比。
            Canvas.ForceUpdateCanvases();
            Vector2 canvasSize = overlay.GetComponent<RectTransform>().rect.size;
            Rect spriteRect = pictureImage.sprite.rect;
            float aspect = spriteRect.width / spriteRect.height;
            float width = layout.Width;
            float height = layout.Height;
            if (width <= 0f && height <= 0f)
            {
                width = Mathf.Min(canvasSize.x, canvasSize.y * aspect);
                height = width / aspect;
            }
            else if (width <= 0f)
                width = height * aspect;
            else if (height <= 0f)
                height = width / aspect;

            RectTransform rect = pictureImage.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = layout.Anchor;
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(layout.OffsetX, layout.OffsetY);
            // 宽高均指定时精确使用指定尺寸；自动尺寸已按原图比例计算。
            pictureImage.preserveAspect = false;
        }

        private IEnumerator LoadPrefabContent(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) yield break;
            if (name.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 7);
            bool loaded = false;
            // ResourcesManager 返回独立实例；回调迟到时只销毁该运行时实例。
            ResourcesManager.GetInstance().LoadOptionalAsync<GameObject>("VNovelizerRes/VNPrefabs/Transitions/" + name, instance =>
            {
                if (CanContinue) prefabContent = instance;
                else if (instance != null) Object.Destroy(instance);
                if (instance != null && CanContinue) instance.SetActive(false);
                loaded = true;
            });
            while (CanContinue && !loaded) yield return null;
            if (!CanContinue) yield break;
            if (prefabContent == null)
            {
                Debug.LogWarning($"[BlackTransition] 过渡预制体未找到，改为纯黑场: {name}");
                yield break;
            }
            if (!(prefabContent.transform is RectTransform))
            {
                Debug.LogWarning($"[BlackTransition] 过渡预制体根节点必须是 RectTransform: {name}");
                Object.Destroy(prefabContent);
                prefabContent = null;
                yield break;
            }
            prefabContent.transform.SetParent(overlay.transform, false);
            prefabSettings = prefabContent.GetComponent<TransitionContent>();
            contentGroup = prefabContent.GetComponent<CanvasGroup>();
            if (contentGroup == null) contentGroup = prefabContent.AddComponent<CanvasGroup>();
            contentGroup.alpha = 0f;
            contentGroup.interactable = false;
            contentGroup.blocksRaycasts = false;
        }

        private void ApplyPrefabLayout(PictureLayout layout)
        {
            Canvas.ForceUpdateCanvases();
            RectTransform rect = (RectTransform)prefabContent.transform;
            Vector2 design = prefabSettings != null ? prefabSettings.designSize : rect.sizeDelta;
            if (design.x <= 0f || design.y <= 0f) design = new Vector2(1920f, 1080f);
            Vector2 bounds = overlay.GetComponent<RectTransform>().rect.size;
            float scale;
            if (layout.Width > 0f && layout.Height > 0f)
                scale = Mathf.Min(layout.Width / design.x, layout.Height / design.y);
            else if (layout.Width > 0f) scale = layout.Width / design.x;
            else if (layout.Height > 0f) scale = layout.Height / design.y;
            else scale = Mathf.Min(bounds.x / design.x, bounds.y / design.y);
            rect.anchorMin = rect.anchorMax = layout.Anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = design;
            rect.localScale = Vector3.one * scale;
            rect.anchoredPosition = new Vector2(layout.OffsetX + (0.5f - layout.Anchor.x) * design.x * scale,
                layout.OffsetY + (0.5f - layout.Anchor.y) * design.y * scale);
        }

        private IEnumerator FadeContent(float from, float to)
        {
            if (contentGroup == null)
            {
                yield return Fade(pictureImage, from, to);
                yield break;
            }
            float elapsed = 0f;
            while (CanContinue && contentGroup != null && elapsed < contentFadeDuration)
            {
                UpdateCustomContent();
                contentGroup.alpha = Mathf.Lerp(from, to, elapsed / contentFadeDuration);
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            if (CanContinue && contentGroup != null) contentGroup.alpha = to;
        }

        private IEnumerator LoadPicture(string pictureName)
        {
            string path = VNProjectConfig.Instance.BackgroundResPath + "/" + pictureName;
            bool loaded = false;
            Sprite sprite = null;
            ResourcesManager.GetInstance().LoadOptionalAsync<Sprite>(path, result =>
            {
                sprite = result;
                loaded = true;
            });
            while (CanContinue && !loaded) yield return null;
            if (!CanContinue) yield break;

            if (sprite == null)
            {
                loaded = false;
                Texture2D texture = null;
                ResourcesManager.GetInstance().LoadOptionalAsync<Texture2D>(path, result =>
                {
                    texture = result;
                    loaded = true;
                });
                while (CanContinue && !loaded) yield return null;
                if (!CanContinue) yield break;
                if (texture != null)
                {
                    generatedSprite = Sprite.Create(texture,
                        new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                    sprite = generatedSprite;
                }
            }

            pictureImage.sprite = sprite;
            if (sprite == null)
                Debug.LogWarning($"[BlackTransition] 图片未找到，改为纯黑场过渡: {path}");
        }

        private void CreateOverlay()
        {
            // 独立根 Canvas，避免受玩法 Canvas 的相机、裁切或排序约束。
            overlay = new GameObject("__BlackTransitionCanvas", typeof(RectTransform),
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            int highestLayerValue = int.MinValue;
            foreach (SortingLayer layer in SortingLayer.layers)
            {
                if (layer.value > highestLayerValue)
                {
                    highestLayerValue = layer.value;
                    canvas.sortingLayerID = layer.id;
                }
            }
            canvas.sortingOrder = short.MaxValue;
            CanvasScaler scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            blackImage = CreateImage("Black", Color.black, true);
            pictureImage = CreateImage("Picture", Color.white, false);
            pictureImage.preserveAspect = true;
        }

        private Image CreateImage(string name, Color color, bool blockRaycasts)
        {
            GameObject child = new GameObject(name, typeof(RectTransform), typeof(Image));
            child.transform.SetParent(overlay.transform, false);
            RectTransform rect = child.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Image image = child.GetComponent<Image>();
            color.a = 0f;
            image.color = color;
            image.raycastTarget = blockRaycasts;
            return image;
        }

        private IEnumerator Fade(Image image, float from, float to, float duration = FadeDuration)
        {
            float elapsed = 0f;
            while (CanContinue && image != null && elapsed < duration)
            {
                SetAlpha(image, Mathf.Lerp(from, to, elapsed / duration));
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            if (CanContinue && image != null) SetAlpha(image, to);
        }

        private static void SetAlpha(Image image, float alpha)
        {
            Color color = image.color;
            color.a = alpha;
            image.color = color;
        }

        private void LockInput()
        {
            previousState = GameStateManager.GetInstance().CurrentState;
            inputLocked = true;
            GameStateManager.GetInstance().SetState(GameState.System);
            foreach (BaseInputModule module in Object.FindObjectsByType<BaseInputModule>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!module.enabled) continue;
                disabledInputModules.Add(module);
                module.enabled = false;
            }
        }

        private void Cleanup(bool completed = false)
        {
            running = false;
            pendingReveal = false;
            revealCoroutine = null;
            activeTransitions.Remove(this);
            if (prefabContent != null)
            {
                prefabContent.SetActive(false);
                Object.Destroy(prefabContent);
                prefabContent = null;
            }
            prefabSettings = null;
            contentGroup = null;
            // 正常结束允许一次性音效自然播完，中断则只取消本次转场自己的音效。
            if (transitionSound != null)
            {
                if (!completed) MusicManager.GetInstance().CancelSFX(transitionSound);
                transitionSound = null;
            }
            if (overlay != null)
            {
                overlay.SetActive(false);
                Object.Destroy(overlay);
                overlay = null;
            }
            if (generatedSprite != null)
            {
                Object.Destroy(generatedSprite);
                generatedSprite = null;
            }
            foreach (BaseInputModule module in disabledInputModules)
                if (module != null) module.enabled = true;
            disabledInputModules.Clear();
            if (inputLocked && GameStateManager.GetInstance().CurrentState == GameState.System)
                GameStateManager.GetInstance().SetState(previousState);
            inputLocked = false;
        }

        public override void Interrupt()
        {
            interrupted = true;
            Coroutine coroutine = revealCoroutine;
            revealCoroutine = null;
            if (coroutine != null) MonoManager.GetInstance().StopCoroutine(coroutine);
            Cleanup();
        }
    }
}
