using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
internal sealed class ScenePhotoFrameOpening : BaseMeshEffect
{
    private readonly List<UIVertex> triangles = new List<UIVertex>();
    private readonly UIVertex[] strip = new UIVertex[4];
    private Image photo;

    internal void SetPhoto(Image value)
    {
        if (photo == value) return;
        photo = value;
        graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vertices)
    {
        if (!IsActive() || photo == null || !(graphic is Image frame) ||
            frame.overrideSprite != null || vertices.currentIndexCount < 6)
        {
            return;
        }

        Rect outer = frame.GetPixelAdjustedRect();
        Rect photoRect = photo.GetPixelAdjustedRect();
        Vector2 photoMin = frame.rectTransform.InverseTransformPoint(photo.rectTransform.TransformPoint(photoRect.min));
        Vector2 photoMax = frame.rectTransform.InverseTransformPoint(photo.rectTransform.TransformPoint(photoRect.max));
        float left = Mathf.Max(outer.xMin, photoMin.x);
        float right = Mathf.Min(outer.xMax, photoMax.x);
        float bottom = Mathf.Max(outer.yMin, photoMin.y);
        float top = Mathf.Min(outer.yMax, photoMax.y);
        if (left >= right || bottom >= top) return;

        // Unity's Shadow prepends its geometry and leaves the original panel quad last.
        triangles.Clear();
        vertices.GetUIVertexStream(triangles);
        int panelStart = triangles.Count - 6;
        UIVertex style = triangles[panelStart];
        triangles.RemoveRange(panelStart, 6);
        vertices.Clear();
        vertices.AddUIVertexTriangleStream(triangles);

        AddStrip(vertices, style, outer.xMin, outer.yMin, outer.xMax, bottom);
        AddStrip(vertices, style, outer.xMin, top, outer.xMax, outer.yMax);
        AddStrip(vertices, style, outer.xMin, bottom, left, top);
        AddStrip(vertices, style, right, bottom, outer.xMax, top);
    }

    private void AddStrip(VertexHelper vertices, UIVertex style, float xMin, float yMin, float xMax, float yMax)
    {
        if (xMin >= xMax || yMin >= yMax) return;

        for (int i = 0; i < strip.Length; i++) strip[i] = style;
        strip[0].position = new Vector3(xMin, yMin);
        strip[1].position = new Vector3(xMin, yMax);
        strip[2].position = new Vector3(xMax, yMax);
        strip[3].position = new Vector3(xMax, yMin);
        vertices.AddUIVertexQuad(strip);
    }
}
