// UI/Default without the step from sRGB to linear. The client renders in linear space and hands the colours of its widgets
// to the shader as they are, so they come out lighter than their numbers. Pictures are decoded as usual. Only the letters
// inside a clipped panel, that is in every list, use a shader of their own: "Unlit/Dynamic Font (SoftClip)" raises their
// colour and their opacity to the power of 2.2.
Shader "MechFront/Interface"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            struct Input { float4 pos : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Pixel { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float4 mask : TEXCOORD1; };
            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color,_TextureSampleAdd;
            float4 _ClipRect;
            float _UIMaskSoftnessX,_UIMaskSoftnessY;
            Pixel vert(Input v)
            {
                Pixel p;
                p.pos=UnityObjectToClipPos(v.pos);
                float2 size=p.pos.w/abs(mul((float2x2)UNITY_MATRIX_P,_ScreenParams.xy));
                float4 area=clamp(_ClipRect,-2e10,2e10);
                p.uv=TRANSFORM_TEX(v.uv,_MainTex);
                p.mask=float4(v.pos.xy*2-area.xy-area.zw,.25/(.25*half2(_UIMaskSoftnessX,_UIMaskSoftnessY)+abs(size)));
                p.color=v.color*_Color;
                #ifdef UNITY_UI_CLIP_RECT
                // Only fonts have a texture without colours, to which the interface adds white. Whatever is not clipped shares the
                // keyword, but its rectangle is boundless.
                if(_TextureSampleAdd.r>.5 && _ClipRect.z-_ClipRect.x<1e6)p.color=pow(p.color,2.2);
                #endif
                return p;
            }
            half4 frag(Pixel p) : SV_Target
            {
                half4 color=p.color*(tex2D(_MainTex,p.uv)+_TextureSampleAdd);
                #ifdef UNITY_UI_CLIP_RECT
                half2 inside=saturate((_ClipRect.zw-_ClipRect.xy-abs(p.mask.xy))*p.mask.zw);
                color.a*=inside.x*inside.y;
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a-.001);
                #endif
                color.rgb*=color.a;
                return color;
            }
            ENDCG
        }
    }
}
