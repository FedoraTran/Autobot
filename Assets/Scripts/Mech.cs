using UnityEngine;

namespace MechFront
{
    public sealed partial class Mech : MonoBehaviour
    {
        internal Team Team { get; private set; }
        internal Chassis Profile { get; private set; }
        internal bool Pilot { get; private set; }
        internal bool Alive => Hp > 0;
        internal float Hp { get; private set; }
        internal float Armor { get; private set; }
        // Share of the gun's heat limit, from 0 to 1.
        internal float Heat { get; private set; }
        internal float Energy { get; private set; }
        internal float RocketDelay { get; private set; }
        internal float BladeDelay { get; private set; }
        internal bool Overheated { get; private set; }
        internal bool Guarding { get; private set; }
        internal bool Boosting { get; private set; }
        internal float Stride { get; private set; }
        internal float Gait { get; private set; }
        private int stage;
        // PC units per source metre. Every speed, range and radius in the tables is in source metres.
        internal float Unit {get;private set;}=.43f;
        // Height, radius and cameraHigh of the Mech table. Only the heavy frames look out from five metres.
        internal const float Height=5.5f,Girth=1.5f;
        private float Lookout=>Profile.Tier==Weight.Heavy?5:4.6f;
        internal float Half=>Height*.5f*Unit;
        internal Vector3 Eye=>transform.position+Vector3.up*(Lookout*Unit+Bob);
        internal Vector3 Center=>transform.position+Vector3.up*Half;
        // Where the bots aim.
        internal Vector3 Chest=>transform.position+Vector3.up*(3.2f*Unit);
        internal Vector3 Ground { get; private set; }
        internal float RespawnDelay;
        // The score sheet: ten points per kill, five per assist, and for kills without a loss in between the combo points of the
        // reward table.
        internal string Nick="",Portrait;
        internal int Rank;
        internal int Kills,Deaths,Assists,Streak;
        internal float Objective;
        private int combo;
        internal int Score=>10*Kills+5*Assists+combo+Mathf.FloorToInt(Objective);
        // The strength every enemy has taken since the last start.
        internal readonly System.Collections.Generic.Dictionary<Mech,float> Attackers=new();
        internal string Face=>Kit.Face(Profile.Spec.portrait,SecondGeneration);
        // The order of the result page.
        internal static int ByMerit(Mech a,Mech b)=>a.Score!=b.Score?b.Score.CompareTo(a.Score):a.Kills!=b.Kills?b.Kills.CompareTo(a.Kills):a.Deaths.CompareTo(b.Deaths);
        // A second of work on a point is worth a point, counted from the first moment: nine for a free point and seventeen for one
        // the rivals held, as on the recorded sheets.
        private float toil;
        internal void Toil(float dt)
        {
            if(dt<=0){toil=0;return;}
            if((toil-=dt)>0)return;
            toil++;
            Objective++;
        }
        internal void Scored()
        {
            Kills++;
            Streak++;
            combo+=Arsenal.Combo(Streak);
        }
        internal bool Floating {get; private set;}
        internal MatchSpec Rule;
        internal int Jets {get;private set;}
        internal int Launches {get;private set;}
        internal bool SecondGeneration {get;private set;}
        // The ring starts over for every charge. It stays empty while no charge is left.
        internal float JetCharge=>Jets==Profile.Spec.jetCount?1:Jets==0?0:1-Mathf.Clamp01(JetCooldown);
        private float protection,jetTimer,jetRecovery,jetWait,guardAge;
        internal float SwitchLeft {get;private set;}
        internal float BladeLeft {get;private set;}
        // Weapon handling, read frame by frame from four recorded salvos and three sword attacks. The sword starts
        // .42 s after the gun is gone, and the gun comes back .3 s after the swing. A returning gun fires after
        // its table draw time.
        internal const float PodRise=.6f,PodLower=.367f,BladeOut=.42f,BladeBack=.3f;
        private float salvoLength,holster,draw;
        // Seconds since the launcher took over, or -1.
        internal float SalvoAge=>salvoLength>0 && SwitchLeft>0?salvoLength-SwitchLeft:-1;
        // The first rocket leaves as soon as the launcher is up. It goes down one interval after the last.
        internal float SalvoEnd=>PodRise+Profile.Spec.rocketNum*Profile.Spec.rocketFreq;
        // Seconds since the blade started to move. Negative while the pilot still draws it.
        internal float SwingAge=>BladeLeft>0?Profile.Spec.bladeTime-BladeLeft:-1;
        internal bool GunAway=>BladeEquipped || holster>0 || SalvoAge>=0;
        internal void Salvo()
        {
            salvoLength=SwitchLeft=SalvoEnd+PodLower+Profile.Spec.drawSpeed;
            model.SetSkillWindow(SwitchLeft);
        }
        internal bool UsingBlade=>BladeLeft>0;
        internal bool BladeEquipped=>Cloaked || UsingBlade;
        internal float BladeInterval=>Cloaked?Profile.Spec.bladeTime:Profile.Spec.bladeGap;
        private bool strikePending;
        internal bool ConsumeStrike()
        {
            if(!Alive || !strikePending || Profile.Spec.bladeTime-BladeLeft<Profile.Spec.bladeReady)return false;
            strikePending=false;
            return true;
        }
        // The shield arm leaves the gun free. Only launchers and placed devices replace the primary.
        internal bool UsingSkill=>!UsingBlade && SwitchLeft>0;
        internal float BladePhase=>1-Mathf.Clamp01(BladeLeft/Mathf.Max(.1f,Profile.Spec.bladeTime));
        internal Vector3 LaunchPoint=>model.LaunchPoint;
        internal float JetCooldown=>Jets<Profile.Spec.jetCount && Profile.Spec.jetDelay>0?jetRecovery/Profile.Spec.jetDelay:0;
        private bool skillOn;
        internal bool SkillActive=>skillOn;
        internal bool Cloaked=>skillOn && Profile.Spec.skillType==4;
        internal bool DropsCrystal=>skillOn && Profile.Spec.CTF_Drop!=0;
        internal bool Protected=>protection>0;
        internal void Protect()=>protection=Rule?.rebornInvincibleTime??0;
        internal float SkillDelay=>skillOn?0:Mathf.Max(RocketDelay,
            (Profile.Spec.activeEn-Energy*Profile.Spec.maxEn)/(Profile.Spec.enRecover*Profile.Spec.Ability.regen));
        internal bool IsLight => Profile.Tier==Weight.Light;
        internal float HitAge=>damageAge;
        // The client turns gauges, cockpit and smoke red below a quarter of the health.
        internal bool Failing=>Alive && Hp<MaxHp*.25f;
        // Energy per second that a damaged turret draws from its owner. It replaces the regeneration of that frame.
        internal float Supply;

