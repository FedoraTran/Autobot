using System;
using UnityEngine;

namespace MechFront
{
    // Query-only children. The navigation capsule and its dimensions stay independent of the pose.
    internal static class HitVolumes
    {
        internal const int MechLayer=26,RaidLayer=27;
        internal const int Mask=(1<<MechLayer)|(1<<RaidLayer);
        internal static Collider[] Bind(ModelLibrary.Rig rig,string body,int layer)
        {
            var source=Array.Find(UpgradeGear.All.hits,h=>h.body==body);
            if(source==null)return Array.Empty<Collider>();
            var result=new Collider[source.shapes.Length];
            int count=0;
            foreach(var shape in source.shapes)
            {
                Transform joint=rig.Joint(shape.bone);
                if(!joint)continue;
                var node=FieldArt.Node(joint,"Hit "+shape.bone,shape.center).gameObject;
                node.layer=layer;
                Collider volume;
                if(shape.radius==0)
                {
                    var box=node.AddComponent<BoxCollider>();
                    box.size=shape.size;
                    volume=box;
                }
                else if(shape.height>0)
                {
                    var capsule=node.AddComponent<CapsuleCollider>();
                    capsule.direction=shape.direction;
                    capsule.radius=shape.radius;
                    capsule.height=shape.height;
                    volume=capsule;
                }
                else
                {
                    var sphere=node.AddComponent<SphereCollider>();
                    sphere.radius=shape.radius;
                    volume=sphere;
                }
                volume.isTrigger=true;
                result[count++]=volume;
            }
            if(count!=result.Length)Array.Resize(ref result,count);
            return result;
        }
    }
}
