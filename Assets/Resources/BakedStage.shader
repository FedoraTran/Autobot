// Lit scenery of the original maps. The client renders in linear space and stores its lightmaps with a doubled
// range, so the baked light is decoded with 2^2.2. Parts without a light map get the flat ambient light of the scene.
Shader "MechFront/BakedStage"
{
    Properties
    {
        _MainTex ("Surface", 2D) = "white" {}
        _LightTex ("Irradiance", 2D) = "gray" {}
        _Flat ("Light without a map, used when its alpha is one", Color) = (0,0,0,0)
        _Tint ("Tint", Color) = (1,1,1,1)
        _Cut ("Cutoff", Float) = 0
        _Src ("Source blend", Float) = 1
        _Dst ("Target blend", Float) = 0
        _ZWrite ("Depth write", Float) = 1
        _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull [_Cull]
        ZWrite [_ZWrite]
        Blend [_Src] [_Dst]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex,_LightTex;
            float4 _Flat,_Tint;
            float _Cut;
            struct Vertex { float4 pos:POSITION; float2 uv:TEXCOORD0; float2 light:TEXCOORD1; };
            struct Pixel { float4 pos:SV_POSITION; float4 uv:TEXCOORD0; };
            Pixel vert(Vertex v) {
                Pixel p;
                p.pos=UnityObjectToClipPos(v.pos);
                p.uv=float4(v.uv,v.light);
                return p;
            }
            float4 frag(Pixel p) : SV_Target {
                float4 base=tex2D(_MainTex,p.uv.xy)*_Tint;
                clip(base.a-_Cut);
                float3 light=_Flat.a>.5?_Flat.rgb:tex2D(_LightTex,p.uv.zw).rgb*4.59482;
                return float4(base.rgb*light,base.a);
            }
            ENDCG
        }
    }
}
