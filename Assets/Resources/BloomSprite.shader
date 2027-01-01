Shader "MechFront/BloomSprite"
{
    Properties
    {
        _MainTex ("Emission", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color;
            struct Input { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Pixel vert(Input v)
            {
                Pixel p;
                p.pos=UnityObjectToClipPos(v.pos);
                p.uv=TRANSFORM_TEX(v.uv,_MainTex);
                p.color=v.color*_Color;
                return p;
            }
            fixed4 frag(Pixel p) : SV_Target
            {
                return float4(tex2D(_MainTex,p.uv).rgb*p.color.rgb,p.color.a);
            }
            ENDCG
        }
    }
}
