using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // The auto turret of the heavy mechs. A thrown pod lands, opens four legs, fights on its own for the time
    // in the Battery table and can be shot down. Match footage supplies the flight, the rest and the repair rule.
    internal sealed class Turret : MonoBehaviour
    {
        // Metres. The recorded pod falls faster than the map gravity. The box follows the original hit volume.
        private const float Drop=37.5f,Rest=.5f,Wide=4.2f;
        internal Mech Owner {get;private set;}
        internal Team Team {get;private set;}
        internal SuitSpec Suit {get;private set;}
        internal MechRules.Barbette Stats {get;private set;}
        internal float Hp {get;private set;}
        internal float Armor {get;private set;}
        internal float Left {get;private set;}
        internal bool Landed {get;private set;}
        internal bool Standing=>Landed && Hp>0 && Left>0;
        internal bool Ready=>Standing && age>=Rest+Stats.unfold;
        internal bool Mending {get;private set;}
        internal Vector3 Center=>transform.position+Vector3.up*(Wide*.5f*unit);

        private float unit,wait,flown,age,mend;
        // The gunner: whom it follows, how long it pauses, and how long the running burst lasts.
        private Mech prey;
        private float pause,burst;
        private bool braced;
        private Vector3 velocity;
        private Transform frame,head,gun,barrel;
        private readonly Transform[] legs=new Transform[4];
        private BoxCollider body;
        private Material field,glow;
        private readonly Transform[] signs=new Transform[9];

        internal static Turret Throw(FieldArt art,Transform root,Mech owner,Vector3 aim)
        {
            var node=FieldArt.Node(root,"Auto turret",owner.LaunchPoint);
            var turret=node.gameObject.AddComponent<Turret>();
            turret.Owner=owner;
            turret.Team=owner.Team;
            turret.Suit=owner.Profile.Spec;
            turret.Stats=turret.Suit.Ability.turret;
            turret.unit=owner.Unit;
            turret.Hp=turret.Stats.hp;
            turret.Armor=turret.Stats.armor;
            turret.Left=turret.Stats.life;
            turret.wait=Mathf.Min(.28f,owner.SwitchLeft);
            turret.velocity=aim.normalized;
            turret.Build(art);
            turret.Pose(0);
            turret.frame.gameObject.SetActive(false);
            return turret;
        }

        // Returns false once the turret has expired or has been destroyed.
        internal bool Advance(FieldGame game,float dt)
        {
            if(!Landed)
            {
                Fly(game,dt);
                return flown<Stats.flight;
            }
            age+=dt;
            Left-=dt;
            if(!Standing)return false;
            float open=Mathf.Clamp01((age-Rest)/Mathf.Max(.01f,Stats.unfold));
            Pose(open);
            Mend(dt);
            Float(game);
            if(open>=1)Fight(game,dt);
            return true;
        }

        private void Fly(FieldGame game,float dt)
        {
            if(!frame.gameObject.activeSelf)
            {
                if((wait-=dt)>0)return;
                frame.gameObject.SetActive(true);
                var from=game.Muzzle(Owner,out var aim);
                transform.SetPositionAndRotation(from,Quaternion.LookRotation(Vector3.ProjectOnPlane(aim,Vector3.up)));
                velocity=aim*(Stats.speed*unit);
            }
            flown+=dt;
            velocity+=Vector3.down*(Drop*unit*dt);
            Vector3 step=velocity*dt;
            float size=.7f*unit;
            if(Physics.SphereCast(transform.position,size,step.normalized,out var hit,step.magnitude,1<<10,QueryTriggerInteraction.Ignore))
            {
                transform.position+=step.normalized*Mathf.Max(0,hit.distance-.01f);
                if(hit.normal.y>.5f){Settle();return;}
                // A wall stops the throw and the pod drops at its foot.
                velocity=Vector3.ProjectOnPlane(velocity,hit.normal)*.2f+Vector3.down*unit;
            }
            else transform.position+=step;
            frame.localRotation*=Quaternion.Euler(420*dt,0,0);
        }

        private void Settle()
        {
            Landed=true;
            frame.localRotation=Quaternion.identity;
            transform.position=Arena.Below(transform.position+Vector3.up*.2f);
            body=gameObject.AddComponent<BoxCollider>();
            body.isTrigger=true;
            body.size=new Vector3(Wide,Wide,Wide)*unit;
            body.center=Vector3.up*(Wide*.5f*unit);
            gameObject.layer=HitVolumes.MechLayer;
            if(Owner.Pilot)DrawRing();
        }

        // Recorded energy falls by five a second while the owner stands in the ring of a damaged turret, and its
        // own regeneration stops. The turret gains one step of health every second.
        private void Mend(float dt)
        {
            Vector3 away=Owner.transform.position-transform.position;
            bool near=Owner.Alive && Mathf.Abs(away.y)<3*unit && new Vector2(away.x,away.z).sqrMagnitude<=Stats.ring*Stats.ring*unit*unit;
            Mending=near && Hp<Stats.hp && Owner.Energy>0;
            if(field)field.SetColor("_Tint",new Color(.03f,.58f,.17f,Mending?.52f:.38f));
            if(!Mending){mend=0;return;}
            Owner.Supply=Stats.cost;
            if((mend+=dt)<1)return;
            mend-=1;
            Hp=Mathf.Min(Stats.hp,Hp+Stats.heal);
        }

        // An idle gun turns a quarter circle every second. The client picks the first enemy in sight, braces, and then fires
        // bursts of the table's length with one brace between them. It searches again only when the target is gone.
        private void Fight(FieldGame game,float dt)
        {
            Vector3 eye=gun.position;
            bool mission=game.Raid!=null;
            float reach=Stats.range*unit;
            Vector3? goal=mission?game.Raid.DeviceTarget(eye,reach):prey?prey.Center:null;
            if(goal.HasValue)
            {
                Vector3 aim=goal.Value-eye;
                float yaw=Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg,lift=-Mathf.Atan2(aim.y,new Vector2(aim.x,aim.z).magnitude)*Mathf.Rad2Deg;
                head.rotation=Quaternion.Euler(0,Mathf.LerpAngle(head.eulerAngles.y,yaw,4*dt),0);
                gun.localRotation=Quaternion.Euler(Mathf.Lerp(Mathf.DeltaAngle(0,gun.localEulerAngles.x),Mathf.Clamp(lift,-Stats.rise,Stats.rise),4*dt),0,0);
            }
            else head.Rotate(0,90*dt,0);
            burst-=dt;
            if((pause-=dt)>0)return;
            if(braced){braced=false;burst=Stats.burst;}
            if(goal.HasValue && (mission || prey.Alive))
            {
                Vector3 aim=goal.Value-eye,ahead=gun.forward;
                aim.y=ahead.y=0;
                if(burst>0 && Vector3.Angle(ahead,aim)<Stats.fan*.5f)
                {
                    pause=Mathf.Max(0,pause+Stats.interval);
                    float half=mission?unit:prey.Half;
                    game.TurretShot(this,barrel.position,goal.Value+UnityEngine.Random.insideUnitSphere*(half*.5f));
                    return;
                }
                if(mission || game.Sees(this,prey,eye,reach)){pause=Stats.setup;braced=true;return;}
            }
            prey=mission?null:game.Prey(this,eye,reach);
            if(prey){pause=Stats.setup+Stats.seek;burst=Stats.setup+Stats.burst;}
            else pause=Stats.seek;
        }

        internal void Take(in Hit hit)
        {
            if(!Standing)return;
            MechRules.Penetrate(hit,Stats.atk,Stats.blast,Stats.thickness,Armor,out float wear,out float damage);
            Armor=Mathf.Max(0,Armor-wear);
            Hp=Mathf.Max(0,Hp-damage);
        }
        // Green plus signs climb out of the ring while it is up.
        private void Float(FieldGame game)
        {
            if(!field)return;
            var facing=game.View.transform.rotation;
            for(int i=0;i<signs.Length;i++)
            {
                float t=Mathf.Repeat(age*(Mending?.62f:.34f)+i*.381f,1);
                float angle=i*2.4f+Mathf.Floor(age*(Mending?.62f:.34f)+i*.381f)*1.7f,length=Stats.ring*unit*(.22f+.7f*Mathf.Repeat(i*.37f,1));
                signs[i].SetPositionAndRotation(transform.position+new Vector3(Mathf.Sin(angle)*length,Mathf.Lerp(.2f,3.6f,t)*unit,Mathf.Cos(angle)*length),facing);
                signs[i].localScale=Vector3.one*(unit*.55f*Mathf.Sin(t*Mathf.PI));
            }
        }
        internal Vector3 Surface(Vector3 point)=>body?body.ClosestPoint(point):transform.position;

        // The mesh is streamed only when a match contains the skill and is absent from the archive. The shape
        // follows the two original turret pictures at the size of the original hit volume.
        private void Build(FieldArt art)
        {
            frame=FieldArt.Node(transform,"Frame",Vector3.zero);
            frame.localScale=Vector3.one*unit;
            var hub=FieldArt.Node(frame,"Hub",Vector3.zero);
            FieldArt.Shape(hub,"Core",new Vector3(0,1.52f,0),new Vector3(1.2f,.86f,1.2f),art.Navy);
            FieldArt.Shape(hub,"Skirt",new Vector3(0,1.96f,0),new Vector3(1.6f,.24f,1.6f),art.Dark);
            FieldArt.Column(hub,"Band",new Vector3(0,2.1f,0),new Vector3(1.78f,.13f,1.78f),art.Band);
            for(int i=0;i<4;i++)
            {
                // Bone01 to Bone16 of the original are four legs with a thigh, a knee, a shin and a foot.
                var leg=legs[i]=FieldArt.Node(FieldArt.Node(hub,"Socket",new Vector3(0,1.78f,0)),"Leg",Vector3.zero);
                leg.parent.localRotation=Quaternion.Euler(0,45+90*i,0);
                FieldArt.Shape(leg,"Hip",new Vector3(0,-.16f,.8f),new Vector3(.66f,.9f,.3f),art.Pale).localRotation=Quaternion.Euler(-20,0,0);
                FieldArt.Rod(leg,"Thigh",new Vector3(0,-.28f,.7f),new Vector3(0,-.1f,1.52f),.24f,art.Navy);
                FieldArt.Shape(leg,"Knee",new Vector3(0,-.08f,1.56f),new Vector3(.44f,.44f,.5f),art.Navy).localRotation=Quaternion.Euler(28,0,0);
                FieldArt.Rod(leg,"Shin",new Vector3(0,-.1f,1.56f),new Vector3(0,-1.48f,2.8f),.19f,art.Pale);
                FieldArt.Rod(leg,"Guard",new Vector3(0,.04f,1.76f),new Vector3(0,-.86f,2.56f),.12f,art.Navy);
                FieldArt.Shape(leg,"Ankle",new Vector3(0,-1.5f,2.84f),new Vector3(.3f,.3f,.34f),art.Navy);
                foreach(var toe in new[]{new Vector3(0,-1.76f,3.36f),new Vector3(.36f,-1.76f,3.04f),new Vector3(-.36f,-1.76f,3.04f)})
                    FieldArt.Rod(leg,"Claw",new Vector3(0,-1.52f,2.84f),toe,.075f,art.Pale);
            }
            head=FieldArt.Node(hub,"Head",new Vector3(0,2.14f,0));
            FieldArt.Shape(head,"Deck",new Vector3(0,.1f,-.1f),new Vector3(1.24f,.2f,1.7f),art.Dark);
            FieldArt.Shape(head,"Housing",new Vector3(.06f,.6f,-.28f),new Vector3(1.02f,.84f,1.24f),art.Navy);
            FieldArt.Shape(head,"Panel",new Vector3(.58f,.58f,-.26f),new Vector3(.08f,.5f,.68f),art.Pale);
            FieldArt.Shape(head,"Panel",new Vector3(-.46f,.58f,-.26f),new Vector3(.08f,.5f,.68f),art.Pale);
            FieldArt.Shape(head,"Rear",new Vector3(.06f,.48f,-.98f),new Vector3(.8f,.56f,.36f),art.Navy);
            FieldArt.Shape(head,"Mark",new Vector3(.06f,.66f,-1.17f),new Vector3(.24f,.24f,.05f),art.Lamp(Team));
            var fin=FieldArt.Shape(head,"Antenna",new Vector3(.4f,1.34f,.34f),new Vector3(.12f,1.2f,.32f),art.Navy);
            fin.localRotation=Quaternion.Euler(14,0,0);
            FieldArt.Shape(head,"Tip",new Vector3(.4f,1.98f,.5f),new Vector3(.09f,.18f,.18f),art.Pale);
            gun=FieldArt.Node(head,"Gun",new Vector3(0,.72f,.42f));
            FieldArt.Shape(gun,"Breech",new Vector3(0,0,.08f),new Vector3(.56f,.6f,.66f),art.Pale);
            FieldArt.Shape(gun,"Ammo",new Vector3(-.36f,-.42f,.2f),new Vector3(.38f,.44f,.62f),art.Pale);
            FieldArt.Rod(gun,"Coaxial",new Vector3(-.36f,-.42f,.44f),new Vector3(-.36f,-.42f,1.2f),.075f,art.Dark,true);
            FieldArt.Rod(gun,"Collar",new Vector3(0,.04f,.36f),new Vector3(0,.04f,.62f),.24f,art.Dark,true);
            var tube=FieldArt.Node(gun,"Barrel",new Vector3(0,.04f,.5f));
            barrel=FieldArt.Node(tube,"Muzzle",new Vector3(0,0,2.4f));
            FieldArt.Rod(tube,"Tube",Vector3.zero,new Vector3(0,0,1.86f),.15f,art.Pale,true);
            if(Stats.model<2)
            {
                FieldArt.Rod(tube,"Brake",new Vector3(0,0,1.8f),new Vector3(0,0,2.3f),.22f,art.Dark,true);
                FieldArt.Rod(tube,"Ring",new Vector3(0,0,1.94f),new Vector3(0,0,2.02f),.25f,art.LightSteel,true);
            }
            else
            {
                // The second generation ends in a cluster of six short barrels.
                FieldArt.Rod(tube,"Cluster",new Vector3(0,0,1.5f),new Vector3(0,0,1.84f),.28f,art.Dark,true);
                for(int i=0;i<6;i++)
                {
                    var at=Quaternion.Euler(0,0,60*i)*Vector3.up*.19f;
                    FieldArt.Rod(tube,"Bore",at+Vector3.forward*1.8f,at+Vector3.forward*2.34f,.06f,art.LightSteel,true);
                }
                FieldArt.Rod(tube,"Clamp",new Vector3(0,0,2.08f),new Vector3(0,0,2.16f),.27f,art.Dark,true);
            }
            foreach(var renderer in frame.GetComponentsInChildren<MeshRenderer>())
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            field=Owner.Pilot?art.RepairRing:null;
            glow=art.RepairEdge;
        }

        // Folded: the legs lie along the hull, the hull sits on the floor and the barrel is drawn in.
        private void Pose(float open)
        {
            float t=Mathf.SmoothStep(0,1,open);
            foreach(var leg in legs)
            {
                leg.localRotation=Quaternion.Euler(Mathf.Lerp(64,0,t),0,0);
                leg.localScale=new Vector3(1,1,Mathf.Lerp(.55f,1,t));
            }
            frame.localPosition=Vector3.up*(Mathf.Lerp(Landed?-.62f:-1.7f,.06f,t)*unit);
            barrel.parent.localScale=new Vector3(1,1,Mathf.Lerp(.22f,1,t));
        }

        // The repair ring of the owner: a green disc draped over the floor inside a curtain of light.
        private void DrawRing()
        {
            const int rings=5,steps=40;
            var points=new List<Vector3>{Vector3.up*.05f};
            var faces=new List<int>();
            float radius=Stats.ring*unit;
            Vector3 Drape(float x,float z,float lift)
            {
                Vector3 at=transform.position+new Vector3(x,0,z);
                float level=Arena.Below(at+Vector3.up*unit*1.5f).y-transform.position.y;
                return new Vector3(x,(Mathf.Abs(level)<unit*1.6f?level:0)+lift,z);
            }
            for(int r=1;r<=rings;r++)
            for(int i=0;i<steps;i++)
            {
                float angle=i*Mathf.PI*2/steps,length=radius*r/rings;
                points.Add(Drape(Mathf.Sin(angle)*length,Mathf.Cos(angle)*length,.05f));
                int a=1+(r-1)*steps+i,b=1+(r-1)*steps+(i+1)%steps;
                if(r==1)faces.AddRange(new[]{0,a,b});
                else faces.AddRange(new[]{a-steps,a,b,a-steps,b,b-steps});
            }
            var mesh=new Mesh{name="Repair ring"};
            mesh.SetVertices(points);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var disc=FieldArt.Node(transform,"Repair ring",Vector3.zero).gameObject;
            disc.AddComponent<MeshFilter>().sharedMesh=mesh;
            var surface=disc.AddComponent<MeshRenderer>();
            surface.sharedMaterial=field;
            surface.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            disc.transform.rotation=Quaternion.identity;
            // A curtain of light stands on the rim. Its colour fades out over a metre and a half.
            var rim=new List<Vector3>();
            var tints=new List<Color>();
            var bands=new List<int>();
            for(int i=0;i<=steps;i++)
            {
                Vector3 foot=points[1+(rings-1)*steps+i%steps];
                rim.AddRange(new[]{foot,foot+Vector3.up*(.16f*unit),foot+Vector3.up*(1.5f*unit)});
                tints.AddRange(new[]{new Color(.75f,1,.25f,.85f),new Color(.3f,1,.3f,.5f),new Color(.1f,1,.3f,0)});
                if(i==0)continue;
                for(int row=0;row<2;row++)
                {
                    int k=i*3+row;
                    bands.AddRange(new[]{k-3,k-2,k+1,k-3,k+1,k});
                }
            }
            curtain=new Mesh{name="Repair curtain"};
            curtain.SetVertices(rim);
            curtain.SetColors(tints);
            curtain.SetTriangles(bands,0);
            curtain.RecalculateBounds();
            var wall=FieldArt.Node(disc.transform,"Curtain",Vector3.zero).gameObject;
            wall.AddComponent<MeshFilter>().sharedMesh=curtain;
            wall.AddComponent<MeshRenderer>().sharedMaterial=glow;
            plus=new Mesh{name="Plus"};
            const float arm=.5f,half=.16f;
            plus.vertices=new[]{new Vector3(-arm,-half),new Vector3(-arm,half),new Vector3(arm,half),new Vector3(arm,-half),
                new Vector3(-half,-arm),new Vector3(-half,arm),new Vector3(half,arm),new Vector3(half,-arm)};
            plus.colors=System.Array.ConvertAll(new int[8],_=>new Color(.3f,1,.35f,.7f));
            plus.triangles=new[]{0,1,2,0,2,3,4,5,6,4,6,7};
            for(int i=0;i<signs.Length;i++)
            {
                signs[i]=FieldArt.Node(transform,"Plus",Vector3.zero);
                signs[i].gameObject.AddComponent<MeshFilter>().sharedMesh=plus;
                signs[i].gameObject.AddComponent<MeshRenderer>().sharedMaterial=glow;
            }
            shape=mesh;
        }
        private Mesh shape,curtain,plus;
        private void OnDestroy()
        {
            foreach(var mesh in new[]{shape,curtain,plus})if(mesh)Destroy(mesh);
        }
    }

    public sealed partial class FieldGame
    {
        private readonly List<Turret> turrets=new();
        // The turret whose clock and health the pilot sees above the gauges.
        internal Turret Barbette=>turrets.FindLast(t=>t.Owner==Pilot);

        private void ThrowTurret(Mech owner,SuitSpec spec,Vector3 aim)
        {
            int count=0;
            for(int i=turrets.Count-1;i>=0;i--)
            {
                if(turrets[i].Owner!=owner || ++count<Mathf.Max(1,spec.maxNum))continue;
                Scrap(i,true);
            }
            turrets.Add(Turret.Throw(art,arena.Root,owner,aim));
            SoundAt("bmachinegun_install",owner.LaunchPoint);
        }
        private void Scrap(int index,bool loud)
        {
            var turret=turrets[index];
            turrets.RemoveAt(index);
            if(loud && turret.Landed)
            {
                Burst(turret.Center,1.6f);
                SoundAt("battery_death",turret.Center);
            }
            Destroy(turret.gameObject);
        }
        private void AdvanceTurrets(float dt)
        {
            for(int i=turrets.Count-1;i>=0;i--)
                if(!turrets[i].Advance(this,dt))Scrap(i,true);
        }
        private void ClearTurrets()
        {
            while(turrets.Count>0)Scrap(turrets.Count-1,false);
        }

        // The mech or turret under the crosshair, out to the longest range of any weapon.
        internal Component Aimed()=>CombatTrace.Spot(eye.transform.position,eye.transform.forward,260*Pilot.Unit,Pilot);

        // The hand that throws the pod, with the aim at the moment of release.
        internal Vector3 Muzzle(Mech owner,out Vector3 aim)
        {
            var from=owner.Pilot?eye.transform.position:owner.Eye;
            aim=owner.Pilot?eye.transform.forward:owner.transform.forward;
            return Origin(owner,from,true);
        }
        internal bool Sees(Turret turret,Mech target,Vector3 from,float reach)=>
            target.Alive && target.Team!=turret.Team && !target.Cloaked && !target.Protected &&
            (target.transform.position-turret.transform.position).sqrMagnitude<=reach*reach &&
            !Physics.Linecast(from,target.Center,1<<10,QueryTriggerInteraction.Ignore);
        internal Mech Prey(Turret turret,Vector3 from,float reach)
        {
            foreach(var target in units)if(Sees(turret,target,from,reach))return target;
            return null;
        }
        internal void TurretShot(Turret turret,Vector3 from,Vector3 goal)
        {
            var stats=turret.Stats;
            effects.Fire(from,(goal-from).normalized,21);
            SoundAt("bmachinegun_fire",from);
            if(Raid!=null)Raid.TurretHit(goal,turret.Suit);
            else
            {
                float range=stats.range*1.15f*turret.Owner.Unit;
                Vector3 aim=(goal-from).normalized;
                if(CombatTrace.Attack(from,aim,range,turret.Owner,out var hit))
                    Strike(turret.Owner,hit,from,new Hit{Live=stats.damage,Blast=stats.bomb,Through=stats.through,From=from,By=Means.Skill});
                if(Options.Trail && Physics.Raycast(from,aim,out var wall,range,1<<10,QueryTriggerInteraction.Ignore))effects.Scar(wall.point,wall.normal);
            }
            if(Options.Trail)effects.Trace(from,from+(goal-from).normalized*(FieldEffects.TracerReach*turret.Owner.Unit));
        }
        private void HurtTurret(Mech source,Turret target,Hit hit)
        {
            if(!target.Standing || target.Team==source.Team)return;
            hit.Part=HitPart.Body;
            target.Take(hit);
            if(source==Pilot)HitMarker(false);
        }
        internal Turret NearTurret(Mech source,float reach)
        {
            Turret found=null;
            foreach(var turret in turrets)
            {
                if(!turret.Standing || turret.Team==source.Team)continue;
                float distance=Vector3.Distance(turret.Center,source.Eye);
                if(distance>=reach)continue;
                reach=distance;
                found=turret;
            }
            return found;
        }
    }
}