        // Recorded pickups raise both gauges by a tenth of their maximum. Letting go keeps the filled share.
        // The jets stay shut down for as long as the crystal is carried.
        internal const float CrystalGuard=.1f;
        internal bool Laden {get;private set;}
        internal float MaxHp=>Profile.Hp*(Laden?1+CrystalGuard:1);
        internal float MaxArmor=>Profile.Armor*(Laden?1+CrystalGuard:1);
        internal void Carry(bool crystal)
        {
            if(Laden==crystal)return;
            Laden=crystal;
            if(crystal)
            {
                Hp+=Profile.Hp*CrystalGuard;
                Armor+=Profile.Armor*CrystalGuard;
                return;
            }
            Hp/=1+CrystalGuard;
            Armor/=1+CrystalGuard;
        }

        // A module stops working at zero durability and returns only after a complete self-repair.
        private readonly float[] modules=new float[4],capacity=new float[4];
        private readonly bool[] broken=new bool[4];
        internal bool Broken(Module part)=>broken[(int)part];
        internal float Durability(Module part)=>capacity[(int)part]>0?modules[(int)part]/capacity[(int)part]:1;
        private void ResetModules()
        {
            var spec=Profile.Spec;
            capacity[0]=spec.weaponProtect;
            capacity[1]=spec.legProtect;
            capacity[2]=spec.skillProtect;
            capacity[3]=spec.cabinProtect;
            for(int i=0;i<modules.Length;i++){modules[i]=capacity[i];broken[i]=false;}
        }
        private void Strain(Module part,float damage)
        {
            int i=(int)part;
            if(damage<=0 || capacity[i]<=0)return;
            modules[i]=Mathf.Max(0,modules[i]-damage);
            if(modules[i]>0 || broken[i])return;
            broken[i]=true;
            if(part==Module.Skill && skillOn)SetAbility(false);
            if(Pilot || UsingBlade)return;
            if(part==Module.Weapon)model.Action("Damage_Arm");
            if(part==Module.Legs)model.Action("Damage_Leg");
        }
        private void RepairModules(float dt)
        {
            for(int i=0;i<modules.Length;i++)
            {
                if(modules[i]>=capacity[i])continue;
                modules[i]=Mathf.Min(capacity[i],modules[i]+Profile.Spec.repairSpeed*dt);
                if(modules[i]>=capacity[i])broken[i]=false;
            }
        }

