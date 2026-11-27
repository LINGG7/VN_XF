using System.Collections;
using TMPro;
using UnityEngine;
using VNovelizer.Core.API;

namespace VNovelizer.Core.Commands
{
    /// <summary>将本行对白作为沿 Z 轴波动的黑幕红字显示。</summary>
    public sealed class BlackFloatTextCommand : BlackTransitionCommand
    {
        internal const string Name = "blackfloattext";
        internal const string DialogueEventKey = "overlayText";

        private const float WavesAcrossText = 1.6f;
        private const float ProjectionDistance = 520f;
        private const float ViewTilt = 0.4f;

        private TextMeshProUGUI text;
        private TMP_MeshInfo[] restMesh;
        private float waveStart;
        private float waveOriginX;
        private float waveNumber;
        private bool waveStarted;
        private float amplitude;
        private float period;
        private bool keepBlack;
        private string caption;

        public override string CommandName => Name;

        // blackfloattext(黑幕淡入,文字淡入淡出,文字停留,黑幕淡出,Z轴波幅,波浪周期,保留黑底)
        public override IEnumerator ExecuteAsync(string args)
        {
            string[] parts = (args ?? "").Split(',');
            float fadeIn = ParseNumber(parts, 0, "黑幕淡入", true, 0.65f);
            float textFade = ParseNumber(parts, 1, "文字淡入淡出", true, 0.75f);
            float hold = ParseNumber(parts, 2, "文字停留", true, 3.5f);
            float fadeOut = ParseNumber(parts, 3, "黑幕淡出", true, 0.8f);
            amplitude = Mathf.Clamp(ParseNumber(parts, 4, "Z轴波幅", true, 16f), 0f, 64f);
            period = Mathf.Max(0.1f, ParseNumber(parts, 5, "波浪周期", true, 5f));
            keepBlack = KeepsBlack(parts);
            caption = VNManager.GetInstance().OverlayDialogueText;
            return PlayTextTransition(fadeIn, fadeOut, textFade, hold);
        }

        public override void Simulate(string args)
        {
            if (KeepsBlack((args ?? "").Split(','))) VNAPI.UpdateBGData("black");
        }

        private static bool KeepsBlack(string[] parts) =>
            parts.Length > 6 && bool.TryParse(parts[6].Trim(), out bool value) && value;

        protected override CanvasGroup CreateCustomContent(Transform parent)
        {
            if (string.IsNullOrWhiteSpace(caption)) return null;

            var content = new GameObject("FloatingText", typeof(RectTransform),
                typeof(CanvasGroup), typeof(TextMeshProUGUI));
            content.transform.SetParent(parent, false);
            var textRect = content.GetComponent<RectTransform>();
            textRect.anchorMin = new Vector2(0.1f, 0.3f);
            textRect.anchorMax = new Vector2(0.9f, 0.7f);
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            var group = content.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            text = content.GetComponent<TextMeshProUGUI>();
            TMP_Text source = VNAPI.GetDialogueText();
            text.font = source != null && source.font != null ? source.font : TMP_Settings.defaultFontAsset;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color32(231, 64, 74, 255);
            text.fontSize = 54f;
            text.enableAutoSizing = true;
            text.fontSizeMin = 28f;
            text.fontSizeMax = 54f;
            text.richText = false;
            text.raycastTarget = false;
            if (amplitude > 0f) text.OnPreRenderText += CaptureTextMesh;
            text.text = caption;
            return group;
        }

        protected override void OnBlackFrame()
        {
            waveStart = Time.unscaledTime;
            waveStarted = true;
            if (text != null && amplitude > 0f) text.ForceMeshUpdate();
            if (!keepBlack) return;

            VNAPI.UpdateBGData("black");
            EventCenter.GetInstance().EventTrigger(VNGameEvents.ChangeBackground, "black");
        }

        protected override void UpdateCustomContent()
        {
            if (text == null || restMesh == null) return;
            ApplyWave(text.textInfo);
            text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }

        private void CaptureTextMesh(TMP_TextInfo textInfo)
        {
            restMesh = textInfo.CopyMeshInfoVertexData();
            float left = float.PositiveInfinity;
            float right = float.NegativeInfinity;
            for (int i = 0; i < textInfo.characterCount; i++)
            {
                TMP_CharacterInfo character = textInfo.characterInfo[i];
                if (!character.isVisible) continue;
                Vector3[] vertices = restMesh[character.materialReferenceIndex].vertices;
                left = Mathf.Min(left, vertices[character.vertexIndex].x);
                right = Mathf.Max(right, vertices[character.vertexIndex + 2].x);
            }

            if (left >= right)
            {
                restMesh = null;
                return;
            }

            waveOriginX = left;
            waveNumber = 2f * Mathf.PI * WavesAcrossText / (right - left);
            if (waveStarted) ApplyWave(textInfo);
        }

        private void ApplyWave(TMP_TextInfo textInfo)
        {
            float timePhase = (Time.unscaledTime - waveStart) * (2f * Mathf.PI / period);
            for (int i = 0; i < textInfo.characterCount; i++)
            {
                TMP_CharacterInfo character = textInfo.characterInfo[i];
                if (!character.isVisible) continue;

                Vector3[] source = restMesh[character.materialReferenceIndex].vertices;
                Vector3[] target = textInfo.meshInfo[character.materialReferenceIndex].vertices;
                for (int corner = character.vertexIndex; corner < character.vertexIndex + 4; corner++)
                {
                    Vector3 vertex = source[corner];
                    float depth = amplitude * Mathf.Sin((vertex.x - waveOriginX) * waveNumber - timePhase);
                    // Overlay Canvas 没有透视投影，从略微倾斜的视角表现 Z 轴的前后起伏。
                    float scale = ProjectionDistance / (ProjectionDistance - depth);
                    target[corner] = new Vector3(vertex.x * scale, (vertex.y + depth * ViewTilt) * scale,
                        vertex.z + depth);
                }
            }
        }
    }
}
