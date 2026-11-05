using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class GalleryOrnamentGraphic : MaskableGraphic
{
    public enum Ornament { NumberPaper, Tape, Scene, Music, Ending, Star, ArrowLeft, ArrowRight, Lock, PlayCircle, PauseCircle, Previous, Next, Equalizer, Speaker, Dot, PaperStrip }
    public Ornament ornament;
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if(ornament==Ornament.PaperStrip)
        {
            Polygon(vh,new[]{new Vector2(0,.04f),new Vector2(.16f,.02f),new Vector2(.39f,.04f),new Vector2(.62f,0),new Vector2(.84f,.03f),new Vector2(1,.02f),new Vector2(.998f,.26f),new Vector2(1,.44f),new Vector2(.997f,.73f),new Vector2(1,.97f),new Vector2(.81f,.99f),new Vector2(.53f,.98f),new Vector2(.28f,1),new Vector2(.002f,.98f),new Vector2(.003f,.76f),new Vector2(0,.52f),new Vector2(.002f,.25f)});return;
        }
        if (ornament == Ornament.Dot) { Circle(vh,.5f,.5f,.48f); return; }
        if (ornament == Ornament.PlayCircle || ornament == Ornament.PauseCircle)
        {
            for(int i=0;i<64;i++){float a=i*Mathf.PI*2/64,b=(i+1)*Mathf.PI*2/64;Line(vh,.5f+Mathf.Cos(a)*.47f,.5f+Mathf.Sin(a)*.47f,.5f+Mathf.Cos(b)*.47f,.5f+Mathf.Sin(b)*.47f,.028f);}
            if(ornament==Ornament.PlayCircle)Polygon(vh,new[]{new Vector2(.41f,.29f),new Vector2(.70f,.5f),new Vector2(.41f,.71f)});
            else {Polygon(vh,new[]{new Vector2(.36f,.29f),new Vector2(.44f,.29f),new Vector2(.44f,.71f),new Vector2(.36f,.71f)});Polygon(vh,new[]{new Vector2(.56f,.29f),new Vector2(.64f,.29f),new Vector2(.64f,.71f),new Vector2(.56f,.71f)});}
            return;
        }
        if(ornament==Ornament.Previous || ornament==Ornament.Next)
        {
            bool next=ornament==Ornament.Next;float side=next?.78f:.22f;
            Line(vh,side,.2f,side,.8f,.075f);
            Polygon(vh,next?new[]{new Vector2(.2f,.2f),new Vector2(.68f,.5f),new Vector2(.2f,.8f)}:new[]{new Vector2(.8f,.2f),new Vector2(.32f,.5f),new Vector2(.8f,.8f)});return;
        }
        if(ornament==Ornament.Equalizer)
        {
            float[] heights={.38f,.78f,.57f,.28f};for(int i=0;i<4;i++){float x=.12f+i*.23f;Polygon(vh,new[]{new Vector2(x,.12f),new Vector2(x+.1f,.12f),new Vector2(x+.1f,.12f+heights[i]),new Vector2(x,.12f+heights[i])});}return;
        }
        if(ornament==Ornament.Speaker)
        {
            Polygon(vh,new[]{new Vector2(.08f,.36f),new Vector2(.28f,.36f),new Vector2(.52f,.15f),new Vector2(.52f,.85f),new Vector2(.28f,.64f),new Vector2(.08f,.64f)});
            for(int ring=0;ring<2;ring++)for(int i=0;i<16;i++){float a=-.8f+i*1.6f/16,b=-.8f+(i+1)*1.6f/16,r=.26f+ring*.17f;Line(vh,.52f+Mathf.Cos(a)*r,.5f+Mathf.Sin(a)*r,.52f+Mathf.Cos(b)*r,.5f+Mathf.Sin(b)*r,.04f);}return;
        }
        if (ornament == Ornament.Lock)
        {
            for(int i=0;i<16;i++)
            {
                float a=Mathf.PI*i/16;float b=Mathf.PI*(i+1)/16;
                Line(vh,.5f+Mathf.Cos(a)*.22f,.61f+Mathf.Sin(a)*.27f,.5f+Mathf.Cos(b)*.22f,.61f+Mathf.Sin(b)*.27f,.08f);
            }
            Polygon(vh,new[]{new Vector2(.18f,.14f),new Vector2(.82f,.14f),new Vector2(.86f,.2f),new Vector2(.86f,.59f),new Vector2(.81f,.65f),new Vector2(.19f,.65f),new Vector2(.14f,.59f),new Vector2(.14f,.2f)});
            var hole=new Vector2[20];for(int i=0;i<hole.Length;i++){float a=i*Mathf.PI*2/hole.Length;hole[i]=new Vector2(.5f+Mathf.Cos(a)*.065f,.45f+Mathf.Sin(a)*.06f);}Polygon(vh,hole,new Color(.18f,.20f,.24f));
            Polygon(vh,new[]{new Vector2(.47f,.44f),new Vector2(.53f,.44f),new Vector2(.55f,.29f),new Vector2(.45f,.29f)},new Color(.18f,.20f,.24f));
            return;
        }
        if (ornament == Ornament.ArrowLeft || ornament == Ornament.ArrowRight)
        {
            float direction=ornament==Ornament.ArrowRight?1:-1;
            Line(vh,.5f-direction*.18f,.18f,.5f+direction*.18f,.5f,.055f);
            Line(vh,.5f+direction*.18f,.5f,.5f-direction*.18f,.82f,.055f);
            return;
        }
        if (ornament == Ornament.NumberPaper || ornament == Ornament.Tape)
        {
            Polygon(vh, new[] { new Vector2(0,.05f),new Vector2(.21f,0),new Vector2(.34f,.035f),new Vector2(.60f,0),new Vector2(.82f,.05f),new Vector2(.98f,.02f),new Vector2(.96f,.24f),new Vector2(1,.35f),new Vector2(.97f,.68f),new Vector2(1,.88f),new Vector2(.8f,.97f),new Vector2(.52f,.94f),new Vector2(.32f,1),new Vector2(.02f,.95f),new Vector2(.04f,.7f),new Vector2(0,.4f) });
            return;
        }
        if (ornament == Ornament.Star)
        {
            Polygon(vh,new[]{new Vector2(.5f,0),new Vector2(.56f,.43f),new Vector2(1,.5f),new Vector2(.56f,.57f),new Vector2(.5f,1),new Vector2(.44f,.57f),new Vector2(0,.5f),new Vector2(.44f,.43f)});
            return;
        }
        if (ornament == Ornament.Scene)
        {
            Line(vh,.1f,.12f,.9f,.12f,.06f); Line(vh,.9f,.12f,.9f,.88f,.06f);
            Line(vh,.9f,.88f,.1f,.88f,.06f); Line(vh,.1f,.88f,.1f,.12f,.06f);
            Polygon(vh,new[]{new Vector2(.19f,.24f),new Vector2(.44f,.59f),new Vector2(.62f,.38f),new Vector2(.74f,.53f),new Vector2(.84f,.24f)});
            Circle(vh,.71f,.72f,.075f); return;
        }
        if (ornament == Ornament.Music)
        {
            Line(vh,.38f,.28f,.38f,.78f,.08f); Line(vh,.82f,.38f,.82f,.88f,.08f);
            Polygon(vh,new[]{new Vector2(.34f,.78f),new Vector2(.86f,.88f),new Vector2(.86f,.7f),new Vector2(.34f,.60f)});
            Circle(vh,.24f,.26f,.15f); Circle(vh,.68f,.36f,.15f); return;
        }
        Line(vh,.17f,.1f,.17f,.90f,.06f); Line(vh,.17f,.90f,.83f,.90f,.06f); Line(vh,.83f,.9f,.83f,.1f,.06f);
        Line(vh,.17f,.1f,.5f,.33f,.06f); Line(vh,.5f,.33f,.83f,.1f,.06f);
        Polygon(vh,new[]{new Vector2(.5f,.76f),new Vector2(.64f,.58f),new Vector2(.56f,.58f),new Vector2(.64f,.43f),new Vector2(.5f,.48f),new Vector2(.36f,.43f),new Vector2(.44f,.58f),new Vector2(.36f,.58f)});
    }
    void Polygon(VertexHelper vh, Vector2[] points,Color? tint=null)
    {
        var rect=rectTransform.rect; int start=vh.currentVertCount; Vector2 center=Vector2.zero;
        foreach(var point in points) center+=point; center/=points.Length;
        Vertex(vh,center,rect,tint??color); foreach(var point in points) Vertex(vh,point,rect,tint??color);
        for(int i=0;i<points.Length;i++) vh.AddTriangle(start,start+i+1,start+(i+1)%points.Length+1);
    }
    void Vertex(VertexHelper vh, Vector2 point, Rect rect,Color tint) { vh.AddVert(new Vector3(rect.xMin+point.x*rect.width,rect.yMin+point.y*rect.height),tint,Vector2.zero); }
    void Line(VertexHelper vh,float x1,float y1,float x2,float y2,float width)
    {
        var a=new Vector2(x1,y1); var b=new Vector2(x2,y2); var n=new Vector2(-(b-a).y,(b-a).x).normalized*width*.5f;
        Polygon(vh,new[]{a+n,b+n,b-n,a-n});
    }
    void Circle(VertexHelper vh,float x,float y,float radius) { var points=new Vector2[24]; for(int i=0;i<24;i++) {float a=i*Mathf.PI*2/24;points[i]=new Vector2(x+Mathf.Cos(a)*radius,y+Mathf.Sin(a)*radius);} Polygon(vh,points); }
}
