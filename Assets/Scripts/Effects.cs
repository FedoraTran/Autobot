using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace MechFront
{
    // Particle effects, displays and light strips of client 4.9.18. Assets/Editor/EffectImport.cs stores them as
    // prefabs. A child called effect@bone belongs on that bone.
    internal static class Effects
    {
        private const string Folder="Combat760/Fx/";

        internal static Transform Make(string name,Transform parent,int layer)
        {
            var source=Resources.Load<GameObject>(Folder+name);
            if(!source)return null;
            var made=Object.Instantiate(source,parent,false).transform;
            made.name=name;
            FieldArt.ResetLayer(made,layer);
            return made;
        }
        // Hands every part of a prefab to its bone. Parts of a missing bone are dropped.
        internal static List<(string name,string bone,Transform part)> Fit(string name,Transform parent,int layer,Func<string,Transform> bone)
        {
            var parts=new List<(string,string,Transform)>();
            var made=Make(name,parent,layer);
            if(!made)return parts;
            for(int i=made.childCount-1;i>=0;i--)
            {
                var part=made.GetChild(i);
                int cut=part.name.IndexOf('@');
                string place=part.name[(cut+1)..];
                var joint=bone(place);
                if(!joint)continue;
                part.SetParent(joint,false);
                part.name=part.name[..cut];
                parts.Add((part.name,place,part));
            }
            Object.Destroy(made.gameObject);
            return parts;
        }
        // A material of a stored prefab, for parts that are built in code.
        internal static Material Look(string prefab,string name)
        {
            foreach(var part in Resources.Load<GameObject>(Folder+prefab).GetComponentsInChildren<Renderer>(true))
                if(part.sharedMaterial && part.sharedMaterial.name==name)return part.sharedMaterial;
            throw new ArgumentException("No material "+name+" in "+prefab);
        }
        internal static void Show(Transform fx,bool visible)
        {
            if(fx && fx.gameObject.activeSelf!=visible)fx.gameObject.SetActive(visible);
        }
        // The systems start on their own when the object wakes up.
        internal static void Burst(Transform fx)
        {
            if(!fx)return;
            fx.gameObject.SetActive(false);
            fx.gameObject.SetActive(true);
        }
    }

    // Everything the cockpit glass shows, after the table CabinEffect: the start-up, the running displays, the
    // broken ones, hits, repairs and the jet.
    internal sealed class CabinScreen
    {
        internal readonly Transform Root;
        private readonly Transform load,idle,broken,sparks,jet,armour,shatter,blast,health,plates,power,shield;
        private readonly Transform[] hits=new Transform[3];
        private bool low;
        private float bootLeft;

        private readonly Transform lens;
        internal CabinScreen(string cabin,Transform parent,int layer,Transform lens)
        {
            this.lens=lens;
            Root=Effects.Make(cabin,parent,layer);
            if(!Root)return;
            foreach(Transform fx in Root.GetChild(0))
            {
                string name=fx.name;
                fx.gameObject.SetActive(false);
                bool second=name.EndsWith("01",StringComparison.Ordinal);
                if(name=="P_JijiaPingmuHit")blast=fx;
                else if(name=="P_JijiaHujiaPingmuHit")armour=fx;
                else if(name.StartsWith("P_JijiaPingm",StringComparison.Ordinal))load=fx;
                else if(name.StartsWith("P_JijiaZuochang",StringComparison.Ordinal)){if(second)broken=fx;else idle=fx;}
                else if(name.StartsWith("P_JiJiaZCDamage",StringComparison.Ordinal) || name=="P_JiJiaDamageJichang01")sparks=fx;
                else if(name.StartsWith("P_JiJiaDamageJichang",StringComparison.Ordinal))hits[name.Length>20?name[20]-'0':0]=fx;
                else if(name=="P_JijiaHuixue")health=fx;
                else if(name=="P_JijiaHuiHJ")plates=fx;
                else if(name=="P_JijiaHuiNL")power=fx;
                else if(name=="P_JijiaHJsuilie")shatter=fx;
                else if(name=="P_JijiaFukong")jet=fx;
                else if(name=="P_JJShieldHit")shield=fx;
            }
            // The pack scatters this flash over a plane of 600 units, which only makes sense on a screen of pixels. Here
            // it stays around the point of impact.
            if(shield)foreach(var system in shield.GetComponentsInChildren<ParticleSystem>(true))
            {
                var shape=system.shape;
                if(shape.shapeType==ParticleSystemShapeType.Mesh)shape.enabled=false;
                else shape.scale*=.001f;
            }
        }
        internal void Open(bool visible)
        {
            if(!Root)return;
            Root.gameObject.SetActive(visible);
            if(!visible)return;
            foreach(Transform fx in Root.GetChild(0))fx.gameObject.SetActive(false);
            low=false;
            bootLeft=0;
            Effects.Show(idle,true);
        }
        internal void Boot()
        {
            Effects.Burst(load);
            bootLeft=3;
        }
        internal void Advance(bool critical,float dt)
        {
            if(bootLeft>0 && (bootLeft-=dt)<=0)Effects.Show(load,false);
            if(critical==low)return;
            low=critical;
            Effects.Show(idle,!low);
            Effects.Show(broken,low);
            Effects.Show(sparks,low);
        }
        // The pack holds sparks for the right side, the left side and both ends of the canopy.
        internal void Hit(Vector3 from,bool plated,bool explosion)
        {
            if(explosion)Effects.Burst(blast);
            if(plated)Effects.Burst(armour);
            else Effects.Burst(hits[Mathf.Abs(from.x)<Mathf.Abs(from.z)*.6f?2:from.x<0?1:0]);
        }
        internal void Shatter()=>Effects.Burst(shatter);
        internal void Jet()=>Effects.Burst(jet);
        internal void Restore(SupplyType type)=>Effects.Burst(type==SupplyType.Health?health:type==SupplyType.Armor?plates:power);
        // Rounds on the raised shield flash where they strike. The prefab keeps the flash .9 metres ahead.
        internal void Guard(Vector3 view)
        {
            if(!shield)return;
            const float depth=.9f;
            Vector2 at=new Vector2(view.x,view.y)*(depth/Mathf.Max(1,view.z));
            shield.position=lens.TransformPoint(Mathf.Clamp(at.x,-.5f,.5f),Mathf.Clamp(at.y,-.3f,.3f),depth);
            Effects.Burst(shield);
        }
    }
}
