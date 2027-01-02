using System;
using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // One copy of a short effect serves every use. Its systems stay in the world and emit where the copy is put.
    internal sealed class Stamp
    {
        internal readonly Transform Node;
        private readonly List<(ParticleSystem system,int least,int most)> parts=new();
        internal Stamp(string name,Transform root,float scale,int layer=0)
        {
            Node=Effects.Make(name,root,layer);
            if(!Node)throw new ArgumentException("No effect "+name);
            Node.gameObject.SetActive(true);
            Node.localScale=Vector3.one*scale;
            foreach(var system in Node.GetComponentsInChildren<ParticleSystem>(true))
            {
                var emission=system.emission;
                float least=0,most=0;
                for(int i=0;i<emission.burstCount;i++)
                {
                    var burst=emission.GetBurst(i).count;
                    least+=burst.mode==ParticleSystemCurveMode.TwoConstants?burst.constantMin:burst.constantMax;
                    most+=burst.constantMax;
                }
                emission.enabled=false;
                var children=system.subEmitters;
                children.enabled=false;
                var main=system.main;
                if(name is "P_Knife001" or "P_HitMetal"){main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=500;}
                most=Mathf.Clamp(most,1,main.maxParticles);
                parts.Add((system,(int)Mathf.Clamp(least,1,most),(int)most));
            }
        }
        internal void At(Vector3 place,Quaternion turn)
        {
            Node.SetPositionAndRotation(place,turn);
            foreach(var (system,least,most) in parts)system.Emit(least==most?most:UnityEngine.Random.Range(least,most+1));
        }
        internal int Count {get{int n=0;foreach(var (system,_,_) in parts)n+=system.particleCount;return n;}}
        internal void Clear(){foreach(var (system,_,_) in parts)system.Clear();}
    }

    internal sealed class FieldEffects
    {
        // AAmmoTrail: 200 metres a second would need .55 s for the hundred metres of a mech round. Anything above .3 s
        // is cut to .3 s and the speed grows by the same factor, so every tracer runs 110 metres and then vanishes.
        internal const float TracerReach=100,TracerTime=.3f,TracerSpeed=200*((TracerReach/200+.05f)/TracerTime);
        internal const int TracersPerShot=6;
        // PhysicsManager of the client.
        private const float Gravity=9.8f;
        private sealed class Tracer
        {
            public LineRenderer Line;
            public float Age=-1,Speed,Width;
            public Vector3 Start,Way;
        }

        private sealed class Missile
        {
            public Transform Model;
            public TrailRenderer Ribbon;
            public Transform Glow;
            public Mech Owner;
            public SuitSpec Spec;
            public Vector3 Velocity,Start;
            public float Left,Distance,Fall,Rest;
            public bool Special;
            public Action Arrive;
            public string Shape;
        }

        internal enum Surface { Hull, Plate, Shield, Blade, Metal }
        private static readonly string[] HitNames={"P_JiJiaHit01","P_JiJiaHujiaHit","P_JJShieldHit01","P_Knife001","P_HitMetal"};
        private readonly Stamp[] hits;
        private readonly Stamp dust;
        private readonly Dictionary<string,Stamp> blasts=new();
        private readonly Dictionary<int,Stamp> flashes=new();
        private readonly Transform[] grenades=new Transform[6];
        private int grenade;

        // BulletHole: a picture of .2 metres that stays for a second.
        private const float HoleSize=.2f,HoleTime=1;
        private readonly (Transform node,float left)[] holes=new (Transform,float)[120];
        private int hole;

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

        private readonly Tracer[] tracers=new Tracer[160];
        private readonly List<Missile> missiles=new();
        private readonly Transform root;
        private readonly FieldArt art;
        private readonly float unit;
        private int tracer;

        public FieldEffects(Transform parent,FieldArt art,float unit)
        {
            this.art=art;
            this.unit=unit;
            root=FieldArt.Node(parent,"Combat effects",Vector3.zero);
            for(int i=0;i<tracers.Length;i++)
            {
                var line=FieldArt.Line(root,"P_JijiaTail",art.MobileTrail,1);
                CombatLibrary.Data.trail.Configure(line);
                line.enabled=false;
                tracers[i]=new Tracer{Line=line};
            }
            hits=Array.ConvertAll(HitNames,name=>new Stamp(name,root,name=="P_Knife001"?unit*4:unit));
            dust=new Stamp("P_JijiaHit",root,unit);
            for(int i=0;i<grenades.Length;i++)
            {
                grenades[i]=Effects.Make("P_GrenadeBombHigh",root,0);
                grenades[i].gameObject.SetActive(false);
            }
            var print=Effects.Look("BulletHole","M_BulletHole");
            for(int i=0;i<holes.Length;i++)
            {
                var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name="BulletHole";
                UnityEngine.Object.Destroy(quad.GetComponent<Collider>());
                quad.transform.SetParent(root,false);
                quad.transform.localScale=Vector3.one*(HoleSize*unit);
                var face=quad.GetComponent<MeshRenderer>();
                face.sharedMaterial=print;
                face.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                face.receiveShadows=false;
                quad.SetActive(false);
                holes[i]=(quad.transform,0);
            }
        }

        // AAmmo.Trigger sends a tracer from the muzzle to the point a hundred metres down the line of sight. It does
        // not care what the round hits. Rounds of the pilot's own gun have none, see FieldGame.FireRound.
        public void Trace(Vector3 from,Vector3 to)
        {
            Vector3 way=to-from;
            if(way.sqrMagnitude<.01f)return;
            var shot=tracers[tracer++%tracers.Length];
            shot.Start=from;
            shot.Way=way.normalized;
            shot.Speed=TracerSpeed*unit;
            shot.Width=CombatLibrary.Data.trail.width*unit;
            shot.Age=0;
            shot.Line.enabled=false;
        }
        private static void Advance(Tracer shot,float dt)
        {
            if(shot.Age<0)return;
            if((shot.Age+=dt)>TracerTime){shot.Age=-1;shot.Line.enabled=false;return;}
            // A trail renderer keeps the places of the last tenth of a second.
            float head=shot.Age*shot.Speed,last=Mathf.Max(0,shot.Age-CombatLibrary.Data.trail.lifetime)*shot.Speed;
            int steps=shot.Line.positionCount-1;
            for(int i=0;i<=steps;i++)shot.Line.SetPosition(i,shot.Start+shot.Way*Mathf.Lerp(head,last,(float)i/steps));
            shot.Line.widthMultiplier=shot.Width;
            shot.Line.enabled=head>last;
        }

        // MuzzleFlash_TP_19 to 23.
        public void Fire(Vector3 at,Vector3 aim,int kind)
        {
            if(!flashes.TryGetValue(kind,out var flash))flashes[kind]=flash=new Stamp("MuzzleFlash_TP_"+kind,root,unit);
            flash.At(at,Quaternion.LookRotation(aim));
        }

        // A round that meets the scene: the hole and P_JijiaHit, turned out of the surface.
        internal void Scar(Vector3 at,Vector3 normal)
        {
            var turn=Quaternion.LookRotation(-normal,Mathf.Abs(normal.y)>.99f?Vector3.forward:Vector3.up);
            ref var print=ref holes[hole++%holes.Length];
            print.left=HoleTime;
            print.node.SetPositionAndRotation(at+normal*(.02f*unit),turn);
            print.node.gameObject.SetActive(true);
            dust.At(at,Quaternion.LookRotation(normal,Mathf.Abs(normal.y)>.99f?Vector3.forward:Vector3.up));
        }
        // TipInjure.GetHitFX: a round on armour, on the bare hull or on the force field, turned to the shooter.
        public void Contact(Vector3 at,Surface surface,Vector3 from)
        {
            Vector3 way=from-at;
            way.y=0;
            hits[(int)surface].At(at,way.sqrMagnitude>.0001f?Quaternion.LookRotation(way):Quaternion.identity);
        }

        // AProjectile.PresentBlast
        public void Blast(Vector3 at,string name)
        {
            if(name=="P_Dileibomb"){Grenade(at,10*unit*1.28f,4.3f);return;}
            if(!blasts.TryGetValue(name,out var blast))blasts[name]=blast=new Stamp(name,root,unit);
            blast.At(at,Quaternion.identity);
        }
        // Mines and wreckage. P_Dileibomb is not installed, the grenade of the infantry modes stands in for it.
        public void Grenade(Vector3 at,float radius,float most)
        {
            var fx=grenades[grenade++%grenades.Length];
            fx.position=at;
            // The first flash of the prefab is 3.9 metres wide.
            fx.localScale=Vector3.one*(Mathf.Clamp(radius*1.42f,.84f,most)/3.9f);
            // Only an explosion on the ground leaves a scorch mark.
            bool ground=Physics.Raycast(at+Vector3.up*.2f,Vector3.down,.75f,1<<10,QueryTriggerInteraction.Ignore);
            foreach(var part in fx.GetComponentsInChildren<ParticleSystemRenderer>(true))
                if(part.renderMode==ParticleSystemRenderMode.HorizontalBillboard)part.enabled=ground;
            Effects.Burst(fx);
        }

        // ACannon.Send and AMechLauncher: the shell leaves the muzzle for the point under the crosshair. Shells of the second
        // kind, the 90 and 120 millimetre guns, start a little higher and fall. Nothing else feels gravity. A shell bursts by
        // itself after a second and a half, a rocket after two.
        public void Launch(Mech owner,Vector3 start,Vector3 target,bool special,Action arrive=null)
        {
            var spec=owner.Profile.Spec;
            string key=special?"paodan_huojiandan":spec.Shell;
            // A trail fades on its own after the shell is gone.
            var shot=missiles.Find(q=>q.Left<=0 && q.Rest<=0 && q.Shape==key);
            if(shot==null)
            {
                Transform body;
                if(key=="PaoDan_LiuDan")body=Effects.Make(key,root,0);
                // The three other shells of the pack are plain grey balls.
                else body=art.Models.Equipment(root,key,art.Shell);
                body.localScale*=key=="PaoDan_LiuDan"?unit:special?unit*1.5f:unit;
                string tail=special?spec.skillTrail:spec.trail;
                // The plasma ball has no trail in the tables.
                var ribbon=Effects.Make(string.IsNullOrEmpty(tail)?"P_JipaoDandao":tail,root,0).GetComponent<TrailRenderer>();
                ribbon.widthMultiplier=unit;
                ribbon.transform.localScale=Vector3.one*unit;
                shot=new Missile{Model=body,Ribbon=ribbon,Shape=key,Glow=ribbon.transform.childCount>0?ribbon.transform.GetChild(0):null};
                missiles.Add(shot);
            }
            shot.Owner=owner;
            shot.Start=start;
            shot.Spec=spec;
            shot.Special=special;
            shot.Arrive=arrive;
            Vector3 direction=(target-start).normalized;
            if(direction.sqrMagnitude<.001f)direction=owner.transform.forward;
            bool falls=!special && spec.shellType>1 && arrive==null;
            if(falls)direction=(direction+Vector3.up*spec.boostY).normalized;
            float speed=Mathf.Max(1,special?spec.rocketVelocity:spec.shellSpeed)*owner.Unit;
            shot.Velocity=direction*speed;
            shot.Fall=falls?Gravity*owner.Unit:0;
            shot.Distance=arrive!=null?Vector3.Distance(start,target):float.MaxValue;
            shot.Left=arrive!=null?shot.Distance/speed+.01f:special?2:1.5f;
            shot.Model.SetPositionAndRotation(start,Quaternion.LookRotation(direction));
            shot.Model.gameObject.SetActive(true);
            shot.Ribbon.transform.position=start;
            shot.Ribbon.Clear();
            shot.Ribbon.emitting=!string.IsNullOrEmpty(special?spec.skillTrail:spec.trail);
            Effects.Show(shot.Glow,true);
        }
        internal int Flying {get{int n=0;foreach(var shot in missiles)if(shot.Left>0)n++;return n;}}
        internal int Tracers {get{int n=0;foreach(var shot in tracers)if(shot.Age>=0)n++;return n;}}

        public void Clear()
        {
            foreach(var shot in tracers){shot.Age=-1;shot.Line.enabled=false;}
            foreach(var stamp in hits)stamp.Clear();
            foreach(var stamp in blasts.Values)stamp.Clear();
            foreach(var stamp in flashes.Values)stamp.Clear();
            dust.Clear();
            foreach(var fx in grenades)fx.gameObject.SetActive(false);
            for(int i=0;i<holes.Length;i++){holes[i].left=0;holes[i].node.gameObject.SetActive(false);}
            foreach(var shot in missiles){shot.Arrive=null;End(shot);shot.Ribbon.Clear();}
        }
        private static void End(Missile shot)
        {
            shot.Left=0;
            shot.Rest=shot.Ribbon.time;
            shot.Ribbon.emitting=false;
            shot.Model.gameObject.SetActive(false);
            Effects.Show(shot.Glow,false);
        }

        public void Advance(FieldGame field,float dt)
        {
            AdvanceRuins(dt);
            foreach(var shot in tracers)Advance(shot,dt);
            for(int i=0;i<holes.Length;i++)
                if(holes[i].left>0 && (holes[i].left-=dt)<=0)holes[i].node.gameObject.SetActive(false);
            // A blast can start new missiles only through the players' turns, never from inside this loop.
            for(int i=0;i<missiles.Count;i++)
            {
                var shot=missiles[i];
                if(shot.Left<=0){shot.Rest-=dt;continue;}
                Vector3 at=shot.Model.position;
                shot.Velocity+=Vector3.down*(shot.Fall*dt*.5f);
                Vector3 move=shot.Velocity*Mathf.Min(dt,shot.Left);
                shot.Velocity+=Vector3.down*(shot.Fall*dt*.5f);
                if(move.magnitude>shot.Distance)move=move.normalized*shot.Distance;
                float step=move.magnitude;
                shot.Left-=dt;
                shot.Distance-=step;
                if(step>0)
                {
                    Vector3 way=move/step;
                    shot.Model.rotation=Quaternion.LookRotation(way);
                    if(shot.Arrive==null && CombatTrace.Attack(at,way,step,shot.Owner,out var hit))
                    {
                        shot.Model.position=shot.Ribbon.transform.position=hit.point;
                        End(shot);
                        field.Impact(shot.Owner,hit.point,hit.collider,shot.Start,shot.Spec,shot.Special);
                        continue;
                    }
                }
                shot.Model.position=shot.Ribbon.transform.position=at+move;
                if(shot.Left>0 && shot.Distance>.0001f)continue;
                End(shot);
                var done=shot.Arrive;
                shot.Arrive=null;
                if(done!=null)done();
                else field.Impact(shot.Owner,at+move,null,shot.Start,shot.Spec,shot.Special);
            }
        }
    }
}
