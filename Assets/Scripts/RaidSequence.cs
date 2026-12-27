using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // The two authored takes drive the actual skinned actors and a separate camera track.
    internal sealed class RaidSequence
    {
        private readonly struct Sample
        {
            internal readonly Vector3 Position;
            internal readonly Quaternion Rotation;

            public Sample(System.IO.BinaryReader input)
            {
                Position=ModelLibrary.Point(input);
                Rotation=new Quaternion(input.ReadSingle(),input.ReadSingle(),input.ReadSingle(),input.ReadSingle()).normalized;
            }
        }

        private readonly ModelLibrary.Rig rig;
        internal Transform Joint(string name)=>rig.Joint(name);
        private readonly Sample[][] tracks;
        private readonly Transform[] targets;
        // The clip of the film switches the fire on after six and a half seconds.
        private const float BreathAt=6.5f;
        private readonly Transform breath;
        private readonly Transform lens;
        private readonly Transform hips;
        private readonly float restHeight;
        private readonly float length;
        private readonly int samples;
        private readonly float fieldOfView;
        internal readonly Transform Root;

        internal RaidSequence(FieldArt art,Transform parent,bool descent,SuitSpec equipped=null,List<Material> lava=null)
        {
            Root=FieldArt.Node(parent,descent?"Deployment":"Yogda arrival",descent?new Vector3(0,0,-21.40f):new Vector3(0,-2.265f,67.4f));
            if(!descent) Root.localRotation=Quaternion.Euler(0,180,0);
            rig=new ModelLibrary.Rig(art.Models,Root,descent?equipped?.body??"Hellfire":"Dragon",equipped==null?1:.5f);
            if(equipped!=null)
            {
                hips=rig.Joint("Bip01");
                restHeight=hips.localPosition.y;
                art.Armory.Held(rig.Joint("Bone_S_weapon"),Armory.Gun(equipped).held,out _);
            }
            else if(descent)
            {
                foreach(var attachment in CombatLibrary.Data.landing)
                    attachment.Attach(art.Models,rig);
            }
            var style=new MaterialPropertyBlock();
            style.SetVectorArray(Armory.Probe,art.Probe);
            foreach(var part in Root.GetComponentsInChildren<Renderer>())part.SetPropertyBlock(style);
            if(!descent)
                foreach(var (name,_,part) in Effects.Fit("Dragon",rig.Root,0,rig.Joint))
                {
                    if(name=="P_HLPenHuo")breath=part;
                    if(name is not ("P_HLEye" or "P_HLJiZui"))Effects.Show(part,false);
                }
            if(lava!=null)Flood(lava);
            lens=FieldArt.Node(Root,"Lens",Vector3.zero);
            fieldOfView=descent ? 65 : 60;
            using var input=ModelLibrary.Read(descent?"Models/Deployment":"Models/Arrival");
            int count=input.ReadInt32();
            samples=input.ReadInt32();
            length=input.ReadSingle();
            tracks=new Sample[count][];
            targets=new Transform[count];
            for(int i=0;i<count;i++)
            {
                string joint=input.ReadString();
                targets[i]=joint=="Dummy01" || joint=="Lens" ? lens : rig.Joint(joint);
                var row=tracks[i]=new Sample[samples];
                for(int j=0;j<samples;j++) row[j]=new Sample(input);
            }
            if(!descent)
            {
                // The dragon camera is parented to a second, scaled pivot in the scene.
                var pivot=FieldArt.Node(Root,"Flight pivot",Vector3.zero);
                pivot.localScale=Vector3.one*2;
                lens.SetParent(pivot,false);
            }
        }

        // Items/Dragon_Fake/Huohai: the sea of fire around the base is only there while the film runs.
        private void Flood(List<Material> lava)
        {
            var sea=DragonScript.Data.sea;
            var looks=new[]{lava[1],lava[3],lava[5]};
            for(int i=0;i<looks.Length;i++)
            {
                var layer=FieldArt.Node(Root,"Sea of fire",Vector3.zero);
                layer.SetPositionAndRotation(Vector3.up*sea.levels[i],Quaternion.identity);
                layer.gameObject.AddComponent<MeshFilter>().sharedMesh=flood??=new Mesh{name="Sea of fire",vertices=sea.points,uv=sea.uv,triangles=sea.triangles};
                layer.gameObject.AddComponent<MeshRenderer>().sharedMaterial=looks[i];
            }
        }
        private static Mesh flood;

        // The clip runs at its own speed and rests on its last picture.
        public void SampleAt(Camera eye,float seconds)
        {
            float time=Mathf.Clamp(seconds,0,length);
            if(breath)Effects.Show(breath,time>=BreathAt);
            float frame=time*(samples-1)/length;
            int a=Mathf.Clamp((int)frame,0,samples-1),b=Mathf.Min(samples-1,a+1);
            for(int i=0;i<targets.Length;i++)
            {
                if(!targets[i])continue;
                var from=tracks[i][a];
                var to=tracks[i][b];
                var target=targets[i];
                var rotation=Quaternion.Slerp(from.Rotation,to.Rotation,frame-a);
                var position=Vector3.Lerp(from.Position,to.Position,frame-a);
                if(hips && target!=lens)
                {
                    // Retarget the drop to the equipped skeleton without stretching the limbs.
                    if(target==hips)
                    {
                        position*=2;
                        position.y+=restHeight-2*tracks[i][samples-1].Position.y;
                        target.localPosition=position;
                    }
                    target.localRotation=rotation;
                }
                else target.SetLocalPositionAndRotation(position,rotation);
            }
            eye.fieldOfView=fieldOfView;
            eye.transform.SetPositionAndRotation(lens.position,lens.rotation*Quaternion.Euler(0,180,0));
        }
    }
}
