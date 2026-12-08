using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

[DisallowMultipleComponent]
internal sealed class SceneImageCenterCrop : BaseMeshEffect
{
    internal static bool TryApplyTo(Image image)
    {
        if (image.type != Image.Type.Simple || image.useSpriteMesh)
        {
            return false;
        }

        image.preserveAspect = false;
        if (!image.TryGetComponent<SceneImageCenterCrop>(out _))
        {
            image.gameObject.AddComponent<SceneImageCenterCrop>();
        }

        return true;
    }

    public override void ModifyMesh(VertexHelper vertices)
    {
        if (!IsActive() || vertices.currentVertCount != 4 || !(graphic is Image image) ||
            image.preserveAspect || image.type != Image.Type.Simple || image.useSpriteMesh)
        {
            return;
        }

        Sprite sprite = image.overrideSprite;
        if (sprite == null)
        {
            return;
        }

        Rect frame = image.GetPixelAdjustedRect();
        Rect source = sprite.rect;
        if (frame.width <= 0f || frame.height <= 0f || source.width <= 0f || source.height <= 0f)
        {
            return;
        }

        float aspectScale = (frame.width / frame.height) / (source.width / source.height);
        if (Mathf.Approximately(aspectScale, 1f))
        {
            return;
        }

        // Shrink the sampled region around the sprite center while keeping the quad fixed.
        float scaleU = Mathf.Min(1f, aspectScale);
        float scaleV = Mathf.Min(1f, 1f / aspectScale);
        Vector4 spriteUV = DataUtility.GetOuterUV(sprite);
        float centerU = (spriteUV.x + spriteUV.z) * 0.5f;
        float centerV = (spriteUV.y + spriteUV.w) * 0.5f;

        UIVertex vertex = default;
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            vertex.uv0.x = Mathf.Lerp(centerU, vertex.uv0.x, scaleU);
            vertex.uv0.y = Mathf.Lerp(centerV, vertex.uv0.y, scaleV);
            vertices.SetUIVertex(vertex, i);
        }
    }
}
