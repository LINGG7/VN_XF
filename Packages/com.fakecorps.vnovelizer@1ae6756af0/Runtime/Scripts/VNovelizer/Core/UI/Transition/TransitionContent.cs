using UnityEngine;

namespace VNovelizer.Core.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public sealed class TransitionContent : MonoBehaviour
    {
        [Header("过渡设置（秒）")]
        [Min(0.01f)] public float fadeDuration = 1f;
        [Min(0f)] public float holdDuration = 4.5f;
        [Tooltip("内容开始渐入时播放；命令第七个参数可覆盖此值。")]
        public string defaultSoundName = "";
        public Vector2 designSize = new Vector2(1920f, 1080f);

        public CanvasGroup Group => GetComponent<CanvasGroup>();
        public float FadeDuration => Mathf.Max(0.01f, fadeDuration);
        public float HoldDuration => Mathf.Max(0f, holdDuration);
    }
}
