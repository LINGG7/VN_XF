using UnityEngine;
using UnityEngine.UI;

namespace VNovelizer.Core.UI
{
    /// <summary>Draws the soft red lights in one UI mesh behind the dialogue.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RedFloatLights : MaskableGraphic
    {
        private const int Sides = 12;
        private const float DirectionStep = 2f * Mathf.PI / Sides;

        [SerializeField, Range(1, 64)] private int lightCount = 24;
        [SerializeField] private Vector2 diameterRange = new Vector2(15f, 30f);
        [SerializeField] private int seed = 62;

        private struct Light
        {
            public Vector2 Origin;
            public float Diameter;
            public float Phase;
            public float Speed;
            public float Brightness;
        }

        private Light[] lights;
        private Image background;
        private CanvasRenderer lightRenderer;
        private float startTime;

        protected override void OnEnable()
        {
            // Prefabs saved before the requirement can lack the renderer.
            if (!TryGetComponent(out lightRenderer) && Application.isPlaying && gameObject.scene.IsValid())
                lightRenderer = gameObject.AddComponent<CanvasRenderer>();
            base.OnEnable();
        }

        public void Begin(Image backgroundImage)
        {
            background = backgroundImage;
            startTime = Time.unscaledTime;
            SetVerticesDirty();
        }

        private void LateUpdate()
        {
            if (background == null || lightRenderer == null) return;
            lightRenderer.SetAlpha(background.color.a);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (lights == null || lights.Length != lightCount) InitializeLights();

            Rect rect = rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f) return;
            float scale = rect.height / 1080f;
            float elapsed = Time.unscaledTime - startTime;
            float visibility = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.65f));
            foreach (Light light in lights)
            {
                float phase = light.Phase + elapsed * light.Speed;
                Vector2 normalized = light.Origin + new Vector2(Mathf.Sin(phase) * 0.026f,
                    Mathf.Cos(phase * 0.77f + light.Phase) * 0.037f);
                Vector2 center = Rect.NormalizedToPoint(rect, normalized);
                float alpha = visibility * light.Brightness * (0.78f + 0.22f * Mathf.Sin(phase * 1.2f));
                DrawLight(vertices, center, light.Diameter * scale * 0.5f, alpha * color.a);
            }
        }

        private void InitializeLights()
        {
            lights = new Light[lightCount];
            var random = new System.Random(seed);
            const int columns = 6;
            int rows = Mathf.CeilToInt(lightCount / (float)columns);
            for (int i = 0; i < lightCount; i++)
            {
                float x = (i % columns + RandomRange(random, 0.2f, 0.8f)) / columns;
                float y = (i / columns + RandomRange(random, 0.2f, 0.8f)) / rows;
                lights[i] = new Light
                {
                    Origin = new Vector2(Mathf.Lerp(0.05f, 0.95f, x), Mathf.Lerp(0.08f, 0.92f, y)),
                    Diameter = RandomRange(random, diameterRange.x, diameterRange.y),
                    Phase = RandomRange(random, 0f, 2f * Mathf.PI),
                    Speed = RandomRange(random, 0.24f, 0.63f),
                    Brightness = RandomRange(random, 0.48f, 0.96f)
                };
            }
        }

        private static float RandomRange(System.Random random, float min, float max)
        {
            return Mathf.Lerp(min, max, (float)random.NextDouble());
        }

        private static void DrawLight(VertexHelper mesh, Vector2 center, float radius, float alpha)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(center, new Color(1f, 0.37f, 0.32f, alpha), Vector2.zero);
            for (int i = 0; i < Sides; i++)
            {
                float angle = i * DirectionStep;
                Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                mesh.AddVert(center + offset * 0.33f, new Color(1f, 0.12f, 0.14f, alpha * 0.8f), Vector2.zero);
                mesh.AddVert(center + offset, new Color(0.8f, 0.015f, 0.035f, 0f), Vector2.zero);
            }

            for (int i = 0; i < Sides; i++)
            {
                int inner = start + 1 + i * 2;
                int nextInner = start + 1 + ((i + 1) % Sides) * 2;
                mesh.AddTriangle(start, inner, nextInner);
                mesh.AddTriangle(inner, inner + 1, nextInner);
                mesh.AddTriangle(inner + 1, nextInner + 1, nextInner);
            }
        }
    }
}
