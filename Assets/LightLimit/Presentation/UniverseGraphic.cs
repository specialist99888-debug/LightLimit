using UnityEngine;
using UnityEngine.UI;

namespace LightLimit
{
    // One mesh per texture; texture coordinates stay fixed while orbits and accretion evolve.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UniverseGraphic : MaskableGraphic
    {
        public enum Layer { Field, Mist, Galaxies, Planets }
        public Layer layer;
        public GameSession session;
        public int specimen = -1, observedWorld = -1;
        static Texture worlds, galaxy, nursery, satellites;
        float assembledAt=-100;
        public void BeginAssembly(){assembledAt=Time.unscaledTime;}
        public static Texture Worlds => worlds ? worlds : worlds = Resources.Load<Texture>("DeepSpace/Worlds");
        public static Texture Galaxy => galaxy ? galaxy : galaxy = Resources.Load<Texture>("DeepSpace/Galaxy");
        public override Texture mainTexture
        {
            get
            {
                if(layer==Layer.Planets)return Worlds;
                if(layer==Layer.Galaxies)return Galaxy;
                if(layer==Layer.Mist && session!=null && session.State.form==10)
                    return satellites ? satellites : satellites=Resources.Load<Texture>("DeepSpace/Satellites");
                if(layer==Layer.Mist) return nursery ? nursery : nursery=Resources.Load<Texture>("DeepSpace/Nursery");
                return Texture2D.whiteTexture;
            }
        }
        static readonly Color pearl=new Color(.89f,.91f,1);
        static readonly Color amber=new Color(1,.70f,.40f);
        static readonly Color blue=new Color(.39f,.66f,1);
        static readonly Color rose=new Color(1,.45f,.65f);
        const float Tau=Mathf.PI*2;
        struct Grain { public float angle, radial, noise, height; }
        static readonly Grain[] catalog=MakeCatalog();
        static Grain[] MakeCatalog()
        {
            var random=new System.Random(48911); var result=new Grain[1050];
            for(int i=0;i<result.Length;i++) result[i]=new Grain { angle=(float)random.NextDouble()*Tau,
                radial=Mathf.Sqrt((float)random.NextDouble()), noise=(float)random.NextDouble(), height=(float)random.NextDouble()-.5f };
            return result;
        }
        protected override void Awake(){base.Awake();raycastTarget=false;}
        bool wasVisible;
        void Update()
        {
            if(specimen>=0 || session==null)return;
            var s=session.State;
            bool worldsVisible=s.form<7 && (s.worldMask!=0 || s.seed!=0);
            bool visible=observedWorld>=0 || (layer==Layer.Mist ? s.form==7 || s.form==8 || s.form==10 :
                layer==Layer.Galaxies ? s.form>=8 : layer==Layer.Planets ? worldsVisible : s.form>=5 || s.seed!=0);
            if(visible || visible!=wasVisible)SetVerticesDirty();
            wasVisible=visible;
        }
        public void ShowSpecimen(int i){if(specimen!=i){specimen=i;SetVerticesDirty();}}
        static Vector2 Polar(float a,float r,float flat=1) => new Vector2(Mathf.Cos(a)*r,Mathf.Sin(a)*r*flat);
        static Vector2 Turn(Vector2 p,float a) => new Vector2(p.x*Mathf.Cos(a)-p.y*Mathf.Sin(a),p.x*Mathf.Sin(a)+p.y*Mathf.Cos(a));
        static Color Fade(Color c,float alpha){c.a=alpha;return c;}
        static void Quad(VertexHelper m,Vector2 p,Vector2 a,Vector2 b,Color tint)
        {
            int k=m.currentVertCount;
            m.AddVert(p-a-b,tint,Vector2.zero);m.AddVert(p-a+b,tint,Vector2.zero);
            m.AddVert(p+a+b,tint,Vector2.zero);m.AddVert(p+a-b,tint,Vector2.zero);
            m.AddTriangle(k,k+1,k+2);m.AddTriangle(k,k+2,k+3);
        }
        static void Stroke(VertexHelper m,Vector2 a,Vector2 b,float width,Color tint)
        {
            var d=(b-a)*.5f; var n=new Vector2(-d.y,d.x).normalized*width*.5f;
            Quad(m,(a+b)*.5f,d,n,tint);
        }
        static void Star(VertexHelper m,Vector2 p,float radius,Color tint)
        {
            Quad(m,p,new Vector2(radius,0),new Vector2(0,radius),Fade(tint,tint.a*.14f));
            Quad(m,p,new Vector2(radius*.51f,radius*.51f),new Vector2(-radius*.51f,radius*.51f),tint);
        }
        static void Halo(VertexHelper m,Vector2 p,float radius,Color tint)
        {
            int k=m.currentVertCount;m.AddVert(p,tint,Vector2.zero);
            for(int i=0;i<=28;i++) m.AddVert(p+Polar(i*Tau/28,radius),Fade(tint,0),Vector2.zero);
            for(int i=0;i<28;i++)m.AddTriangle(k,k+i+1,k+i+2);
        }
        // Polar UV mesh reveals the galaxy from the nucleus outward; missing arms remain transparent.
        static void Disc(VertexHelper m,Vector2 center,float size,float angle,int index,float extent,float alpha,Color tint,int strip=-1,float aspect=1)
        {
            bool planet=index>=0;
            Vector2 uv=planet ? new Vector2((index%3+.5f)/3,(1-index/3+.5f)/2) : Vector2.one*.5f;
            Vector2 uvScale=planet ? new Vector2(.47f/3,.47f/2) : Vector2.one*.50f;
            if(strip>=0){uv=new Vector2((strip+.5f)/3,.5f);uvScale=new Vector2(.495f/3,.495f);}
            int rings=planet?2:13, sides=planet?48:64, start=m.currentVertCount;
            for(int band=0;band<=rings;band++)
            {
                float radius=(float)band/rings;
                float reveal=planet?1:1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(extent-.21f,extent+.02f,radius));
                Color c=Fade(tint,reveal*alpha);
                for(int j=0;j<=sides;j++)
                {
                    Vector2 v=Polar(Tau*j/sides,radius);
                    m.AddVert(center+Turn(new Vector2(v.x*aspect,v.y),angle)*size,c,uv+Vector2.Scale(v,uvScale));
                    if(band==0||j==0)continue;
                    int d=start+band*(sides+1)+j, b=d-(sides+1);
                    m.AddTriangle(b-1,d-1,d);m.AddTriangle(b-1,d,b);
                }
            }
        }
        internal static bool ShowWorldOrbits(int form) => form < 3 || form == 5 || form == 6;

