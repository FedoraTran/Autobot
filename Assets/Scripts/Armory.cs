using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace MechFront
{
    // Art of the official mech pack: the first-person guns with their clips, the guns other mechs carry, the
    // cockpits, the paint and the emblems. Tools/import_mech_pack.py writes the files.
    internal sealed class Armory : IDisposable
    {
#pragma warning disable 0649
        [Serializable] internal sealed class Item { public int id; public string view,held; }
        [Serializable] internal sealed class Coat
        {
            public int id,kind;
            public string name,icon,texture;
            public string[] colors;
            // stock: an item of its own. Otherwise the materials with their counts and the cans, one kind for each colour.
            public bool stock;
            public int[] needs,counts,jars;
            public int cans;
            // The attribute that it raises, with the words of the client.
            public int leg,thick,cool;
            public string note;
        }
        [Serializable] private sealed class Index { public Item[] guns,launchers,blades,cabins; public Coat[] coats; }
#pragma warning restore 0649

        // The original hand camera draws layer 9 only.
        internal const int HandLayer=9;
        private const string Folder="Combat760/Arms/",Rooms="Combat760/Cabin/";
        private static Index index;
        private static Index All=>index??=JsonUtility.FromJson<Index>(Resources.Load<TextAsset>("Combat760/Arms").text);
        private static Item Find(Item[] rows,int id)
        {
            foreach(var row in rows)if(row.id==id)return row;
            return null;
        }
        internal static Item Gun(SuitSpec suit)=>Find(All.guns,suit.unlockWeapon)??
            throw new InvalidDataException("No gun model for "+suit.unlockWeapon);
        internal static Item Launcher(SuitSpec suit)=>suit.skillType==2?Find(All.launchers,suit.unlockSkill):null;
        // The raid suit lists no sword. It swings the one of its class.
        internal static Item Sword(SuitSpec suit)=>Find(All.blades,suit.unlockMelee)??Find(All.blades,890001+suit.tier*100);
        internal static Item Cabin(SuitSpec suit)=>Find(All.cabins,suit.id)??
            throw new InvalidDataException("No cockpit for "+suit.id);

        private static readonly List<Coat> patterns=new(),emblems=new();
        private static List<Coat> Rows(int kind)
        {
            if(patterns.Count==0)foreach(var row in All.coats)(row.kind==2?emblems:patterns).Add(row);
            return kind==2?emblems:patterns;
        }
        // Entry 0 of both lists is the plain finish.
        internal static IReadOnlyList<Coat> Patterns=>Rows(1);
        internal static IReadOnlyList<Coat> Emblems=>Rows(2);

        private enum Look { Body, Held, View, Sword, Room }
        private readonly Shader armor=Resources.Load<Shader>("Armor"),emblem=Resources.Load<Shader>("Emblem");
        private readonly Dictionary<string,Material> finishes=new();
        private readonly Dictionary<string,Piece> pieces=new();
        private readonly Dictionary<string,Mesh> meshes=new();

        private static readonly int MainTex=Shader.PropertyToID("_MainTex"),DecalTex=Shader.PropertyToID("_DecalTex"),
            Tone=Shader.PropertyToID("_Color"),Coated=Shader.PropertyToID("_Coat"),Base=Shader.PropertyToID("_Base"),
            Self=Shader.PropertyToID("_Self"),Top=Shader.PropertyToID("_Top"),Gloss=Shader.PropertyToID("_Gloss"),
            Power=Shader.PropertyToID("_Power"),Fine=Shader.PropertyToID("_Fine");
        internal static readonly int Probe=Shader.PropertyToID("_Probe");

        private Material Finish(string texture,Look look,float specular=0,float shininess=0)
        {
            string key=$"{texture}|{look}|{specular}|{shininess}";
            if(finishes.TryGetValue(key,out var found))return found;
            var image=Resources.Load<Texture2D>(texture);
            if(!image)throw new InvalidDataException("Missing texture "+texture);
            var made=new Material(armor){name=key,mainTexture=image};
            made.SetFloat(Base,look==Look.Held?2:1);
            made.SetFloat(Self,look switch{Look.Body=>.8f,Look.Room=>1,Look.Sword=>.5f,_=>0});
            made.SetFloat(Top,look is Look.Body or Look.Held?2:100);
            if(look==Look.Held)made.SetFloat(Gloss,specular*.1f);
            if(look==Look.Sword)
            {
                made.SetFloat(Gloss,specular);
                made.SetFloat(Power,shininess*128);
                made.SetFloat(Fine,1);
            }
            return finishes[key]=made;
        }
        internal Material Body(string texture)=>Finish(texture,Look.Body);
        internal Material Carried(string texture)=>Finish(texture,Look.Held,2);
        // Lit like the first-person guns, for parts without a source file.
        internal Material Plain(Texture2D image)
        {
            if(finishes.TryGetValue(image.name,out var found))return found;
            var made=new Material(armor){name=image.name,mainTexture=image};
            made.SetFloat(Self,0);
            made.SetFloat(Top,100);
            return finishes[image.name]=made;
        }
        internal Material Emblem(Coat row)
        {
            if(finishes.TryGetValue(row.texture,out var found))return found;
            return finishes[row.texture]=new Material(emblem){name=row.texture,mainTexture=Resources.Load<Texture2D>(Folder+row.texture)};
        }
        // Paint covers the second submesh only, with the share of ambient light its own shader uses.
        internal static void Paint(MaterialPropertyBlock block,Coat row,int color)
        {
            bool coated=row!=null && !string.IsNullOrEmpty(row.texture);
            block.SetFloat(Coated,coated?1:0);
            if(!coated)return;
            block.SetTexture(DecalTex,Resources.Load<Texture2D>(Folder+row.texture));
            ColorUtility.TryParseHtmlString(row.colors[Mathf.Clamp(color,0,row.colors.Length-1)],out var tone);
            block.SetColor(Tone,tone);
            block.SetFloat(Self,1);
        }

        public void Dispose()
        {
            foreach(var mesh in meshes.Values)UnityEngine.Object.Destroy(mesh);
            foreach(var piece in pieces.Values)UnityEngine.Object.Destroy(piece.Mesh);
            foreach(var finish in finishes.Values)UnityEngine.Object.Destroy(finish);
            meshes.Clear();
            pieces.Clear();
            finishes.Clear();
        }

        private static Mesh ReadMesh(BinaryReader b,string name)
        {
            int count=b.ReadInt32();
            var points=new Vector3[count];
            var normals=new Vector3[count];
            var uv=new Vector2[count];
            for(int i=0;i<count;i++)points[i]=ModelLibrary.Point(b);
            for(int i=0;i<count;i++)normals[i]=ModelLibrary.Point(b);
            for(int i=0;i<count;i++)uv[i]=ModelLibrary.UV(b);
            var mesh=new Mesh{name=name,vertices=points,normals=normals,uv=uv,subMeshCount=b.ReadInt32()};
            for(int i=0;i<mesh.subMeshCount;i++)mesh.SetTriangles(ModelLibrary.Indices(b),i);
            return mesh;
        }
        private Material[] ReadFinish(BinaryReader b,int count,Look look)
        {
            var made=new Material[count];
            for(int i=0;i<count;i++)made[i]=Finish(Folder+b.ReadString(),look,b.ReadSingle(),b.ReadSingle());
            return made;
        }
        private static Matrix4x4 ReadMatrix(BinaryReader b)
        {
            var m=new Matrix4x4();
            for(int row=0;row<4;row++)for(int col=0;col<4;col++)m[row,col]=b.ReadSingle();
            return m;
        }
        private static void ReadWeights(BinaryReader b,Mesh mesh)
        {
            var weights=new BoneWeight[mesh.vertexCount];
            for(int i=0;i<weights.Length;i++)weights[i]=new BoneWeight
                {boneIndex0=b.ReadInt32(),boneIndex1=b.ReadInt32(),boneIndex2=b.ReadInt32(),boneIndex3=b.ReadInt32()};
            for(int i=0;i<weights.Length;i++)
            {
                weights[i].weight0=b.ReadSingle();weights[i].weight1=b.ReadSingle();
                weights[i].weight2=b.ReadSingle();weights[i].weight3=b.ReadSingle();
            }
            mesh.boneWeights=weights;
        }

        private sealed class Take
        {
            public float Length;
            public Vector3[] Points;
            public Quaternion[] Turns;
            public float[] Sizes;
        }
        private sealed class Piece
        {
            public Mesh Mesh;
            public Material[] Finish;
            public string[] Nodes;
            public readonly Dictionary<string,Take> Takes=new();
            // Held guns: the pose of the weapon bone inside the model, and the muzzle.
            public Vector3 Seat,Muzzle;
            public Quaternion Turn;
            public float Size;
        }

        private Piece Model(string name)
        {
            if(pieces.TryGetValue(name,out var found))return found;
            using var b=ModelLibrary.Read(Folder+name);
            var piece=new Piece{Mesh=ReadMesh(b,name)};
            piece.Finish=ReadFinish(b,piece.Mesh.subMeshCount,Look.Held);
            piece.Seat=ModelLibrary.Point(b);
            piece.Turn=new Quaternion(b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            piece.Size=b.ReadSingle();
            piece.Muzzle=ModelLibrary.Point(b);
            return pieces[name]=piece;
        }
        // Every prefab carries a copy of the weapon bone. The copy goes onto the bone of the body, which gives
        // the same offset as the deployment scene of the raid.
        internal Transform Held(Transform socket,string name,out Transform muzzle)
        {
            var piece=Model(name);
            var node=FieldArt.Node(socket,name,Vector3.zero);
            node.localScale=Vector3.one/piece.Size;
            node.localRotation=Quaternion.Inverse(piece.Turn);
            node.localPosition=node.localRotation*-piece.Seat/piece.Size;
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=piece.Mesh;
            var renderer=node.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=piece.Finish;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            muzzle=FieldArt.Node(node,"Muzzle",piece.Muzzle);
            // Guns of the fourth grade carry light strips.
            Effects.Fit(name,node,0,_=>node);
            return node;
        }

        internal MeshRenderer Room(Transform parent,Item cabin)
        {
            if(!meshes.TryGetValue(cabin.view,out var mesh))
            {
                using var b=ModelLibrary.Read(Rooms+cabin.view);
                meshes[cabin.view]=mesh=ReadMesh(b,cabin.view);
            }
            var node=FieldArt.Node(parent,cabin.held,Vector3.zero);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=node.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=Finish(Rooms+cabin.held,Look.Room);
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            return renderer;
        }

        // Second texture coordinates of a body. The paint pattern follows them.
        internal static Vector2[] CoatMap(string body,int count)
        {
            var file=Resources.Load<TextAsset>(Folder+"Coat_"+body);
            if(!file)return null;
            var uv=new Vector2[count];
            using var b=new BinaryReader(new MemoryStream(file.bytes,false));
            for(int i=0;i<count;i++)uv[i]=ModelLibrary.UV(b);
            return uv;
        }
        internal SkinnedMeshRenderer Badge(ModelLibrary.Rig rig,string body,Coat row)
        {
            string key="Badge_"+body;
            using var b=ModelLibrary.Read(Folder+key);
            var mesh=ReadMesh(b,key);
            ReadWeights(b,mesh);
            var bones=new Transform[b.ReadInt32()];
            var bind=new Matrix4x4[bones.Length];
            for(int i=0;i<bones.Length;i++)
            {
                bones[i]=rig.Joint(b.ReadString());
                bind[i]=ReadMatrix(b);
            }
            mesh.bindposes=bind;
            if(meshes.TryGetValue(key,out var old)){UnityEngine.Object.Destroy(mesh);mesh=old;}
            else meshes[key]=mesh;
            var renderer=FieldArt.Node(rig.Root,"Emblem",Vector3.zero).gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh=mesh;
            renderer.bones=bones;
            renderer.rootBone=rig.Root;
            renderer.sharedMaterial=Emblem(row);
            renderer.localBounds=new Bounds(Vector3.zero,Vector3.one*14);
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            return renderer;
        }

        internal Arm View(Transform parent,string name)
        {
            string key="Fps_"+name;
            if(!pieces.TryGetValue(key,out var piece))
            {
                using var b=ModelLibrary.Read(Folder+key);
                piece=new Piece{Mesh=ReadMesh(b,key)};
                piece.Finish=ReadFinish(b,piece.Mesh.subMeshCount,name.StartsWith("RW_Dao",StringComparison.Ordinal)?Look.Sword:Look.View);
                ReadWeights(b,piece.Mesh);
                piece.Nodes=new string[b.ReadInt32()];
                var bind=new Matrix4x4[piece.Nodes.Length];
                for(int i=0;i<bind.Length;i++){piece.Nodes[i]=b.ReadString();bind[i]=ReadMatrix(b);}
                piece.Mesh.bindposes=bind;
                for(int left=b.ReadInt32();left>0;left--)
                {
                    string take=b.ReadString();
                    var read=new Take{Length=b.ReadSingle()};
                    int cells=b.ReadInt32()*bind.Length;
                    read.Points=new Vector3[cells];
                    read.Turns=new Quaternion[cells];
                    read.Sizes=new float[cells];
                    for(int i=0;i<cells;i++)
                    {
                        read.Points[i]=ModelLibrary.Point(b);
                        read.Turns[i]=new Quaternion(b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                        read.Sizes[i]=b.ReadSingle();
                    }
                    piece.Takes.Add(take,read);
                }
                pieces[key]=piece;
            }
            return new Arm(parent,piece,name);
        }

        // One first-person weapon. The frames hold the place of every bone in camera space, 30 per second.
        internal sealed class Arm
        {
            private const float Rate=30;
            internal readonly Transform Root,Fire,Flash,Hot;
            internal readonly SkinnedMeshRenderer Skin;
            private readonly Transform[] nodes;
            private readonly Piece piece;
            private Take take;
            private float clock;
            internal string Playing {get;private set;}
            internal bool Done=>take==null || clock>=take.Length;

            internal Arm(Transform parent,object source,string name)
            {
                piece=(Piece)source;
                Root=FieldArt.Node(parent,name,Vector3.zero);
                nodes=new Transform[piece.Nodes.Length];
                for(int i=0;i<nodes.Length;i++)
                {
                    nodes[i]=FieldArt.Node(Root,piece.Nodes[i],Vector3.zero);
                    if(piece.Nodes[i]=="FirePoint")Fire=nodes[i];
                    else if(piece.Nodes[i]=="MuzzleFlash")Flash=nodes[i];
                    else if(piece.Nodes[i]=="HotLight")Hot=nodes[i];
                }
                var body=FieldArt.Node(Root,"Weapon",Vector3.zero);
                Skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();
                Skin.sharedMesh=piece.Mesh;
                Skin.sharedMaterials=piece.Finish;
                Skin.bones=nodes;
                Skin.rootBone=Root;
                Skin.quality=SkinQuality.Bone4;
                Skin.localBounds=new Bounds(Vector3.zero,Vector3.one*12);
                Skin.updateWhenOffscreen=true;
                Skin.shadowCastingMode=ShadowCastingMode.Off;
                Play("Idle");
            }
            internal bool Has(string name)=>piece.Takes.ContainsKey(name);
            internal Transform Bone(string name)
            {
                int i=Array.IndexOf(piece.Nodes,name);
                return i<0?null:nodes[i];
            }
            internal float Length(string name)=>piece.Takes.TryGetValue(name,out var found)?found.Length:0;
            // A take that is already running starts over, like a shot of the next round.
            internal void Play(string name)
            {
                if(!piece.Takes.TryGetValue(name,out take))take=piece.Takes[name="Idle"];
                Playing=name;
                clock=0;
                Sample(0);
            }
            internal void Advance(float dt)
            {
                if(take==null)return;
                clock+=dt;
                Sample(clock);
            }
            internal void Sample(float time)
            {
                int count=nodes.Length,last=take.Points.Length/count-1;
                float at=Mathf.Clamp(time,0,take.Length)*Rate;
                int a=Mathf.Min((int)at,last),b=Mathf.Min(a+1,last);
                // The final frame sits at the end of the clip, which can fall between two steps.
                float span=b==last && b>a?take.Length*Rate-a:1,w=span>0?Mathf.Clamp01((at-a)/span):0;
                for(int i=0;i<count;i++)
                {
                    int from=a*count+i,to=b*count+i;
                    nodes[i].SetLocalPositionAndRotation(Vector3.LerpUnclamped(take.Points[from],take.Points[to],w),
                        Quaternion.SlerpUnclamped(take.Turns[from],take.Turns[to],w));
                    nodes[i].localScale=Vector3.one*Mathf.LerpUnclamped(take.Sizes[from],take.Sizes[to],w);
                }
            }
            internal void Show(bool visible)
            {
                if(Root.gameObject.activeSelf!=visible)Root.gameObject.SetActive(visible);
            }
        }
    }
}
