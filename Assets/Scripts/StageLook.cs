using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace MechFront
{
    // Materials of the original scenes. Looks.bytes lists them for the sections of a stage, Gates.bytes for the doors.
    //   0  Mobile/VertexLit under a light map        tex*light
    //   1  Particles/Additive                        2*tex*tint, added
    //   2  GWebtop/Environment/Scroll 2 Layers       tex*detail*tint, both moving, added
    //   3  CGwell FX/Displacement Map Add            2*tex(uv+noise)*tint, added
    //   4  GWebtop/Environment/Self-illumination     1.3*tex*tint
    //   5  Mobile/VertexLit without a light map      tex*ambient
    //   6  Mobile/Particles/Alpha Blended            tex*vertex, blended
    //   7  Transparent/Diffuse                       tex*tint*light, blended
    //   8  Transparent/Cutout/Diffuse                tex*tint*light, cut at the given alpha
    //   9  Unlit/Texture Colored                     tex*vertex*factor
    //  10  Unlit/Texture Colored without colours     tex
    //  11  InterlacePatternBlend                     tex*moving pattern, blended
    //  12  Mobile/Unlit                              tex
    // Of all the shaders in client 4.9.18 a single one was built with fog: the alpha blended one (6) of Command Post. Walls,
    // sky and mechs never take it, the names of the mech shaders even end with "noFog".
    internal static class StageLook
    {
        internal static bool Lit(int kind)=>kind is 0 or 5 or 7 or 8 or 12;
        internal static bool Painted(int kind)=>kind is 6 or 9;

        internal static Material Make(int kind,Texture picture,Color tint,float gain,Texture light,Color ambient)
        {
            var made=new Material(Resources.Load<Shader>(Lit(kind)?"BakedStage":"Effect")){mainTexture=picture};
            void Blend(BlendMode from,BlendMode to,bool depth,bool front)
            {
                made.SetFloat("_Src",(float)from);
                made.SetFloat("_Dst",(float)to);
                made.SetFloat("_ZWrite",depth?1:0);
                made.SetFloat("_Cull",(float)(front?CullMode.Back:CullMode.Off));
                made.renderQueue=(int)(to==BlendMode.Zero?RenderQueue.Geometry:RenderQueue.Transparent);
            }
            if(Lit(kind))
            {
                if(kind==12)made.SetColor("_Flat",Color.white);
                else if(light)made.SetTexture("_LightTex",light);
                else made.SetColor("_Flat",new Color(ambient.r,ambient.g,ambient.b,1));
                if(kind is 7 or 8)made.SetColor("_Tint",tint);
                if(kind==7)Blend(BlendMode.SrcAlpha,BlendMode.OneMinusSrcAlpha,false,true);
                if(kind==8)
                {
                    made.SetFloat("_Cut",gain);
                    made.renderQueue=(int)RenderQueue.AlphaTest;
                }
                return made;
            }
            made.SetFloat("_Painted",Painted(kind)?1:0);
            made.SetFloat("_Hazy",kind==6?1:0);
            made.SetFloat("_Kind",kind switch{1=>2,2=>5,3=>4,6=>0,11=>6,_=>3});
            made.SetColor("_TintColor",tint);
            made.SetVector("_Force",new Vector4(0,0,0,gain));
            if(kind is 1 or 3)Blend(BlendMode.SrcAlpha,BlendMode.One,false,false);
            else if(kind==2)Blend(BlendMode.SrcAlpha,BlendMode.One,true,true);
            else if(kind is 6 or 11)Blend(BlendMode.SrcAlpha,BlendMode.OneMinusSrcAlpha,false,false);
            else Blend(BlendMode.One,BlendMode.Zero,true,true);
            return made;
        }

        // The second picture and the motion of kinds 2, 3 and 11 in Looks.bytes.
        internal static bool Moving(int kind)=>kind is 2 or 3 or 11;
        internal static void Layers(BinaryReader b,Material made,int kind,string directory)
        {
            made.SetTexture("_DetailTex",Resources.Load<Texture2D>(directory+b.ReadString()));
            foreach(string slot in new[]{"_MainTex","_DetailTex"})
            {
                Vector4 tile=Four(b);
                made.SetTextureScale(slot,new Vector2(tile.x,tile.y));
                made.SetTextureOffset(slot,new Vector2(tile.z,tile.w));
            }
            Vector4 motion=Four(b);
            if(kind==2)made.SetVector("_Scroll",motion);
            else if(kind==3)made.SetVector("_Force",new Vector4(motion.x,motion.y,motion.z,1));
        }

        // GWebtop/Sorted Alpha Blended: the plain picture from both sides, cut below seven tenths.
        internal static Material Skin(Texture picture)
        {
            var made=new Material(Resources.Load<Shader>("BakedStage")){mainTexture=picture};
            made.SetColor("_Flat",Color.white);
            made.SetFloat("_Cut",.7f);
            made.SetFloat("_Src",(float)BlendMode.SrcAlpha);
            made.SetFloat("_Dst",(float)BlendMode.OneMinusSrcAlpha);
            made.SetFloat("_Cull",(float)CullMode.Off);
            made.renderQueue=(int)RenderQueue.Transparent-1;
            return made;
        }

        internal static Vector4 Four(BinaryReader b)=>new(b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle());

        // One line of Gates.bytes: kind, pictures, tint, tilings, motion, gain and the light map of the metal parts.
        internal static Material Read(BinaryReader b,string directory,Color ambient,Dictionary<string,Material> known,List<Object> owned)
        {
            int kind=b.ReadInt32();
            string main=b.ReadString(),detail=b.ReadString();
            Vector4 tint=Four(b),tile=Four(b),motion=Four(b);
            float gain=b.ReadSingle();
            string key=kind+main+detail+tint;
            if(known.TryGetValue(key,out var made))return made;
            made=Make(kind,Resources.Load<Texture2D>(main),tint,gain,null,ambient);
            made.name=main;
            owned.Add(made);
            known[key]=made;
            if(kind is not (2 or 3))return made;
            made.SetTexture("_DetailTex",Resources.Load<Texture2D>(detail));
            made.SetTextureScale("_MainTex",new Vector2(tile.x,tile.y));
            made.SetTextureScale("_DetailTex",new Vector2(tile.z,tile.w));
            if(kind==2)made.SetVector("_Scroll",motion);
            else made.SetVector("_Force",new Vector4(motion.x,motion.y,motion.z,1));
            return made;
        }
    }
}
