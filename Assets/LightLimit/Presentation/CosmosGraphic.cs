using UnityEngine;
using UnityEngine.UI;

namespace LightLimit
{
    // A single batched vector mesh, with a fixed particle budget independent of levels.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed partial class CosmosGraphic : MaskableGraphic
    {
        public GameSession session; public VisualConfig config;
        readonly float[] waves = new float[8]; int waveIndex; float clock, burst = -100, pulseAt = -100, evolutionAt = -100;
        VertexHelper mesh; float opacity=1;
        public override Texture mainTexture => ObservatoryArt.Sky;
        static readonly Vector2 whiteUV = new Vector2(.875f,.25f);
        public float FormationProgress
        {
            get
            {
                if(session==null)return 0;var s=session.State;var b=session.Balance;
                double start=b.forms[s.form].earnedRequired,end=s.form+1<b.forms.Length?b.forms[s.form+1].earnedRequired:b.finalMass;
                return Mathf.Clamp01((float)((s.earned-start)/System.Math.Max(1,end-start)));
            }
        }
        protected override void Awake() { base.Awake(); raycastTarget = false; for (int i=0;i<waves.Length;i++) waves[i] = -10; }
        public void Pulse() { waves[waveIndex++ % waves.Length] = clock; pulseAt=clock; }
        public void Burst() { burst = clock; Pulse(); }
        public void Evolve() { evolutionAt=clock;Pulse(); }
        public void SkipEvolution() { evolutionAt=-100; }
        void Update() { clock += Time.unscaledDeltaTime; SetVerticesDirty(); }
        static float R(int i) => Mathf.Repeat(Mathf.Sin(i * 127.173f + 32.87f) * 43758.54f, 1);
        static Vector2 P(float angle, float radius, float flatten = 1) => new Vector2(Mathf.Cos(angle)*radius,Mathf.Sin(angle)*radius*flatten);
        void Tri(Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc)
        { ca.a*=opacity;cb.a*=opacity;cc.a*=opacity;int n=mesh.currentVertCount; mesh.AddVert(a,ca,whiteUV);mesh.AddVert(b,cb,whiteUV);mesh.AddVert(c,cc,whiteUV);mesh.AddTriangle(n,n+1,n+2); }
        void Disc(Vector2 p, float r, Color c, int segments=24, bool soft=false)
        { for(int i=0;i<segments;i++) Tri(p,p+P(i*Mathf.PI*2/segments,r),p+P((i+1)*Mathf.PI*2/segments,r),c,soft?Palette.Alpha(c,0):c,soft?Palette.Alpha(c,0):c); }
        void Line(Vector2 a, Vector2 b, float width, Color c)
        { var d=(b-a).normalized; var q=new Vector2(-d.y,d.x)*width*.5f; Tri(a-q,a+q,b+q,c,c,c);Tri(a-q,b+q,b-q,c,c,c); }
        void Plate(int index, Vector2 center, float rx, float ry, float angle=0, float alpha=1, float bottom=-1, float top=1)
        {
            var uv=ObservatoryArt.Tile(index);
            var u=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*rx;
            var v=new Vector2(-Mathf.Sin(angle),Mathf.Cos(angle))*ry;
            Color32 tint=new Color(1,1,1,alpha*opacity);
            int k=mesh.currentVertCount;
            float lo=uv.y+uv.height*(bottom+1)*.5f, hi=uv.y+uv.height*(top+1)*.5f;
            mesh.AddVert(center-u+v*bottom,tint,new Vector2(uv.xMin,lo));
            mesh.AddVert(center-u+v*top,tint,new Vector2(uv.xMin,hi));
            mesh.AddVert(center+u+v*top,tint,new Vector2(uv.xMax,hi));
            mesh.AddVert(center+u+v*bottom,tint,new Vector2(uv.xMax,lo));
            mesh.AddTriangle(k,k+1,k+2);mesh.AddTriangle(k,k+2,k+3);
        }
        void Glow(Vector2 p,float r,Color c)
        { Disc(p,r*2.7f,Palette.Alpha(c,.09f),36,true);Disc(p,r*1.6f,Palette.Alpha(c,.18f),36,true);Disc(p,r,c,48,true);Disc(p,r*.25f,Palette.Ink,24,true); }
        void Mineral(Vector2 p,float size,Color c)
        {
            Disc(p,size,c,10);
            Disc(p+new Vector2(-.26f,.30f)*size,size*.37f,Color.Lerp(c,Palette.Ink,.39f),8);
        }
        static readonly Vector2[] surveySky = { new Vector2(-.64f,.79f), new Vector2(-.82f,.90f),
            new Vector2(-1.07f,.54f), new Vector2(-.92f,.40f), new Vector2(-.74f,.52f),
            new Vector2(-.55f,.65f), new Vector2(-.37f,.59f) };
        void Satellite(Vector2 p,float size,Color c)
        { var arm=new Vector2(size*1.7f,size*.55f);var wing=new Vector2(-size*.24f,size*.68f);
          Line(p-arm,p+arm,size*.31f,c);Disc(p,size*.77f,Palette.Warm,6);
          for(int sign=-1;sign<=1;sign+=2){var inner=p+arm*.46f*sign;var outer=p+arm*1.45f*sign;
          Tri(inner-wing,inner+wing,outer+wing,c,c,Palette.Muted);Tri(inner-wing,outer+wing,outer-wing,c,Palette.Muted,c);} }
        void Assemble(float scale,float remaining,float t,int count,Color c)
        {
            int form=session.State.form;
            for(int i=0;i<count;i++)
            {
                float a=i*2.39996f+t*.03f;var origin=P(a+remaining*1.7f,scale*(1.08f+R(i+9)*.25f),.76f);
                var target=P(a,scale*(form==4?.19f:.42f+R(i+22)*.13f));
                if(form==2){var v=P(a,scale*.89f,.3f);target=new Vector2(v.x*.955f+v.y*.296f,-v.x*.296f+v.y*.955f);}
                if(form==3)target=P(t*.1f,scale*.36f,.67f)*(i%2==0?1:-1)+P(a,scale*.18f);
                var p=Vector2.Lerp(target,origin,remaining*remaining);float alpha=Mathf.Clamp01(remaining*5);
                Mineral(p,.7f+R(i+82)*1.1f,Palette.Alpha(c,alpha));
                Line(p,Vector2.Lerp(p,origin,.14f),.7f,Palette.Alpha(c,alpha*.4f));
            }
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); mesh=vh;opacity=1;
            if(config==null)return;
            if(deliveriesOnly){DrawDeliveries();return;}
            var s=session?.State; int form=s?.form??0; bool reduced=s?.settings.reducedEffects??false;
            float t=reduced?clock*.25f:clock, w=rectTransform.rect.width,h=rectTransform.rect.height;
            Vector2 center=new Vector2(0,0); float scale=Mathf.Min(w*.42f,h*.43f); Color accent=Palette.Form(form);
            float growth=Mathf.Pow(FormationProgress,.55f),pull=Mathf.Exp(-(clock-pulseAt)*5)*.13f;
            float evolve=reduced?1:Mathf.SmoothStep(0,1,(clock-evolutionAt)/config.evolutionSeconds);
            Plate(6,center,w*.50f,h*.50f,0,form==0?.025f+.49f*growth:form==3||form==4?.31f:.52f);
            for(int i=0;i<config.stars;i++)
            { var pos=new Vector2((R(i*3)-.5f)*w,(R(i*3+1)-.5f)*h); Disc(pos,.4f+R(i*3+2)*1.1f,Palette.Alpha(Palette.Muted,.16f+.33f*R(i+66)+.06f*Mathf.Sin(t*.4f+i)),6); }

            if(session!=null && session.BurstLeft>0)
            {
                float strength=Mathf.Min(1,(float)session.BurstLeft)*(.72f+.14f*Mathf.Sin(t*2));
                int streams=reduced?2:4+session.ResonatorRank;
                for(int lane=0;lane<streams;lane++)
                {
                    float direction=lane%2==0?1:-1;
                    Vector2 previous=Vector2.zero;
                    for(int j=0;j<=32;j++)
                    {
                        float f=j/32f;
                        float x=(f-.5f)*w*.95f;
                        float y=direction*h*(.34f+.055f*Mathf.Sin(f*5.2f+t*.48f+lane*.4f)+lane*.008f);
                        Vector2 next=new Vector2(x,y);
                        if(j>0)Line(previous,next,scale*(.007f+.002f*lane),Palette.Alpha(lane%2==0?Palette.Violet:Palette.Accent,strength*.46f*Mathf.Sin(f*Mathf.PI)));
                        previous=next;
                    }
                }
            }
            float unfold=Mathf.Clamp01((clock-burst)/1.6f); float zoom=1f+.05f*Mathf.Sin(unfold*Mathf.PI); scale*=zoom;
            int memory=0;if(s!=null)foreach(int step in session.Balance.memorySteps)if(s.imprints>=step)memory++;
            for(int i=0;i<memory;i++)
            {
                Vector2 MemoryPoint(int j) => P(2.6f+j*.19f,scale*1.17f,.84f);
                var point = MemoryPoint(i);
                Disc(point,2.2f,Palette.Violet,8);
                if (i > 0) Line(MemoryPoint(i-1),point,.65f,Palette.Alpha(Palette.Violet,.28f));
            }
            if (s != null)
            {
                Vector2 SurveyPoint(int i) => surveySky[i]*scale;
                for (int i=0; i<s.discoveries; i++)
                {
                    var p = SurveyPoint(i);
                    var tint = i%2 == 0 ? Palette.Accent : Palette.Violet;
                    if (i > 0) Line(SurveyPoint(i-1),p,1.1f,Palette.Alpha(tint,.65f));
                    if (i == 3) Line(p,SurveyPoint(0),1.1f,Palette.Alpha(Palette.Accent,.65f));
                    Disc(p,8,Palette.Alpha(tint,.5f),12,true);
                    Line(p-Vector2.up*4,p+Vector2.up*4,1.2f,tint);
                    Line(p-Vector2.right*3,p+Vector2.right*3,1.2f,tint);
                }
            }
            opacity=.12f+.88f*evolve;
            if(form==2)
            {
                DrawRingHalf(false,growth);
            }
            else if(form==3)
            {
                // Resolve the binary along a fixed sky axis so neither star eclipses its companion.
                var separation=new Vector2(.54f,.17f)*scale*(1+.09f*growth);
                var left=-separation;var right=separation;
                float l=s?.channel==0?1.12f:s?.channel==2?.90f:1;
                float warm=scale*(.38f+.10f*growth)*l, cool=scale*(.31f+.08f*growth)*(2-l);
                for(int j=0;j<3;j++)
                {
                    Vector2 previous=left;
                    for(int i=1;i<=32;i++)
                    {
                        float f=i/32f;
                        var p=Vector2.Lerp(left,right,f)+Vector2.up*(Mathf.Sin(f*Mathf.PI)*
                            (.10f+.025f*j)*Mathf.Sin(f*5.2f+t*.20f+j*.5f)*scale);
                        Line(previous,p,scale*.0035f,Palette.Alpha(Palette.Warm,.23f));previous=p;
                    }
                }
                Glow(left,warm*.65f,Palette.Warm);Glow(right,cool*.68f,Palette.Violet);
                Plate(3,left,warm,warm,0);Plate(4,right,cool,cool,0);
            }
            else if(form==4)
            {
                float charge=(float)(s.charge/session.Balance.chargeMax);
                float a=.38f; var beam=P(a+Mathf.PI*.5f,scale*(.58f+.48f*growth+.18f*charge));
                Plate(0,center,scale*(.78f+growth*.29f),scale*.34f,a,.70f);
                var side=P(a,scale);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Vector2 tip=beam*sign;
                    Vector2 Edge(float f,float offset)
                    {
                        float spread=.05f+.26f*f*f;
                        float drift=.16f*f*f*Mathf.Sin(f*5-t*.36f);
                        return tip*f+side*(drift+offset*spread);
                    }
                    for(int j=0;j<28;j++)
                    {
                        float f=j/28f, next=(j+1)/28f;
                        float light=(.65f+.27f*charge)*Mathf.Pow(1-f,1.3f);
                        var spine=Palette.Alpha(Palette.Ink,light);
                        var mist=Palette.Alpha(Palette.Violet,0);
                        for(int edge=-1;edge<=1;edge+=2)
                        {
                            var start=Edge(f,0);var finish=Edge(next,0);
                            var wing=Edge(f,edge);var end=Edge(next,edge);
                            Tri(start,finish,end,spine,Palette.Alpha(spine,(.65f+.27f*charge)*Mathf.Pow(1-next,1.3f)),mist);
                            Tri(start,end,wing,spine,mist,mist);
                        }
                    }
                }
                float starSize=scale*(.34f+.40f*growth);
                Glow(center,starSize*(.72f+.29f*charge),Palette.Violet);
                Plate(4,center,starSize,starSize,0);
            }
            opacity=1;
            if(evolve<1)Assemble(scale,1-evolve,t,reduced?35:110,accent);
            if(unfold<1)Assemble(scale,1-unfold,t,reduced?14:35,accent);
            float flash=Mathf.Clamp01(1-(clock-pulseAt)/.32f);
            if(flash>0 && form>=3)Disc(center,scale*.18f,Palette.Alpha(accent,flash*.28f),24,true);
        }
    }
}
