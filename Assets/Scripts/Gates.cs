using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace MechFront
{
    // The doors of the spawn rooms. They stay shut during the countdown and slide open when the round starts.
    // Tools/import_gates.py writes the leaves, their boxes and the travel from the MechDoor table.
    internal sealed class Gates
    {
        // AMapEffects.OpenDoors moves every leaf at an even pace for one second.
        private const float Travel=1;
        private sealed class Leaf
        {
            public Transform Node;
            public Vector3 Move;
            public readonly List<Collider> Boxes=new();
        }
        private readonly List<Leaf> leaves=new();
        private float open=1;
        internal bool Shut {get;private set;}
        internal int Count=>leaves.Count;

        internal static Gates Load(Transform root,string directory,Color ambient,List<Object> owned)
        {
            if(!Resources.Load<TextAsset>(directory+"Gates"))return null;
            var gates=new Gates();
            var looks=new Dictionary<string,Material>();
            using var b=ModelLibrary.Read(directory+"Gates");
            for(int left=b.ReadInt32();left>0;left--)
            {
                var leaf=new Leaf{Node=FieldArt.Node(root,"Gate "+b.ReadString(),Vector3.zero),Move=ModelLibrary.Point(b)};
                for(int n=b.ReadInt32();n>0;n--)
                {
                    var box=FieldArt.Node(leaf.Node,"Barrier",ModelLibrary.Point(b));
                    box.localScale=ModelLibrary.Point(b);
                    box.localRotation=new Quaternion(b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                    box.gameObject.layer=10;
                    leaf.Boxes.Add(box.gameObject.AddComponent<BoxCollider>());
                }
                for(int n=b.ReadInt32();n>0;n--)
                {
                    var material=StageLook.Read(b,directory,ambient,looks,owned);
                    int count=b.ReadInt32();
                    var points=new Vector3[count];
                    var uv=new Vector2[count];
                    for(int i=0;i<count;i++)points[i]=ModelLibrary.Point(b);
                    for(int i=0;i<count;i++)uv[i]=ModelLibrary.UV(b);
                    var mesh=new Mesh{name="Gate",vertices=points,uv=uv,triangles=ModelLibrary.Indices(b)};
                    owned.Add(mesh);
                    var part=FieldArt.Node(leaf.Node,"Leaf",Vector3.zero).gameObject;
                    part.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var surface=part.AddComponent<MeshRenderer>();
                    surface.sharedMaterial=material;
                    surface.shadowCastingMode=ShadowCastingMode.Off;
                }
                gates.leaves.Add(leaf);
            }
            gates.Set(false);
            return gates;
        }

        internal void Set(bool shut)
        {
            Shut=shut;
            open=shut?0:1;
            Place();
        }
        internal void Release()=>Shut=false;
        internal void Advance(float dt)
        {
            if(Shut || open>=1)return;
            open=Mathf.Min(1,open+dt/Travel);
            Place();
        }
        private void Place()
        {
            foreach(var leaf in leaves)
            {
                leaf.Node.localPosition=leaf.Move*open;
                // An open leaf rests inside the wall. Its box must not catch a passing shoulder.
                foreach(var box in leaf.Boxes)box.enabled=open<1;
            }
        }
    }
}
