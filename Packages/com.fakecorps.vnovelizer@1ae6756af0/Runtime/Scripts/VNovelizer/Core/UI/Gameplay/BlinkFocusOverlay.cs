using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace VNovelizer.Core.UI
{
    [RequireComponent(typeof(CanvasRenderer), typeof(Image))]
    public sealed class BlinkFocusOverlay : MonoBehaviour
    {
        private static readonly int Opening = Shader.PropertyToID("_Opening");
        private static readonly int BlurRadius = Shader.PropertyToID("_BlurRadius");
        private static readonly int SpriteUV = Shader.PropertyToID("_SpriteUV");

        [SerializeField] private Shader effectShader;
        private Image image;
        private Material effectMaterial;

        public bool Begin()
        {
            image = GetComponent<Image>();
            if (effectShader == null || !effectShader.isSupported)
            {
                Debug.LogWarning("[BlinkFocus] 眨眼 Shader 不可用，直接显示背景。");
                return false;
            }

            effectMaterial = new Material(effectShader);
            image.maskable = false;
            image.raycastTarget = false;
            image.material = effectMaterial;
            image.sprite = null;
            SetState(0f, 0f);
            return true;
        }

        public void ShowBackground(Image background)
        {
            image.sprite = background.sprite;
            image.color = background.color;
            effectMaterial.SetVector(SpriteUV, DataUtility.GetOuterUV(background.sprite));
        }

        public void SetState(float opening, float blurRadius)
        {
            effectMaterial.SetFloat(Opening, opening);
            effectMaterial.SetFloat(BlurRadius, blurRadius);
        }

        private void OnDestroy()
        {
            if (effectMaterial == null) return;
            if (Application.isPlaying) Destroy(effectMaterial);
            else DestroyImmediate(effectMaterial);
        }
    }
}
