using System.Collections;
using UnityEngine;
using VNovelizer.Core.API;
using VNovelizer.Core.UI;

namespace VNovelizer.Core.Commands
{
    /// <summary>在闭眼遮罩下切换背景，通过数次睁眼逐渐恢复清晰。</summary>
    public sealed class BlinkFocusCommand : VNCommand
    {
        private const string PrefabPath = "VNovelizerRes/VNPrefabs/UI/VNGamePlay/BlinkFocus";
        private BlinkFocusOverlay overlay;
        private bool interrupted;

        public override string CommandName => "blinkfocus";

        public override bool Execute(string args)
        {
            Debug.LogWarning("[BlinkFocus] 请在剧本 Command 列异步执行 blinkfocus(背景名,次数)。");
            return false;
        }

        public override IEnumerator ExecuteAsync(string args)
        {
            string[] parts = (args ?? "").Split(',');
            string backgroundName = parts[0].Trim();
            if (backgroundName.Length == 0 || !VNAPI.TryGetGameplayPanel(out VNGameplayPanel panel))
                yield break;

            int count = 3;
            if (parts.Length > 1 && int.TryParse(parts[1].Trim(), out int requested))
                count = Mathf.Clamp(requested, 1, 5);

            interrupted = false;
            try
            {
                if (panel.GetBG_F() != null)
                {
                    GameObject prefab = Resources.Load<GameObject>(PrefabPath);
                    if (prefab != null && prefab.TryGetComponent(out BlinkFocusOverlay template))
                    {
                        overlay = Object.Instantiate(template, panel.GetBG_F().rectTransform, false);
                        if (!overlay.Begin()) ReleaseOverlay();
                    }
                    else
                    {
                        Debug.LogWarning($"[BlinkFocus] 眨眼预制体缺失，直接显示背景: {PrefabPath}");
                    }
                }

                bool backgroundApplied = false;
                yield return panel.PreloadAndApplyBackgroundAsync(backgroundName,
                    applied => backgroundApplied = applied);
                if (panel == null || !backgroundApplied) yield break;

                var background = panel.GetBG_F();
                if (background == null) yield break;
                background.gameObject.SetActive(true);
                VNAPI.UpdateBGData(backgroundName);
                if (interrupted || overlay == null || background.sprite == null) yield break;

                overlay.ShowBackground(background);
                for (int blink = 0; blink < count; blink++)
                {
                    bool last = blink == count - 1;
                    float progress = count > 1 ? (float)blink / (count - 1) : 1f;
                    float opening = Mathf.Lerp(0.66f, 1f, progress);
                    float blur = Mathf.Lerp(18f, 4f, progress);
                    yield return Animate(0f, opening, blur, blur, last ? 0.40f : 0.34f);
                    if (last)
                        yield return Animate(1f, 1f, blur, 0f, 0.60f);
                    else
                    {
                        yield return Animate(opening, opening, blur, blur, 0.25f + 0.1f * progress);
                        yield return Animate(opening, 0f, blur, blur, 0.17f);
                    }
                }
            }
            finally
            {
                ReleaseOverlay();
            }
        }

        public override void Simulate(string args)
        {
            string backgroundName = (args ?? "").Split(',')[0].Trim();
            if (backgroundName.Length > 0) VNAPI.UpdateBGData(backgroundName);
        }

        public override void Interrupt()
        {
            interrupted = true;
            ReleaseOverlay();
        }

        private IEnumerator Animate(float fromOpening, float toOpening, float fromBlur, float toBlur,
            float duration)
        {
            float elapsed = 0f;
            while (!interrupted && overlay != null && elapsed < duration)
            {
                float progress = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                overlay.SetState(Mathf.Lerp(fromOpening, toOpening, progress),
                    Mathf.Lerp(fromBlur, toBlur, progress));
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            if (!interrupted && overlay != null) overlay.SetState(toOpening, toBlur);
        }

        private void ReleaseOverlay()
        {
            if (overlay == null) return;
            overlay.gameObject.SetActive(false);
            Object.Destroy(overlay.gameObject);
            overlay = null;
        }
    }
}
