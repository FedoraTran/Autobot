using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    internal sealed class FieldEffects
    {
        private sealed class Pulse
        {
            public LineRenderer Line;
            public float Left, Total;
            public Vector3 Start,End;
        }

        private sealed class Missile
        {
            public Transform Model;
            public Mech Owner;
            public SuitSpec Spec;
            public Vector3 Velocity,Start;
            public float Left,Distance,Damage,Travel,ArcLength,ArcLift;
            public bool Special;
            public LineRenderer Ribbon;
            public System.Action Arrive;
            public string Shape;
        }

        private sealed class Flare
        {
            public Transform Node;
            public MeshRenderer Surface;
            public float Duration,Left,Size,Roll;
            public int Columns;
        }
        private readonly Flare[] flashes=new Flare[36];
        private readonly MaterialPropertyBlock glow=new();
        private int flashIndex;

        // One copy of a short effect serves every hit. Its systems emit where they are told.
        private sealed class Shower
        {
            private readonly List<(ParticleSystem system,int count)> parts=new();
            public Shower(string name,Transform root,float scale)
            {
                var made=Effects.Make(name,root,0);
                made.gameObject.SetActive(true);
                made.localScale=Vector3.one*scale;
                foreach(var system in made.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var emission=system.emission;
                    int count=0;
                    for(int i=0;i<emission.burstCount;i++)count+=(int)emission.GetBurst(i).count.constantMax;
                    count=Mathf.Clamp(count,1,system.main.maxParticles);
                    emission.enabled=false;
                    var children=system.subEmitters;
                    children.enabled=false;
                    var main=system.main;
                    if(name=="P_JJShieldHit")main.startColor=new Color(.24f,.5f,1);
                    main.simulationSpace=ParticleSystemSimulationSpace.World;
                    main.maxParticles=500;
                    // The delay of a system only counts when it plays by itself.
                    parts.Add((system,count));
                }
            }
            public void Emit(Vector3 at)
            {
                foreach(var (system,count) in parts)
                    system.Emit(new ParticleSystem.EmitParams{position=at,applyShapeToPosition=true},count);
            }
            public void Clear(){foreach(var (system,_) in parts)system.Clear();}
        }
        internal enum Surface { Scene, Hull, Plate, Blade }
        private readonly Shower[] showers;
        private readonly Transform[] blasts=new Transform[10];
        private int blastIndex;
        // The end of a mech. The client drops the effect after a second and a half, whatever it still shows.
        private readonly List<(Transform fx,float left)> ruins=new();
        internal void Ruin(Transform wreck,float unit)
        {
            var fx=Effects.Make("P_JijiaBomb",root,0);
            if(!fx)return;
            fx.SetPositionAndRotation(wreck.position,wreck.rotation);
            fx.localScale=Vector3.one*unit;
            ruins.Add((fx,1.5f));
        }
        private void AdvanceRuins(float dt)
        {
            for(int i=ruins.Count-1;i>=0;i--)
            {
                var (fx,left)=ruins[i];
                if((left-=dt)>0){ruins[i]=(fx,left);continue;}
                UnityEngine.Object.Destroy(fx.gameObject);
                ruins.RemoveAt(i);
            }
        }

        private readonly Pulse[] traces = new Pulse[96];
        private readonly List<Missile> missiles=new();
        private readonly Transform root;
        private readonly FieldArt art;
        private int tracerIndex;

        public FieldEffects(Transform parent, FieldArt art, float unit)
        {
            this.art = art;
            root = FieldArt.Node(parent, "Combat effects", Vector3.zero);
            for (int i = 0; i < traces.Length; i++)
            {
                var line = FieldArt.Line(root,"P_JijiaTail",art.MobileTrail,1);
                CombatLibrary.Data.trail.Configure(line);
                line.enabled = false;
                traces[i] = new Pulse { Line = line };
            }
            // The bundles P_JiJiaHujiaHit, P_JiJiaHit01, P_JijiaHit and P_HuojiandanBomb are not installed. Recorded hits
            // on armour throw the same blue hexagons as the shield flash of the cockpit, so that one stands in for them.
            // The metal sparks, the knife mark and the blast are the versions of the infantry modes, scaled up.
            showers=new[]{new Shower("P_HitMetal",root,unit*.9f),new Shower("P_HitMetal",root,unit*1.6f),
                new Shower("P_JJShieldHit",root,unit*5),new Shower("P_Knife001",root,unit*4)};
            for(int i=0;i<blasts.Length;i++)
            {
                blasts[i]=Effects.Make("P_GrenadeBombHigh",root,0);
                blasts[i].gameObject.SetActive(false);
            }
        }

        public void Trace(Vector3 from, Vector3 to, Team side, bool pilot)
        {
            Pulse shot=traces[tracerIndex++%traces.Length];
            var tail=CombatLibrary.Data.trail;
            float distance=Vector3.Distance(from,to);
            if(distance<=tail.spacing){shot.Line.enabled=false;return;}
            shot.Total=Mathf.Clamp(distance*.0016f,.043f,.16f);
            shot.Left=shot.Total+tail.lifetime;
            shot.Start=from;
            shot.End=to;
            shot.Line.enabled=true;
            AdvanceTrace(shot,0);
        }
        private static void AdvanceTrace(Pulse p,float dt)
        {
            if(!p.Line.enabled)return;
            p.Left-=dt;
            if(p.Left<=0){p.Line.enabled=false;return;}
            // Sample a moving head and its history in simulation time, including pauses.
            var tail=CombatLibrary.Data.trail;
            float age=p.Total+tail.lifetime-p.Left;
            float head=Mathf.Clamp01(age/p.Total);
            float last=Mathf.Clamp01((age-tail.lifetime)/p.Total);
            int steps=p.Line.positionCount-1;
            for(int i=0;i<=steps;i++)
                p.Line.SetPosition(i,Vector3.Lerp(p.Start,p.End,Mathf.Lerp(head,last,(float)i/steps)));
            float fade=Mathf.Clamp01(p.Left/tail.lifetime);
            p.Line.widthMultiplier=tail.width*fade;
        }

        private void Emit(Vector3 at,Material material,float size,int columns,float duration)
        {
            int slot=flashIndex;
            flashIndex=(slot+1)%flashes.Length;
            if(flashes[slot]==null)
            {
                var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name="Combat particle";
                quad.transform.SetParent(root,false);
                quad.GetComponent<Collider>().enabled=false;
                var surface=quad.GetComponent<MeshRenderer>();
                surface.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                surface.receiveShadows=false;
                flashes[slot]=new Flare{Node=quad.transform,Surface=surface};
            }
            var frame=flashes[slot];
            frame.Node.position=at;
            frame.Surface.sharedMaterial=material;
            frame.Surface.enabled=false;
            frame.Node.gameObject.SetActive(true);
            frame.Columns=columns;
            frame.Left=frame.Duration=duration;
            frame.Size=size;
            frame.Roll=slot*137.5f;
        }

        public void Fire(Vector3 at,bool player)=>Emit(at,art.FlashSheet,player?.42f:.83f,2,.085f);
        public void Contact(Vector3 at,Surface surface)=>showers[(int)surface].Emit(at);

        private void UpdateFlashes(Quaternion facing,float dt)
        {
            foreach(var frame in flashes)
            {
                if(frame==null || !frame.Node.gameObject.activeSelf)continue;
                if(frame.Left<=0){frame.Node.gameObject.SetActive(false);continue;}
                float t=1-frame.Left/frame.Duration;
                int n=frame.Columns;
                int index=Mathf.Min(n*n-1,(int)(t*n*n));
                float scale=1f/n;
                glow.SetVector("_MainTex_ST",new Vector4(scale,scale,index%n*scale,(n-1-index/n)*scale));
                glow.SetColor("_Color",new Color(1,1,1,.9f*(1-t*t)));
                frame.Surface.SetPropertyBlock(glow);
                frame.Surface.enabled=true;
                frame.Node.localScale=Vector3.one*(frame.Size*(.87f+.31f*t));
                frame.Node.rotation=facing*Quaternion.Euler(0,0,frame.Roll);
                frame.Left-=dt;
            }
        }

        public void Blast(Vector3 at,float radius,float most=4.3f)
        {
            var fx=blasts[blastIndex++%blasts.Length];
            fx.position=at;
            // The first flash of the prefab is 3.9 metres wide.
            fx.localScale=Vector3.one*(Mathf.Clamp(radius*1.42f,.84f,most)/3.9f);
            // Only an explosion on the ground leaves a scorch mark.
            bool ground=Physics.Raycast(at+Vector3.up*.2f,Vector3.down,.75f,1<<10,QueryTriggerInteraction.Ignore);
            foreach(var part in fx.GetComponentsInChildren<ParticleSystemRenderer>(true))
                if(part.renderMode==ParticleSystemRenderMode.HorizontalBillboard)part.enabled=ground;
            Effects.Burst(fx);
        }

        public void Launch(Mech owner,Vector3 start,Vector3 target,bool special,System.Action arrive=null)
        {
            var spec=owner.Profile.Spec;
            string key=special?"paodan_huojiandan":spec.shellType==2?"paodan_jianong":"paodan_jipao";
            var shot=missiles.Find(q=>q.Left<=0 && q.Shape==key);
            if(shot==null)
            {
                var body=art.Models.Equipment(root,key,art.DragonCore);
                var trail=FieldArt.Line(root,"Projectile trail",art.WhiteTrace,.042f);
                trail.positionCount=2;
                shot=new Missile{Model=body,Ribbon=trail,Shape=key};
                missiles.Add(shot);
            }
            shot.Owner=owner;
            shot.Start=start;
            shot.Spec=spec;
            shot.Special=special;
            shot.Arrive=arrive;
            shot.Damage=owner.Profile.ShotDamage;
            shot.Distance=arrive!=null?Vector3.Distance(start,target):spec.FlightRange(owner.Unit,special);
            float speed=Mathf.Max(1,special?spec.rocketVelocity:spec.shellSpeed)*owner.Unit;
            Vector3 direction=(target-start).normalized;
            if(direction.sqrMagnitude<.001f)direction=owner.transform.forward;
            shot.Velocity=direction*speed;
            shot.Travel=0;
            shot.ArcLength=Mathf.Max(.01f,Vector3.Distance(start,target));
            shot.ArcLift=special?0:spec.boostY;
            shot.Left=shot.Distance/speed+.01f;
            shot.Model.SetPositionAndRotation(start,Quaternion.LookRotation(direction));
            shot.Model.gameObject.SetActive(true);
            string style=special?spec.skillTrail:spec.trail;
            shot.Ribbon.sharedMaterial=style=="P_JianongDandao"?art.AmberTrace:
                style=="P_JipaoDandao01"?art.WhiteTrace:string.IsNullOrEmpty(style)?art.BlueTrace:art.DragonCore;
            shot.Ribbon.widthMultiplier=special?.078f:spec.shellType==2?.057f:.035f;
            shot.Ribbon.SetPosition(0,start);shot.Ribbon.SetPosition(1,start);
            shot.Ribbon.enabled=true;
        }

        public void Clear()
        {
            foreach(var frame in flashes)if(frame!=null)frame.Node.gameObject.SetActive(false);
            foreach (Pulse pulse in traces)
                pulse.Line.enabled = false;
            foreach(var shower in showers)shower.Clear();
            foreach(var blast in blasts)blast.gameObject.SetActive(false);
            foreach (Missile missile in missiles)
            {
                missile.Left = 0;
                missile.Arrive=null;
                missile.Ribbon.enabled=false;
                missile.Model.gameObject.SetActive(false);
            }
        }

        public void Advance(FieldGame field, float dt)
        {
            UpdateFlashes(field.View.transform.rotation,dt);
            AdvanceRuins(dt);
            foreach (Pulse pulse in traces)
                AdvanceTrace(pulse,dt);
            foreach (Missile missile in missiles)
            {
                if (missile.Left <= 0f)
                    continue;
                var at=missile.Model.position;
                float advance=Mathf.Min(missile.Distance,missile.Velocity.magnitude*dt);
                missile.Travel+=advance;
                // Bow only the elevated shell family. Intersect the actual swept segment each update.
                float progress=Mathf.Clamp01(missile.Travel/missile.ArcLength);
                Vector3 next=missile.Start+missile.Velocity.normalized*missile.Travel+
                    Vector3.up*(missile.ArcLift*missile.Travel*(1-progress));
                float step=Vector3.Distance(at,next);
                Vector3 dir=(next-at).normalized;
                if(step>0)missile.Model.rotation=Quaternion.LookRotation(dir);
                missile.Left-=dt;
                missile.Distance-=advance;
                if(missile.Arrive==null && step>0 && CombatTrace.Attack(at,dir,step,missile.Owner,out var hit))
                {
                    missile.Left=0;
                    if(missile.Special)field.Detonate(missile.Owner,hit.point,hit.collider,missile.Spec,missile.Start);
                    else field.Impact(missile.Owner,hit,missile.Start,missile.Spec,missile.Damage);
                }
                if(missile.Left<=0 || missile.Distance<=.0001f)
                {
                    missile.Left=0;
                    missile.Ribbon.enabled=false;
                    missile.Model.gameObject.SetActive(false);
                    var done=missile.Arrive;
                    missile.Arrive=null;
                    done?.Invoke();
                    continue;
                }
                Vector3 head=at+dir*step;
                missile.Model.position=head;
                float tail=Mathf.Min((head-missile.Start).magnitude,missile.Special?2.9f:1.8f);
                missile.Ribbon.SetPosition(0,head-dir*tail);
                missile.Ribbon.SetPosition(1,head);
            }
        }

    }
}