        internal static Vector2 Orbit(int i,float scale,float t)
        {
            float radius=scale*(.52f+i*.119f);
            return Turn(Polar(i*2.39f+.5f+t*(.095f/(1+i*.36f)),radius,.48f),.14f);
        }
        internal static float Stage(GameSession game)
        {
            var s=game.State;var b=game.Balance;
            double lo=b.forms[s.form].earnedRequired,hi=s.form+1<b.forms.Length?b.forms[s.form+1].earnedRequired:b.finalMass;
            return Mathf.Clamp01((float)((s.earned-lo)/(hi-lo)));
        }
        protected override void OnPopulateMesh(VertexHelper m)
        {
            m.Clear();
            if(specimen>=0)
            {
                float size=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)*.48f;
                Disc(m,rectTransform.rect.center,size,0,specimen<6?specimen:-1,1.3f,1,Color.white);return;
            }
            if(session==null)return;
            var s=session.State;int form=s.form;
            float scale=Mathf.Min(rectTransform.rect.width*.405f,rectTransform.rect.height*.43f);
            if(scale<1)return;
            float t=Time.unscaledTime*(s.settings.reducedEffects?.22f:1);
            float growth=Stage(session);
            if(observedWorld>=0)
            {
                int i=observedWorld;
                float mass=s.seed==i+1 ? (float)s.Accretion : 1;

                if(layer==Layer.Field)
                {
                    if(s.seed==i+1) for(int j=0;j<20;j++)
                    {
                        var g=catalog[j+271];
                        var pos=Polar(g.angle+t*.038f,scale*(.30f+g.radial*.46f),.70f);
                        Halo(m,pos,scale*(.04f+.05f*g.noise),Fade(i%2==0?amber:blue,.09f));
                    }
                    if(s.seed==i+1) for(int j=0;j<180;j++)
                    {
                        var g=catalog[j];float flight=Mathf.Repeat(t*.09f+g.noise,1);
                        float r=scale*(.15f+.82f*(1-flight)+mass*.16f);
                        var p=Polar(g.angle+flight*2.7f,r,.76f);
                        Star(m,p,.65f+g.radial*.7f,Fade(i%2==0?amber:blue,.75f*Mathf.Sin(flight*Mathf.PI)));
                    }
                    for(int j=0;j<190;j++)
                    {
                        var g=catalog[j]; var p=new Vector2((Mathf.Cos(g.angle)*g.radial)*rectTransform.rect.width*.5f,g.height*rectTransform.rect.height);
                        Star(m,p,.55f+g.noise*.65f,Fade(pearl,.22f+g.noise*.39f));
                    }
                }
                return;
            }
            float assembly=s.settings.reducedEffects?1:Mathf.SmoothStep(0,1,(Time.unscaledTime-assembledAt)/2.1f);
            scale*=Mathf.Lerp(.30f,1,assembly);
            if(layer==Layer.Mist)
            {
                if(form==7 || form==8)
                {
                    float density=form==7?.72f+.19f*growth:.46f*(1-growth);
                    Disc(m,Vector2.zero,scale*(.78f+.18f*growth),.05f*Mathf.Sin(t*.016f),-1,1.10f,density,Color.white,-1,1.48f);
                }
                if(form==10) for(int i=0;i<6;i++)
                {
                    float join=Mathf.Clamp01(growth*6.6f-i+.55f);
                    if(join<=0)continue;
                    var pos=Turn(Polar(i*2.399f+.6f+t*.015f,scale*(1.37f-.19f*join),.77f),-.17f);
                    float radius=scale*(.12f+.25f*join)*(i%3==0?1.35f:1);
                    Disc(m,pos,radius,.16f+i*.41f,-1,.45f+join,.55f+.45f*join,Color.white,i%3);
                }
                return;
            }
            if(layer==Layer.Galaxies)
            {
                if(form<8)return;
                float orientation=.12f*Mathf.Sin(t*.027f);
                if(form==8)Disc(m,Vector2.zero,scale*(.68f+.53f*growth),orientation,-1,.29f+.60f*growth,.64f,Color.white);
                if(form==9)Disc(m,Vector2.zero,scale*(1.01f+.32f*growth),orientation,-1,.73f+.49f*growth,1,Color.white);
                if(form==10)
                {
                    Disc(m,Vector2.zero,scale*(1.12f-.32f*growth),orientation,-1,1.25f,1,Color.white);

                }
                return;
            }
            if(form>=5)
            {
                bool stellar=form>=7;
                int count=form==5?450:form==6?225:form==7?390+(int)(420*growth):620+(int)(350*growth);
                if(s.settings.reducedEffects) count/=2;
                float extent=scale*(form==7?.96f+.20f*growth:1.04f);
                for(int i=0;i<count;i++)
                {
                    var g=catalog[i];float rad=g.radial;
                    float a=g.angle+t*.03f;
                    Vector2 loose=Polar(a,rad*extent,stellar?.70f:.38f);
                    Vector2 spiral=Polar((i%3)*Tau/3+rad*5.7f+g.height*.46f+t*.018f,rad*extent,.67f);
                    float curl=form==8?.12f+.8f*growth:form>=9?.94f:form==5?.66f*(1-growth):0;
                    var p=Turn(Vector2.Lerp(loose,spiral,curl),.24f);
                    if(form==7)
                    {
                        Vector2 knot=Polar((i%5)*2.399f,scale*(.23f+.45f*growth),.7f);
                        p=knot+loose*(.20f+.26f*g.noise);
                    }
                    Color c=(i%9==0)?rose:g.noise>.64f?amber:blue;
                    float radius=scale*(.0017f+.006f*Mathf.Pow(g.noise,4));
                    float intensity=(form>=9?.38f:.80f)*(.45f+.55f*g.noise);
                    Star(m,p,Mathf.Max(.42f,radius),Fade(c,intensity));
                    if(i%43==0)Halo(m,p,radius*6,Fade(c,.29f));
                }
                if(form<=6)
                {
                    float sun=scale*(form==5?Mathf.Lerp(.58f,1,growth):Mathf.Lerp(1,1.30f,growth));
                    Halo(m,Vector2.zero,sun*.46f,Fade(amber,.24f));Halo(m,Vector2.zero,sun*.23f,amber);
                    Halo(m,Vector2.zero,sun*.12f,pearl);Star(m,Vector2.zero,sun*.026f,Color.white);
                }
                if(form==7)for(int j=0;j<5;j++)
                {
                    var pos=Polar(j*2.399f,scale*(.23f+.45f*growth),.7f);
                    Halo(m,pos,scale*(.15f+.10f*growth),Fade(j%2==0?blue:amber,.45f));
                    Star(m,pos,scale*.012f,pearl);
                }
            }
            if(!ShowWorldOrbits(form))return;
            for(int i=0;i<6;i++)
            {
                if(!s.HasWorld(i)&&s.seed!=i+1)continue;
                if(form>=5)
                {
                    float radius=scale*(.52f+i*.119f);
                    Vector2 prev=Turn(Polar(0,radius,.48f),.14f);
                    for(int j=1;j<=72;j++){
                        var next=Turn(Polar(Tau*j/72,radius,.48f),.14f);
                        Stroke(m,prev,next,.7f,Fade(pearl,.14f));prev=next;
                    }
                }
                if(s.seed!=i+1)continue;
                var origin=Orbit(i,scale,t);float build=(float)s.Accretion;
                int n=s.settings.reducedEffects?28:82;
                for(int j=0;j<n;j++)
                {
                    var g=catalog[j];float phase=Mathf.Repeat(t*.13f+g.radial,1);
                    var path=Polar(g.angle+phase*2,scale*(.035f+(1-phase)*(.40f-.22f*build)),.68f);
                    Star(m,origin+path,Mathf.Max(.65f,scale*.008f),Fade(amber,Mathf.Sin(phase*Mathf.PI)*.8f));
                }
            }
        }
    }
}
