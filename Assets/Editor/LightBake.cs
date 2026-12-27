using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace MechFront
{
    // Bakes the stages again with the lights of the original scenes. Tools/rebake_light.py writes the input to
    // Build/StageLight and takes from the result only the parts where the stored light maps are out of place.
    public static class LightBake
    {
        private const string Place="Assets/LightBake";

        [MenuItem("Mech Front/Bake stage light")]
        public static void Run()
        {
            if(!AssetDatabase.IsValidFolder(Place))AssetDatabase.CreateFolder("Assets","LightBake");
            string only=Environment.GetEnvironmentVariable("MECH_STAGE");
            foreach(string file in Directory.GetFiles("Build/StageLight","*.bin"))
            {
                string stage=Path.GetFileNameWithoutExtension(file);
                if(!string.IsNullOrEmpty(only) && !only.Split(',').Contains(stage))continue;
                var clock=System.Diagnostics.Stopwatch.StartNew();
                Bake(stage,file);
                Debug.Log($"LIGHT {stage} done in {clock.Elapsed.TotalSeconds:0} s");
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            AssetDatabase.DeleteAsset(Place);
        }

        private static void Bake(string stage,string file)
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            using var b=new BinaryReader(File.OpenRead(file));
            Vector3 Point()=>new(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            Vector2 Spot()=>new(b.ReadSingle(),b.ReadSingle());
            T[] Many<T>(int count,Func<T> read){var a=new T[count];for(int i=0;i<count;i++)a[i]=read();return a;}
            var paints=new Dictionary<string,Material>();
            Material Paint(string picture)
            {
                if(paints.TryGetValue(picture,out var made))return made;
                made=new Material(Shader.Find("Legacy Shaders/Diffuse")){mainTexture=Resources.Load<Texture2D>("Stages/"+stage+"/"+picture)};
                AssetDatabase.CreateAsset(made,$"{Place}/{stage}_{(picture==""?"plain":picture)}.mat");
                return paints[picture]=made;
            }
            var parts=new MeshRenderer[b.ReadInt32()];
            for(int k=0;k<parts.Length;k++)
            {
                var node=new GameObject(b.ReadString());
                int count=b.ReadInt32();
                var mesh=new Mesh{indexFormat=IndexFormat.UInt32,vertices=Many(count,Point),normals=Many(count,Point),uv=Many(count,Spot),uv2=Many(count,Spot)};
                var sets=new List<int[]>();
                var looks=new List<Material>();
                for(int n=b.ReadInt32();n>0;n--)
                {
                    string picture=b.ReadString();
                    bool clear=b.ReadInt32()!=0;
                    var faces=Many(b.ReadInt32(),b.ReadInt32);
                    // Glass and glowing sheets neither block nor reflect the light.
                    if(clear)continue;
                    sets.Add(faces);
                    looks.Add(Paint(picture));
                }
                mesh.subMeshCount=sets.Count;
                for(int i=0;i<sets.Count;i++)mesh.SetTriangles(sets[i],i);
                node.AddComponent<MeshFilter>().sharedMesh=mesh;
                var shown=parts[k]=node.AddComponent<MeshRenderer>();
                shown.sharedMaterials=looks.ToArray();
                GameObjectUtility.SetStaticEditorFlags(node,StaticEditorFlags.ContributeGI);
                shown.receiveGI=ReceiveGI.Lightmaps;
                shown.scaleInLightmap=1;
            }
            for(int n=b.ReadInt32();n>0;n--)
            {
                var light=new GameObject("Light").AddComponent<Light>();
                int type=b.ReadInt32();
                light.type=type switch{0=>LightType.Spot,1=>LightType.Directional,3=>LightType.Rectangle,_=>LightType.Point};
                light.transform.position=Point();
                Vector3 ahead=Point();
                light.transform.rotation=Quaternion.LookRotation(ahead,Point());
                light.color=new Color(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                light.intensity=b.ReadSingle();
                light.range=b.ReadSingle();
                light.spotAngle=b.ReadSingle();
                light.bounceIntensity=b.ReadSingle();
                light.areaSize=Spot();
                light.shadows=(LightShadows)b.ReadInt32();
                light.lightmapBakeType=LightmapBakeType.Baked;
            }
            RenderSettings.skybox=null;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            var settings=new LightingSettings
            {
                name="Stage",bakedGI=true,realtimeGI=false,lightmapper=LightingSettings.Lightmapper.ProgressiveCPU,
                lightmapResolution=4,lightmapMaxSize=2048,lightmapPadding=2,maxBounces=4,directSampleCount=32,indirectSampleCount=192,
                environmentSampleCount=192,lightmapCompression=LightmapCompression.None,ao=false,directionalityMode=LightmapsMode.NonDirectional,
                albedoBoost=b.ReadSingle(),indirectScale=1,mixedBakeMode=MixedLightingMode.IndirectOnly
            };
            Lightmapping.lightingSettings=settings;
            EditorSceneManager.SaveScene(scene,$"{Place}/{stage}.unity");
            using var w=new BinaryWriter(File.Create(Path.ChangeExtension(file,".out")));
            // The second pass doubles the indirect light. The difference tells how much of the light is indirect.
            for(int pass=1;pass<3;pass++)
            {
                settings.indirectScale=pass;
                if(!Lightmapping.Bake())throw new InvalidOperationException("The bake of "+stage+" failed");
                w.Write(parts.Length);
                foreach(var part in parts)
                {
                    var at=part.lightmapScaleOffset;
                    w.Write(part.lightmapIndex);
                    w.Write(at.x);w.Write(at.y);w.Write(at.z);w.Write(at.w);
                }
                Write(w);
            }
            Debug.Log($"LIGHT {stage}: {parts.Length} parts, {LightmapSettings.lightmaps.Length} maps");
        }

        private static void Write(BinaryWriter w)
        {
            var maps=LightmapSettings.lightmaps;
            w.Write(maps.Length);
            foreach(var map in maps)
            {
                // The importer would encode the picture. As plain data it gives the raw values.
                string path=AssetDatabase.GetAssetPath(map.lightmapColor);
                var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType=TextureImporterType.Default;
                importer.sRGBTexture=false;
                importer.isReadable=true;
                importer.mipmapEnabled=false;
                importer.maxTextureSize=4096;
                importer.npotScale=TextureImporterNPOTScale.None;
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings{name="Standalone",overridden=true,maxTextureSize=4096,format=TextureImporterFormat.RGBAHalf});
                importer.SaveAndReimport();
                var picture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                w.Write(picture.width);
                w.Write(picture.height);
                foreach(var c in picture.GetPixels()){w.Write(c.r);w.Write(c.g);w.Write(c.b);}
            }
        }
    }
}
