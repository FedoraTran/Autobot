using System;
using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // Flight tracks and attacks of Yogda·Soto. Tools/import_dragon.py takes them from the raid scene and the tables.
#pragma warning disable 0649
    [Serializable] internal sealed class DragonScript
    {
        [Serializable] internal struct Point { public Vector3 at; public Quaternion turn; }
        [Serializable] internal sealed class Track
        {
            public string name;
            public Point[] points;
            [NonSerialized] private float[] miles;
            // PC units from the first point to every other one.
            internal float[] Miles
            {
                get
                {
                    if(miles!=null)return miles;
                    miles=new float[points.Length];
                    for(int i=1;i<points.Length;i++)miles[i]=miles[i-1]+Vector3.Distance(points[i].at,points[i-1].at);
                    return miles;
                }
            }
            internal float Length=>Miles[^1];
            // Straight lines from point to point, with the turn blended the same way.
            internal Point Sample(float way)
            {
                if(points.Length==1 || way<=0)return points[0];
                int i=1;
                while(i<points.Length-1 && Miles[i]<way)i++;
                float t=Mathf.InverseLerp(Miles[i-1],Miles[i],way);
                return new Point{at=Vector3.Lerp(points[i-1].at,points[i].at,t),turn=Quaternion.Lerp(points[i-1].turn,points[i].turn,t)};
            }
        }
        [Serializable] internal sealed class Stage { public int id; public string[] idle; public float pace,rest; }
        [Serializable] internal sealed class Skill
        {
            public int id,kind,sound,times;
            public string track;
            public float ready,release,length,speed,life,start,end,beat,reach,fan,size;
            public float power,least,radius,burn,burnTime,burnRadius;
        }
        [Serializable] internal sealed class Area { public float[] pos,size; }
        // The flat sea of fire of the film, three layers at different heights.
        [Serializable] internal sealed class Sea { public Vector3[] points; public Vector2[] uv; public int[] triangles; public float[] levels; }
        public Sea sea;
        public Track[] tracks;
        public Stage[] stages;
        public Skill[] skills;
        // The area a lost pilot returns to, by difficulty: before the dragon and during its fight.
        public Area[] homes,docks;
        // The table CostRelive: diamonds for an immediate return and seconds for a free one, by the number of losses.
        public int[] prices,priceSteps,waits,waitSteps;
        private static int Row(int[] steps,int losses)
        {
            int i=0;
            while(i<steps.Length-1 && losses>steps[i])i++;
            return i;
        }
        internal int Price(int losses)=>prices[Row(priceSteps,losses)];
        internal int Wait(int losses)=>waits[Row(waitSteps,losses)];
        // The same in revival coins.
        public int[] coins;
        internal int Coins(int losses)=>coins[Row(priceSteps,losses)];
        // The shops around the landing area.
        [Serializable] internal sealed class Shop { public Vector3 at; public float radius; }
        public Shop[] stores;
        private static DragonScript data;
        internal static DragonScript Data=>data??=JsonUtility.FromJson<DragonScript>(Resources.Load<TextAsset>("Combat760/Dragon").text);
        internal static Track Way(string name)=>Array.Find(Data.tracks,t=>t.name==name);
        internal static Stage Of(int id)=>Array.Find(Data.stages,s=>s.id==id);
        internal static Skill Move(int id)=>Array.Find(Data.skills,s=>s.id==id);
    }
