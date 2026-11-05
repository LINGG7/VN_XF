using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

// Draws the two halves of the painted book separately without changing the source texture.
[RequireComponent(typeof(CanvasRenderer))]
public class GalleryBookArtwork : MaskableGraphic
{
    public Texture artwork;
    public Vector2[] outline;
    // Optional per-vertex atlas coordinates, independent from the authored page
    // boundary, so repaired artwork can retain the existing book/spine layout.
    public Vector2[] artworkUVs;
    // When supplied, draw only the strip between the page and the outer binding.
    // This keeps the source leather and stacked sheets without drawing its desk.
    public Vector2[] innerOutline;
    public Vector2[] innerArtworkUVs;
    public override Texture mainTexture => artwork != null ? artwork : Texture2D.whiteTexture;

    // Runtime-only geometry. Both faces use the same surface, with independent
    // atlas UVs and opposite winding; the authored prefab stays flat.
    public sealed class CurlGeometry
    {
        internal Vector2[] front, back, frontUV, backUV;
        internal Vector2 hinge, axis, outward;
        internal float width, height;
        internal bool reverseWinding;
        internal readonly Dictionary<int,CurlGrid> grids = new Dictionary<int,CurlGrid>();
    }
    internal sealed class CurlGrid
    {
        internal Vector2[] front,back,frontUV,backUV;
        internal Vector3[] deformed;
        internal float[] light;
        internal int[] triangles;
        internal float progress = float.NaN;
    }
    CurlGeometry curl;
    float curlProgress;
    bool curlBack;
    int curlRadial = 48, curlAlongEdge = 8;
    public bool IsCurled => curl != null;
    float rigidEdgeDepth;
    public void SetRigidEdge(float depth) { rigidEdgeDepth = Mathf.Max(0, depth); SetVerticesDirty(); }

    public static CurlGeometry CreateCurlGeometry(GalleryBookArtwork front, GalleryBookArtwork back,
        Vector2 spineTop, Vector2 spineBottom, bool forward)
    {
        return CreateCurlGeometry(front.rectTransform.rect, front.outline, front.artworkUVs,
            back.outline, back.artworkUVs, spineTop, spineBottom, forward);
    }

