using UnityEngine;
using UnityEngine.UI;

namespace LightLimit
{
    // A single batched vector mesh, with a fixed particle budget independent of levels.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CosmosGraphic : MaskableGraphic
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
                double start=b.forms[s.form].earnedRequired,end=s.form+1<b.forms.Length?b.forms[s.form+1].earnedRequired:b.imprintRequired;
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
        void Arc(Vector2 p, float r, float flat, float rotation, float from, float to, float width, Color c, int count=80)
        {
            Vector2 previous=Vector2.zero;
            for(int i=0;i<=count;i++) { var v=P(Mathf.Lerp(from,to,(float)i/count),r,flat); var v2=new Vector2(v.x*Mathf.Cos(rotation)-v.y*Mathf.Sin(rotation),v.x*Mathf.Sin(rotation)+v.y*Mathf.Cos(rotation))+p; if(i>0)Line(previous,v2,width,c);previous=v2; }
        }
        // A cropped plane lets the back and front halves of a ring straddle its planet.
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
        void Shard(Vector2 p,float size,float angle,Color c)
        { Tri(p+P(angle,size),p+P(angle+2.2f,size*.72f),p+P(angle+4.1f,size*.9f),c,Color.Lerp(c,Palette.Void,.45f),c); }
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
                Shard(p,2.5f+R(i+82)*2,a+remaining*2,Palette.Alpha(c,alpha));
                Line(p,Vector2.Lerp(p,origin,.14f),.7f,Palette.Alpha(c,alpha*.4f));
            }
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); mesh=vh;opacity=1;
            if(config==null)return;
            var s=session?.State; int form=s?.form??0; bool reduced=s?.settings.reducedEffects??false;
            float t=reduced?clock*.25f:clock, w=rectTransform.rect.width,h=rectTransform.rect.height;
            Vector2 center=new Vector2(0,0); float scale=Mathf.Min(w*.42f,h*.43f); Color accent=Palette.Form(form);
            float growth=Mathf.Pow(FormationProgress,.55f),pull=Mathf.Exp(-(clock-pulseAt)*5)*.13f;
            float evolve=reduced?1:Mathf.SmoothStep(0,1,(clock-evolutionAt)/config.evolutionSeconds);
            Plate(6,center,w*.50f,h*.50f,0,.52f);
            for(int i=0;i<config.stars;i++)
            { var pos=new Vector2((R(i*3)-.5f)*w,(R(i*3+1)-.5f)*h); Disc(pos,.4f+R(i*3+2)*1.1f,Palette.Alpha(Palette.Muted,.16f+.33f*R(i+66)+.06f*Mathf.Sin(t*.4f+i)),6); }
            Arc(center,scale*.98f,.54f,-.2f,0,Mathf.PI*2,.55f,Palette.Alpha(Palette.Line,.65f));
            Arc(center,scale*1.2f,.75f,.2f,0,Mathf.PI*2,.4f,Palette.Alpha(Palette.Line,.32f));
            float unfold=Mathf.Clamp01((clock-burst)/1.6f); float zoom=1f+.05f*Mathf.Sin(unfold*Mathf.PI); scale*=zoom;
            int memory=0;if(s!=null)foreach(int step in session.Balance.memorySteps)if(s.imprints>=step)memory++;
            for(int i=0;i<memory;i++){var p=P(i*2.399f,scale*1.08f,.8f);var q=P((i+1)*2.399f,scale*1.08f,.8f);Disc(p,2.2f,Palette.Violet,8);Line(p,q,.65f,Palette.Alpha(Palette.Violet,.28f));}
            opacity=.12f+.88f*evolve;
            if(form==0)
            {
                Disc(center,scale*(.8f-growth*.35f),Palette.Alpha(accent,.11f+growth*.15f),48,true);
                float seedRadius=scale*(.025f+growth*.46f);
                float extent=scale*(1.15f-.48f*growth-pull);
                for(int i=0;i<6;i++)
                {
                    float a=i*2.39996f+t*.015f;
                    var offset=P(a,extent*(.13f+.45f*R(i+27))*(1-growth),.74f);
                    Plate(6,offset,extent*(.39f+.17f*R(i+47)),extent*.42f,a,.70f*(1-growth));
                }
                Plate(0,center,extent,extent*.85f,.20f+t*.017f,.09f+growth*.82f);
                Plate(0,center,extent*.75f,extent*.46f,-.32f-t*.013f,.09f+.36f*growth);
                if(growth>.19f)Plate(1,center,seedRadius,seedRadius,t*.008f,Mathf.InverseLerp(.19f,.86f,growth));
                int count=reduced?config.reducedParticles:config.dustParticles;
                for(int i=0;i<count;i++)
                {
                    float rad=(.25f+Mathf.Pow(R(i+401),.6f)*.87f)*scale;
                    float a=R(i+900)*Mathf.PI*2+t*(.04f+.08f*R(i+88));
                    var cloud=P(a,rad,.64f);var surface=P(a+t*.025f,seedRadius*Mathf.Sqrt(R(i+721)),.94f);
                    float flow=s!=null&&s.Level("collector")>0?Mathf.Repeat(t*.1f+R(i),1)*.25f*(1-growth):0;
                    var p=Vector2.Lerp(cloud,surface,Mathf.Clamp01(growth*.88f+pull+flow));
                    Color c=Color.Lerp(accent,Palette.Warm,growth*.75f);float size=.5f+R(i+232)*(1.15f+growth*.6f);
                    if(growth>.58f&&i%4==0)Shard(p,size*1.5f,a,Palette.Alpha(c,.75f));else Disc(p,size,Palette.Alpha(c,.35f+R(i+331)*.6f),6);
                    if(flow>0&&i%9==0)Line(p,p+(cloud-surface).normalized*8,.6f,Palette.Alpha(c,.22f));
                }
                Glow(center,scale*(.06f+growth*.16f),Palette.Alpha(accent,.7f));
            }
            else if(form==1)
            {
                Disc(center,scale*.6f,Palette.Alpha(Palette.Warm,.15f),48,true);
                float radius=scale*(.51f+growth*.13f);
                Plate(0,center,scale*1.04f,scale*.54f,.28f,.33f);
                Plate(1,center,radius*1.24f,radius*1.24f,.06f*Mathf.Sin(t*.08f));
                for(int i=0;i<46;i++)
                {
                    float a=i*2.39996f+t*.065f,join=Mathf.SmoothStep(R(i+80)*.65f,.65f+R(i+80)*.35f,growth);
                    float from=scale*(.74f+R(i+12)*.38f),to=radius*(.88f+R(i+32)*.18f);
                    Shard(P(a,Mathf.Lerp(from,to,join),Mathf.Lerp(.63f,1,join)),scale*(.018f+.025f*R(i+90)),a,Color.Lerp(Palette.Warm,Palette.Raised,R(i+100)*.6f));
                }
                if(growth>.25f){float band=Mathf.InverseLerp(.25f,1,growth);Arc(center,scale*.94f,.30f,-.3f,0,Mathf.PI*2*band,1+3*band,Palette.Alpha(Palette.Violet,.55f));}
            }
            else if(form==2)
            {
                float rings=scale*(.89f+.27f*growth), tilt=.28f+.12f*growth;
                float planet=scale*(.52f+.12f*growth);
                Plate(5,center,rings,rings*tilt,-.36f,1,0,1);
                Plate(2,center,planet,planet,.09f*Mathf.Sin(t*.06f));
                Plate(5,center,rings,rings*tilt,-.36f,1,-1,0);
                if(growth>.24f)Plate(5,center,rings*1.10f,rings*tilt*1.10f,-.36f,(growth-.24f)*.38f);
                if(s!=null && s.completedProjects.Contains("network"))for(int i=0;i<6;i++)Satellite(P(t*.12f+i*Mathf.PI/3,scale*1.06f,.65f),3,Palette.Warm);
                if(s!=null && s.completedProjects.Contains("archive"))Arc(center,scale*.36f,1,0,0,Mathf.PI*2,1.2f,Palette.Warm);
            }
            else if(form==3)
            {
                var left=P(t*.1f,scale*(.36f+growth*.1f),.67f); var right=-left;
                for(int i=0;i<16;i++){float f=i/15f;Disc(Vector2.Lerp(left,right,f),scale*.06f,Palette.Alpha(Palette.Violet,.06f),12,true);}
                float l=s?.channel==0?1.18f:s?.channel==2?.82f:1;
                Glow(left,scale*(.27f+growth*.06f)*l,Palette.Warm);Glow(right,scale*(.25f+growth*.06f)*(2-l),Palette.Violet);
                Plate(3,left,scale*(.43f+growth*.15f)*l,scale*(.43f+growth*.15f)*l,t*.018f);
                Plate(4,right,scale*(.37f+growth*.13f)*(2-l),scale*(.37f+growth*.13f)*(2-l),-t*.024f);
                for(int j=0;j<3+(int)(growth*7);j++){var prev=left;for(int i=1;i<=25;i++){float f=i/25f;var p=Vector2.Lerp(left,right,f)+new Vector2(0,Mathf.Sin(f*Mathf.PI)*Mathf.Sin(t*.4f+j)*scale*.09f);Line(prev,p,.6f,Palette.Alpha(j%2==0?Palette.Warm:Palette.Violet,.25f));prev=p;}}
                Arc(center,scale*.76f,.58f,.1f,t*.1f,t*.1f+Mathf.PI*1.2f,1.4f,s?.channel==2?Palette.Violet:Palette.Warm,60);
            }
            else
            {
                float a=.4f+Mathf.Sin(t*.12f)*.2f; var beam=P(a+Mathf.PI*.5f,scale*.95f);
                Plate(0,center,scale*(.78f+growth*.29f),scale*.34f,a,.70f);
                var side=P(a,scale*.09f);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Vector2 tip=beam*sign;var previous=center;
                    for(int j=1;j<=24;j++){
                        float f=j/24f;var next=tip*f+side*Mathf.Sin(f*9-t*.45f)*f*.7f;
                        float width=scale*(.065f*(1-f)+.006f);Line(previous,next,width,Palette.Alpha(Palette.Violet,.50f*(1-f)));
                        Line(previous,next,width*.23f,Palette.Alpha(Palette.Ink,.80f*(1-f)));previous=next;
                    }
                }
                Glow(center,scale*(.31f-growth*.08f),Palette.Violet);Glow(center,scale*.08f,Palette.Ink);
                for(int i=0;i<1+(int)(growth*4);i++)Arc(center,scale*(.42f+i*.091f),.34f+i*.055f,a+i*.25f,t*.1f+i,t*.1f+i+Mathf.PI*(1.1f+growth*.7f),.8f,Palette.Alpha(Palette.Violet,.7f-i*.05f));
                Arc(center,scale*.45f,.34f,a,t*.4f,t*.4f+Mathf.PI*2,1.5f,Palette.Alpha(Palette.Violet,.75f));
                Plate(4,center,scale*.32f,scale*.32f,t*.075f);
                float charge=(float)((s?.charge??0)/session.Balance.chargeMax);
                Arc(center,scale*.52f,1,0,-Mathf.PI*.5f,-Mathf.PI*.5f+Mathf.PI*2*charge,1.5f,accent);
            }
            opacity=1;
            if(s!=null)
            {
                foreach(var g in session.Balance.generators)
                {
                    int level=s.Level(g.id); if(level==0)continue;int index=System.Array.IndexOf(session.Balance.generators,g);
                    int count=level>=25?5:level>=10?3:1;
                    float radius=scale*(.79f+.085f*index);if(g.id=="drone")radius=scale*(s.orbit==0?.73f:1.08f);
                    for(int i=0;i<count;i++)
                    {float a=t*(.15f+.03f*index)+i*Mathf.PI*2/count+index;var p=P(a,radius,.63f);Satellite(p,2+index*.5f,Palette.Form(index));
                     for(int j=0;j<(reduced?2:5);j++){float f=Mathf.Repeat(t*(.2f+index*.035f)+j/(reduced?2f:5f)+i*.13f,1);var end=P(a+.7f,scale*(form==0?.07f+growth*.35f:.45f));var grain=Vector2.Lerp(p,end,f)+P(a+1.6f,Mathf.Sin(f*Mathf.PI)*scale*.12f);Disc(grain,1+index*.17f,Palette.Alpha(Palette.Form(index),Mathf.Sin(f*Mathf.PI)*.8f),6);}}
                }
            }
            if(evolve<1)Assemble(scale,1-evolve,t,reduced?35:110,accent);
            if(unfold<1)Assemble(scale,1-unfold,t,reduced?14:35,accent);
            foreach(float start in waves)
            {float f=(clock-start)/config.waveSeconds;if(f>=0&&f<1)Arc(center,scale*(.16f+.95f*f),.8f,0,0,Mathf.PI*2,reduced?.7f:1.5f,Palette.Alpha(accent,(1-f)*.7f));}
        }
    }
}
