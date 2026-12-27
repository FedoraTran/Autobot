using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    internal sealed partial class DragonRaid
    {
        private sealed class Orb
        {
            public Vector3 Origin, Target;
            public Transform Visual;
            public float Age, Duration;
            public System.Action Landed;
        }

        private readonly RaidSpec spec;
        private readonly int[] spawned;
        private readonly float[] nextSpawn;
        private readonly List<(float at,Summon summon)> reinforcements=new();
        private int summonedStage,spawnedCount,xp;
        // The standalone mission skips the infantry sections. In the recording they end at the ninth level, twice the damage:
        // the rockets of one salvo take 10,318 to 17,357 of the monsters around, and up to 18,625 of the dragon.
        private int raidLevel=8;
        private SuitSpec Suit=>game.Pilot.Profile.Spec;
        // True in a suit that the mission lends. Its figures are made for the mission and need no conversion.
        internal bool Classic=>game.Pilot.Profile.OnLoan;
        private bool Rockets=>Classic && Suit.skillType==2;
        private const float DropDuration = 3.9f;
        private float MaxCharge=>Suit.maxEn;
        private int remaining;
        private readonly List<Intruder> enemies = new();
        private readonly List<Orb> projectiles = new();
        private readonly FieldGame game;
        private readonly FieldArt art;
        private readonly Transform root;
        private readonly Camera eye;
        private readonly RaidSequence drop;
        private RaidSequence flyover;
        private float elapsed, transition = -1, bootAt = DropDuration, bossAt = 99999;
        private float primary, barrage, nextRocket, flash, chainDelay;
        private bool hasLanded;
        private Intruder locked;
        private bool onBoss, critical;
        public bool BossActive { get; private set; }
        public bool AutoFire { get; private set; } = true;
        public bool Cinematic { get; private set; }
        // The gun is up a second and a half after the start of the cockpit.
        private bool Waking => elapsed<bootAt+1.5f;
        // Two recorded missions to the frame: the screen fades for a second, stays black for two and a half, and the film
        // runs from its first picture until the next section of the story cuts it off. The cockpit returns within half a second.
        // Then the dragon is born: the warning stands for two seconds, and the bar appears below it.
        private const float FadeAt=11.55f,FilmAt=FadeAt+3.5f,FilmCut=8.52f,BornAt=1.05f,BarAt=1.4f;
        internal float Darkness => !hasLanded ? Mathf.Clamp01(1-elapsed/.35f) : Cinematic ? 0 :
            BossActive ? Mathf.Clamp01(1-(elapsed-bossAt)/.5f) : Mathf.Clamp01(transition-FadeAt);
        internal float Alarm => elapsed-bossAt is >BornAt and <BornAt+2 ? elapsed-bossAt-BornAt : -1;
        // Seconds since the bar of the dragon came up, or less than nought.
        internal float BarAge => BossActive ? elapsed-bossAt-BarAt : -1;
        internal bool DragonBorn => BossActive && elapsed-bossAt>=BornAt;
        public float Flash => Mathf.Clamp01(flash/.085f);
        private float classicCharge;
        public float Charge=>Rockets?classicCharge:game.Pilot.Energy*MaxCharge;
        public int Combo { get; private set; }
        // Tables ComboKill and PVERule: five percent per ten kills up to twenty. A streak lasts 20 seconds after a kill
        // on the easy level, 25 on the normal and 30 on the hard one.
        public int Bonus => Mathf.Min(20,Combo/10*5);
        private float Chain => 20+5*game.Profile.difficulty;
        internal int BestCombo { get; private set; }
        // Read off two recorded missions: a kill pays its row of the table with the bonus of the run, the last monster the
        // points of its section, and the dragon one point for every point of health.
        internal long Score => KillScore+DamageScore;
        internal long KillScore { get; private set; }
        internal long DamageScore { get; private set; }
        // Three hundred points a second for a quick end. The two recorded windows give 875 seconds with 5:09 left on the clock
        // and 797 with 3:51, which makes 566 seconds more than were left.
        internal long TimeScore { get; private set; }
        internal long Total => Score+TimeScore;
        public float Barrage => barrage;
        public float Fallen { get; private set; }
        public float TargetHealth => locked!=null ? locked.Health/locked.MaxHealth :
            onBoss ? game.Dragon.Health/game.Dragon.MaxHealth : 0;
        public string TargetName => locked!=null ? locked.Spec.name :
            onBoss ? DragonBoss.Name : "";
        public string Message => !hasLanded || Down ? "" : elapsed<DropDuration+5 ? "Now you can kill monsters with Mech. Don't miss any biochemical variant!" :
            transition is >=1.55f and <6.55f ? "All monsters have been killed... Wait, there's an unusual source of energy moving up from the depths of the magma!" :
            transition is >=7.6f and <12.6f && !BossActive ? "Yogda·Soto: \"Reptile... Die!!! \"" : "";

        public DragonRaid(FieldGame field,FieldArt art,Transform parent,Camera camera)
        {
            game=field;
            spec=Archive49.Data.raids[game.Profile.difficulty];
            spawned=new int[spec.hatches.Length];
            nextSpawn=new float[spec.hatches.Length];
            for(int i=0;i<nextSpawn.Length;i++) nextSpawn[i]=DropDuration+spec.hatches[i].delay;
            this.art=art;
            eye=camera;
            root=FieldArt.Node(parent,"Lava Base raid",Vector3.zero);
            game.Dragon.Root.gameObject.SetActive(false);
            bool lent=game.UsingRaidKit;
            if(lent)
            {
                game.Pilot.EquipRaidSuit();
                game.Pilot.Bequeath(art,game.SelectedChassis,game.Profile);
            }
            classicCharge=MaxCharge;
            drop=new RaidSequence(art,root,true,lent?null:Suit);
            BeginScene(drop);
        }

        private void BeginScene(RaidSequence sequence)
        {
            Cinematic=true;
            game.ShowCabin(false);
            sequence.SampleAt(eye,0);
        }

        // The film of the dragon leaves the pilot where he stood, with the same view and the same run of kills.
        private void EndScene(RaidSequence sequence)
        {
            sequence.Root.gameObject.SetActive(false);
            Cinematic=false;
            if(sequence==drop)game.ResetPilotView();
            else game.ShowCabin(true);
        }

        public bool Advance(float dt)
        {
            elapsed+=dt;
            kitLeft=Mathf.Max(0,kitLeft-dt);
            rage=game.Pilot.Alive?Mathf.Max(0,rage-dt):0;
            AdvanceFading(dt);
            AdvanceFallen(dt);
            bool skip=Input.GetKeyDown(KeyCode.Space);
            if (!hasLanded)
            {
                if(!skip && elapsed<DropDuration)
                {
                    drop.SampleAt(eye,elapsed);
                    return true;
                }
                hasLanded=true;
                elapsed=DropDuration;
                EndScene(drop);
                game.WakeCockpit();
                game.Call("round_start");
            }
            if(!game.Pilot.Alive)
            {
                if(downFor<0)
                {
                    downFor=0;
                    // ClientManager.HumanKillAudio
                    if(gifts==0){falls++;game.Shout("guide_26");}
                }
                downFor+=dt;
                if(gifts>0)
                {
                    if(downFor>=Gift){gifts--;Return();}
                }
                else if(Input.GetKeyDown(KeyCode.R) && Pay() || Waits && downFor>=Pause)Return();
                else if(downFor>=Wipe)
                {
                    game.Fail();
                    return true;
                }
            }
            Deliver(dt);

            if(!BossActive)
            {
                if(transition<0)
                {
                    AdvanceHatches();
                    AdvanceWaves(dt);
                    if(spawnedCount==spec.Count && enemies.Count==0)
                    {
                        transition=0;
                        KillScore+=spec.endScore;
                        ClearOrbs();
                    }
                }
                else
                {
                    transition+=dt;
                    if(transition>=FilmAt)
                    {
                        if(flyover==null)
                        {
                            flyover=new RaidSequence(art,root,false,null,game.Lava);
                            BeginScene(flyover);
                            game.Film(flyover.Joint("Bip01"));
                        }
                        float shown=transition-FilmAt;
                        if(shown<FilmCut && !skip)
                        {
                            flyover.SampleAt(eye,shown);
                            return true;
                        }
                        BossActive=true;
                        bossAt=elapsed;
                        EndScene(flyover);
                        // StorySection 10704: the music of the dragon starts with the fight.
                        game.Music("bgm_dragon_boss");
                        transition=-1;
                    }
                }
            }
            // ClientManager.SignBoss: the warning and its siren come with the birth of the dragon.
            if(DragonBorn && !game.Dragon.Root.gameObject.activeSelf && !game.Dragon.Defeated)
            {
                game.Dragon.Root.gameObject.SetActive(true);
                game.Shout("boss_warning");
            }
            if(BossActive)
            {
                AdvanceReinforcements();
                AdvanceWaves(dt);
            }
            if(Classic)classicCharge=Mathf.Min(MaxCharge,classicCharge+Suit.enRecover*dt);
            flash-=dt;
            primary=Mathf.Max(-.01f,primary-dt);
            chainDelay-=dt;
            if(chainDelay<=0) Combo=0;
            if(Input.GetKeyDown(KeyCode.T))
            {
                AutoFire=!AutoFire;
                game.Tap("ui_switch");
            }
            AdvanceOrbs(dt);
            return false;
        }

        // ScPVEReliveTimes carries the free returns that are left. While there is one the client opens no window
        // (ClientManager.Response), and the pilot of a recorded mission stands again a quarter of a second after his first loss.
        // Without one the team counts as lost after fifteen seconds, because a pilot on his own is the whole team
        // (AllWaitRelive). The pause of the third row of CostRelive is shorter for the first three losses: the team mates of a
        // recorded hard mission count down from ten and stand again without paying.
        private const float Gift=.25f,Wipe=15;
        private int falls,gifts=1;
        // Seconds since the pilot went down, less than nought while he stands.
        private float downFor=-1;
        private int Pause=>DragonScript.Data.Wait(falls);
        // True while the window of a loss is open.
        internal bool Down=>downFor>=0 && gifts==0;
        internal float DownFor=>downFor;
        // Seconds until the mission is lost, and until the pilot stands again on his own if that comes first.
        public float Respawn=>Down?Wipe-downFor:0;
        internal bool Waits=>Down && Pause<Wipe;
        internal float Comeback=>Pause-downFor;
        // PvEDeathPanel.UpdateMoney: revival coins pay as long as there are enough of them, diamonds otherwise.
        internal bool PaysCoins=>game.Profile.Count(HangarProfile.RevivalCoin)>=DragonScript.Data.Coins(falls);
        internal int RevivePrice=>PaysCoins?DragonScript.Data.Coins(falls):DragonScript.Data.Price(falls);
        // True once the pilot came back from a loss.
        internal bool Returned {get;private set;}
        // Where the drop leaves the pilot looking.
        internal const float Heading=62;
        private bool Pay()
        {
            int price=RevivePrice;
            if(PaysCoins)game.Profile.Spend(HangarProfile.RevivalCoin,price);
            else if(game.Profile.gems<price){game.Post("Insufficient Diamonds.");return false;}
            else game.Profile.gems-=price;
            game.Profile.Save();
            return true;
        }
        private void Return()
        {
            downFor=-1;
            // The last section of the story before the dragon names the landing pad, the stage of its fight the outer one.
            var area=(BossActive || transition>=0?DragonScript.Data.docks:DragonScript.Data.homes)[game.Profile.difficulty];
            var spot=new[]{area.pos[0]+Random.Range(-.5f,.5f)*area.size[0],area.pos[1],area.pos[2]+Random.Range(-.5f,.5f)*area.size[2]};
            game.Pilot.Land(Arena.Floor(Arena.LavaBase(spot))+Vector3.up*.05f);
            Rearm();
            Returned=true;
            game.WakeCockpit();
            bootAt=elapsed;
            Combo=0;
        }

        private void Rearm()
        {
            barrage=nextRocket=primary=flash=0;
            remaining=burstLeft=0;
            // 150 of 500 points in every recorded return and purchase.
            classicCharge=MaxCharge*MechRules.RespawnEnergy;
        }

        // Every throw of the mission: the ball of the dragon, and at half its size that of the flying monsters.
        internal void Fireball(Vector3 start,Vector3 target,float travel,System.Action landed)=>Hurl("P_HLHuoqiu_DA01",2*Unit,start,target,travel,landed);
        private void Hurl(string look,float size,Vector3 start,Vector3 target,float travel,System.Action landed)
        {
            var node=FieldArt.Node(root,"Thrown",start);
            var flame=Effects.Make(look,node,0);
            if(flame)flame.localScale=Vector3.one*size;
            projectiles.Add(new Orb{Visual=node,Origin=start,Target=target,Duration=Mathf.Max(.05f,travel),Landed=landed});
        }

        // The warning, the pillar and the burning ground are streamed only during a mission and missing from the archive.
        // These stand in for them at the original size and for the original time.
        internal Transform Warn(Vector3 at)
        {
            return Lay("P_HLHuoZhu_Yujing",at);
        }
        internal Transform Embers(Vector3 at)
        {
            return Lay("P_HLDiHuo",at);
        }
        internal void Pillar(Vector3 at)=>fading.Add((Lay("P_HLHuoZhu",at),1.6f));
        // The archive holds the small blast. The dragon's is twice as large, like its ball.
        internal void Splash(Vector3 at,float size=2)
        {
            var fx=Lay("P_HLHuoqiuBomb_Da",at);
            fx.localScale*=size;
            fading.Add((fx,2.2f));
        }
        // The blast that takes the dragon has the ring, the core and the sparks of a ball of fire, and flames on top. In both
        // recordings the ring grows to two thirds of the wing span within .2 s.
        internal void LastBlast(Vector3 at)
        {
            var fx=Lay("P_HLHuoqiuBomb_Da",at);
            fx.localScale*=6;
            foreach(var part in fx.GetComponentsInChildren<Transform>(true))
                if(part.name=="HLHuoqiuBomb01")part.localScale*=.5f;
            fading.Add((fx,2.2f));
        }
        private const float Unit=.5f;
        private readonly List<(Transform fx,float left)> fading=new();
        private Transform Lay(string name,Vector3 at)
        {
            var fx=Effects.Make(name,root,0);
            fx.position=at;
            fx.localScale=Vector3.one*Unit;
            return fx;
        }
        private void AdvanceFading(float dt)
        {
            for(int i=fading.Count-1;i>=0;i--)
            {
                var (fx,left)=fading[i];
                if((left-=dt)>0){fading[i]=(fx,left);continue;}
                Object.Destroy(fx.gameObject);
                fading.RemoveAt(i);
            }
        }

        private void ClearOrbs()
        {
            foreach(var orb in projectiles) Object.Destroy(orb.Visual.gameObject);
            projectiles.Clear();
        }

        private void AdvanceOrbs(float dt)
        {
            for(int i=projectiles.Count-1;i>=0;i--)
            {
                var orb=projectiles[i];
                orb.Age+=dt;
                float t=Mathf.Clamp01(orb.Age/orb.Duration);
                // Thrown so that a fall of ten metres per second squared brings it down on the spot.
                orb.Visual.position=Vector3.Lerp(orb.Origin,orb.Target,t)+Vector3.up*(2.5f*orb.Age*Mathf.Max(0,orb.Duration-orb.Age));
                orb.Visual.rotation=Quaternion.LookRotation(orb.Target-orb.Origin);
                if(t<1)continue;
                projectiles.RemoveAt(i);
                Object.Destroy(orb.Visual.gameObject);
                orb.Landed();
            }
        }

        internal int Alive=>enemies.Count;
        private Vector3 contactPoint;
        private void FindTarget(Vector3 origin,Vector3 aim)
        {
            locked=null;
            onBoss=critical=false;
            bool prey=DragonBorn && !game.Dragon.Defeated;
            // The mission gives its own suit a 1,000 metre gun. Garage weapons share that reach here.
            float reach=Mathf.Max(Suit.maximumRange,Chassis.Raid.Spec.maximumRange)*game.Pilot.Unit;
            if(Physics.Raycast(origin,aim,out var wall,reach,1<<10,QueryTriggerInteraction.Ignore))reach=wall.distance;
            contactPoint=origin+aim*Mathf.Min(reach,72f);
            if(Physics.Raycast(origin,aim,out var hit,reach,1<<HitVolumes.RaidLayer,QueryTriggerInteraction.Collide))
            {
                if(prey && game.Dragon.Owns(hit.collider))
                {
                    contactPoint=hit.point;
                    onBoss=true;
                    var center=game.Dragon.Root.position+Vector3.up*2;
                    critical=Vector3.Cross(center-origin,aim).sqrMagnitude<4.9f;
                    return;
                }
                foreach(var candidate in enemies)
                    if(hit.transform.IsChildOf(candidate.Root))
                    {
                        contactPoint=hit.point;
                        locked=candidate;
                        return;
                    }
            }
            // The assist of the mission also takes near misses.
            float nearest=reach;
            foreach(var unit in enemies)
            {
                if(!AutoFire && unit.Volumes.Length!=0)continue;
                var offset=unit.Center-origin;
                float ahead=Vector3.Dot(offset,aim);
                if(ahead<=0 || ahead>nearest)continue;
                var miss=offset-aim*ahead;
                float radius=unit.Width+ahead*.015f;
                if(miss.sqrMagnitude>radius*radius)continue;
                nearest=ahead;
                contactPoint=unit.Center;
                locked=unit;
            }
            if(prey && locked==null)
            {
                Vector3 delta=game.Dragon.Root.position-origin;
                float d=Vector3.Dot(delta,aim);
                var local=game.Dragon.Root.InverseTransformVector(aim*d-delta);
                onBoss=(AutoFire || game.Dragon.Volumes.Length==0) && d>0 && d<reach && (Mathf.Abs(local.x)<4.2f && Mathf.Abs(local.y)<5.9f ||
                    Mathf.Abs(local.x)<13.1f && Mathf.Abs(local.y-2)<2.8f);
                if(onBoss)contactPoint=origin+aim*d;
                critical=onBoss && (aim*d-delta-Vector3.up*2).sqrMagnitude<4.9f;
            }
        }

        private void StartBarrage()
        {
            if(barrage>0 || Suit.skillType!=2)return;
            if(Classic)
            {
                if(Charge<MaxCharge)return;
                classicCharge=0;
                game.Pilot.Salvo();
            }
            else if(!game.Pilot.Special())return;
            burstLeft=0;
            remaining=Suit.rocketNum;
            barrage=game.Pilot.SwitchLeft;
            nextRocket=Mech.PodRise+Suit.rocketFreq;
        }

        public void Controls(float dt,Vector3 from,Vector3 direction)
        {
            if(Waking)return;
            FindTarget(from,direction);
            bool hasTarget=locked!=null || onBoss;
            if(Input.GetKeyDown(KeyCode.Q)||Input.GetMouseButtonDown(1))UseSkill(from,direction);
            var pilot=game.Pilot;
            bool trigger=Input.GetMouseButton(0) || AutoFire && hasTarget;
            if(barrage<=0 && (Input.GetKeyDown(KeyCode.F) || pilot.Cloaked &&
                (Input.GetKey(KeyCode.F) || Input.GetMouseButton(0) || AutoFire && locked!=null &&
                 Vector3.Distance(pilot.Center,locked.Center)<Suit.bladeReach*pilot.Unit)))game.BeginBlade();
            if(barrage>0)
            {
                barrage=Mathf.Max(0,barrage-dt);
                nextRocket-=dt;
                if(remaining>0 && nextRocket<=0)
                {
                    remaining--;
                    nextRocket+=Suit.rocketFreq;
                    Fire(from,direction,true);
                }
            }
            else if(!Classic)AdvancePrimary(dt,from,direction,trigger);
            else if(pilot.GunAway)burstLeft=0;
            else if(burstLeft>0)
            {
                burstDelay-=dt;
                if(burstDelay<=0)
                {
                    Fire(from,direction,false);
                    burstDelay+=Suit.shootInterval;
                    burstLeft--;
                }
            }
            else if(trigger && primary<=0)
            {
                primary+=Suit.shootSpeed;
                Fire(from,direction,false);
                burstLeft=Mathf.Max(0,Suit.firePerShoot-1);
                burstDelay=Suit.shootInterval;
            }
            if(game.Pilot.ConsumeStrike())
            {
                bool hit=false;
                var center=game.Pilot.Center;
                float sweep=Suit.bladeReach*game.Pilot.Unit+.8f;
                for(int i=enemies.Count-1;i>=0;i--)
                {
                    var unit=enemies[i];
                    var delta=unit.Center-center;
                    if(delta.sqrMagnitude>sweep*sweep || Vector3.Dot(delta,direction)<0)continue;
                    if(Physics.Linecast(center,unit.Center,1<<10,QueryTriggerInteraction.Ignore))continue;
                    int damage=Mathf.RoundToInt(17500*game.Pilot.BladePower/Chassis.Raid.Spec.bladeDamage);
                    game.RaidImpact(damage,false,unit.Center);
                    Strike(unit,damage);
                    hit=true;
                }
                if(DragonBorn && onBoss && Vector3.Distance(center,game.Dragon.Root.position)<sweep+4.2f)
                {
                    HitDragon(17500,false,game.Dragon.Root.position);
                    hit=true;
                }
                game.BladeContact(hit,direction);
            }
        }

        private void Fire(Vector3 from,Vector3 aim,bool rocket)
        {
            flash=.083f;
            Vector3 target=contactPoint;
            float power=Classic?(rocket?Suit.skillPower:Suit.basicDamage):
                rocket?Suit.skillPower*SkillScale:PrimaryPower();
            if(Raging && !rocket)power*=RagePower;
            // A rocket knows no weak spot. Those of the recorded salvo do 17,953 to 18,625 of their 20,000 to the dragon, whose
            // middle is that far from its skin.
            bool weakSpot=critical && !rocket;
            int damage=Mathf.RoundToInt(power*LevelMultiplier*(weakSpot?Archive49.Data.weakPoint:rocket && onBoss?.92f:1));
            // Damage of a blast falls evenly from the point of impact to the edge, as everywhere else in the game.
            float radius=(rocket?Suit.skillRadius:Suit.blastRange)*game.Pilot.Unit;
            float edge=rocket?Suit.skillMin/Mathf.Max(1,Suit.skillPower):Suit.maxDamage>0?Suit.minDamage/Suit.maxDamage:1;
            var enemy=locked;
            bool bossTarget=onBoss;
            game.RaidTrace(rocket,target,()=>
            {
                if(bossTarget && !game.Dragon.Defeated && (target-game.Dragon.Root.position).sqrMagnitude<17*17)
                {
                    HitDragon(damage,weakSpot,target);
                }
                else if(enemy!=null && enemies.Contains(enemy) && (enemy.Center-target).sqrMagnitude<Mathf.Pow(enemy.Width+radius+1.7f,2))
                {
                    game.RaidImpact(damage,false,target);
                    Strike(enemy,damage);
                }
                if(radius<=0)return;
                // The rockets of the recordings burst about twelve metres wide.
                game.Burst(target,rocket?4.4f:radius,rocket?6.2f:4.3f);
                for(int i=enemies.Count-1;i>=0;i--)
                {
                    var unit=enemies[i];
                    float away=Vector3.Distance(unit.Center,target);
                    if(unit!=enemy && away<radius)Strike(unit,damage*Mathf.Lerp(1,edge,away/radius));
                }
            });
        }

        private void Strike(Intruder enemy,float damage)
        {
            enemy.Health-=damage;
            if(enemy.Health>0)return;
            xp+=enemy.Spec.killExp;
            var levels=Archive49.Data.pveLevels;
            int previous=raidLevel;
            while(raidLevel+1<levels.Length && xp>=levels[raidLevel+1].exp) xp-=levels[++raidLevel].exp;
            if(previous!=raidLevel)game.Sound("besuper");
            // Giants and replicants have a voice of their own at the end.
            if(enemy.Spec.actorid==5203)game.Sound("tankman_die");
            else if(enemy.Spec.actorid==5205)game.Sound("man_dead03");
            game.RaidKill();
            Tally();
            KillScore+=enemy.Spec.killContent*(100+Bonus)/100;
            Fell(enemy);
        }

        // Seconds after the end of the dragon, measured on both fights of youtube uIOk3ghnHEM. The notice board waits .15 s
        // before it shows a kill (MyKillNoticeBoard.DelayNotice).
        private const float BadgeAt=.2f,VictoryAt=2.8f;
        internal const float OverAt=5.95f;
        public void Finale(float dt)
        {
            float before=Fallen;
            Fallen+=dt;
            game.SetShop(false);
            if(before<BadgeAt && Fallen>=BadgeAt)game.Trophy();
            if(before<VictoryAt && Fallen>=VictoryAt)game.Salute();
            AdvanceFallen(dt);
        }
    }
}
