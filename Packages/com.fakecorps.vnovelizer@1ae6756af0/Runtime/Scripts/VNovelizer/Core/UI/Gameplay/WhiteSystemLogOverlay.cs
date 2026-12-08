using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace VNovelizer.Core.UI
{
    public sealed class WhiteSystemLogOverlay : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI caption;
        [SerializeField, Min(0.05f)] private float lineInterval = 0.32f;

        private readonly List<int> lineEnds = new List<int>();
        private int lineBreakCount;
        private int pauseCharacterCount;
        private int pauseLineBreakCount;
        private float pauseDuration;

        private float LineInterval => Mathf.Max(0.05f, lineInterval);
        public int LineCount => lineEnds.Count;

        public bool Prepare(string text, TMP_FontAsset font, string pauseAfter = null, float pauseSeconds = 0f)
        {
            TMP_FontAsset effectiveFont = font != null ? font : TMP_Settings.defaultFontAsset;
            if (caption == null || effectiveFont == null) return false;

            caption.font = effectiveFont;
            caption.horizontalAlignment = HorizontalAlignmentOptions.Left;
            caption.useMaxVisibleDescender = false;
            caption.OnPreRenderText -= CenterTextBlock;
            caption.OnPreRenderText += CenterTextBlock;
            caption.text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            caption.maxVisibleCharacters = 0;
            caption.ForceMeshUpdate();

            // Respect original line breaks even if a line wraps on a narrow screen.
            lineEnds.Clear();
            pauseCharacterCount = 0;
            pauseLineBreakCount = 0;
            int markerStart = string.IsNullOrEmpty(pauseAfter)
                ? -1
                : caption.text.IndexOf(pauseAfter, StringComparison.Ordinal);
            int markerEnd = markerStart >= 0 ? markerStart + pauseAfter.Length : -1;
            TMP_TextInfo info = caption.textInfo;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo character = info.characterInfo[i];
                bool isLineBreak = character.character == '\n';
                if (isLineBreak) lineEnds.Add(i + 1);
                if (character.index < markerEnd)
                {
                    pauseCharacterCount = i + 1;
                    if (isLineBreak) pauseLineBreakCount++;
                }
            }
            pauseDuration = pauseCharacterCount > 0 && pauseCharacterCount < info.characterCount ? pauseSeconds : 0f;
            lineBreakCount = lineEnds.Count;
            if (lineEnds.Count == 0 || lineEnds[lineEnds.Count - 1] < info.characterCount)
                lineEnds.Add(info.characterCount);
            return true;
        }

        private void CenterTextBlock(TMP_TextInfo info)
        {
            // TMP lays out the whole caption even while the typewriter hides some glyphs.
            float left = float.PositiveInfinity;
            float right = float.NegativeInfinity;
            for (int i = 0; i < info.lineCount; i++)
            {
                TMP_LineInfo line = info.lineInfo[i];
                if (line.visibleCharacterCount == 0) continue;
                left = Mathf.Min(left, line.lineExtents.min.x);
                right = Mathf.Max(right, line.lineExtents.max.x);
            }

            if (right <= left) return;
            Vector4 margin = caption.margin;
            float center = caption.rectTransform.rect.center.x + (margin.x - margin.z) * 0.5f;
            float shift = center - (left + right) * 0.5f;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo character = info.characterInfo[i];
                if (!character.isVisible) continue;
                Vector3[] vertices = info.meshInfo[character.materialReferenceIndex].vertices;
                for (int corner = 0; corner < 4; corner++)
                    vertices[character.vertexIndex + corner].x += shift;
            }
        }

        private void OnDestroy()
        {
            if (caption != null) caption.OnPreRenderText -= CenterTextBlock;
        }

        public float GetTypingDuration(float secondsPerCharacter)
        {
            int characterCount = caption.textInfo.characterCount - lineBreakCount;
            return characterCount * secondsPerCharacter + (LineCount - 1) * LineInterval + pauseDuration;
        }

        public void RevealAtTime(float elapsed, float secondsPerCharacter)
        {
            int minimumVisibleCharacters = 0;
            if (pauseDuration > 0f)
            {
                float pauseStart = (pauseCharacterCount - pauseLineBreakCount) * secondsPerCharacter +
                    pauseLineBreakCount * LineInterval;
                if (elapsed >= pauseStart)
                {
                    if (elapsed < pauseStart + pauseDuration)
                    {
                        caption.maxVisibleCharacters = pauseCharacterCount;
                        return;
                    }
                    elapsed -= pauseDuration;
                    minimumVisibleCharacters = pauseCharacterCount;
                }
            }

            int start = 0;
            for (int i = 0; i < lineEnds.Count; i++)
            {
                int end = lineEnds[i];
                int visibleEnd = i < lineBreakCount ? end - 1 : end;
                float typingTime = (visibleEnd - start) * secondsPerCharacter;
                if (elapsed < typingTime)
                {
                    caption.maxVisibleCharacters = Mathf.Max(minimumVisibleCharacters,
                        start + Mathf.FloorToInt(elapsed / secondsPerCharacter));
                    return;
                }

                elapsed -= typingTime;
                if (elapsed < LineInterval)
                {
                    caption.maxVisibleCharacters = Mathf.Max(minimumVisibleCharacters, end);
                    return;
                }

                elapsed -= LineInterval;
                start = end;
            }

            RevealLines(LineCount);
        }

        public void RevealLines(int count)
        {
            int shown = Mathf.Clamp(count, 0, lineEnds.Count);
            caption.maxVisibleCharacters = shown == 0 ? 0 : lineEnds[shown - 1];
        }
    }
}
