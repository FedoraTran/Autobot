Shader "MechFront/MechTrail"
{
    Properties
    {
        _MainTex ("Trail", 2D) = "white" {}
        _TintColor ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 _TintColor;
            struct Attributes { float4 pos:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct Pixel { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            Pixel vert(Attributes v)
            {
                Pixel p;
                p.pos=UnityObjectToClipPos(v.pos);
                p.uv=v.uv;
                p.color=v.color*_TintColor;
                return p;
            }
            fixed4 frag(Pixel p):SV_Target
            {
                return tex2D(_MainTex,p.uv)*p.color;
            }
            ENDCG
        }
    }
}