        private void SetAbility(bool enabled)
        {
            if(Profile.Spec.skillType==4 && skillOn!=enabled)
            {
                // The stealth stance owns its own recovery and cannot queue an attack after expiry.
                BladeDelay=BladeLeft=0;
                strikePending=false;
                // Warrior.MechFadeEnd takes the gun in hand again.
                if(!enabled)draw=Profile.Spec.drawSpeed;
            }
            skillOn=enabled;
            guardAge=0;
            bool flying=enabled && Profile.Spec.skillType==1;
            // The booster starts from a standstill. It lets go into a free fall.
            if(flying && !Floating)HaltMotion();
            if(!flying && Floating)gravity=0;
            Floating=flying;
            Guarding=enabled && Profile.Spec.skillType==3;
            model.Root.gameObject.SetActive(!Cloaked);
        }
        // The suits that the mission lends carry no sword, and the button for it is missing in every recording of them.
        internal bool HasBlade=>Profile.Spec.unlockMelee!=0;
        internal bool Special()
        {
            // The mission runs the rockets of its own suits itself.
            // A cloaked mech holds the sword all the time. Only a stroke in progress locks the button (AMelee.Locked).
            if(!Alive || UsingBlade || SwitchLeft>0 || Broken(Module.Skill) || Profile.OnLoan && Profile.Spec.skillType==2)return false;
            // MechaSettings.OnSkill: flight, shield and camouflage end at the second press and keep the energy that is left.
            if(skillOn){SetAbility(false);model.Hold(false,false,0);RocketDelay=Pilot?0:.4f;return true;}
            var spec=Profile.Spec;
            // A running jet keeps the booster from starting.
            if(SkillDelay>.001f || spec.skillType==1 && Boosting)return false;
            Energy=Mathf.Clamp01(Energy-spec.activeEn/spec.maxEn);
            if(spec.lossEnPerSec>0)SetAbility(true);
            if(spec.skillType==2)Salvo();
            else if(spec.skillType is 6 or 7 or 8)SwitchLeft=Mathf.Clamp(spec.drawSpeed+.3f,.45f,.86f);
            model.SetSkillWindow(SwitchLeft);
            model.Action("Skill");
            model.Hold(UsingSkill || Guarding,BladeEquipped,0,Guarding);
            RocketDelay=spec.rocketNum>0?SalvoEnd+spec.rocketReload:.55f;
            return true;
        }
        internal void StopSkill()
        {
            if(!skillOn)return;
            SetAbility(false);
            model.Hold(false,false,0);
        }
        internal bool HasVolumes=>model?.Volumes?.Length>0;

        // Recorded rounds still land for about half a second after the shield is raised.
        internal bool ShieldUp=>Guarding && guardAge>=Profile.Spec.Ability.raise*.5f;
        // The barrier is a flat panel ahead of the cockpit. A round that passes beside it reaches the mech.
        internal bool Blocks(Vector3 from,Vector3 to)
        {
            if(!ShieldUp)return false;
            const float front=3,middle=2.9f;
            var panel=Profile.Spec.Ability;
            Vector3 a=transform.InverseTransformPoint(from)/Unit,b=transform.InverseTransformPoint(to)/Unit;
            if(a.z<=front)return false;
            Vector3 cross=Vector3.Lerp(a,b,a.z-b.z<.001f?1:(a.z-front)/(a.z-b.z));
            return Mathf.Abs(cross.x)<=panel.width*.5f && Mathf.Abs(cross.y-middle)<=panel.height*.5f;
        }
        // Closest point of the walking capsule, used for blast distance.
        internal Vector3 Surface(Vector3 point)=>body.enabled?body.ClosestPoint(point):Center;
        // The section of the body nearest to an explosion.
        internal HitPart Facing(Vector3 point)
        {
            Vector3 local=transform.InverseTransformPoint(point)/Unit;
            return local.y<2.6f?HitPart.Leg:local.y>4.6f?HitPart.Head:Mathf.Abs(local.x)>1.3f?HitPart.Arm:HitPart.Chest;
        }

