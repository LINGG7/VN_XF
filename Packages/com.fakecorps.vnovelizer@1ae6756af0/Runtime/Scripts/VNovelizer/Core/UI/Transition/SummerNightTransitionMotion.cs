using UnityEngine;

namespace VNovelizer.Core.UI
{
    /// <summary>预制体中的独立可调动画；座舱绕轮心运动并保持竖直。</summary>
    public sealed class SummerNightTransitionMotion : MonoBehaviour
    {
        [Header("摩天轮")]
        public RectTransform rotor;
        public RectTransform[] cabins = new RectTransform[0];
        public float degreesPerSecond = 10f;
        [Header("落日光晕")]
        public CanvasGroup glow;
        [Range(0f, 1f)] public float glowMinimum = 0.7f;
        [Range(0f, 1f)] public float glowMaximum = 0.95f;
        [Min(0f)] public float glowCyclesPerSecond = 0.2f;
        [Header("薄云")]
        public RectTransform cloud;
        public Vector2 cloudOrigin = new Vector2(-350f, -100f);
        public float cloudDrift = 40f;
        [Header("光点")]
        public RectTransform[] particles = new RectTransform[0];
        [Min(0.1f)] public float particleCycle = 8f;
        public float particleRise = 270f;

        private float elapsed;

        private void OnEnable()
        {
            elapsed = 0f;
            Evaluate(0f);
        }

        private void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            Evaluate(elapsed);
        }

        // 确定性预览入口，不修改任何素材或场景资产。
        public void Evaluate(float time)
        {
            if (rotor != null)
            {
                rotor.localRotation = Quaternion.Euler(0f, 0f, -degreesPerSecond * time);
                foreach (RectTransform cabin in cabins)
                    if (cabin != null) cabin.localRotation = Quaternion.Inverse(rotor.localRotation);
            }
            if (glow != null)
                glow.alpha = Mathf.Lerp(glowMinimum, glowMaximum,
                    0.5f + 0.5f * Mathf.Sin(time * glowCyclesPerSecond * Mathf.PI * 2f));
            if (cloud != null)
                cloud.anchoredPosition = cloudOrigin + new Vector2(Mathf.Sin(time * 0.11f) * cloudDrift, 0f);
            for (int i = 0; i < particles.Length; i++)
            {
                RectTransform particle = particles[i];
                if (particle == null) continue;
                float cycle = Mathf.Repeat(time / Mathf.Max(0.1f, particleCycle) + i * 0.137f, 1f);
                particle.anchoredPosition = new Vector2(-770f + (i * 173) % 1480 + Mathf.Sin(time * 0.3f + i) * 10f,
                    -310f + particleRise * cycle + (i % 3) * 80f);
                CanvasGroup group = particle.GetComponent<CanvasGroup>();
                if (group != null) group.alpha = Mathf.Sin(cycle * Mathf.PI) * 0.5f;
            }
        }
    }
}