#pragma warning restore 0649

    // The dragon of the client: it circles on the idle track of its stage, picks an attack by weight once the rest of the
    // table is over, flies to where the attack begins, carries it out and flies back.
    internal sealed class DragonBoss
    {
        private enum Step { Idle, Approach, Attack, Return, Fallen }
        // The table keeps a fresh boss still for six seconds.
        private const float Birth=6,Metre=.5f;
        public const string Name="Yogda·Soto";
        private readonly FieldArt art;
        private readonly Transform holder;
        private readonly ModelLibrary.Rig body;
        private readonly Renderer skin;
        // Fire that belongs to one kind of attack: the breath, the ball that gathers in the mouth, the call for help, the
        // pillar, and the end.
        private readonly Transform breath,charge,call,gather;
        private readonly Transform glow;
        private readonly List<Transform> dying=new();
        private int cell=-1;
        internal readonly Collider[] Volumes;
        private readonly DragonRules rules;
        public float MaxHealth=>rules.MaxHp;
        public float Health=>rules.Hp;
        public int Phase=>rules.Phase;
        public bool Defeated=>Health<=0;
        public readonly Transform Root;

        private Step step=Step.Idle;
        private DragonScript.Skill move;
        private DragonScript.Track loop;
        private float clock,nextAttack=Birth,way,age,span,tick,swayed;
        private int hits,stage;
        private DragonScript.Point from,to;
        private readonly List<Pyre> pyres=new();

        // A pillar of fire that waits under its warning, or ground that keeps burning.
        private sealed class Pyre
        {
            internal Vector3 at;
            internal float wait,left,next;
            internal DragonScript.Skill move;
            internal Transform mark;
            internal Fade[] light;
            internal bool burning;
        }

        public DragonBoss(FieldArt art,Transform parent,int difficulty)
        {
            this.art=art;
            holder=parent;
            rules=new DragonRules(difficulty);
            Root=FieldArt.Node(parent,Name,Vector3.zero);
            // The scene shows the dragon at twice its model size.
            body=new ModelLibrary.Rig(art.Models,Root,"Dragon",1f);
            skin=body.Root.GetComponentInChildren<Renderer>();
            foreach(var (name,_,part) in Effects.Fit("Dragon",body.Root,0,body.Joint))
                switch(name)
                {
                    case "P_HLBody":glow=part;break;
                    case "P_HLTuhuo":breath=part;break;
                    case "P_HLZhaohuan01":charge=part;break;
                    case "P_HLZhaohuan":call=part;break;
                    case "P_HLXinengliang":gather=part;break;
                    case "P_HLDie":case "P_HLDie02":dying.Add(part);break;
                    // The film uses this one.
                    case "P_HLPenHuo":Effects.Show(part,false);break;
                }
            foreach(var part in new[]{breath,charge,call,gather})Effects.Show(part,false);
            foreach(var part in dying)Effects.Show(part,false);
            Effects.Show(glow,true);
            Volumes=HitVolumes.Bind(body,"AI_L_Boss_FlyDragon",HitVolumes.RaidLayer);
            var bodyHit=Root.gameObject.AddComponent<BoxCollider>();
            bodyHit.size=new Vector3(5.65f,7.82f,8.7f);
            bodyHit.center=new Vector3(0,0,-.5f);
            var headHit=FieldArt.Node(Root,"Head",new Vector3(0,1.32f,6.66f)).gameObject.AddComponent<BoxCollider>();
            headHit.size=new Vector3(3.8f,3.5f,4.6f);
            Settle();
            Put(loop.Sample(0));
        }

        public bool Owns(Collider collider)=>collider.transform.IsChildOf(Root);
        public void Hit(float damage,bool hitCore)
        {
            if(!Defeated)rules.Damage(damage,hitCore);
        }

        private DragonScript.Stage Now=>DragonScript.Of(rules.Stage.id);
        private void Put(DragonScript.Point pose)=>Root.SetPositionAndRotation(pose.at,pose.turn);
        private DragonScript.Point Here=>new(){at=Root.position,turn=Root.rotation};
        private void Settle()
        {
            stage=rules.Phase;
            loop=DragonScript.Way(Now.idle[UnityEngine.Random.Range(0,Now.idle.Length)]);
        }
        private void Travel(DragonScript.Point goal,float speed,Step purpose)
        {
            from=Here;
            to=goal;
            age=0;
            span=Mathf.Max(.01f,Vector3.Distance(from.at,to.at)/(Mathf.Max(speed,Now.pace)*Metre));
            step=purpose;
        }

        public void Update(FieldGame field,Mech player,float dt)
        {
            art.Shade(skin,Root.position,ref cell);
            Burn(field,player,dt);
            if(Defeated){Fallen(field,dt);return;}
            clock+=dt;
            age+=dt;
            bool fire=false;
            switch(step)
            {
                case Step.Idle:
                    if(stage!=rules.Phase){Settle();way=0;Travel(loop.Sample(0),Now.pace,Step.Return);break;}
                    if(loop.Length>0)way=Mathf.Repeat(way+Now.pace*Metre*dt,loop.Length);
                    var pose=loop.Sample(way);
                    if(loop.Length<=0)pose.turn=Quaternion.Lerp(Root.rotation,pose.turn,dt);
                    Put(pose);
                    if(clock>=nextAttack)Begin(field,player);
                    break;
                case Step.Approach:
                case Step.Return:
                    float t=age/span;
                    Put(new DragonScript.Point{at=Vector3.Lerp(from.at,to.at,t),turn=Quaternion.Lerp(from.turn,to.turn,t)});
                    if(t<1)break;
                    age=0;
                    if(step==Step.Return)step=Step.Idle;
                    else Strike(field);
                    break;
                case Step.Attack:fire=Attack(field,player,dt);break;
            }
            Effects.Show(breath,fire);
            swayed+=dt;
            body.Fly(swayed,fire || step==Step.Attack && move.kind==10 && age<move.release);
        }

        private void Begin(FieldGame field,Mech player)=>Begin(player,field,DragonScript.Move(rules.Pick().id));
        internal void Begin(Mech player,FieldGame field,DragonScript.Skill attack)
        {
            move=attack;
            nextAttack=clock+Now.rest;
            switch(move.kind)
            {
                case 21:Travel(DragonScript.Way(move.track).points[0],move.speed,Step.Approach);break;
                case 27:
                    // It stops short of the pilot, at half to all of its reach. The clock of the match picks the share.
                    Vector3 line=(player.transform.position-Root.position).normalized;
                    float share=.5f+.1f*(Mathf.FloorToInt(field.Clock/10)%6);
                    Travel(new DragonScript.Point{at=player.transform.position-line*(move.reach*share*Metre),turn=Quaternion.LookRotation(line)},
                        move.speed,Step.Approach);
                    break;
                default:Strike(field);break;
            }
        }

        // PVESkillBase.FireBegin plays the short sound of the table at the dragon. Nothing else is heard of its attacks: the
        // scene of Yogda·Soto gives the effects no sounds, and the recordings have none of the roars of the Sky Queen.
        private void Strike(FieldGame field)
        {
            step=Step.Attack;
            age=tick=0;
            hits=0;
            field.SoundAt(move.kind==2?"scorpion_fire_1":"gunguard_fire",Root.position);
            // In the recording the dragon gathers light when it calls its fireballs, at 1177.8 s. The three bursts come before a
            // pillar: the easy fight has no other attack that could belong to them.
            Effects.Burst(move.kind switch{10=>charge,28=>gather,_=>null});
            if(move.kind==28)field.Raid.Summon(Mathf.RoundToInt(move.power),Phase);
            if(move.kind!=2)return;
            // The pillar rises where the pilot stands now.
            var at=field.Pilot.transform.position;
            at.y=Arena.Floor(at).y;
            var sign=field.Raid.Warn(at);
            pyres.Add(new Pyre{at=at,wait=move.release,move=move,mark=sign,light=sign.GetComponentsInChildren<Fade>()});
            Face(field.Pilot,1);
        }
        private void Face(Mech player,float share)
        {
            Vector3 toward=player.transform.position-Root.position;
            toward.y=0;
            if(toward.sqrMagnitude>.01f)Root.rotation=Quaternion.Slerp(Root.rotation,Quaternion.LookRotation(toward),share);
        }

        // True while the dragon breathes fire.
        private bool Attack(FieldGame field,Mech player,float dt)
        {
            switch(move.kind)
            {
                case 10:
                    if(hits==0)
                    {
                        Face(player,4*dt);
                        if(age>=move.release)
                        {
                            hits=1;
                            Face(player,1);
                            Effects.Show(charge,false);
                            var mouth=body.Joint("Bone08");
                            Vector3 start=mouth?mouth.position:Root.position+Root.forward*6,goal=player.transform.position;
                            goal.y=Arena.Floor(goal).y;
                            var thrown=move;
                            field.Raid.Fireball(start,goal,Mathf.Min(thrown.life,Vector3.Distance(start,goal)/(thrown.speed*Metre)),
                                ()=>Land(field,thrown,goal));
                        }
                    }
                    if(age>=move.length)Home(move.speed);
                    return false;
                case 21:
                    var track=DragonScript.Way(move.track);
                    Put(track.Sample(track.Length*age/move.length));
                    // The client counts the start of the breath twice, so it ends that much earlier than its table says.
                    bool open=age>=move.start && age<move.start+(move.end-move.start)-move.start;
                    if(open && (tick-=dt)<=0)
                    {
                        tick+=move.beat;
                        if(Within(player,move.reach,move.fan))field.DamagePilot(move.power,Root.position);
                    }
                    if(age>=move.length)Home(move.speed);
                    return open;
                case 27:
                    if(hits<move.times && age>=move.beat*(hits+1))
                    {
                        hits++;
                        if(Within(player,move.reach+2,move.fan))field.DamagePilot(move.power,Root.position);
                    }
                    if(hits>=move.times && age>=Mathf.Max(1,move.beat*move.times))Home(move.speed);
                    return false;
                case 2:
                    if(hits==0 && age>=.48f*move.release){hits=1;Effects.Burst(call);}
                    if(age>=move.release)Home(0);
                    return false;
                default:
                    if(age>=move.length)Home(move.speed);
                    return false;
            }
        }
        private void Home(float speed)
        {
            if(stage!=rules.Phase)Settle();
            way=0;
            Travel(loop.Sample(0),speed,Step.Return);
        }
        // The fan counts to both sides and ignores the height. The distance does not.
        private bool Within(Mech player,float reach,float fan)
        {
            Vector3 delta=player.transform.position-Root.position,ahead=Root.forward;
            if(delta.magnitude>reach*Metre)return false;
            delta.y=ahead.y=0;
            return Vector3.Angle(ahead,delta)<fan;
        }

        private void Land(FieldGame field,DragonScript.Skill thrown,Vector3 at)
        {
            Blast(field,thrown,at);
            field.Raid.Splash(at);
            if(thrown.burn>0)pyres.Add(new Pyre{at=at,move=thrown,burning=true,left=thrown.burnTime,next=1,mark=field.Raid.Embers(at)});
        }
        // Full power in the middle, falling evenly to the least at the rim.
        private void Blast(FieldGame field,DragonScript.Skill blow,Vector3 at)
        {
            float radius=blow.radius*Metre,distance=Vector3.Distance(field.Pilot.transform.position,at);
            // The blast of the ball carries the sound of a grenade.
            field.SoundAt("he_grenade",at,1,FieldAudio.Hall);
            if(distance<radius)field.DamagePilot(Mathf.Lerp(blow.power,blow.least,distance/radius),at+Vector3.up,Root.position);
        }
        private void Burn(FieldGame field,Mech player,float dt)
        {
            for(int i=pyres.Count-1;i>=0;i--)
            {
                var pyre=pyres[i];
                if(!pyre.burning)
                {
                    // The light grows until the fire breaks out.
                    pyre.wait-=dt;
                    foreach(var veil in pyre.light)veil.alpha=Mathf.Lerp(.9f,.22f,pyre.wait/pyre.move.release);
                    if(pyre.wait>0)continue;
                    Blast(field,pyre.move,pyre.at);
                    field.Raid.Pillar(pyre.at);
                }
                else
                {
                    if((pyre.next-=dt)<=0)
                    {
                        pyre.next+=1;
                        if((player.transform.position-pyre.at).magnitude<pyre.move.burnRadius*Metre)field.DamagePilot(pyre.move.burn,pyre.at,Root.position);
                    }
                    if((pyre.left-=dt)>0)continue;
                }
                if(pyre.mark)UnityEngine.Object.Destroy(pyre.mark.gameObject);
                pyres.RemoveAt(i);
            }
        }

        // The client lays down a body of its own here, AI_L_Boss_FlyDragonDeath, which no package contains. Its fire is the
        // one of the Sky Queen. The moves follow two recorded fights: the dragon rears up in the air, throws its head back and
        // beats its wings, sinks after a while, and the last blast takes it.
        private const float SinkAt=1.6f,LastBlast=3.87f,GoneAt=4.4f;
        private void Fallen(FieldGame field,float dt)
        {
            if(step!=Step.Fallen)
            {
                step=Step.Fallen;
                from=Here;
                age=0;
                foreach(var part in new[]{glow,breath,charge,call,gather})Effects.Show(part,false);
                foreach(var part in dying)Effects.Burst(part);
                foreach(var pyre in pyres)if(pyre.mark)UnityEngine.Object.Destroy(pyre.mark.gameObject);
                pyres.Clear();
            }
            bool whole=age<LastBlast;
            age+=dt;
            float rear=Mathf.SmoothStep(0,1,age/.4f),sink=Mathf.Max(0,age-SinkAt);
            Root.SetPositionAndRotation(from.at+Vector3.down*(3*sink*sink),
                Quaternion.Euler(0,from.turn.eulerAngles.y,0)*Quaternion.Euler(-62*rear+5*Mathf.Sin(age*5.3f),0,9*rear*Mathf.Sin(age*3.7f)));
            swayed+=dt*2;
            body.Fly(swayed,true);
            if(whole && age>=LastBlast)field.Raid.LastBlast(from.at+Vector3.up*14);
            if(age>=GoneAt)Root.gameObject.SetActive(false);
        }
    }
}