        private SkillMovement abilityMotion;
        internal float BladePower=>Profile.Spec.bladeDamage*(Cloaked?1+(abilityMotion?.meleebuff??0)*.01f:1);
        private CharacterController body;
        private MechModel model;
        private Vector3 velocity;
        private float gravity, shotCooldown, coolingDelay, damageAge, fallAge;
        // True at the moment the wreck blows up.
        internal bool AdvanceFall(float dt)
        {
            if(Alive)return false;
            const float blast=.7f;
            bool due=fallAge<blast && fallAge+dt>=blast;
            Wreck.SampleFall(fallAge+=dt,stage==5);
            return due;
        }
        internal bool Falling=>!Alive && fallAge>0;
        internal Transform Remains=>Wreck.Root;
        // A pilot on the loan mech of the mission sees the wreck of the mech from the own garage, a slip of the client
        // that recordings show as well.
        private MechModel husk;
        private MechModel Wreck=>husk??model;
        internal void Bequeath(FieldArt art,int chassis,HangarProfile data)
        {
            husk=new MechModel(art,transform,Team,chassis,true,equipped:Chassis.Standard[chassis].Configure(data,chassis).Spec);
            data.Finish(husk,chassis);
            husk.Root.localScale=Vector3.one*(Unit/.6f);
            husk.Stow(transform);
        }

        internal static Mech Create(Transform parent, FieldArt art, Team team, int slot, int chassis, bool pilot, Vector3 at, HangarProfile data,int stage)
        {
            Transform node = FieldArt.Node(parent, pilot ? "Piloted mech" : team + " " + slot, at);
            var mech = node.gameObject.AddComponent<Mech>();
            mech.Team = team;
            mech.Pilot = pilot;
            mech.Profile = pilot ? Chassis.Standard[chassis].Configure(data,chassis) : Chassis.Standard[chassis];
            mech.body = node.gameObject.AddComponent<CharacterController>();
            mech.stage=stage;
            mech.Unit=Arena.BodyScale(stage);
            mech.model = new MechModel(art, node, team, chassis, pilot, equipped:mech.Profile.Spec);
            mech.FitChassis();
            if(pilot) data.Finish(mech.model,chassis);
            mech.Ground = at;
            mech.Respawn(true);
            return mech;
        }

        private void FitChassis()
        {
            abilityMotion=UpgradeGear.Movement(Profile.Spec.unlockSkill);
            Arena.ConfigureController(body,stage);
            model.Root.localScale=Vector3.one*(Unit/.6f);
        }

        internal void EquipRaidSuit()
        {
            Profile=Chassis.Raid;
            Respawn(true);
        }

        internal void Refit(FieldArt art,int index,HangarProfile data)
        {
            Dress(art,Chassis.Standard[index].Configure(data,index),index);
            data.Finish(model,index);
        }
        // A suit bought in the mission replaces the one the pilot sits in, on the spot and with a whole hull.
        internal void Board(FieldArt art,Chassis suit)
        {
            Dress(art,suit,suit.Body);
            Ground=transform.position;
            Respawn();
        }
        private void Dress(FieldArt art,Chassis suit,int index)
        {
            model.Root.gameObject.SetActive(false);
            Destroy(model.Root.gameObject);
            Profile=suit;
            model=new MechModel(art,transform,Team,index,true,equipped:Profile.Spec);
            FitChassis();
        }

        // The mission sends its pilot back to any spot of the landing area.
        internal void Land(Vector3 at)
        {
            Ground=at;
            Respawn();
        }
        // Round and match openings are fully charged. A respawn or a repick starts at 30 percent.
        internal void Respawn(bool fresh=false)
        {
            body.enabled = false;
            transform.position = Ground;
            transform.rotation = Quaternion.Euler(0f, Team == Team.Blue ? 0f : 180f, 0f);
            gameObject.SetActive(true);
            body.enabled = true;
            Laden = false;
            Attackers.Clear();
            Hp = Profile.Hp;
            Armor = Profile.Armor;
            Heat = 0f;
            Energy = fresh?1:MechRules.RespawnEnergy;
            RespawnDelay = 0f;
            RocketDelay = 0f;
            BladeDelay = 0f;
            shotCooldown = coolingDelay = Stride = Gait = 0f;
            damageAge=60;
            SwitchLeft=BladeLeft=salvoLength=holster=0;
            draw=Profile.Spec.drawSpeed;
            strikePending=false;
            model.ResetPose(transform);
            husk?.Stow(transform);
            model.Hold(false,false,0);
            Overheated = Guarding = Boosting = false;
            SetAbility(false);
            ResetModules();
            jetRecovery=jetWait=0;
            ResetMotion();
            ResetSight();
            Jets=Profile.Spec.jetCount;
            // Raid Hellfire has two charges at G.I. Never infer the suit generation from its charge count.
            SecondGeneration=false;
            foreach(var plan in Archive49.Data.plans)
                if(plan.id==Profile.Spec.id){SecondGeneration=plan.generation==2;break;}
            Protect();
            model.Animate(0, 0, 0, false);
        }

