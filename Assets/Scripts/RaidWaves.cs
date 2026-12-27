using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // The monsters of the mission. What they do and when follows the tables ChallengeMonster, MonsterSkill, SkillThrow,
    // SkillPhysical and SkillRapid.
    internal sealed partial class DragonRaid
    {
        private enum Act { Run, Bite, Throw, Slam, Dash, Burst }
        private sealed class Intruder
        {
            public Transform Root;
            public ModelLibrary.Rig Rig;
            public Renderer Skin;
            public int Cell=-1;
            public Collider[] Volumes;
            // Burning: the fireballs on legs that the dragon calls. They come close and blow themselves up.
            public bool Flying,Crawling,Burning;
            public int Source=-1;
            public ActorSpec Spec;
            public float Health,MaxHealth,Age,Lane;
            // What it does right now and since when, and the rest until the next bite and the next skill.
            public Act Act;
            public ActionSpec Move;
            public float Clock,Rest,Cool;
            public bool Struck;
            // Seconds since the end, the speed of the fall and the side it falls to.
            public float Dead,Drop,Side;
            public float Width => Flying ? 1.75f : Burning ? 1.5f : Crawling ? 1.25f : .92f;
            public Vector3 Center => Root.position + Vector3.up * (Flying ? 2.12f : Burning ? 1.9f : .83f);
        }

        private void AdvanceHatches()
        {
            if(spawnedCount>=spec.Count) return;
            bool alert=spawnedCount==0;
            for(int i=0;i<spawned.Length;i++)
            {
                var point=spec.hatches[i];
                if(elapsed<nextSpawn[i] || spawned[i]>=point.totalNumber) continue;
                int alive=0;
                foreach(var enemy in enemies) if(enemy.Source==i)alive++;
                int count=Mathf.Min(point.gushNumber,Mathf.Min(point.maxNumber-alive,point.totalNumber-spawned[i]));
                if(count<=0)continue;
                nextSpawn[i]=elapsed+point.interval;
                for(int j=0;j<count;j++)
                {
                    int pick=Random.Range(0,10000),choice=0;
                    while(choice<point.monsterIds.Length-1 && (pick-=point.monsterRates[choice])>=0)choice++;
                    var actor=System.Array.Find(spec.actors,r=>r.id==point.monsterIds[choice]);
                    var enemy=Hatch(actor,Arena.LavaBase(point.pos)+Vector3.forward*((j-(count-1)*.5f)*1.6f),i+j*.7f);
                    enemy.Source=i;
                    spawned[i]++;
                    spawnedCount++;
                }
            }
            // The voice at the first monster of a mission.
            if(alert && spawnedCount>0)game.Shout("guide_24");
        }
        private Intruder Hatch(ActorSpec actor,Vector3 at,float lane)
        {
            var anchor=FieldArt.Node(root,actor.name,at);
            anchor.localRotation=Quaternion.LookRotation(new Vector3(-Mathf.Sign(at.x),0,0));
            var enemy=new Intruder{Root=anchor,Spec=actor,Health=actor.hpBase,MaxHealth=actor.hpBase,Rest=actor.atkRate,Cool=actor.cdTime,Lane=lane,
                Side=Random.value<.5f?-1:1,Flying=actor.actorid==5208,Crawling=actor.actorid==5206,Burning=actor.actorid==3033};
            enemies.Add(enemy);
            if(enemy.Burning)
            {
                // AI_Z_FireBall. The scene keeps its flame.
                var flame=Effects.Make("P_HLHuoqiu_Da",anchor,0);
                flame.localPosition=Vector3.up*1.9f;
                flame.localScale=Vector3.one*Unit;
                var ball=FieldArt.Node(anchor,"Ball",Vector3.up*1.9f).gameObject;
                ball.layer=HitVolumes.RaidLayer;
                var volume=ball.AddComponent<SphereCollider>();
                volume.radius=1.7f;
                volume.isTrigger=true;
                enemy.Volumes=new Collider[]{volume};
                return enemy;
            }
            string key=enemy.Flying?"Flier":enemy.Crawling?"Crawler":"Raider";
            enemy.Rig=new ModelLibrary.Rig(art.Models,anchor,key,enemy.Flying?.535f:enemy.Crawling?.58f:actor.actorid==5203?1.22f:1.03f);
            if(enemy.Flying)enemy.Rig.Root.localPosition=Vector3.forward*1.18f;
            enemy.Rig.Run(0);
            enemy.Skin=enemy.Rig.Root.GetComponentInChildren<Renderer>();
            enemy.Volumes=HitVolumes.Bind(enemy.Rig,actor.actorid switch{5208=>"AI_Z_ZBFly",5206=>"AI_Z_ZBCrawl",5205=>"AI_Z_ZBCyborg",_=>"AI_Z_ZBsoldier"},HitVolumes.RaidLayer);
            return enemy;
        }

        public void Summon(int nest,int phase)
        {
            if(phase==summonedStage)return;
            summonedStage=phase;
            foreach(var row in spec.summons)
                if(row.nest==nest) reinforcements.Add((elapsed+row.delay,row));
        }
        private void AdvanceReinforcements()
        {
            for(int i=reinforcements.Count-1;i>=0;i--)
            {
                var call=reinforcements[i];
                if(elapsed<call.at)continue;
                reinforcements.RemoveAt(i);
                Hatch(call.summon.actor,Arena.LavaBase(call.summon.pos),i);
            }
        }

        private void AdvanceWaves(float dt)
        {
            for(int i=enemies.Count-1;i>=0;i--)
            {
                var enemy=enemies[i];
                enemy.Age+=dt;
                enemy.Clock+=dt;
                enemy.Rest-=dt;
                enemy.Cool-=dt;
                if(enemy.Skin)art.Shade(enemy.Skin,enemy.Center,ref enemy.Cell);
                enemy.Rig?.Run(enemy.Age);
                // Nobody to hunt: a cloaked mech is invisible, a lost one lies on the ground.
                bool blind=game.Pilot.Cloaked || !game.Pilot.Alive;
                if(blind){enemy.Act=Act.Run;continue;}
                float unit=game.Pilot.Unit;
                var p=enemy.Root.position;
                var to=game.Pilot.transform.position-p;
                to.y=0;
                float distance=to.magnitude;
                if(distance>.15f)enemy.Root.rotation=Quaternion.Slerp(enemy.Root.rotation,Quaternion.LookRotation(to),dt*6);
                if(enemy.Act==Act.Run)Choose(enemy,distance/unit);
                float speed=enemy.Act switch
                {
                    Act.Run or Act.Bite=>enemy.Spec.runSpeed,
                    Act.Dash when enemy.Clock>enemy.Move.ready=>enemy.Move.speed,
                    _=>0
                };
                float halt=enemy.Flying?13:enemy.Burning?.5f:enemy.Spec.reach*unit*.75f+.4f;
                if(distance>halt)p+=to.normalized*Mathf.Min(distance-halt,speed*unit*dt);
                Vector3 sway=Vector3.Cross(Vector3.up,to.normalized);
                if(enemy.Flying)
                {
                    p+=sway*(Mathf.Sin(enemy.Age*.82f+enemy.Lane)*dt*3.75f);
                    p.y=1.95f+Mathf.Sin(enemy.Lane+enemy.Age*1.7f)*.58f;
                }
                else
                {
                    if(speed>0)p+=sway*(Mathf.Sin(enemy.Age*1.36f+enemy.Lane)*dt);
                    // The hatches open below the deck.
                    p.y=Mathf.MoveTowards(p.y,Mathf.Abs(p.x)>30.5f?p.y:p.z< -14f?-.16f:-.32f,dt*2);
                }
                enemy.Root.position=p;
                Behave(enemy,distance/unit,unit);
            }
        }
        // Distances in metres.
        private void Choose(Intruder enemy,float distance)
        {
            void Start(Act act,ActionSpec move)
            {
                enemy.Act=act;
                enemy.Move=move;
                enemy.Clock=0;
                enemy.Struck=false;
            }
            if(enemy.Cool<=0 && enemy.Spec.skills.Length>0)
            {
                // The weights are shares of a hundred. What is left over is the plain attack.
                int roll=Random.Range(0,100);
                foreach(var move in enemy.Spec.skills)
                {
                    if((roll-=move.weight)>=0)continue;
                    if(distance>move.range*(move.type==4?.9f:1))break;
                    enemy.Cool=enemy.Spec.cdTime;
                    Start(move.type switch{10=>Act.Throw,11=>Act.Slam,1=>Act.Dash,_=>Act.Burst},move);
                    if(move.type==1)game.SoundAt("tankman_fire_1",enemy.Root.position);
                    return;
                }
                // Out of reach or a plain attack: it thinks again a moment later.
                enemy.Cool=.5f;
            }
            if(enemy.Rest<=0 && enemy.Spec.damage>0 && !enemy.Flying && !enemy.Burning && distance<=enemy.Spec.reach+1)
            {
                Start(Act.Bite,null);
                enemy.Rest=enemy.Spec.atkRate;
            }
        }
        private void Behave(Intruder enemy,float distance,float unit)
        {
            var move=enemy.Move;
            var at=enemy.Root.position;
            switch(enemy.Act)
            {
                case Act.Bite:
                    if(enemy.Clock<enemy.Spec.hitTime)break;
                    enemy.Act=Act.Run;
                    if(!enemy.Crawling)game.SoundAt("soldier_miss",at);
                    if(distance<=enemy.Spec.reach+1.2f)game.DamagePilot(enemy.Spec.damage,at);
                    break;
                case Act.Throw:
                    if(!enemy.Struck && enemy.Clock>=move.ready+move.strike)
                    {
                        enemy.Struck=true;
                        Throw(enemy,move,unit);
                    }
                    if(enemy.Clock>=move.ready+move.span)enemy.Act=Act.Run;
                    break;
                case Act.Slam:
                    if(enemy.Clock<move.ready+move.strike)break;
                    enemy.Act=Act.Run;
                    var spot=at+enemy.Root.forward*(move.ahead*unit);
                    game.SoundAt("gunguard_fire",at);
                    game.Burst(spot,1.2f,1.3f);
                    if(Flat(spot,game.Pilot.transform.position)<=(move.radius+1)*unit)game.DamagePilot(move.power,at);
                    break;
                case Act.Dash:
                    if(enemy.Clock<move.ready || distance>enemy.Spec.reach+1 && enemy.Clock<move.ready+move.range/move.speed)break;
                    enemy.Act=Act.Run;
                    enemy.Rest=enemy.Spec.atkRate;
                    game.SoundAt("tankman_fire",at);
                    if(distance<=enemy.Spec.reach+1.2f)game.DamagePilot(enemy.Spec.damage,at);
                    break;
                case Act.Burst:
                    if(enemy.Clock<move.ready)break;
                    enemies.Remove(enemy);
                    if(locked==enemy)locked=null;
                    Detonate(enemy.Center,move,unit,2);
                    Object.Destroy(enemy.Root.gameObject);
                    break;
            }
        }
        private static float Flat(Vector3 a,Vector3 b)=>new Vector2(a.x-b.x,a.z-b.z).magnitude;
        private void Throw(Intruder enemy,ActionSpec move,float unit)
        {
            var from=enemy.Flying?enemy.Center+enemy.Root.forward*1.4f:enemy.Center+enemy.Root.forward*.4f+Vector3.up*.5f;
            var goal=game.Pilot.transform.position+Vector3.up*(1.2f*unit);
            float travel=Mathf.Min(1.5f,Vector3.Distance(from,goal)/(move.speed*unit));
            if(enemy.Flying)
            {
                game.SoundAt("gunguard_fire",from);
                Hurl("P_HLHuoqiu_DA01",Unit,from,goal,travel,()=>Detonate(goal,move,unit,.5f));
                return;
            }
            // The blood that the replicants throw is not in the archive. A small red flame flies in its place.
            game.SoundAt("snowball_grenade",from);
            Hurl("P_HLHuoqiu_DA01",.3f*Unit,from,goal,travel,()=>Hurt(goal,move,unit));
        }
        private void Detonate(Vector3 at,ActionSpec move,float unit,float size)
        {
            Splash(at,size);
            game.SoundAt("he_grenade",at);
            Hurt(at,move,unit);
        }
        private void Hurt(Vector3 at,ActionSpec move,float unit)
        {
            float away=Vector3.Distance(at,game.Pilot.Center)/unit;
            // The blast reaches the body before it reaches the middle.
            away=Mathf.Max(0,away-1.2f);
            if(away<move.radius)game.DamagePilot(Mathf.Lerp(move.power,move.least,away/move.radius),at);
        }

        // Role.bodyTime: the dead lie for three seconds. What flew comes down, the others tip over. Their own clips are not in
        // the archive.
        private const float BodyTime=3;
        private readonly List<Intruder> fallen=new();
        private void Fell(Intruder enemy)
        {
            if(locked==enemy)locked=null;
            enemies.Remove(enemy);
            foreach(var volume in enemy.Volumes)if(volume)volume.enabled=false;
            if(enemy.Burning)
            {
                Splash(enemy.Center,1);
                Object.Destroy(enemy.Root.gameObject);
                return;
            }
            fallen.Add(enemy);
        }
        private void AdvanceFallen(float dt)
        {
            for(int i=fallen.Count-1;i>=0;i--)
            {
                var body=fallen[i];
                body.Dead+=dt;
                if(body.Dead>=BodyTime)
                {
                    Object.Destroy(body.Root.gameObject);
                    fallen.RemoveAt(i);
                    continue;
                }
                var at=body.Root.position;
                float floor=Mathf.Min(at.y,Arena.Floor(at).y);
                body.Drop+=9.8f*dt;
                at.y=Mathf.Max(floor,at.y-(body.Flying?body.Drop:2)*dt);
                body.Root.position=at;
                // The wings go limp, a runner falls forward, a crawler rolls on its back.
                if(body.Flying)body.Rig.Run(body.Age+=dt*Mathf.Clamp01(1-2*body.Dead));
                float lean=Mathf.SmoothStep(0,1,body.Dead/(body.Flying?.7f:.4f));
                var pose=body.Rig.Root;
                pose.localRotation=body.Flying?Quaternion.Euler(18*lean,0,24*lean*body.Side):body.Crawling?Quaternion.Euler(0,0,165*lean*body.Side):Quaternion.Euler(84*lean,0,0);
                if(body.Crawling)pose.localPosition=Vector3.up*(.55f*lean);
                else if(!body.Flying)pose.localPosition=Vector3.up*(.2f*lean);
            }
        }
        // With the end of the dragon its fireballs go out.
        private void Extinguish()
        {
            reinforcements.Clear();
            for(int i=enemies.Count-1;i>=0;i--)Fell(enemies[i]);
        }
    }
}
