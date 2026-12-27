using UnityEngine;

namespace MechFront
{
    internal sealed class MechModel
    {
        public readonly Transform Root;
        private readonly FieldArt art;
        private readonly ModelLibrary.Rig rig;
        internal readonly Collider[] Volumes;
        private readonly MechMotion motion;
        private readonly MechMotion.Lobby lobby;
        private readonly Transform shield;
        private readonly Renderer hull;
        private readonly MaterialPropertyBlock plain=new(),coated=new();
        private readonly Vector4[] probe=new Vector4[7];
        private int cell=-1;
        private readonly bool showcase;
        private readonly Transform frame;
        private readonly string body;
        private SkinnedMeshRenderer emblem;

        public MechModel(FieldArt art, Transform parent, Team team, int profile, bool hideFromPilot, bool showcase=false, SuitSpec equipped=null,Camera preview=null)
        {
            this.art=art;
            this.showcase=showcase;
            Root=FieldArt.Node(parent,Chassis.Standard[profile].Name,Vector3.zero);
            frame=FieldArt.Node(Root,"Armature",Vector3.zero);
            var spec=equipped??Chassis.Standard[profile].Spec;
            // Every generation uses the exact body key stored in the 4.9.18 roster.
            skillType=spec.skillType;
            body=spec.body;
            rig=new ModelLibrary.Rig(art.Models,frame,spec.body,.6f);
            hull=rig.Root.GetComponent<Renderer>();
            if(showcase)
            {
                lobby=new MechMotion.Lobby(spec.tier,rig,preview);
                lobby.Sample(Time.time);
                Shade();
                return;
            }
            motion=new MechMotion(rig,spec.tier,spec.body=="RW_HeavyShock003");
            motion.Play(Vector3.zero,false,0,false);
            MountEquipment(art,spec,team==Team.Amber);
            // The visual root is built at .6 units per source metre. The panel covers the same
            // rectangle that stops incoming rounds.
            shield=FieldArt.Node(Root,"Force shield",new Vector3(0,2.9f,3f)*.6f);
            var panel=spec.Ability;
            var pane=GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
            pane.name="Barrier";
            Object.Destroy(pane.GetComponent<Collider>());
            pane.SetParent(shield,false);
            // The picture fades towards its edge, so it is drawn larger than the area that stops the rounds.
            pane.localScale=new Vector3(Mathf.Max(6,panel.width),Mathf.Max(4,panel.height),1)*(.6f*1.5f);
            var glass=pane.GetComponent<MeshRenderer>();
            glass.sharedMaterial=art.ShieldPane;
            glass.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            shield.gameObject.SetActive(false);
            if (hideFromPilot) FieldArt.ResetLayer(Root,OwnLayer);
            Volumes=HitVolumes.Bind(rig,spec.body,HitVolumes.MechLayer);
            Shade();
        }
        // The pilot's camera skips this layer until the mech falls.
        internal const int OwnLayer=8;

        private Transform weapon,auxiliary,blade,weaponEnd,auxiliaryEnd;
        // Effects of the original body: the jet, the hover flame of the light mechs, and the sparks and smoke of
        // broken parts. The names in the pack read arm, leg and low, the plain one is taken as the cockpit.
        private Transform jet,hover,cockpit,ruin;
        private readonly Transform[] arms=new Transform[2],legs=new Transform[2];
        private bool jetting;
        private float bladeProgress,skillLeft,skillLength;
        private readonly int skillType;
        private bool carried;
        private MeshRenderer[] gear=System.Array.Empty<MeshRenderer>();
        internal void SetSkillWindow(float left)
        {
            skillLeft=left;
            skillLength=left==0?0:Mathf.Max(skillLength,left);
        }
        private bool skillActive,swinging,guarding;
        internal Vector3 LaunchPoint
        {
            get
            {
                bool special=skillActive && !guarding;
                var end=special?auxiliaryEnd:weaponEnd;
                return end?end.position:Root.position+Vector3.up*2;
            }
        }
        private void MountEquipment(FieldArt art,SuitSpec spec,bool hostile)
        {
            var right=rig.Joint("Bone_S_weapon");
            var left=rig.Joint("Bone_S_weapon_L");
            weapon=art.Armory.Held(right,Armory.Gun(spec).held,out weaponEnd);
            blade=art.Armory.Held(right,Armory.Sword(spec).held,out _);
            foreach(var (name,bone,part) in Effects.Fit("Body_"+body,frame,0,rig.Joint))
            {
                int side=bone.Contains(" L ")?0:1;
                part.gameObject.SetActive(false);
                switch(name)
                {
                    case "P_JijiaPenshe01":jet=part;break;
                    case "P_JijiaPenshe":hover=part;break;
                    case "P_JijiaDamage":cockpit=part;break;
                    case "P_JijiaDamageDi":ruin=part;break;
                    case "P_JijiaDamage_shou":arms[side]=part;break;
                    case "P_JijiaDamage_Tui":legs[side]=part;break;
                    // Recorded enemies carry a red light on the chest and on the engine.
                    case "P_JiJiaMB002R":part.gameObject.SetActive(hostile);break;
                }
            }
            var launcher=Armory.Launcher(spec);
            if(launcher!=null)
            {
                auxiliary=art.Armory.Held(left,launcher.held,out auxiliaryEnd);
                carried=true;
            }
            // The pack has no file for these. The shield and the devices keep their inventory shapes.
            else if(spec.skillType==3)auxiliary=art.Models.Buckler(frame);
            else if(spec.skillType==6)auxiliary=art.Models.Equipment(frame,spec.skillGen==2?"RW_Floating_A02":"RW_Floating_A01");
            else if(spec.skillType==7)auxiliary=art.Models.Equipment(frame,"RW_Mine_A01");
            if(auxiliary && !carried)auxiliaryEnd=FieldArt.Node(auxiliary,"Muzzle",Vector3.forward*.93f);
            gear=launcher!=null?new[]{Look(weapon),Look(blade),Look(auxiliary)}:new[]{Look(weapon),Look(blade)};
            Hold(false,false,0);
            AimEquipment(0);
        }
        private static MeshRenderer Look(Transform part)=>part.GetComponent<MeshRenderer>();
        internal void Hold(bool skill,bool cut,float progress,bool guard=false)
        {
            guarding=guard;
            bladeProgress=cut?progress:0;
            if(!weapon)return;
            swinging=cut;
            skillActive=skill && auxiliary && !cut;
            weapon.gameObject.SetActive(!swinging && (!skillActive || guard));
            if(auxiliary)auxiliary.gameObject.SetActive(skillActive);
            blade.gameObject.SetActive(swinging);
        }
        private void AimEquipment(float pitch)
        {
            if(!auxiliary || carried)return;
            var hand=rig.Joint("Bone_S_weapon_L");
            var aim=Quaternion.Euler(pitch,0,0);
            auxiliary.localPosition=(hand?frame.InverseTransformPoint(hand.position):new Vector3(-.9f,1.76f,.24f))+aim*new Vector3(0,.02f,.35f);
            auxiliary.localRotation=skillType==3?aim*Quaternion.Euler(0,-90,0):aim;
        }