        internal void Drive(Vector3 desired, float yaw, float pitch, bool boost, bool guard, float dt)
        {
            var spec=Profile.Spec;
            damageAge+=dt;
            guardAge+=dt;
            draw=Mathf.Max(0,draw-dt);
            if(holster>0 && (holster-=dt)<=0)draw=spec.drawSpeed;
            if(SwitchLeft>0 && (SwitchLeft=Mathf.Max(0,SwitchLeft-dt))<=0 && salvoLength>0)
            {
                salvoLength=0;
                draw=spec.drawSpeed;
            }
            if(BladeLeft>0)
            {
                bool drawn=SwingAge>=0;
                BladeLeft=Mathf.Max(0,BladeLeft-dt);
                if(!drawn && SwingAge>=0)model.Action("MeleeAttack");
                if(BladeLeft<=0 && !Cloaked)holster=BladeBack;
            }
            boot=Mathf.Max(0,boot-dt);
            protection=Mathf.Max(0,protection-dt);
            shotCooldown=Mathf.Max(-dt,shotCooldown-dt);
            RocketDelay=Mathf.Max(0,RocketDelay-dt);
            BladeDelay=Mathf.Max(0,BladeDelay-dt);
            AdvanceHeat(dt);
            RepairModules(dt);
            if(!Pilot && spec.skillType==3 && guard!=Guarding && RocketDelay<=0)Special();
            Energy=Mathf.Clamp01(Energy+(Supply>0?-Supply:skillOn?-spec.lossEnPerSec:spec.enRecover*spec.Ability.regen)*dt/spec.maxEn);
            Supply=0;
            if(skillOn && Energy<=0)SetAbility(false);
            transform.rotation=Quaternion.Euler(0,yaw,0);
            float rate=Order(desired);
            AdvanceJets(boost,dt);
            Accelerate(rate,dt);
            Travel(dt);
            if(transform.position.y < -9f)
            {
                body.enabled=false;
                transform.position=Ground;
                body.enabled=true;
                gravity=0;
            }
            AdvanceSight(dt);
            Stride = Mathf.Clamp01(velocity.magnitude / Mathf.Max(.1f,Profile.Speed*Unit));
            Gait += Stride * (Boosting ? 12f : 9f) * dt;
            model.SetSkillWindow(SwitchLeft);
            model.Hold(UsingSkill || Guarding,BladeEquipped,BladePhase,Guarding);
            model.Animate(Gait,Stride,pitch,Guarding,transform.InverseTransformDirection(velocity)/Unit,Boosting,Floating);
            model.Wear(Broken(Module.Weapon),Broken(Module.Skill),Broken(Module.Legs),Broken(Module.Cockpit),Failing);
        }

        internal bool Primary()
        {
            if (Broken(Module.Weapon) || Overheated || UsingSkill || GunAway || draw>0 || shotCooldown > 0f)
                return false;
            shotCooldown+=Profile.ShotInterval;
            model.Action("Fire");
            Warmed();
            return true;
        }

        // A broken weapon mount stops shooting. The sword stays available.
        internal bool Blade()
        {
            if (!Alive || !HasBlade || UsingSkill || BladeDelay > 0f)
                return false;
            // A cloaked mech already holds the sword.
            BladeLeft=Profile.Spec.bladeTime+(Cloaked?0:BladeOut);
            if(Cloaked)model.Action("MeleeAttack");
            holster=0;
            BladeDelay=BladeInterval;
            strikePending=true;
            model.Hold(false,true,0);
            return true;
        }

