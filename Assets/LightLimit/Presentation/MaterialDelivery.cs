using UnityEngine;

namespace LightLimit
{
    public sealed partial class CosmosGraphic
    {
        public bool deliveriesOnly;
        public int observedWorld=-1;
        static readonly Color cargoColor=Palette.Hex("#F5CCA1");
        static readonly Color flightLight=Palette.Hex("#8EDCE7");
        static readonly Color basalt=Palette.Hex("#A68B7D");

        static Vector2 Flight(Vector2 source,Vector2 landing,float fraction,float curve)
        {
            Vector2 diff=landing-source;
            Vector2 side=new Vector2(-diff.y,diff.x);
            return Vector2.Lerp(source,landing,fraction)+side*(Mathf.Sin(fraction*Mathf.PI)*curve);
        }

        void Courier(int lane,float time,float fieldSize,float radius,Vector2 body,bool reduced)
        {
            float a=lane*2.39996f+.38f+.12f*Mathf.Sin(time*.05f+lane);
            Vector2 outward=P(a,1);
            Vector2 source=body+P(a+.42f,fieldSize*(1.07f+.13f*R(lane+66)),.77f);
            Vector2 surface=body+outward*(radius*.95f);
            float unit=Mathf.Clamp(fieldSize*.017f,2.1f,5.3f);
            Vector2 dock=surface+outward*(unit*2.6f);
            float phase=Mathf.Repeat(time/(6.0f+1.6f*R(lane+43))+lane*.377f,1);
            float inbound=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.60f,phase));
            float outbound=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.73f,1,phase));
            bool returning=phase>=.73f;
            Vector2 position=returning?Flight(dock,source,outbound,-.24f):Flight(source,dock,inbound,.24f);
            Vector2 heading=(returning?source-dock:dock-source).normalized;
            Vector2 side=new Vector2(-heading.y,heading.x);

            // Material is visible in the pickup pocket, in the hold, then falling onto the surface.
            for(int j=0;j<5;j++)
            {
                Vector2 pile=source+P(j*2.39996f,unit*(.7f+.31f*j),.65f);
                Vector2 hold=position-heading*unit*1.35f+side*(j-2)*unit*.30f;
                Vector2 endpoint=surface+side*(j-2)*unit*.53f;
                float collected=Mathf.SmoothStep(0,1,Mathf.InverseLerp(j*.015f,.075f+j*.015f,phase));
                float unloaded=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.60f+j*.013f,.67f+j*.013f,phase));
                Vector2 parcel=returning?pile:Vector2.Lerp(Vector2.Lerp(pile,hold,collected),endpoint,unloaded);
                float alpha=returning?outbound:1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,.73f,phase));
                Mineral(parcel,unit*(.32f+.11f*R(lane*13+j)),Palette.Alpha(cargoColor,alpha));
                if(!returning && unloaded>0 && unloaded<1)
                    Line(parcel,parcel+outward*unit*1.9f,.65f,Palette.Alpha(cargoColor,.65f));
            }

            var tail=position-heading*unit*1.25f;
            Disc(tail-heading*unit,unit*1.65f,Palette.Alpha(flightLight,.23f),12,true);
            Line(tail,tail-heading*(returning?2.4f:1.55f)*unit,unit*.38f,flightLight);
            Line(position-side*unit*1.65f,position+side*unit*1.65f,unit*.52f,Palette.Muted);
            for(int sign=-1;sign<=1;sign+=2)
            {
                Vector2 pod=position+side*(sign*unit*1.36f);
                Line(pod-heading*unit*.65f,pod+heading*unit*.55f,unit*.69f,flightLight);
            }
            Line(tail,position+heading*unit,unit*1.15f,Palette.Ink);
            Disc(position+heading*unit*.75f,unit*.41f,Palette.Warm,10);

            float impact=Mathf.Clamp01(1-Mathf.Abs(phase-.69f)/.065f);
            if(impact<=0)return;
            Disc(surface,unit*(2+3*impact),Palette.Alpha(cargoColor,.48f*impact),16,true);
            if(!reduced) for(int j=0;j<7;j++)
            {
                Vector2 kick=outward*(.4f+R(lane+j))+side*(R(lane+3*j)-.5f)*2;
                Disc(surface+kick*unit*(1-impact)*4,unit*.30f,Palette.Alpha(cargoColor,impact),8);
            }
        }

        void DrawRingHalf(bool front,float growth)
        {
            float scale=Mathf.Min(rectTransform.rect.width*.405f,rectTransform.rect.height*.43f);
            float surface=AccretionSurface.Radius(scale*.91f,AccretionSurface.PrimaryMass(session));
            float inner=surface*1.09f,outer=inner+scale*(.12f+.25f*growth);
            float tilt=.26f+.11f*growth, alpha=.25f+.75f*growth;
            Rect tile=ObservatoryArt.Tile(5);
            int k=mesh.currentVertCount;
            for(int j=0;j<=80;j++)
            {
                float a=j*Mathf.PI/80*(front?-1:1);
                Vector2 v=P(a,1);
                for(int edge=0;edge<2;edge++)
                {
                    var plane=new Vector2(v.x,v.y*tilt)*(edge==0?inner:outer);
                    var p=new Vector2(plane.x*.9359f+plane.y*.3523f,-plane.x*.3523f+plane.y*.9359f);
                    var uv=tile.center+Vector2.Scale(v,tile.size)*(edge==0?.255f:.495f);
                    mesh.AddVert(p,Palette.Alpha(Color.white,alpha),uv);
                }
                if(j==0)continue;
                int n=k+j*2;
                mesh.AddTriangle(n-2,n-1,n+1);mesh.AddTriangle(n-2,n+1,n);
            }
        }

        void DrawDeliveries()
        {
            if(session==null)return;
            var state=session.State;
            bool detail=observedWorld>=0, seed=detail && state.seed==observedWorld+1;
            if(detail && !seed)return;
            if(!detail && state.form>=3)return;
            bool reduced=state.settings.reducedEffects;
            float time=Time.unscaledTime*(reduced?.72f:1);
            float scale=Mathf.Min(rectTransform.rect.width*.405f,rectTransform.rect.height*.43f);
            float mass=detail?(float)state.Accretion:AccretionSurface.PrimaryMass(session);
            float r=AccretionSurface.Radius(scale*(detail?.96f:.91f),mass);
            if(!detail && state.form==2)
            {
                float g=Mathf.Pow(UniverseGraphic.Stage(session),.55f);
                DrawRingHalf(true,g);
                if(state.completedProjects.Contains("network"))
                    for(int j=0;j<6;j++)Satellite(P(time*.12f+j*Mathf.PI/3,scale*1.08f,.65f),2.6f,Palette.Warm);
            }
            float activity=detail||state.form>0?1:Mathf.Clamp01((float)state.earned/55);
            int grains=Mathf.RoundToInt((reduced?50:155)*activity);
            for(int i=0;i<grains;i++)
            {
                float a=i*2.39996f+.15f*Mathf.Sin(time*.08f+i);
                float phase=Mathf.Repeat(time*(.07f+R(i+27)*.11f)+R(i+304),1);
                Vector2 source=P(a+.43f,scale*(.86f+.36f*R(i+98)),.77f);
                Vector2 end=P(a,r*(.83f+.17f*R(i+71)));
                Vector2 spot=Flight(source,end,Mathf.SmoothStep(0,1,phase),.30f+R(i+41)*.20f);
                float alpha=Mathf.Min(1,phase*9)*Mathf.Min(1,(1-phase)*16)*(.24f+.60f*R(i+76));
                float size=Mathf.Clamp(scale*(.0017f+.0037f*R(i+261)),.45f,1.8f);
                Disc(spot,size,Palette.Alpha(i%3==0?cargoColor:basalt,alpha),8);
                if(!reduced && phase>.55f && i%5==0)
                    Line(spot,spot+(source-end).normalized*size*2.7f,.55f,Palette.Alpha(cargoColor,alpha*.42f));
            }
            int collectors=state.Level("collector"),drones=state.Level("drone");
            int fleet=(collectors>0?1:0)+(collectors>=10?1:0)+(drones>0?1:0)+(drones>=10?1:0)+(drones>=25?1:0);
            for(int i=0;i<Mathf.Min(reduced?3:5,fleet);i++)Courier(i,time,scale,r,Vector2.zero,reduced);
        }
    }
}
