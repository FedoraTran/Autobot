using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace MechFront
{
    internal sealed class ModelLibrary : IDisposable
    {
        private readonly Dictionary<string,Template> templates = new();
        private readonly Dictionary<string,Material> paint = new();
        private readonly Dictionary<string,Mesh> plates = new();
        private readonly Shader shader = Resources.Load<Shader>("Alloy");
        private readonly Armory armory;
        internal ModelLibrary(Armory shared)=>armory=shared;

        internal Mesh Plate(string name, Func<Mesh> build)
        {
            if (!plates.TryGetValue(name,out Mesh mesh)) plates[name] = mesh = build();
            return mesh;
        }

        internal Material Paint(string resource, float shine = .74f, bool transparent = false)
        {
            if (paint.TryGetValue(resource, out Material found)) return found;
            var m = new Material(shader) { mainTexture = Resources.Load<Texture2D>(resource), name = resource };
            m.SetFloat("_Strength", shine);
            if (transparent) m.SetFloat("_Cut", .095f);
            return paint[resource] = m;
        }

        private Material Skin(string resource)
        {
            if(paint.TryGetValue(resource,out var found))return found;
            return paint[resource]=StageLook.Skin(Resources.Load<Texture2D>(resource));
        }

        public void Dispose()
        {
            foreach (var item in templates.Values) UnityEngine.Object.Destroy(item.Mesh);
            foreach (var item in paint.Values) UnityEngine.Object.Destroy(item);
            foreach (var item in plates.Values) UnityEngine.Object.Destroy(item);
        }

        internal static BinaryReader Read(string path) =>
            new(new MemoryStream(Resources.Load<TextAsset>(path).bytes, false));
        internal static Vector3 Point(BinaryReader b) => new(b.ReadSingle(), b.ReadSingle(), b.ReadSingle());
        internal static Vector2 UV(BinaryReader b) => new(b.ReadSingle(), b.ReadSingle());
        internal static int[] Indices(BinaryReader b)
        {
            int[] indices = new int[b.ReadInt32()];
            Buffer.BlockCopy(b.ReadBytes(indices.Length * 4), 0, indices, 0, indices.Length * 4);
            return indices;
        }

        private readonly struct Pose
        {
            public readonly Vector3 Position;
            public readonly Quaternion Rotation;
            public Pose(BinaryReader b)
            {
                Position = Point(b);
                Rotation = new Quaternion(b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle()).normalized;
            }
        }

        private sealed class Template
        {
            public readonly Mesh Mesh;
            public readonly Material[] Materials;
            public readonly string[] Bones, Names;
            public readonly int[] Parents;
            public readonly Pose[] Rest;
            public readonly Pose[][] Idle;
            public Template(ModelLibrary library, string key, bool rigged)
            {
                var path=key.StartsWith("Combat760/",StringComparison.Ordinal)?key:"Models/"+key;
                using var b = Read(path);
                int count = b.ReadInt32();
                var v = new Vector3[count];
                var n = new Vector3[count];
                var uv = new Vector2[count];
                for (int i=0;i<count;i++) v[i]=Point(b);
                for (int i=0;i<count;i++) n[i]=Point(b);
                for (int i=0;i<count;i++) uv[i]=UV(b);
                Mesh = new Mesh { name = key, vertices = v, normals = n, uv = uv, subMeshCount = b.ReadInt32() };
                Materials = new Material[Mesh.subMeshCount];
                for (int i=0;i<Mesh.subMeshCount;i++)
                {
                    Mesh.SetTriangles(Indices(b), i);
                    string surface=key==Plating?"Archive49/Hud/icon_skill_shield_1":path+(key.StartsWith("RW_",StringComparison.Ordinal)?0:i);
                    // The chassis, the monsters and the dragon share one body material in the original. The wings
                    // of the dragon are plain cut-out skins.
                    bool body=key is "Hellfire" or "Dragon" or "Flier" or "Crawler" or "Raider" || key.StartsWith("RW_",StringComparison.Ordinal);
                    Materials[i]=key=="Dragon" && i==1?library.Skin(surface):body?library.armory.Body(surface):
                        key.StartsWith("Combat760/RW_",StringComparison.Ordinal)?library.armory.Carried(surface):
                        library.Paint(surface,.82f);
                }
                if(key.StartsWith("RW_",StringComparison.Ordinal))Mesh.uv2=Armory.CoatMap(key,count);
                if (!rigged) return;
                var skin = new BoneWeight[count];
                for (int i=0;i<count;i++)
                    skin[i] = new BoneWeight { boneIndex0=b.ReadInt32(),boneIndex1=b.ReadInt32(),boneIndex2=b.ReadInt32(),boneIndex3=b.ReadInt32() };
                for (int i=0;i<count;i++)
                {
                    skin[i].weight0=b.ReadSingle(); skin[i].weight1=b.ReadSingle();
                    skin[i].weight2=b.ReadSingle(); skin[i].weight3=b.ReadSingle();
                }
                Bones = new string[b.ReadInt32()];
                var bind = new Matrix4x4[Bones.Length];
                for(int i=0;i<Bones.Length;i++)
                {
                    Bones[i]=b.ReadString();
                    for (int r=0;r<4;r++)
                        for (int c=0;c<4;c++) bind[i][r,c]=b.ReadSingle();
                }
                Mesh.bindposes=bind;
                Mesh.boneWeights=skin;
                Names=new string[b.ReadInt32()];
                Parents=new int[Names.Length];
                Rest=new Pose[Names.Length];
                for(int i=0;i<Names.Length;i++)
                {
                    Names[i]=b.ReadString();
                    Parents[i]=Array.IndexOf(Names,b.ReadString());
                    Rest[i]=new Pose(b);
                }
                Idle=new Pose[b.ReadInt32()][];
                for(int i=0;i<Idle.Length;i++)
                {
                    Idle[i]=new Pose[Names.Length];
                    for(int j=0;j<Names.Length;j++) Idle[i][j]=new Pose(b);
                }
            }
        }

        private Template Get(string key, bool rigged)
        {
            if (!templates.TryGetValue(key,out var data)) templates[key] = data = new Template(this,key,rigged);
            return data;
        }

        // The bundle rw_shield is not installed: a plate cut after its picture carries the picture itself.
        private const string Plating="Combat760/Equipment/icon_skill_shield_1";
        internal Transform Buckler(Transform parent)=>Mount(parent,Plating);
        internal Transform Equipment(Transform parent,string key,Material surface=null)
        {
            var mesh=Plate("Equipment/"+key,()=>
            {
                using var b=Read("Combat760/"+key);
                int count=b.ReadInt32();
                var v=new Vector3[count];
                var uv=new Vector2[count];
                for(int i=0;i<count;i++)v[i]=Point(b);
                for(int i=0;i<count;i++)uv[i]=UV(b);
                // The field mesh survived without its material. Fit the inventory art over its top.
                if(key=="RW_Mine_A01")
                    for(int i=0;i<count;i++)uv[i]=new Vector2(.50f+v[i].x*.248f,.50f+v[i].y*.48f);
                var data=new Mesh{name=key,vertices=v,uv=uv,triangles=Indices(b)};
                data.RecalculateNormals();
                data.RecalculateBounds();
                return data;
            });
            var t=FieldArt.Node(parent,key,Vector3.zero);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=surface??Paint("Archive49/Hud/"+(key=="RW_Mine_A01"?"icon_skill_mine_1":"icon_skill_floating_1"),.84f);
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            return t;
        }

        internal Transform Mount(Transform parent, string key)
        {
            var data = Get(key,false);
            var t = FieldArt.Node(parent,key,Vector3.zero);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = data.Mesh;
            var renderer=t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=data.Materials;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            return t;
        }

        internal sealed class Rig
        {
            private readonly Template data;
            private readonly Transform[] joints;
            private readonly Dictionary<string,int> indices = new();
            public readonly Transform Root;

            public Rig(ModelLibrary library, Transform parent, string key, float scale)
            {
                data=library.Get(key,true);
                Root=FieldArt.Node(parent,key,Vector3.zero);
                Root.localScale=Vector3.one*scale;
                joints=new Transform[data.Names.Length];
                for (int j=0;j<joints.Length;j++)
                {
                    int index=data.Parents[j];
                    var t=FieldArt.Node(index<0? Root:joints[index],data.Names[j],data.Rest[j].Position);
                    t.localRotation=data.Rest[j].Rotation;
                    indices.Add(data.Names[j],j);
                    joints[j]=t;
                }
                var renderer=Root.gameObject.AddComponent<SkinnedMeshRenderer>();
                renderer.bones=Array.ConvertAll(data.Bones,name=>joints[indices[name]]);
                renderer.rootBone=Root;
                renderer.sharedMesh=data.Mesh;
                renderer.sharedMaterials=data.Materials;
                renderer.localBounds=new Bounds(Vector3.zero,Vector3.one*(key=="Dragon"?62:14));
                renderer.quality=SkinQuality.Bone4;
                renderer.updateWhenOffscreen=true;
            }

            public Transform Joint(string name) => indices.TryGetValue(name,out int index) ? joints[index] : null;

            public void Run(float time)
            {
                float phase=Mathf.Repeat(time*1.25f,1f)*data.Idle.Length;
                int a=Mathf.Min((int)phase,data.Idle.Length-1),b=(a+1)%data.Idle.Length;
                for(int j=0;j<joints.Length;j++)
                {
                    var from=data.Idle[a][j];
                    var to=data.Idle[b][j];
                    joints[j].SetLocalPositionAndRotation(Vector3.Lerp(from.Position,to.Position,phase-a),
                        Quaternion.Slerp(from.Rotation,to.Rotation,phase-a));
                }
            }

            public void Play(float time, float gait, float amount, float pitch, bool blocking)
            {
                float frame=Mathf.Repeat(time*.375f,1f)*data.Idle.Length;
                int a=(int)frame, b=(a+1)%data.Idle.Length;
                for(int j=0;j<joints.Length;j++)
                {
                    var first=data.Idle[a][j];
                    var next=data.Idle[b][j];
                    joints[j].SetLocalPositionAndRotation(Vector3.Lerp(first.Position,next.Position,frame-a),
                        Quaternion.Slerp(first.Rotation,next.Rotation,frame-a));
                }
                float step=Mathf.Sin(gait)*amount;
                Rotate("Bip01 L Thigh",step*26f);
                Rotate("Bip01 R Thigh",-step*26f);
                Rotate("Bip01 L Calf",-Mathf.Max(0,Mathf.Cos(gait))*amount*23);
                Rotate("Bip01 R Calf",-Mathf.Max(0,-Mathf.Cos(gait))*amount*23);
                Rotate("Bip01 L UpperArm",blocking?-57:-step*18);
                Rotate("Bip01 R UpperArm",step*18);
                Rotate("Bip01 Spine1",pitch*.38f);
            }

            private void Rotate(string name, float angle)
            {
                var joint=joints[indices[name]];
                joint.rotation=Quaternion.AngleAxis(angle,Root.right)*joint.rotation;
            }

            public void Fly(float age, bool warning)
            {
                // The final second of the entrance contains one complete wing cycle.
                Run(age*.8f);
                if(!warning)return;
                var jaw=Joint("Bone08");
                if(jaw!=null) jaw.rotation=Quaternion.AngleAxis(18,Root.right)*jaw.rotation;
            }
        }
    }
}
