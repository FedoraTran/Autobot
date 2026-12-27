// Finishes without a source shader. Their look was set by eye on picture values, so the sums stay in that space.
Shader "MechFront/Alloy"
{
    Properties
    {
        _MainTex ("Plating", 2D) = "white" {}
        _Tint ("Finish", Color) = (1,1,1,1)
        _Strength ("Lighting", Range(0,1)) = 0.65
        _Cut ("Cutoff", Float) = 0
        _Wing ("Wing finish", Float) = 0
        _Panel ("Beveled plating", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Pixel { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 normal:TEXCOORD1; float3 view:TEXCOORD2; float4 metal:COLOR; };
            sampler2D _MainTex;
            float4 _Tint;
            float _Strength, _Cut, _Wing, _Panel;
            Pixel vert(appdata_full v) {
                Pixel p;
                p.pos=UnityObjectToClipPos(v.vertex);
                p.uv=v.texcoord.xy;
                p.normal=UnityObjectToWorldNormal(v.normal);
                p.metal=v.color;
                p.view=WorldSpaceViewDir(v.vertex);
                return p;
            }
            float4 frag(Pixel p) : SV_Target {
                float3 tex=LinearToGammaSpace(tex2D(_MainTex,p.uv).rgb),tint=LinearToGammaSpace(_Tint.rgb);
                if (_Wing>.5) {
                    float blue=saturate((tex.b-tex.r)*6);
                    tex=lerp(tex,float3(tex.b*.93,tex.g*.29,tex.b*.64),blue);
                }
                clip(max(max(tex.r,tex.g),tex.b)-_Cut);
                float3 n=normalize(p.normal);
                float3 v=normalize(p.view);
                float3 key=normalize(v+float3(-.45,.88,0));
                float lit=saturate(dot(n,key));
                float fresnel=pow(1-saturate(abs(dot(v,n))),3);
                float gleam=pow(saturate(dot(n,normalize(key+v))),24)*.24;
                if(_Panel>.5) {
                    float3 pigment=p.metal.rgb * (.71+tex.g*.68);
                    float3 light=pigment * (.45+lit*.65) + .65*gleam + fresnel*.09;
                    return float4(GammaToLinearSpace(lerp(light*tint,p.metal.rgb,p.metal.a)),1);
                }
                float3 rgb=tex*tint;
                rgb=lerp(rgb,rgb*(.78+lit*.53)+gleam*tex+.11*fresnel*float3(.68,.8,1),_Strength);
                return float4(GammaToLinearSpace(rgb),1);
            }
            ENDCG
        }
    }
}
