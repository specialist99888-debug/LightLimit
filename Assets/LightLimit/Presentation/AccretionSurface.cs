using UnityEngine;
using UnityEngine.UI;

namespace LightLimit
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class AccretionSurface : MaskableGraphic
    {
        public GameSession session;
        public int observedWorld=-1;
        static Material surfaceMaterial;

        public override Texture mainTexture => UniverseGraphic.Worlds;
        public override Material defaultMaterial
        {
            get
            {
                if(!surfaceMaterial)
                {
                    surfaceMaterial=new Material(Resources.Load<Shader>("DeepSpace/Accretion"));
                    surfaceMaterial.hideFlags=HideFlags.HideAndDontSave;
                }
                return surfaceMaterial;
            }
        }
        protected override void Awake(){base.Awake();raycastTarget=false;}
        void Update(){if(session!=null && (observedWorld>=0 || session.State.form<7))SetVerticesDirty();}

        public static float PrimaryMass(GameSession game)
        {
            float stage=UniverseGraphic.Stage(game);
            switch(game.State.form)
            {
                case 0: return Mathf.Lerp(0,.29f,stage);
                case 1: return Mathf.Lerp(.29f,.67f,stage);
                default: return Mathf.Lerp(.67f,1,stage);
            }
        }
        public static float Radius(float extent,float mass) => extent*(.021f+.89f*Mathf.Pow(Mathf.Clamp01(mass),.62f));

        static void Deposit(VertexHelper mesh,Vector2 p,float extent,float mass,int world,bool primary)
        {
            Vector4 data=new Vector4((world%3+.5f)/3,(1-world/3+.5f)/2,mass,primary?1:0);
            int k=mesh.currentVertCount;
            void Corner(float x,float y)
            {
                var v=UIVertex.simpleVert;v.position=p+new Vector2(x,y)*extent;
                v.color=Color.white;v.uv0=new Vector4(x,y,0,0);v.uv1=data;mesh.AddVert(v);
            }
            Corner(-1,-1);Corner(-1,1);Corner(1,1);Corner(1,-1);
            mesh.AddTriangle(k,k+1,k+2);mesh.AddTriangle(k,k+2,k+3);
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();if(session==null)return;
            var s=session.State;var rect=rectTransform.rect;
            float scale=Mathf.Min(rect.width*.405f,rect.height*.43f);
            if(observedWorld>=0)
            {
                float mass=s.seed==observedWorld+1?(float)s.Accretion:1;
                Deposit(mesh,Vector2.zero,scale*.96f,mass,observedWorld,false);return;
            }
            if(s.form<3) Deposit(mesh,Vector2.zero,scale*.91f,PrimaryMass(session),0,true);
            if(!UniverseGraphic.ShowWorldOrbits(s.form))return;
            float time=Time.unscaledTime*(s.settings.reducedEffects?.22f:1);
            for(int i=0;i<session.Balance.worlds.Length;i++)
            {
                if(!s.HasWorld(i)&&s.seed!=i+1)continue;
                float mass=s.seed==i+1?(float)s.Accretion:1;
                float extent=scale*((s.form>=5?.16f:.095f)+(i==3?.04f:0));
                Deposit(mesh,UniverseGraphic.Orbit(i,scale,time),extent,mass,i,false);
            }
        }
    }
}