        internal void Take(in Hit hit)
        {
            if (!Alive || Protected)
                return;
            damageAge = 0f;
            var spec=Profile.Spec;
            if(hit.Part==HitPart.Shield)
            {
                Energy=Mathf.Clamp01(Energy-MechRules.ShieldCost(hit,spec.Ability)/Mathf.Max(1,spec.maxEn));
                if(Energy<=0)SetAbility(false);
                return;
            }
            bool hadArmor=Armor>0;
            MechRules.Resolve(hit,spec,Armor,out float wear,out float damage);
            Armor=Mathf.Max(0,Armor-wear);
            if(hit.Drain>0)Energy=Mathf.Clamp01(Energy-hit.Drain/Mathf.Max(1,spec.maxEn));
            float live=hit.Live*MechRules.Data.Part(hit.Part);
            switch(hit.Part)
            {
                case HitPart.Arm:Strain(Module.Weapon,live*spec.Arms.atk+hit.Blast*spec.Arms.blast);break;
                case HitPart.Leg:Strain(Module.Legs,(live*spec.legLive+hit.Blast*spec.legBlast)*.01f);break;
                case HitPart.Head:Strain(Module.Cockpit,(live*spec.bodyLive+hit.Blast*spec.bodyBlast)*.01f);break;
                // The guide names explosions as the threat to skills. Two recorded rockets into the legs left the
                // skill working, so only the torso carries that equipment.
                default:Strain(Module.Skill,hit.Blast*spec.Ability.blast);break;
            }
            Lose(damage,hit.From,hadArmor);
        }

        // Raid actors list no piercing or blast values, and the loaner suit has no resistances.
        // Their damage empties the armour first.
        internal void Absorb(float damage,Vector3 from)
        {
            if(!Alive || Protected)return;
            damageAge=0;
            Vector3 toward=from-transform.position;
            toward.y=0;
            if(ShieldUp && Vector3.Dot(toward.normalized,transform.forward)>.1f)
            {
                Energy=Mathf.Clamp01(Energy-damage*Profile.Spec.Ability.absorb*Profile.Spec.Ability.shieldBlast*.6f/Mathf.Max(1,Profile.Spec.maxEn));
                if(Energy<=0)SetAbility(false);
                return;
            }
            bool hadArmor=Armor>0;
            float absorbed=Mathf.Min(Armor,damage);
            Armor-=absorbed;
            Lose(damage-absorbed,from,hadArmor);
        }

        private void Lose(float damage,Vector3 from,bool hadArmor)
        {
            Vector3 towardSource = from - transform.position;
            towardSource.y = 0f;
            Hp = Mathf.Max(0f, Hp - damage);
            if (!Alive)
            {
                RespawnDelay=Rule?.rebornTime??0;
                fallAge=0;
                // A blow from ahead throws the mech on its back.
                Wreck.BeginFall(transform.parent,Vector3.Dot(towardSource,transform.forward)<0);
                gameObject.SetActive(false);
            }
            else if(!Pilot && hadArmor && Armor==0 && !UsingBlade && !UsingSkill)
                model.Action(Vector3.Dot(towardSource,transform.forward)>=0?"Hit02_Front":"Hit02_Back");
        }

        internal bool Needs(SupplyType type)=>Alive && type switch
        {
            SupplyType.Health=>Hp<MaxHp-.5f,
            SupplyType.Armor=>Armor<MaxArmor-.5f,
            _=>Energy<.999f
        };
        internal void Restore(SupplyType type,float percent)
        {
            if(type==SupplyType.Health)Hp=Mathf.Min(MaxHp,Hp+MaxHp*percent*.01f);
            else if(type==SupplyType.Armor)Armor=Mathf.Min(MaxArmor,Armor+MaxArmor*percent*.01f);
            else Energy=Mathf.Min(1,Energy+percent*.01f);
        }
    }

    internal sealed class BotPilot
    {
        public readonly Mech Body;
        private readonly float flank, aimPhase;
        private float aimYaw, engageDelay, retarget;
        private Mech enemy;

        public BotPilot(Mech body, int slot)
        {
            Body = body;
            flank = (slot % 2 == 0 ? 1 : -1) * (2f + slot);
            aimPhase = slot * 1.7f + (float)body.Team * .95f;
            Reset();
        }

        public void Reset()
        {
            enemy = null;
            retarget = .1f;
            engageDelay = 1.4f;
            aimYaw = Body.Team == Team.Blue ? 0 : 180;
        }

        // Behind the gates of the countdown.
        internal void Idle(float dt)=>Body.Drive(Vector3.zero,aimYaw,0,false,false,dt);

