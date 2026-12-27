// The lighting of the original mech materials. Version 4.9.18 renders in linear space and so does this project.
// Four recorded paint colours match within one percent.
//   body      GWebtop/BRDFLit        tex*(clamp(probe,0,2)+.8), and +1 under paint (GWebtop/BRDFLit-Decal)
//   held gun  GWebtop/BRDFLit-gun    tex*clamp(probe,0,2)*2 + pow(N.H,40)*factor*.1
//   first person guns                tex*(probe + hand light*N.L), and the red heat lamp
//   swords    GWebtop/BRDFLit-mine   tex*probe + tex*.5 + pow(N.H,gloss)*2.3
//   cockpit   Self-Illumin/Diffuse   tex*(ambient+1)
// The scenes only hold baked suns. The one live directional light hangs on the pilot's camera and reaches the
// layer of the hands alone.
Shader "MechFront/Armor"
{
    Properties
    {
        _MainTex ("Surface", 2D) = "white" {}
        _DecalTex ("Paint pattern", 2D) = "black" {}
        _Color ("Paint", Color) = (1,1,1,1)
        _Coat ("Painted", Float) = 0
        _Base ("Probe share", Float) = 1
        _Self ("Own light", Float) = .8
        _Top ("Brightest probe", Float) = 2
        _Gloss ("Highlight", Float) = 0
        _Power ("Highlight power", Float) = 40
        _Fine ("Highlight per pixel", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct Pixel
            {
                float4 pos:SV_POSITION;
                float4 uv:TEXCOORD0;
                float3 light:TEXCOORD1;
                float3 lamp:TEXCOORD2;
                float3 normal:TEXCOORD3;
                float3 view:TEXCOORD4;
                float shine:TEXCOORD5;
            };
            sampler2D _MainTex,_DecalTex;
            float4 _Color,_Probe[7],_Heat,_HeatAt,_Sun;
            float _Coat,_Base,_Self,_Top,_Gloss,_Power,_Fine;

            float3 Probe(float3 n)
            {
                float4 v=float4(n,1),q=n.yzzx*n.xyzz;
                float3 low=float3(dot(_Probe[0],v),dot(_Probe[1],v),dot(_Probe[2],v));
                float3 high=float3(dot(_Probe[3],q),dot(_Probe[4],q),dot(_Probe[5],q));
                return low+high+_Probe[6].rgb*(n.x*n.x-n.y*n.y);
            }
            // Unity's vertex point light. The last component of the place is the range.
            float3 Lamp(float3 n,float3 at,float4 color,float4 place)
            {
                float3 d=place.xyz-at;
                float s=max(dot(d,d),1e-6);
                return color.rgb*color.a*max(0,dot(n,d)/sqrt(s))/(1+25*s/max(1e-4,place.w*place.w));
            }
            // Without a live light Unity hands these shaders one along +Z.
            float Shine(float3 n,float3 view)
            {
                float3 l=_Sun.w>0?_Sun.xyz:float3(0,0,1);
                return pow(saturate(dot(n,normalize(view+l))),_Power)*_Gloss;
            }
            Pixel vert(appdata_full v)
            {
                Pixel p;
                float3 at=mul(unity_ObjectToWorld,v.vertex).xyz;
                float3 n=normalize(mul((float3x3)unity_ObjectToWorld,v.normal));
                p.pos=UnityObjectToClipPos(v.vertex);
                p.uv=float4(v.texcoord.xy,v.texcoord1.xy);
                p.normal=n;
                p.view=normalize(_WorldSpaceCameraPos-at);
                p.light=clamp(Probe(n),0,_Top)+(_Fine>.5?0:_Sun.w*saturate(dot(n,_Sun.xyz)));
                p.lamp=Lamp(n,at,_Heat,_HeatAt);
                p.shine=Shine(n,p.view);
                return p;
            }
            float4 frag(Pixel p):SV_Target
            {
                float3 raw=tex2D(_MainTex,p.uv.xy).rgb,tex=raw;
                if(_Coat>.5)
                {
                    float tone=dot(tex,float3(.0396819152,.45802179,.00609653955));
                    float3 decal=tex2D(_DecalTex,p.uv.zw).rgb;
                    tex=lerp(tex,tone*_Color.rgb*decal.g,decal.r);
                }
                float shine=_Fine>.5?Shine(normalize(p.normal),normalize(p.view)):p.shine;
                float3 lit=tex*(p.light*_Base+_Self)+shine;
                // The strength of the heat lamp comes from recorded pictures and adds to the picture values.
                if(_Heat.a>0)lit=GammaToLinearSpace(LinearToGammaSpace(lit)+LinearToGammaSpace(raw)*p.lamp);
                return float4(lit,1);
            }
            ENDCG
        }
    }
}