    internal static CurlGeometry CreateCurlGeometry(Rect rect, Vector2[] frontOutline, Vector2[] frontUV,
        Vector2[] backOutline, Vector2[] backUV, Vector2 spineTop, Vector2 spineBottom, bool forward)
    {
        Vector2 hinge = new Vector2(rect.xMin + spineTop.x, rect.yMax - spineTop.y);
        Vector2 axis = (new Vector2(spineTop.x - spineBottom.x, spineBottom.y - spineTop.y)).normalized;
        var geometry = new CurlGeometry { hinge = hinge, axis = axis,
            outward = new Vector2(axis.y, -axis.x) * (forward ? 1 : -1), reverseWinding = !forward,
            height = Vector2.Distance(spineTop, spineBottom) };
        List<Vector2> a, b, au, bu;
        Boundary(rect, frontOutline, frontUV, spineTop, spineBottom, out a, out au);
        Boundary(rect, backOutline, backUV, spineTop, spineBottom, out b, out bu);
        // Reflect the destination into the source half before bending it.
        for (int i = 0; i < b.Count; i++)
        {
            Vector2 delta = b[i] - hinge;
            b[i] = hinge + 2 * Vector2.Dot(delta, axis) * axis - delta;
        }
        float[] at = BoundaryTimes(a), bt = BoundaryTimes(b);
        var times = new List<float>(at); times.AddRange(bt); times.Sort();
        for (int i = times.Count - 1; i > 0; i--)
            if (Mathf.Abs(times[i] - times[i - 1]) < .000001f) times.RemoveAt(i);
        int count = times.Count;
        geometry.front = new Vector2[count]; geometry.back = new Vector2[count];
        geometry.frontUV = new Vector2[count]; geometry.backUV = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            SampleBoundary(a, au, at, times[i], out geometry.front[i], out geometry.frontUV[i]);
            SampleBoundary(b, bu, bt, times[i], out geometry.back[i], out geometry.backUV[i]);
            geometry.width = Mathf.Max(geometry.width, Vector2.Dot(geometry.front[i] - hinge, geometry.outward),
                Vector2.Dot(geometry.back[i] - hinge, geometry.outward));
        }
        geometry.width = Mathf.Max(1, geometry.width);
        return geometry;
    }

    static void Boundary(Rect rect, Vector2[] outline, Vector2[] artworkUVs, Vector2 top, Vector2 bottom,
        out List<Vector2> points, out List<Vector2> uvs)
    {
        int first = 0, last = 0;
        float topError = float.MaxValue, bottomError = float.MaxValue;
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 design = Vector2.Scale(outline[i], rect.size);
            float a = (design - top).sqrMagnitude, b = (design - bottom).sqrMagnitude;
            if (a < topError) { first = i; topError = a; }
            if (b < bottomError) { last = i; bottomError = b; }
        }
        // Take the long path around the outside, excluding the hinge edge.
        int step = (first + 1) % outline.Length == last ? -1 : 1;
        points = new List<Vector2>(); uvs = new List<Vector2>();
        for (int i = first; ; i = (i + step + outline.Length) % outline.Length)
        {
            Vector2 p = outline[i];
            points.Add(new Vector2(rect.xMin + p.x * rect.width, rect.yMax - p.y * rect.height));
            uvs.Add(artworkUVs != null && artworkUVs.Length == outline.Length ? artworkUVs[i] : p);
            if (i == last) break;
        }
    }

    static float[] BoundaryTimes(List<Vector2> points)
    {
        var times = new float[points.Count];
        for (int i = 1; i < times.Length; i++) times[i] = times[i - 1] + Vector2.Distance(points[i - 1], points[i]);
        float length = Mathf.Max(.001f, times[times.Length - 1]);
        for (int i = 1; i < times.Length; i++) times[i] /= length;
        return times;
    }

    static void SampleBoundary(List<Vector2> points, List<Vector2> uvs, float[] times, float t,
        out Vector2 point, out Vector2 uv)
    {
        int i = 0;
        while (i < times.Length - 2 && times[i + 1] < t) i++;
        float blend = Mathf.InverseLerp(times[i], times[i + 1], t);
        point = Vector2.Lerp(points[i], points[i + 1], blend);
        uv = Vector2.Lerp(uvs[i], uvs[i + 1], blend);
    }

    public void SetCurl(CurlGeometry geometry, float progress, bool backside, int radialSegments = 48, int edgeSegments = 8)
    {
        progress = Mathf.Clamp01(progress);radialSegments = Mathf.Clamp(radialSegments,12,48);edgeSegments = Mathf.Clamp(edgeSegments,2,8);
        if(curl==geometry && curlProgress==progress && curlBack==backside && curlRadial==radialSegments && curlAlongEdge==edgeSegments)return;
        curl = geometry; curlProgress = progress; curlBack = backside;
        curlRadial = radialSegments; curlAlongEdge = edgeSegments;
        SetVerticesDirty();
    }

    public void ClearCurl() { if (curl == null) return; curl = null; SetVerticesDirty(); }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (rigidEdgeDepth > 0) { PopulateRigidEdge(vh); return; }
        if (curl != null) { PopulateCurl(vh); return; }
        if (outline == null || outline.Length < 3) return;
        Rect r = rectTransform.rect;
        if (innerOutline != null && innerOutline.Length == outline.Length &&
            innerArtworkUVs != null && innerArtworkUVs.Length == outline.Length &&
            artworkUVs != null && artworkUVs.Length == outline.Length)
        {
            for (int i = 0; i < outline.Length; i++)
            {
                Add(vh, outline[i], artworkUVs[i], r);
                Add(vh, innerOutline[i], innerArtworkUVs[i], r);
            }
            for (int i = 0; i < outline.Length; i++)
            {
                int next = (i + 1) % outline.Length;
                vh.AddTriangle(i * 2, next * 2, i * 2 + 1);
                vh.AddTriangle(i * 2 + 1, next * 2, next * 2 + 1);
            }
            return;
        }
        Vector2 center = Vector2.zero;
        Vector2 uvCenter = Vector2.zero;
        bool mapped = artworkUVs != null && artworkUVs.Length == outline.Length;
        foreach (var point in outline) center += point;
        center /= outline.Length;
        for (int i = 0; i < outline.Length; i++) uvCenter += mapped ? artworkUVs[i] : outline[i];
        uvCenter /= outline.Length;
        Add(vh, center, uvCenter, r);
        for (int i = 0; i < outline.Length; i++) Add(vh, outline[i], mapped ? artworkUVs[i] : outline[i], r);
        for (int i = 0; i < outline.Length; i++) vh.AddTriangle(0, i + 1, (i + 1) % outline.Length + 1);
    }

    void PopulateRigidEdge(VertexHelper vh)
    {
        if (outline == null || outline.Length < 3) return;
        Rect rect = rectTransform.rect;
        Vector2 center = Vector2.zero;float area = 0;
        for (int i = 0; i < outline.Length; i++)
        {
            center += outline[i];var a = outline[i];var b = outline[(i + 1) % outline.Length];
            area += a.x * -b.y - b.x * -a.y;
        }
        center /= outline.Length;
        center = new Vector2(rect.xMin + center.x * rect.width, rect.yMax - center.y * rect.height);
        float[] depths = { 0, .07f, .16f, .84f, .94f, 1 };
        Color[] tones = { new Color(.12f,.16f,.18f),new Color(.38f,.37f,.29f),new Color(.38f,.32f,.23f),
            new Color(.27f,.23f,.18f),new Color(.17f,.22f,.25f),new Color(.47f,.40f,.25f) };
        for (int edge = 0; edge < outline.Length; edge++)
        {
            Vector2 u = outline[edge],v = outline[(edge + 1) % outline.Length];
            Vector2 a = new Vector2(rect.xMin + u.x * rect.width, rect.yMax - u.y * rect.height);
            Vector2 b = new Vector2(rect.xMin + v.x * rect.width, rect.yMax - v.y * rect.height);
            Vector2 direction = (b - a).normalized;
            Vector2 normal = new Vector2(direction.y, -direction.x) * (area >= 0 ? 1 : -1);
            float light = .8f + .2f * Vector2.Dot(normal, new Vector2(.3f,.954f));
            for (int band = 0; band < depths.Length - 1; band++)
            {
                int start = vh.currentVertCount;
                for (int corner = 0; corner < 4; corner++)
                {
                    bool upper = corner >= 2;
                    int ring = band + (upper ? 1 : 0);
                    Vector2 p = corner == 0 || corner == 3 ? a : b;
                    if (ring > 0 && ring < depths.Length - 1) p += (p - center).normalized * 1.4f;
                    var vertex = UIVertex.simpleVert;
                    vertex.position = new Vector3(p.x,p.y,rigidEdgeDepth * depths[ring]);
                    vertex.uv0 = new Vector2(.5f,.5f);
                    Color shade = tones[ring];vertex.color = new Color(shade.r*light,shade.g*light,shade.b*light,1);
                    vh.AddVert(vertex);
                }
                if (area >= 0) { vh.AddTriangle(start,start+1,start+2);vh.AddTriangle(start,start+2,start+3); }
                else { vh.AddTriangle(start,start+2,start+1);vh.AddTriangle(start,start+3,start+2); }
            }
        }
    }

    static CurlGrid GetCurlGrid(CurlGeometry geometry,int radial,int alongEdge)
    {
        int key=radial*16+alongEdge;
        if(geometry.grids.TryGetValue(key,out var cached))return cached;
        int count=geometry.front.Length,vertices=count*(radial+1)*(alongEdge+1);
        var grid=new CurlGrid{front=new Vector2[vertices],back=new Vector2[vertices],frontUV=new Vector2[vertices],backUV=new Vector2[vertices],deformed=new Vector3[vertices],light=new float[vertices],triangles=new int[count*radial*alongEdge*6]};
        Vector2 frontCenter=Vector2.zero,backCenter=Vector2.zero,frontUV=Vector2.zero,backUV=Vector2.zero;
        for (int i = 0; i < count; i++)
        {
            frontCenter+=geometry.front[i];backCenter+=geometry.back[i];frontUV+=geometry.frontUV[i];backUV+=geometry.backUV[i];
        }
        frontCenter/=count;backCenter/=count;frontUV/=count;backUV/=count;
        int vertex=0,triangle=0;
        for (int edge = 0; edge < count; edge++)
        {
            int next = (edge + 1) % count;
            int start = vertex;
            for (int row = 0; row <= radial; row++)
            for (int column = 0; column <= alongEdge; column++)
            {
                float r = row / (float)radial, s = column / (float)alongEdge;
                grid.front[vertex]=Vector2.Lerp(frontCenter,Vector2.Lerp(geometry.front[edge],geometry.front[next],s),r);
                grid.back[vertex]=Vector2.Lerp(backCenter,Vector2.Lerp(geometry.back[edge],geometry.back[next],s),r);
                grid.frontUV[vertex]=Vector2.Lerp(frontUV,Vector2.Lerp(geometry.frontUV[edge],geometry.frontUV[next],s),r);
                grid.backUV[vertex]=Vector2.Lerp(backUV,Vector2.Lerp(geometry.backUV[edge],geometry.backUV[next],s),r);vertex++;
            }
            for (int row = 0; row < radial; row++)
            for (int column = 0; column < alongEdge; column++)
            {
                int a0 = start + row * (alongEdge + 1) + column, a1 = a0 + alongEdge + 1;
                grid.triangles[triangle++]=a0;grid.triangles[triangle++]=a1;grid.triangles[triangle++]=a1+1;
                grid.triangles[triangle++]=a0;grid.triangles[triangle++]=a1+1;grid.triangles[triangle++]=a0+1;
            }
        }
        geometry.grids.Add(key,grid);return grid;
    }

    void PopulateCurl(VertexHelper vh)
    {
        var grid=GetCurlGrid(curl,curlRadial,curlAlongEdge);
        if(grid.progress!=curlProgress)
        {
            var frame=CreateCurlFrame(curl,curlProgress);
            for(int i=0;i<grid.front.Length;i++)grid.deformed[i]=CurlPoint(curl,Vector2.Lerp(grid.front[i],grid.back[i],curlProgress),frame,out grid.light[i]);
            grid.progress=curlProgress;
        }
        var atlas=curlBack?grid.backUV:grid.frontUV;Color tint=color;
        for(int i=0;i<grid.deformed.Length;i++)
        {
            Vector3 p=grid.deformed[i];
            if(curlBack)
            {
                Vector2 d=(Vector2)p-curl.hinge;Vector2 plane=curl.hinge+2*Vector2.Dot(d,curl.axis)*curl.axis-d;
                p=new Vector3(plane.x,plane.y,-p.z);
            }
            var v=UIVertex.simpleVert;v.position=p;v.uv0=new Vector2(atlas[i].x,1-atlas[i].y);
            float light=grid.light[i];v.color=new Color(tint.r*light,tint.g*light,tint.b*light,tint.a);vh.AddVert(v);
        }
        bool reverse=curlBack!=curl.reverseWinding;
        for(int i=0;i<grid.triangles.Length;i+=3)
            if(reverse)vh.AddTriangle(grid.triangles[i],grid.triangles[i+2],grid.triangles[i+1]);
            else vh.AddTriangle(grid.triangles[i],grid.triangles[i+1],grid.triangles[i+2]);
    }

    // The free lower corner leads the upper corner. A narrow rolled region
    // advances inward from the outer edge, while the spine stays pinned.
    // Return coordinates before the leaf's hinge rotation, for either face.
    internal static Vector3 CurlPoint(CurlGeometry geometry, Vector2 point, float progress, out float light)
    {
        return CurlPoint(geometry,point,CreateCurlFrame(geometry,progress),out light);
    }
    struct CurlFrame { internal float progress,theta,envelope,sin,cos,start,spanInverse; }
    static CurlFrame CreateCurlFrame(CurlGeometry geometry,float progress)
    {
        float theta=Mathf.PI*progress,envelope=Mathf.Sin(theta);
        float start=geometry.width*(.06f+.8f*(1-envelope)*(1-envelope));
        return new CurlFrame{progress=progress,theta=theta,envelope=envelope,sin=Mathf.Sin(theta),cos=Mathf.Cos(theta),start=start,spanInverse=1/Mathf.Max(1,geometry.width-start)};
    }
    static Vector3 CurlPoint(CurlGeometry geometry,Vector2 point,CurlFrame frame,out float light)
    {
        light = 1;
        if (frame.progress <= 0 || frame.progress >= 1) return new Vector3(point.x, point.y, 0);
        float theta=frame.theta,envelope=frame.envelope;
        Vector2 delta = point - geometry.hinge;
        float along = Vector2.Dot(delta, geometry.axis);
        float down = Mathf.Clamp01(-along / geometry.height);
        float distance = Mathf.Max(0, Vector2.Dot(delta, geometry.outward));
        float root = Mathf.Clamp(theta + .9f * envelope * (down - .5f), 0, Mathf.PI);
        float bend = Mathf.Min(1.2f * envelope, (Mathf.PI - root) * .9f);
        float start = frame.start;
        float straight = Mathf.Min(distance, start);
        float rolled = Mathf.Max(0, distance - start);
        float curve = bend * frame.spanInverse;
        float tip = root + curve * rolled;
        float sinRoot=Mathf.Sin(root),cosRoot=Mathf.Cos(root),sinTip=Mathf.Sin(tip),cosTip=Mathf.Cos(tip);
        float across = straight * cosRoot;
        float lift = straight * sinRoot;
        if (curve > .00001f)
        {
            across += (sinTip - sinRoot) / curve;
            lift += (cosRoot - cosTip) / curve;
        }
        else { across += rolled * cosRoot; lift += rolled * sinRoot; }
        // A small view tilt makes the raised corner travel upward, as in a
        // photographed book, without changing the authored canvas or camera.
        along += lift * .10f;
        float localAcross = across * frame.cos + lift * frame.sin;
        float localDepth = across * frame.sin - lift * frame.cos;
        Vector2 plane = geometry.hinge + geometry.axis * along + geometry.outward * localAcross;
        light = 1 - envelope * (.19f * sinTip + .13f * (sinTip*cosRoot-cosTip*sinRoot));
        return new Vector3(plane.x, plane.y, localDepth);
    }

    void Add(VertexHelper vh, Vector2 p, Vector2 uv, Rect r)
    {
        var vertex = UIVertex.simpleVert;
        vertex.position = new Vector3(r.xMin + p.x * r.width, r.yMax - p.y * r.height);
        vertex.uv0 = new Vector2(uv.x, 1f - uv.y);
        vertex.color = color;
        vh.AddVert(vertex);
    }
}
