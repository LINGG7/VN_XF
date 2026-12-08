using UnityEngine;
using UnityEngine.UI;

namespace VNovelizer.Core.UI
{
    [RequireComponent(typeof(CanvasRenderer), typeof(Image))]
    public sealed class MemoryBlurOverlay : MonoBehaviour
    {
        private static readonly int BlurRadius = Shader.PropertyToID("_BlurRadius");
        [SerializeField] private Shader blurShader;

        private Image layer;
        private Image background;
        private Material material;
        private bool backgroundWasEnabled;

        public bool Show(Image source, float radius)
        {
            if (source == null || source.sprite == null || blurShader == null || !blurShader.isSupported)
                return false;

            if (layer == null) layer = GetComponent<Image>();
            if (material == null)
            {
                material = new Material(blurShader);
                layer.material = material;
            }

            if (background != source)
            {
                RestoreBackground();
                background = source;
                backgroundWasEnabled = source.enabled;
            }

            layer.sprite = source.sprite;
            layer.preserveAspect = source.preserveAspect;
            layer.color = source.color;
            material.SetFloat(BlurRadius, radius);
            gameObject.SetActive(true);
            // The filter draws the image itself. Hide the sharp draw so only one image is blended during a fade.
            source.enabled = false;
            return true;
        }

        public void Hide()
        {
            RestoreBackground();
            gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (background != null && layer.color != background.color)
                layer.color = background.color;
        }

        private void RestoreBackground()
        {
            if (background != null) background.enabled = backgroundWasEnabled;
            background = null;
        }

        private void OnDestroy()
        {
            RestoreBackground();
            if (material == null) return;
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
        }
    }
}