        // Pattern and emblem are rows of the original paint table. Everyone starts in the factory finish.
        public void SetPaint(int pattern,int color=0,int badge=0)
        {
            Armory.Paint(coated,Armory.Patterns[Mathf.Clamp(pattern,0,Armory.Patterns.Count-1)],color);
            if(emblem)Object.Destroy(emblem.gameObject);
            emblem=null;
            if(badge>0 && badge<Armory.Emblems.Count)
            {
                emblem=art.Armory.Badge(rig,body,Armory.Emblems[badge]);
                emblem.gameObject.layer=hull.gameObject.layer;
            }
            Shade();
        }
        // The probe sits in the middle of the body, where the engine samples a skinned mesh.
        private void Shade()
        {
            if(!showcase && art.Light!=null)art.Light.Sample(Root.position+Vector3.up*(2.9f*.6f*Root.localScale.y),ref cell,probe);
            else System.Array.Copy(showcase?StageLight.Lobby:art.Still,probe,7);
            plain.SetVectorArray(Armory.Probe,probe);
            coated.SetVectorArray(Armory.Probe,probe);
            hull.SetPropertyBlock(plain,0);
            for(int i=1;i<hull.sharedMaterials.Length;i++)hull.SetPropertyBlock(coated,i);
            foreach(var part in gear)part.SetPropertyBlock(plain);
        }

        public void Action(string key)=>motion?.Action(key);
        // The right arm carries the weapon and the left one the skill.
        internal void Wear(bool gun,bool skill,bool leg,bool head,bool critical)
        {
            Effects.Show(arms[1],gun);
            Effects.Show(arms[0],skill);
            foreach(var part in legs)Effects.Show(part,leg);
            Effects.Show(cockpit,head);
            Effects.Show(ruin,critical);
        }
        private void AnimateEquipment(bool boosting,bool hovering)
        {
            if(boosting && !jetting)Effects.Burst(jet);
            jetting=boosting;
            Effects.Show(hover,hovering);
        }
        private void ResetEffects()
        {
            Wear(false,false,false,false,false);
            Effects.Show(jet,false);
            Effects.Show(hover,false);
            jetting=false;
        }
        internal void BeginFall(Transform arena,bool front)
        {
            // Detach only the visual rig. The hit collider and AI retire immediately.
            foreach(var volume in Volumes)volume.enabled=false;
            Root.SetParent(arena,true);
            Root.gameObject.SetActive(true);
            shield.gameObject.SetActive(false);
            Hold(false,false,0);
            if(weapon)weapon.gameObject.SetActive(false);
            ResetEffects();
            Wear(true,true,true,false,true);
            motion.BeginFall(front);
            motion.SampleFall(0);
            Shade();
        }
        // A wreck lies there until its pilot returns, but for ten seconds at most. The mission clears it after three.
        internal void SampleFall(float age,bool mission=false)
        {
            if(!Root.gameObject.activeSelf)return;
            if(age>(mission?3:10))Root.gameObject.SetActive(false);
            else motion.SampleFall(age);
        }
        // Puts a spare body away. Nothing can hit it.
        internal void Stow(Transform unit)
        {
            ResetPose(unit);
            foreach(var volume in Volumes)volume.enabled=false;
            Root.gameObject.SetActive(false);
        }
        internal void ResetPose(Transform unit)
        {
            foreach(var volume in Volumes)volume.enabled=true;
            if(Root.parent!=unit)
            {
                Root.SetParent(unit,false);
                Root.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            }
            ResetEffects();
            motion.Reset();
            SetSkillWindow(0);
            Root.gameObject.SetActive(true);
        }
        public void Animate(float gait,float stride,float pitch,bool guard,Vector3 velocity=default,bool boosting=false,bool hovering=false)
        {
            float t=Time.time;
            if(lobby!=null)
            {
                lobby.Sample(t);
                return;
            }
            if (shield!=null) shield.gameObject.SetActive(guard);
            motion.Stance(hovering,bladeProgress,skillType==2?skillLeft:0,skillLength);
            motion.Play(velocity,boosting,pitch,guard);
            AimEquipment(pitch);
            AnimateEquipment(boosting,hovering);
            Shade();
        }

    }
}