        public void Update(FieldGame field, float dt)
        {
            if (!Body.Alive)
                return;
            retarget -= dt;
            engageDelay -= dt;
            if (retarget <= 0f || enemy == null || !enemy.Alive || enemy.Cloaked)
            {
                retarget = .43f;
                enemy = field.NearEnemy(Body);
            }

            var spec=Body.Profile.Spec;
            float unit=Body.Unit;
            // Stay inside the range where the equipped weapon still does useful damage.
            float reach=Mathf.Min(110,spec.maximumRange*.92f)*unit;
            float comfort=Mathf.Min(60,spec.effectiveRange*.85f)*unit;
            Vector3 at = Body.transform.position;
            Vector3 origin = Body.Eye;
            Vector3 aim = enemy != null ? enemy.Chest : at + field.ZoneDirection(at) * 10f;
            Vector3 delta = aim - origin;
            float distance = delta.magnitude;
            bool clear = enemy != null && distance < reach &&
                CombatTrace.Attack(origin, delta.normalized, distance + .6f, Body, out RaycastHit obstruction) &&
                obstruction.collider.GetComponentInParent<Mech>() == enemy;
            Vector3 desired = new Vector3(flank * .43f, 0, flank * .29f) - at;
            if (!clear)
            {
                // With no mech in view, an enemy turret in range is the next target.
                var nest = field.NearTurret(Body, reach);
                if (nest && CombatTrace.Attack(origin, (nest.Center - origin).normalized, reach, Body, out RaycastHit first) &&
                    first.collider.gameObject == nest.gameObject)
                {
                    delta = nest.Center - origin;
                    distance = delta.magnitude;
                    clear = true;
                }
            }
            if (clear)
            {
                Vector3 forward = Vector3.ProjectOnPlane(delta, Vector3.up).normalized;
                Vector3 shift = Vector3.Cross(Vector3.up, forward) * Mathf.Sin(field.PlayTime * 1.1f + aimPhase);
                if (distance < 14f*unit)
                    desired = -forward + shift * .7f;
                else if (distance > comfort || (field.ActiveMode == Mode.Control && !field.InZone(Body)))
                    desired = (field.ActiveMode == Mode.Control ? desired.normalized : forward) + shift * .30f;
                else
                    desired = shift;
            }
            else if (desired.sqrMagnitude < 4f && enemy != null)
                desired = Vector3.ProjectOnPlane(enemy.Center - at, Vector3.up);

            // A badly damaged mech backs away toward the nearest box and keeps firing.
            Vector3? crate=field.Carrying(Body)?null:field.SupplyFor(Body);
            if(crate.HasValue)desired=field.Route(at,crate.Value,true);
            else if (!clear || field.Carrying(Body) || (field.ActiveMode==Mode.Crystal && Mathf.Abs(flank)<4))
                desired=field.Route(at,field.Destination(Body,desired+at),field.Bases!=null);
            if(clear && Body.Cloaked)
                desired=distance>spec.bladeReach*.65f*unit?delta:Vector3.zero;
            desired.y = 0f;
            desired = Steer(desired.normalized,crate.HasValue);
            Vector3 face = clear ? delta : desired;
            if (face.sqrMagnitude > .001f)
                aimYaw = Mathf.MoveTowardsAngle(aimYaw, Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg, 170f * dt);
            // Raise the shield under fire and lower it before the last energy is gone.
            bool guarding = spec.skillType==3 && clear && (Body.Guarding?Body.Energy>.05f:Body.Energy>.4f && Body.HitAge<.8f);
            Body.Drive(desired, aimYaw, clear ? -Mathf.Asin(Mathf.Clamp(delta.normalized.y, -1f, 1f)) * Mathf.Rad2Deg : 0f,
                crate.HasValue || !clear && desired.sqrMagnitude > .3f && field.PointDistance(at) > 30f*unit, guarding, dt);
            if(!clear && !Body.Floating && !Body.Cloaked && Body.IsLight && Body.SkillDelay<=0 && !field.Carrying(Body)
                && Mathf.Sin(field.PlayTime*.73f+aimPhase)>.97f) Body.Special();
            if(Body.Cloaked)
            {
                if(clear && distance<spec.bladeReach*unit &&
                    Vector3.Dot(Body.transform.forward,delta.normalized)>.7f)Body.Blade();
                field.Swing(Body,Body.transform.forward);
                return;
            }
            if (!clear || engageDelay > 0f)
                return;

            float targetYaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(Mathf.DeltaAngle(aimYaw, targetYaw)) < 15f)
            {
                Vector3 inaccuracy = new Vector3(Mathf.Sin(field.PlayTime * 5.9f + aimPhase), .2f, Mathf.Cos(field.PlayTime * 4.4f + aimPhase));
                if(spec.skillType is 2 or 6 or 7 or 8 && Mathf.Sin(field.PlayTime*1.6f+aimPhase)>.89f && Body.Special())
                    field.Deploy(Body,origin,(delta+inaccuracy).normalized);
                else field.Shoot(Body, origin, (delta + inaccuracy * 1.05f).normalized, false);
                engageDelay = Body.Profile.ShotInterval*.92f;
            }
        }

