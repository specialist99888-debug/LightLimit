using UnityEngine;
using UnityEngine.UI;

namespace LightLimit
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BeaconGraphic : MaskableGraphic
    {
        public int units;
        public bool animate=true;
        static readonly Color blue=new Color(.32f,.79f,.95f),gold=new Color(1,.70f,.38f),glass=new Color(.18f,.32f,.50f);
        VertexHelper mesh;
        void Update(){if(animate)SetVerticesDirty();}
        protected override void Awake(){base.Awake();raycastTarget=false;}
        Vector2 At(float x,float y)=>new Vector2(x,y);
        void Facet(Vector2 a,Vector2 b,Vector2 c,Color ca,Color cb,Color cc)
        {
            int k=mesh.currentVertCount;mesh.AddVert(a,ca,Vector2.zero);mesh.AddVert(b,cb,Vector2.zero);mesh.AddVert(c,cc,Vector2.zero);mesh.AddTriangle(k,k+1,k+2);
        }
        void Rod(Vector2 a,Vector2 b,float w,Color color)
        {
            var axis=(b-a).normalized;var v=new Vector2(-axis.y,axis.x)*w;
            Facet(a+v,a-v,b-v,color,color,color);Facet(a+v,b-v,b+v,color,color,color);
        }
        void Light(Vector2 p,float r,Color color)
        {
            for(int j=0;j<20;j++)
            {
                float a=j*Mathf.PI/10,b=(j+1)*Mathf.PI/10;
                Facet(p,p+At(Mathf.Cos(a),Mathf.Sin(a))*r,p+At(Mathf.Cos(b),Mathf.Sin(b))*r,color,Palette.Alpha(color,0),Palette.Alpha(color,0));
            }
        }
        protected override void OnPopulateMesh(VertexHelper m)
        {
            m.Clear();mesh=m;
            var rect=rectTransform.rect;var c=rect.center;float s=Mathf.Min(rect.width/2.5f,rect.height/1.35f);
            float time=animate?Time.unscaledTime:0;
            int stage=units>=22?2:units>=8?1:0;
            int start=stage==0?0:stage==1?8:22,end=stage==0?8:stage==1?22:44;
            float growth=Mathf.Clamp01((float)(units-start)/(end-start));
            var hue=stage==0?blue:stage==1?gold:new Color(.74f,.60f,1);
            for(int j=0;j<65;j++)
            {
                float x=Mathf.Repeat(j*.61803f,1),y=Mathf.Repeat(Mathf.Sin(j*17.374f)*153.7f,1);
                Light(rect.min+Vector2.Scale(rect.size,At(x,y)),j%7==0?2.3f:1.2f,Palette.Alpha(Palette.Ink,.61f));
            }
            var hub=c+At(0,-.12f)*s;
            for(int j=0;j<12;j++)
            {
                float a=j*Mathf.PI/6;var axis=At(Mathf.Cos(a),Mathf.Sin(a)*.55f);
                var edge=hub+axis*s*.70f;Rod(hub,edge,s*.007f,glass);
                float completion=Mathf.Clamp01(growth*12-j);
                if(completion<=0)continue;
                var side=At(-Mathf.Sin(a),Mathf.Cos(a)*.55f)*s*.14f*completion;
                var root=hub+axis*s*.15f;var tip=hub+axis*s*(.21f+.53f*completion)+Vector2.up*s*.15f;
                var mid=(root+tip)*.5f;Facet(root,mid-side,tip,glass,hue,glass);Facet(root,tip,mid+side,glass,hue,blue);
                Rod(mid-side,tip,s*.005f,Palette.Ink);Light(tip,s*.04f,hue);
            }
            var focus=hub+At(0,.29f+.12f*growth)*s;
            Rod(hub,focus,s*.013f,hue);Light(hub,s*.09f,hue);Light(focus,s*(.07f+.03f*Mathf.Sin(time*1.6f)),hue);
            if(growth>.45f)Rod(focus,focus+At(.31f,.17f)*s,s*.005f,Palette.Alpha(hue,.45f));
        }
    }
}
