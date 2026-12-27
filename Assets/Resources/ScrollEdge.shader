// "Scroll 2 Layers Blended" of the client: a mask at rest over a tiled picture that runs along it.
Shader "MechFront/ScrollEdge"
{
    Properties
    {
        _MainTex ("Mask", 2D) = "white" {}
        _DetailTex ("Running layer", 2D) = "white" {}
        _Scroll ("Tiling and speed", Vector) = (1,1,0,0)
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
            sampler2D _MainTex,_DetailTex;
            float4 _Scroll;
            struct Input { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Pixel { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; float4 color : COLOR; };
            Pixel vert(Input v)
            {
                Pixel p;
                p.pos=UnityObjectToClipPos(v.pos);
                p.uv=float4(v.uv,v.uv*_Scroll.xy+frac(_Time.xy*_Scroll.zw));
                p.color=float4(GammaToLinearSpace(v.color.rgb),v.color.a);
                return p;
            }
            fixed4 frag(Pixel p) : SV_Target
            {
                return tex2D(_MainTex,p.uv.xy)*tex2D(_DetailTex,p.uv.zw)*p.color;
            }
            ENDCG
        }
    }
}
