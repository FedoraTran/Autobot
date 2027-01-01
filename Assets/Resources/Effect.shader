// The unlit effect shaders of the client in one place. The importer picks the formula and the blend state.
//   0  Mobile/Particles/Additive and Alpha Blended, GWebtop/Add without Z     tex*vertex
//   1  Particles/Additive (Soft)                                             tex*vertex, colour times alpha
//   2  Particles/Additive, GWebtop/Transparent/Tint Color                    2*tex*vertex*tint
//   3  AngryBots/FX/Additive and AlphaBlend                                  tex*tint
//   4  CGwell FX/Displacement Map Add                                        2*tex(uv+noise)*tint
//   5  GWebtop/Environment/Scroll 2 Layers                                   tex*detail*tint, both moving
//   6  AngryBots/InterlacePatternAdditive                                    tex*pattern
//   7  Particles/Alpha Blended Premultiply                                   tex*vertex*vertex.a
//   8  GWebtop/Environment/Self-illumination                                 1.3*tex*tint, opaque
Shader "MechFront/Effect"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {}
        _DetailTex ("Second layer", 2D) = "white" {}
        _TintColor ("Tint", Color) = (1,1,1,1)
        _Kind ("Formula", Float) = 0
        _Painted ("Uses vertex colour", Float) = 1
        _Hazy ("Takes the fog of the stage", Float) = 0
        _Scroll ("Scroll", Vector) = (0,0,0,0)
        _Wave ("Sine size", Vector) = (0,0,0,0)
        _Pace ("Sine speed", Vector) = (0,0,0,0)
        _Force ("Noise force, speed, gain", Vector) = (0,0,0,1)
        _Src ("Source blend", Float) = 5
        _Dst ("Target blend", Float) = 1
        _ZTest ("Depth test", Float) = 4
        _ZWrite ("Depth write", Float) = 0
        _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull [_Cull]
        ZWrite [_ZWrite]
        ZTest [_ZTest]
        Blend [_Src] [_Dst]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Haze.cginc"
            sampler2D _MainTex,_DetailTex;
            float4 _MainTex_ST,_DetailTex_ST,_TintColor,_Scroll,_Wave,_Pace,_Force;
            float _Kind,_Painted,_Hazy;
            struct Vertex { float4 pos:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct Pixel { float4 pos:SV_POSITION; float4 uv:TEXCOORD0; float depth:TEXCOORD1; float4 color:COLOR; };
            Pixel vert(Vertex v)
            {
                Pixel p;
                p.pos=UnityObjectToClipPos(v.pos);
                p.depth=p.pos.w;
                p.uv=float4(TRANSFORM_TEX(v.uv,_MainTex),TRANSFORM_TEX(v.uv,_DetailTex));
                p.color=_Painted>.5?v.color:float4(1,1,1,1);
                if(_Kind==5)p.uv+=frac(_Time.xyxy*_Scroll)+sin(_Time.x*_Pace)*_Wave;
                if(_Kind==6)p.uv.zw+=_Time.xx*_DetailTex_ST.zw;
                return p;
            }
            float4 Mix(Pixel p)
            {
                float2 at=p.uv.xy;
                if(_Kind==4)
                {
                    float2 push=tex2D(_DetailTex,at+_Time.xz*_Force.z).r+tex2D(_DetailTex,at+_Time.yx*_Force.z).r-1;
                    at+=push*_Force.xy;
                }
                float4 c=tex2D(_MainTex,at);
                if(_Kind==0)
                {
                    c*=saturate(p.color);
                    return float4(_Hazy>.5?Haze(c.rgb,p.depth):c.rgb,c.a);
                }
                c*=p.color;
                if(_Kind==1)return float4(c.rgb*c.a,c.a);
                if(_Kind==2 || _Kind==4)return c*_TintColor*2;
                if(_Kind==5)return c*tex2D(_DetailTex,p.uv.zw)*_TintColor*_Force.w;
                if(_Kind==6)return c*tex2D(_DetailTex,p.uv.zw);
                if(_Kind==7)return c*p.color.a;
                return c*_TintColor*_Force.w;
            }
            // The screen of a phone cuts every colour and opacity to its range before it blends.
            float4 frag(Pixel p):SV_Target{return saturate(Mix(p));}
            ENDCG
        }
    }
}
