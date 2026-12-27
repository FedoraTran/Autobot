Shader "MechFront/Steel"
{
    Properties
    {
        _Tint ("Color", Color) = (0.3, 0.4, 0.45, 1)
        _Glow ("Emission", Color) = (0, 0, 0, 1)
        _Metal ("Metal", Range(0, 1)) = 0.22
        _Finish ("Smoothness", Range(0, 1)) = 0.32
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        fixed4 _Tint;
        half4 _Glow;
        half _Metal;
        half _Finish;

        struct Input { float3 worldPos; };

        void surf (Input input, inout SurfaceOutputStandard output)
        {
            float3 cell = floor(input.worldPos * 52);
            float grain = frac(sin(dot(cell, float3(17.17, 53.61, 113.11))) * 43758.54);
            output.Albedo = _Tint.rgb * lerp(0.93, 1.05, grain);
            output.Emission = _Glow.rgb;
            output.Metallic = _Metal;
            output.Smoothness = _Finish;
        }
        ENDCG
    }
    FallBack "Standard"
}

