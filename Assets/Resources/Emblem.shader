// GWebtop/Sorted Alpha Blended: an unlit emblem over the painted plates.
Shader "MechFront/Emblem"
{
    Properties { _MainTex ("Emblem", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent-1" "RenderType"="Transparent" }
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Pixel { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            sampler2D _MainTex;
            Pixel vert(appdata_base v) { Pixel p; p.pos=UnityObjectToClipPos(v.vertex); p.uv=v.texcoord.xy; return p; }
            fixed4 frag(Pixel p):SV_Target { fixed4 c=tex2D(_MainTex,p.uv); clip(c.a-.7); return c; }
            ENDCG
        }
    }
}
