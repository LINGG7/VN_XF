using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace VNStoryEditor
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class StoryGraphLines : MaskableGraphic
    {
        internal struct Stroke
        {
            public Vector2 Start;
            public Vector2 End;
            public Color Color;
            public float BendX;
            public float BendY;
            public bool SideRoute;
        }

        private IReadOnlyList<Stroke> strokes;

        internal void Render(IReadOnlyList<Stroke> value)
        {
            strokes = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (strokes == null) return;
            foreach (Stroke stroke in strokes)
            {
                Vector2 start = stroke.Start;
                Vector2 end = stroke.End;
                if (!stroke.SideRoute)
                {
                    Vector2 turn = new Vector2(start.x, stroke.BendY);
                    Vector2 turnEnd = new Vector2(end.x, stroke.BendY);
                    AddLine(mesh, start, turn, stroke.Color);
                    AddLine(mesh, turn, turnEnd, stroke.Color);
                    AddLine(mesh, turnEnd, end, stroke.Color);
                }
                else
                {
                    Vector2 a = start + new Vector2(0, -17);
                    Vector2 b = new Vector2(stroke.BendX, a.y);
                    Vector2 c = new Vector2(stroke.BendX, end.y + 17);
                    Vector2 d = new Vector2(end.x, c.y);
                    AddLine(mesh, start, a, stroke.Color);
                    AddLine(mesh, a, b, stroke.Color);
                    AddLine(mesh, b, c, stroke.Color);
                    AddLine(mesh, c, d, stroke.Color);
                    AddLine(mesh, d, end, stroke.Color);
                }
                int tip = mesh.currentVertCount;
                mesh.AddVert(end, stroke.Color, Vector2.zero);
                mesh.AddVert(end + new Vector2(-5, 8), stroke.Color, Vector2.zero);
                mesh.AddVert(end + new Vector2(5, 8), stroke.Color, Vector2.zero);
                mesh.AddTriangle(tip, tip + 1, tip + 2);
            }
        }

        private static void AddLine(VertexHelper mesh, Vector2 start, Vector2 end, Color tint)
        {
            Vector2 segment = end - start;
            if (segment.sqrMagnitude < 0.01f) return;
            Vector2 normal = Vector2.Perpendicular(segment).normalized * 1.35f;
            int first = mesh.currentVertCount;
            mesh.AddVert(start + normal, tint, Vector2.zero);
            mesh.AddVert(start - normal, tint, Vector2.zero);
            mesh.AddVert(end - normal, tint, Vector2.zero);
            mesh.AddVert(end + normal, tint, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