        // An exact route already keeps clear of the walls and may pass a narrow arch, so it only avoids other mechs.
        private Vector3 Steer(Vector3 wanted,bool exact)
        {
            if (wanted.sqrMagnitude <= .001f)
                return Vector3.zero;
            Vector3 origin = Body.transform.position + Vector3.up * 1.05f;
            if (!CombatTrace.Find(origin, wanted, 1.36f, Body.transform, out var ahead) || exact && ahead.collider.gameObject.layer==10)
                return wanted;
            float angle = Mathf.Sign(flank) * 53f;
            Vector3 one = Quaternion.AngleAxis(angle, Vector3.up) * wanted;
            if (!CombatTrace.Find(origin, one, 3.1f, Body.transform, out _))
                return one;
            return Quaternion.AngleAxis(-angle, Vector3.up) * wanted;
        }
    }

    internal static class CombatTrace
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[192];

        public static bool Find(Vector3 origin, Vector3 direction, float distance, Transform owner, out RaycastHit result)=>
            Nearest(origin,direction,distance,owner,null,out result);

        internal static bool Attack(Vector3 origin,Vector3 direction,float distance,Mech shooter,out RaycastHit result)=>
            Nearest(origin,direction,distance,shooter.transform,shooter,out result);

        // The first mech or turret of either team under the crosshair. A wall hides whatever stands behind it.
        internal static Component Spot(Vector3 origin,Vector3 direction,float distance,Mech viewer)
        {
            int count=Physics.RaycastNonAlloc(origin,direction,Hits,distance,Physics.DefaultRaycastLayers & ~(1<<HitVolumes.RaidLayer),
                QueryTriggerInteraction.Collide);
            Component found=null;
            float nearest=float.PositiveInfinity;
            for(int i=0;i<count;i++)
            {
                var hit=Hits[i];
                if(hit.distance>=nearest || hit.collider.transform.IsChildOf(viewer.transform))continue;
                bool volume=hit.collider.gameObject.layer==HitVolumes.MechLayer;
                if(hit.collider.isTrigger && !volume)continue;
                Component unit=null;
                if(volume && hit.collider.TryGetComponent(out Turret turret))unit=turret.Standing?turret:null;
                else
                {
                    var mech=hit.collider.GetComponentInParent<Mech>();
                    if(mech && (!mech.Alive || mech.Cloaked || !volume && mech.HasVolumes))continue;
                    unit=mech;
                }
                if(volume && !unit)continue;
                nearest=hit.distance;
                found=unit;
            }
            return found;
        }

        private static bool Nearest(Vector3 origin,Vector3 direction,float distance,Transform owner,Mech shooter,out RaycastHit result)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, Hits, distance,
                shooter?Physics.DefaultRaycastLayers & ~(1<<HitVolumes.RaidLayer):Physics.DefaultRaycastLayers & ~HitVolumes.Mask,
                shooter?QueryTriggerInteraction.Collide:QueryTriggerInteraction.Ignore);
            result = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = Hits[i];
                if (hit.collider == null || hit.distance >= nearest || (owner != null && hit.collider.transform.IsChildOf(owner)))
                    continue;
                bool volume=hit.collider.gameObject.layer==HitVolumes.MechLayer;
                if(hit.collider.isTrigger && !volume)continue;
                if(shooter!=null && hit.collider.GetComponentInParent<Mech>() is Mech body)
                {
                    if(!body.Alive || body.Team==shooter.Team || (!volume && body.HasVolumes))continue;
                }
                else if(volume && !(shooter!=null && hit.collider.TryGetComponent(out Turret gun) && gun.Standing && gun.Team!=shooter.Team))continue;
                nearest = hit.distance;
                result = hit;
            }
            return result.collider != null;
        }
    }
}
