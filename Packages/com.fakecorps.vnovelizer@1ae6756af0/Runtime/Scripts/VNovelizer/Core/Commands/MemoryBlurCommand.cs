using System;
using System.Collections;
using System.Globalization;
using UnityEngine;
using VNovelizer.Core.API;

namespace VNovelizer.Core.Commands
{
    /// <summary>Loads a background with a persistent soft-focus filter.</summary>
    public sealed class MemoryBlurCommand : BgFadeCommand
    {
        private const string StatePrefix = "memoryblur:";

        public override string CommandName => "memoryblur";

        public override IEnumerator ExecuteAsync(string args)
        {
            string[] parts = (args ?? "").Split(',');
            string background = parts[0].Trim();
            if (background.Length == 0) yield break;
            float radius = GetRadius(parts);
            float fade = Mathf.Max(0.01f, ReadNumber(parts, 2, 1f));
            yield return FadeToBackground(background, EncodeBackground(background, radius), fade, radius);
        }

        public override void Simulate(string args)
        {
            string[] parts = (args ?? "").Split(',');
            string background = parts[0].Trim();
            if (background.Length > 0) VNAPI.UpdateBGData(EncodeBackground(background, GetRadius(parts)));
        }

        private static float GetRadius(string[] parts)
        {
            return Mathf.Clamp(ReadNumber(parts, 1, 8f), 0f, 24f);
        }

        private static float ReadNumber(string[] parts, int index, float fallback)
        {
            if (index < parts.Length &&
                float.TryParse(parts[index], NumberStyles.Float, CultureInfo.InvariantCulture, out float value) &&
                !float.IsInfinity(value) && value >= 0f)
                return value;
            return fallback;
        }

        private static string EncodeBackground(string background, float radius)
        {
            return radius > 0f ? StatePrefix + radius.ToString(CultureInfo.InvariantCulture) + "|" + background : background;
        }

        internal static string DecodeBackground(string state, out float radius)
        {
            radius = 0f;
            if (string.IsNullOrEmpty(state) || !state.StartsWith(StatePrefix, StringComparison.Ordinal))
                return state;

            int divider = state.IndexOf('|', StatePrefix.Length);
            if (divider <= StatePrefix.Length || divider + 1 >= state.Length ||
                !float.TryParse(state.Substring(StatePrefix.Length, divider - StatePrefix.Length),
                    NumberStyles.Float, CultureInfo.InvariantCulture, out float amount) ||
                float.IsNaN(amount) || float.IsInfinity(amount))
                return state;

            radius = Mathf.Clamp(amount, 0f, 24f);
            return state.Substring(divider + 1);
        }
    }
}
