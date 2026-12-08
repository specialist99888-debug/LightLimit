Shader "LightLimit/Accreting surface"
{
    Properties
    {
        [PerRendererData] _MainTex ("Planet photographic atlas", 2D) = "white" {}
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            sampler2D _MainTex;
            float4 _ClipRect;
            struct Input { float4 vertex:POSITION; fixed4 color:COLOR; float2 local:TEXCOORD0; float4 data:TEXCOORD1; };
            struct Output { float4 vertex:SV_POSITION; fixed4 color:COLOR; float2 local:TEXCOORD0; float4 data:TEXCOORD1; float2 ui:TEXCOORD2; };
            Output vert(Input v)
            {
                Output o; o.vertex=UnityObjectToClipPos(v.vertex); o.ui=v.vertex.xy;
                o.local=v.local; o.data=v.data; o.color=v.color; return o;
            }
            float hash(float2 p)
            {
                float3 n=frac(float3(p.xyx)*float3(.1031,.1030,.0973));
                n+=dot(n,n.yzx+33.33); return frac((n.x+n.y)*n.z);
            }
            float noise(float2 p)
            {
                float2 i=floor(p),f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                    lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            float weld(float a,float b,float k)
            {
                float h=saturate(.5+.5*(b-a)/k); return lerp(b,a,h)-k*h*(1-h);
            }
            float4 frag(Output i):SV_Target
            {
                float mass=i.data.z;
                float radius=.021+.89*pow(saturate(mass),.62);
                float2 q=i.local/radius;
                // Early material occupies separate seeded pockets. Their surfaces weld as mass increases.
                float loose=1-smoothstep(.04,.81,mass);
                float2 seed=i.data.xy*17;
                float hills=noise(q*3.1+seed)*.69+noise(q*9.4+seed)*.23+noise(q*28+seed)*.08;
                float rough=(hills-.5)*lerp(.56,.008,mass);
                float boundary=length(q)-1+rough;
                float2 mapping=q/(1-rough);
                float knots=smoothstep(.001,.05,mass)*loose;
                float dist=lerp(.72,1.76,loose);
                // Sample each incoming clump in its own local frame, including its illuminated limb.
                [unroll] for(int j=0;j<3;j++)
                {
                    float2 direction=j==0?float2(-.87,.31):j==1?float2(.66,.62):float2(.42,-.80);
                    float lobe=knots*(j==0?.34:j==1?.24:.31);
                    float2 offset=q-direction*dist;
                    float pocket=length(offset)-lobe+rough*.43;
                    float weight=smoothstep(-.05,.05,boundary-pocket)*smoothstep(.005,.04,lobe);
                    mapping=lerp(mapping,offset/max(.005,lobe-rough*.43),weight);
                    boundary=weld(boundary,pocket,.10*knots+.0001);
                }
                float flecks=noise(q*36+seed)*.72+noise(q*75+seed)*.28;
                float pores=smoothstep(.35,.91,length(q))*loose*(1-smoothstep(.12,.32,mass));
                boundary+=pores*smoothstep(.51,.76,flecks)*.40;
                float aa=max(fwidth(boundary),.002);
                float opacity=1-smoothstep(-aa,aa,boundary);
                clip(opacity-.002);
                float2 samplePoint=mapping/max(1,length(mapping)/.97);
                float2 uv=i.data.xy+samplePoint*float2(.47/3,.47/2);
                float3 surface=tex2D(_MainTex,uv).rgb;
                float3 cooled=tex2D(_MainTex,float2(.5,.75)+samplePoint*float2(.47/3,.47/2)).rgb;
                float primary=i.data.w;
                surface=lerp(surface,cooled,primary*smoothstep(.60,.99,mass+(hills-.5)*.24));
                float ash=dot(surface,float3(.27,.58,.15));
                float3 aggregate=lerp(float3(.058,.046,.048),float3(.66,.51,.36),saturate(ash*.72+hills*.53+flecks*.31));
                float3 normal=float3(samplePoint,sqrt(saturate(1-dot(samplePoint,samplePoint))));
                float terminator=.20+.86*saturate(dot(normal,normalize(float3(-.72,.55,.55))));
                surface=lerp(aggregate*terminator, surface,smoothstep(.025,.43,mass));
                float edge=(1-smoothstep(.013,.085,abs(boundary)))*loose;
                surface+=float3(.23,.115,.055)*edge*saturate(.6-q.x*.4+q.y*.3);
                float alpha=opacity*i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                alpha*=UnityGet2DClipping(i.ui,_ClipRect);
                #endif
                return float4(surface*i.color.rgb,alpha);
            }
            ENDCG
        }
    }
}
