using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MechFront
{
    public sealed partial class FieldGame : MonoBehaviour
    {
        private enum ScreenState { Hangar, Match, Pause, Results }
        internal IReadOnlyList<Mech> Units=>units;
        internal Camera View=>eye;
        internal MatchSpec Rule=>Archive49.Resolve(ActiveMode,Profile.map,Profile.difficulty);
        internal float ReadyTime {get;private set;}
        internal int BlueKills {get;private set;}
        internal int AmberKills {get;private set;}
        internal void NextStage()
        {
            int current=Stage;
            for(int i=1;i<=5;i++)
            {
                int candidate=(current+i)%5;
                if(Archive49.Resolve(ActiveMode,candidate,0).Stage!=candidate)continue;
                Profile.map=candidate;
                Profile.Save();
                return;
            }
        }

        private readonly List<Mech> units = new List<Mech>(10);
        private readonly List<BotPilot> bots = new List<BotPilot>(9);
        private FieldArt art;
        private FieldHud hud;
        private FieldAudio sounds;
        private Camera eye;
        private Transform cockpit;
        private PilotView view;
        private readonly CabinMotion cabinMotion=new();
        private Arena arena;
        private FieldEffects effects;
        private MechModel showroom;
        internal HangarProfile Profile { get; private set; }
        internal BaseObjective Bases { get; private set; }
        private SupplyField supplies;
        internal Vector3? SupplyFor(Mech mech)=>supplies?.Nearest(mech);
        internal SupplyField Supplies=>supplies;
        internal void Supplied(Mech mech,SupplyType type)
        {
            if(mech!=Pilot)return;
            view.Restore(type);
            // The archive has a clip for every kind of box. The client and its recordings only have this one.
            Sound("pick_item");
        }
        internal void Mended()=>view.Restore(SupplyType.Health);
        private int reserve=-1;
        internal float IncomingAngle {get;private set;}
        internal bool Picking {get;private set;}
        internal int Picked=>reserve<0?SelectedChassis:reserve;
        private readonly List<int> battleSlots=new(HangarProfile.SlotCount);
        internal IReadOnlyList<int> BattleSlots=>battleSlots;
        internal int Stage=>Rule.Stage;
        internal RenderTexture Preview {get; private set;}
        internal float PreviewYaw;
        internal Vector3 Route(Vector3 from,Vector3 to,bool exact=false)=>arena.Path(from,to,exact);
        internal bool Carrying(Mech mech)=>Bases!=null&&Bases.Carrying(mech);
        internal Vector3 Destination(Mech mech,Vector3 fallback)=>Bases==null?arena.Point+fallback:Bases.Target(mech);
        internal string StageName=>Arena.Names[Stage];
        private ScreenState state;
        // Solved from two recorded frames with 13 and 26 landmarks each: 46.0 +- .6 degrees in the Powerstation and
        // 45.2 +- .2 in Griffin Mansion. Raising the shield does not change it.
        private const float Angle=45;
        private float pitch, yaw, hitFlash, roundDelay;
        private readonly Kick kick=new();
        private const float RoundBreak=3.2f;
        private bool coreHit;
        private string notice = "";
        private float noticeLeft;

        internal Mode ActiveMode { get; private set; } = Mode.Control;
        internal void WakeCockpit()
        {
            ResetPilotView();
            Boot();
        }
        // Another suit on the same spot: the view stays, the cockpit starts anew.
        internal void Reboard()
        {
            hud.Rebind();
            Seat(yaw,pitch);
            Boot();
        }
        // The window of the shop in the mission. The fight goes on behind it, the pilot stands still.
        internal bool Shopping {get;private set;}
        internal void SetShop(bool open)
        {
            if(Shopping==open)return;
            Shopping=open;
            LockInput(!open);
            if(open)hud.ShowStore();
            else hud.HideStore();
        }
        // ACabin plays the sound of the start whenever a mech gets its pilot.
        private void Boot()
        {
            view.Boot();
            Sound("mech_wake");
        }
        // The end of the mission. The banner stays until the result page.
        internal void Salute()
        {
            hud.Banner("GameWin",MatchBanner);
            Sound("game_win");
        }
        internal void Trophy()
        {
            hud.KillBoss();
            Sound("killboss");
        }
        internal int SelectedChassis => Profile.selected;
        internal int DeployedChassis => UsingRaidKit?Chassis.RaidIndex:SelectedChassis;
        // The mission lends every pilot the same Hellfire. Going in with an own mech is an extra of this version.
        private bool ownSuit;
        internal bool UsingRaidKit=>ActiveMode==Mode.Dragon && !ownSuit;
        internal void ToggleRaidKit()
        {
            if(ActiveMode==Mode.Dragon)ownSuit=!ownSuit;
        }

        internal void ChooseRaidChassis(int index)
        {
            if(index<0 || index>=Chassis.Standard.Length || Profile.Wrecked(index))return;
            // A solo deployment must not reorder or evict a member of the PvP lineup.
            ownSuit=true;
            Profile.selected=index;
            Profile.Save();
            SetShowroomModel();
        }
        // A won or lost round shows its banner first, then the match shows the final one, as in the recorded matches.
        internal const float RoundBanner=3,MatchBanner=3.5f;
        // The points besides the kills were worked out from the sheets of thirty recorded duels and of five recorded matches of ten
        // pilots (youtube Zp4gmePZYag, WjhQOoGO9bA, td0i24S5TK0, znFRRv6s2QA, A23S2VoOLRY): thirty to the whole team for a round won
        // of the capture or of the hunt; ten to the whole team for a delivered crystal and twenty more to its carrier; fifteen for
        // a crystal that is brought home; fifty for three crystals, thirty-five for the lead when the time is over. What counts as
        // an assist nobody shows. The share of the damage was set so that bots help as often as the recorded pilots, who had 116
        // assists for 261 kills.
        internal const float AssistShare=.35f;
        internal const int RoundPoints=30,SharePoints=10,CarrierPoints=20,ReturnPoints=15,RelayPoints=50,LeadPoints=35;
        internal void Award(Verdict result,int points)
        {
            if(result is not (Verdict.Victory or Verdict.Defeat))return;
            foreach(var mech in units)
                if(mech.Team==(result==Verdict.Victory?Team.Blue:Team.Amber))mech.Objective+=points;
        }
        // Seconds since the gates opened for the first time, the breaks between the rounds included.
        private float span;
        private float ending;
        private bool saluted;
        private Verdict outcome;
        private readonly Dictionary<int,Duty> service=new();
        private Laurels laurels=new();
        private Duty Serve(int id)
        {
            if(!service.TryGetValue(id,out var duty))service[id]=duty=new Duty();
            return duty;
        }
        internal float PlayTime { get; private set; }
        internal float Clock { get; private set; }
        internal int Kills { get; private set; }
        internal int Losses { get; private set; }
        internal int BlueAlive { get; private set; }
        internal int AmberAlive { get; private set; }
        internal bool IsInPoint { get; private set; }
        internal string Notice => noticeLeft > 0 ? notice : "";
        internal ControlRules Control { get; private set; }
        internal EliminationRules Elimination { get; private set; }
        internal DragonRaid Raid { get; private set; }
        internal DragonBoss Dragon { get; private set; }
        internal Mech Pilot { get; private set; }

        private void Start()
        {
            Application.targetFrameRate = 120;
            QualitySettings.vSyncCount = 1;
            QualitySettings.shadowDistance = 67f;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.antiAliasing = 2;
            QualitySettings.pixelLightCount = 4;
            Profile=HangarProfile.Load();
            Preview=new RenderTexture(1024,1024,24,RenderTextureFormat.ARGB32) {antiAliasing=4};
            Preview.Create();
            art = new FieldArt();
            eye = FieldArt.Node(transform, "Pilot camera", Vector3.zero).gameObject.AddComponent<Camera>();
            eye.allowHDR = false;
            eye.nearClipPlane = .04f;
            eye.farClipPlane = 700f;
            eye.fieldOfView = Angle;
            eye.cullingMask &= ~(1 << 8);
            eye.clearFlags = CameraClearFlags.SolidColor;
            ears=FieldArt.Node(transform,"Ears",Vector3.zero);
            ears.gameObject.AddComponent<AudioListener>();
            sounds = new FieldAudio(transform);
            Sheet.Tap=sounds.Tap;
            BuildCockpit();
            hud = new FieldHud(transform, this);
            Hangar();
        }

        internal void Select(Mode mode)
        {
            if(ActiveMode!=mode)ownSuit=false;
            ActiveMode=mode;
        }

        // Mode and map of the next battle, drawn with the weights of the original server.
        internal void Deal()
        {
            var table=MechRules.Data.rewards;
            int pick=0;
            foreach(var row in table)pick+=row.weight;
            pick=UnityEngine.Random.Range(0,pick);
            foreach(var row in table)
            {
                if((pick-=row.weight)>=0)continue;
                var match=System.Array.Find(Archive49.Data.matches,m=>m.id==row.rule);
                Select(match.gameMode switch{37=>Mode.Control,38=>Mode.Elimination,44=>Mode.Crystal,_=>Mode.TeamBattle});
                Profile.map=match.Stage;
                Profile.Save();
                return;
            }
        }

        internal void ChooseChassis(int index)
        {
            Profile.Select(index);
            SetShowroomModel();
        }

        // Shows a finish on the hangar mech without equipping it.
        internal void TryFinish(int pattern,int color,int badge)=>showroom.SetPaint(pattern,color,badge);

        internal void Hangar()
        {
            Time.timeScale=1;
            ResetWorld(true);
            sounds.Stop();
            state = ScreenState.Hangar;
            view.Show(false);
            SetShowroomModel();
            eye.targetTexture=Preview;
            eye.backgroundColor=Color.clear;
            eye.orthographic=false;
            LockInput(false);
            hud.ShowHangar();
        }

        internal void RefreshPreview()=>SetShowroomModel();
        internal void PreviewChassis(int index)=>SetShowroomModel(index);
        private void SetShowroomModel(int index=-1)
        {
            if(index<0)index=SelectedChassis;
            var next=new MechModel(art,arena.Root,Team.Blue,index,false,true,Profile.Equipped(index));
            if (showroom != null)
            {
                showroom.Root.gameObject.SetActive(false);
                Destroy(showroom.Root.gameObject);
            }
            showroom=next;
            showroom.Root.localRotation=Quaternion.Euler(0,PreviewYaw,0);
            Profile.Finish(showroom,index);
            FrameShowroom(frame);
        }
        // Camera and stage of the original windows: MechHomeWindow, MechPaintWindow, MechUpgradeWindow and MechOperate.
        // They show the mech at 1.5 units per metre, the PC model has .6. The upgrade window squeezes its stage.
        internal enum Frame { Home,Paint,Upgrade,Make }
        private Frame frame;
        internal void FrameShowroom(Frame window)
        {
            const float ratio=.4f;
            frame=window;
            eye.fieldOfView=window==Frame.Paint?65.6f:60;
            var (height,back,tilt)=window switch{Frame.Upgrade=>(2.56f,8.78f,7.57f),Frame.Make=>(2.5f,9.51f,5.51f),_=>(2.75f,8.78f,7.57f)};
            eye.transform.SetPositionAndRotation(new Vector3(0,height,-back)*ratio,Quaternion.Euler(-tilt,0,0));
            arena.Root.localScale=window==Frame.Upgrade?new Vector3(.8f,.8f,1):Vector3.one;
        }
        internal void FaceShowroom()=>PreviewYaw=frame is Frame.Paint or Frame.Make?180:160;

        internal void Begin()
        {
            if(!UsingRaidKit && Profile.Wrecked(DeployedChassis))
            {
                if(state!=ScreenState.Hangar) Hangar();
                hud.OpenRepair();
                return;
            }
            Time.timeScale=1;
            eye.targetTexture=null;
            eye.orthographic=false;
            ResetWorld(false);
            reserve=-1;
            Profile.FillBattleSlots(battleSlots);
            Picking=Shopping=false;
            sounds.Paused(false);
            state = ScreenState.Match;
            effects = new FieldEffects(arena.Root, art, Arena.BodyScale(Stage));
            Control = new ControlRules(Rule);
            Elimination = new EliminationRules(Rule.round);
            PlayTime = span = 0;
            BlueKills=AmberKills=Kills=Losses=0;
            ending=0;
            service.Clear();
            laurels=new();
            hitFlash = roundDelay = 0f;
            blowAge=9;
            Pilot = Spawn(Team.Blue, 0, DeployedChassis, true);
            if (ActiveMode==Mode.Dragon)
            {
                Dragon=new DragonBoss(art,arena.Root,Profile.difficulty);
                Raid=new DragonRaid(this,art,arena.Root,eye);
            }
            else
            {
                guests=Account.Guests(9);
                int[] crew=Lineup(),other=Lineup();
                for (int slot = 1; slot <= 4; slot++)
                    Spawn(Team.Blue, slot, crew[slot], false);
                for (int slot = 0; slot < 5; slot++)
                    Spawn(Team.Amber, slot, other[slot], false);
                if (ActiveMode==Mode.Elimination || ActiveMode==Mode.Crystal)
                    Bases=new BaseObjective(art,arena,ActiveMode==Mode.Crystal);
                supplies=new SupplyField(art,arena,Rule.id);
                arena.MarkControl(null,false,true);
            }
            Clock=Rule.roundTime;
            ReadyTime=0;
            if(Raid==null) ResetPilotView();
            CountTeams();
            hud.ShowMatch();
            hud.Refresh(0, false, 0);
            if (ActiveMode == Mode.Dragon)
                Notify("SPACE   SKIP", 3.9f);
            LockInput(true);
            if(Raid==null)Muster();
            else
            {
                Music("bgm_dragon_combat");
                sounds.Landing(true);
            }
        }

        // Recorded matches open every round with the selection screen. The chosen mech then waits behind the
        // shut gates of its room, fully charged, until the countdown is over.
        private void Muster()
        {
            ReadyTime=Rule.ReadyTime;
            arena.Doors?.Set(true);
            Physics.SyncTransforms();
            Music(null);
            urgent=false;
            heardPace=0;
            heardOwner=null;
            SetPicker(true);
        }
        private void Open()
        {
            SetPicker(false);
            arena.Doors?.Release();
            foreach(var mech in units)mech.Protect();
            // Only the modes 37 to 40 of the client open with a call and with music. Team battles and the fight for the
            // crystals have neither.
            if(Scored)sounds.OpenRound();
            hud.Launch();
            if(Elimination.Round>1)Notify("ROUND "+Elimination.Round,2.4f);
        }
        // The pilot may walk, jet and look around behind the gates. The three hunting maps have none, so there
        // the mech keeps its place. Weapons stay safe until the start.
        private void Prepare(float dt)
        {
            Physics.SyncTransforms();
            Hear(dt);
            foreach(var bot in bots)bot.Idle(dt);
            if(Picking)Pilot.Drive(Vector3.zero,yaw,pitch,false,false,dt);
            else DrivePilot(dt);
        }

        private void ResetWorld(bool menu)
        {
            arena?.Dispose();
            Bases=null;
            supplies=null;
            arena = new Arena(transform, art, ActiveMode, menu,Stage);
            eye.backgroundColor = ActiveMode==Mode.Dragon?new Color(.34f,.15f,.10f):new Color(.54f,.69f,.85f);
            deployments.Clear();
            turrets.Clear();
            volleys.Clear();
            units.Clear();
            bots.Clear();
            showroom = null;
            Dragon = null;
            Raid = null;
            Pilot = null;
            IsInPoint = false;
            noticeLeft = 0;
        }

        private Stranger[] guests;
        // Each side brings a different mix of the eight mechs to every match.
        private static int[] Lineup()
        {
            var ids=new int[Chassis.Standard.Length];
            for(int i=0;i<ids.Length;i++)
            {
                int at=UnityEngine.Random.Range(0,i+1);
                ids[i]=ids[at];
                ids[at]=i;
            }
            return ids;
        }

        private Mech Spawn(Team team, int slot, int chassis, bool isPilot)
        {
            Vector3 point = arena.Spawn(team,slot);
            Mech mech = Mech.Create(arena.Root, art, team, slot, chassis, isPilot, point, Profile,Stage);
            mech.Rule=Rule;
            var guest=isPilot?null:guests[units.Count-1];
            mech.Nick=isPilot?HangarProfile.Nick:guest.name;
            mech.Rank=isPilot?Profile.rank:guest.rank;
            mech.Portrait=isPilot?Account.Data.portrait:guest.head;
            mech.Protect();
            units.Add(mech);
            if (!isPilot)
                bots.Add(new BotPilot(mech, slot));
            return mech;
        }

        private void Update()
        {
            if (hud == null)
                return;
            if (state == ScreenState.Hangar)
            {
                if (showroom != null)
                {
                    float t = Time.unscaledTime;
                    hud.MenuInput();
                    if (showroom==null) return;
                    showroom.Root.localRotation = Quaternion.Euler(0,PreviewYaw,0);
                    showroom.Animate(t, .065f, -2f, false);
                }
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if(Picking){SetPicker(false);return;}
                if(Shopping){Tap("ui_close");SetShop(false);return;}
                if(state==ScreenState.Match){Pause();return;}
            }
            if(state!=ScreenState.Match)
            {
                hud.WindowInput();
                return;
            }
            if(Raid==null)hud.Peek(Input.GetKey(KeyCode.Tab) && !Picking);

            arena.Face(eye);
            if(ActiveMode!=Mode.Dragon && (ReadyTime>0 || Picking))
            {
                if(Input.GetKeyDown(KeyCode.R) || Picking && Input.GetKeyDown(KeyCode.Return))
                {
                    Tap("ui_ready");
                    SetPicker(!Picking);
                }
                for(int i=0;i<battleSlots.Count;i++)
                    if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i)) ||
                       Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad1+i)))
                    {
                        ChooseSlot(i);
                        break;
                    }
            }
            float dt = Mathf.Min(Time.deltaTime, .068f);
            if(PlayTime>0 && ending<=0)span+=dt;
            if(ReadyTime>0)
            {
                ReadyTime=Input.GetKeyDown(KeyCode.Space)?0:Mathf.Max(0,ReadyTime-dt);
                if(ReadyTime<=0)Open();
                else Prepare(dt);
                hud.Refresh(0,false,0);
                return;
            }
            arena.Doors?.Advance(dt);
            Hear(dt);
            noticeLeft -= dt;
            hitFlash = Mathf.Max(0, hitFlash - dt);
            blowAge += dt;
            Physics.SyncTransforms();
            foreach(var unit in units)
            {
                if(unit.Alive)continue;
                if(!unit.Falling)
                {
                    effects.Ruin(unit.Remains,unit.Unit);
                    // FPSBehaviour.OnKilled: only the own end has a sound.
                    if(unit.Pilot)Sound("mech_death");
                }
                unit.AdvanceFall(dt);
            }
            if (roundDelay > 0f)
            {
                roundDelay -= dt;
                Clock=Mathf.Max(0,Clock-dt);
                if(Pilot.Alive)DrivePilot(dt);
                else if(Lost && !Picking)WatchLoss(dt);
                effects.Advance(this,dt);
                if (roundDelay <= 0f)
                    NextRound();
                hud.Refresh(hitFlash,coreHit,Blow);
                return;
            }
            if (Dragon != null && Dragon.Defeated)
            {
                sounds.Flight(null,Pilot.Unit);
                if(Raid.Fallen<5)Clock=Mathf.Max(0,Clock-dt);
                Dragon.Update(this,Pilot,dt);
                Raid.Finale(dt);
                if(Pilot.Alive)DrivePilot(dt);
                effects.Advance(this,dt);
                hud.Refresh(hitFlash,coreHit,Blow);
                if(Raid.Fallen>DragonRaid.OverAt)Finish(Verdict.Victory);
                return;
            }

            if(ending>0)
            {
                ending-=dt;
                if(!saluted && ending<=MatchBanner)
                {
                    saluted=true;
                    hud.Banner(outcome==Verdict.Victory?"GameWin":outcome==Verdict.Defeat?"GameLose":"GameDraw",MatchBanner);
                    if(outcome!=Verdict.Draw)Sound(outcome==Verdict.Victory?"game_win":"game_lose");
                }
                if(ending<=0){Finish(outcome);return;}
                if(Raid!=null && Raid.DragonBorn)Dragon.Update(this,Pilot,dt);
                if(Pilot.Alive)DrivePilot(dt);
                else if(Lost && !Picking)WatchLoss(dt);
                effects.Advance(this,dt);
                hud.Refresh(hitFlash,coreHit,Blow);
                return;
            }
            Clock = Mathf.Max(0, Clock - dt);
            PlayTime += dt;
            if(Pilot.Alive && !Pilot.Profile.OnLoan)Serve(DeployedChassis).seconds+=dt;
            if(Raid!=null)
            {
                if(Clock<=0){Fail();return;}
                if(Raid.Advance(dt))
                {
                    hud.Refresh(hitFlash,coreHit,Blow);
                    return;
                }
            }
            if(Raid!=null)Raid.Errands();
            if(Pilot.Alive && Shopping)
            {
                Pilot.Drive(Vector3.zero,yaw,pitch,false,false,dt);
                UpdateCamera(dt);
                view.Display(Pilot,dt);
            }
            else if (Pilot.Alive)
                DrivePilot(dt);
            else if(!Picking)
                WatchLoss(dt);
            foreach (BotPilot bot in bots)
                bot.Update(this, dt);
            AdvanceDeployments(dt);
            AdvanceTurrets(dt);
            effects.Advance(this, dt);
            supplies?.Advance(units,dt,this);
            if (state != ScreenState.Match)
                return;

            if (ActiveMode == Mode.Dragon)
                UpdateHunt(dt);
            else if (ActiveMode != Mode.Elimination)
                UpdateControl(dt);
            else
                UpdateElimination();
            if (state == ScreenState.Match)
                hud.Refresh(hitFlash,coreHit,Blow);
        }

        internal void SetPicker(bool open)
        {
            bool closing=Picking && !open;
            Picking=open;
            if(!open)hud.ClosePicker();
            LockInput(!open);
            if(open)Survey();
            else if(closing && Lost)confirmed=true;
            else if(closing && Pilot.Alive)
            {
                // The cockpit starts up when the pilot leaves the selection screen.
                ResetPilotView();
                Boot();
            }
        }

        internal void ChooseSlot(int slot)
        {
            if(state!=ScreenState.Match || ActiveMode==Mode.Dragon || !Picking && ReadyTime<=0 ||
                slot<0 || slot>=battleSlots.Count)return;
            int id=battleSlots[slot];
            if(Profile.Wrecked(id))return;
            reserve=id;
            if(ReadyTime>0)
            {
                Redeploy(Pilot,true);
                ResetPilotView();
                if(!Picking)Boot();
            }
            if(Picking)SetPicker(false);
        }

        private void Redeploy(Mech mech,bool fresh=false)
        {
            if (mech==Pilot && reserve>=0 && reserve!=SelectedChassis)
            {
                Profile.selected=reserve;
                mech.Refit(art,reserve,Profile);
                hud.Rebind();
            }
            if(mech==Pilot){reserve=-1;if(Picking)SetPicker(false);}
            mech.Respawn(fresh);
        }

        // TouchRotator: with the lens shift every step of the finger, sixty in a second, closes half of the gap to its speed. A
        // finger that lifts off starts again from zero, a mouse that rests stands for it.
        private Vector2 swing;
        private float rest;
        internal Vector2 Swing(Vector2 turn,float dt)
        {
            if(dt<=0)return turn;
            if(turn==Vector2.zero)
            {
                rest+=dt;
                if(rest>.1f)swing=Vector2.zero;
                return turn;
            }
            rest=0;
            swing=Options.Lens?Vector2.Lerp(swing,turn/dt,1-Mathf.Pow(.5f,dt*60)):turn/dt;
            return swing*dt;
        }
        private void DrivePilot(float dt)
        {
            var turn=Swing(new Vector2(Input.GetAxisRaw("Mouse X")*2.05f*Options.Turn.x,Input.GetAxisRaw("Mouse Y")*1.85f*Options.Turn.y),dt);
            yaw = Mathf.Repeat(yaw + turn.x, 360f);
            pitch = Mathf.Clamp(pitch - turn.y, -89.9f, 89.9f);
            int x = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
            int z = (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0);
            Vector3 move = Quaternion.Euler(0, yaw, 0) * new Vector3(x, 0, z).normalized;
            bool armed=ReadyTime<=0;
            if(!armed && arena.Doors==null)move=Vector3.zero;
            bool leap=Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
            if(leap && Pilot.Floating)Announce("Floating, unable to boost up",1.6f);
            else if(leap && Pilot.Guarding)Announce("Shielding, unable to boost up",1.6f);
            Pilot.Drive(move, yaw, pitch, leap, Input.GetMouseButton(1), dt);
            sounds.Hands(Pilot,Raid!=null && Raid.Barrage>0);
            UpdateCamera(dt);
            if(!armed)
            {
                view.Display(Pilot,dt);
                return;
            }
            Vector3 from = eye.transform.position;
            Vector3 aim = eye.transform.forward;
            if(Raid!=null)
            {
                Raid.Controls(dt,from,aim);
                view.Display(Pilot,dt);
                return;
            }
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetMouseButtonDown(1))
            {
                if(!Pilot.SkillActive && Pilot.Profile.Spec.skillType==7 && !Installs(Pilot,from,aim,out _))
                    Announce("Unable to install or out of range",1.6f);
                else if(Pilot.Special())Deploy(Pilot,from,aim);
                // The client words this notice for every jet.
                else if(Pilot.Boosting && Pilot.Profile.Spec.skillType==1)Announce("Painting, unable to launch",1.6f);
            }
            bool firing=Input.GetMouseButton(0);
            if(!firing)kick.Release();
            if (Input.GetKeyDown(KeyCode.F) || (Pilot.Cloaked && (firing || Input.GetKey(KeyCode.F))))BeginBlade();
            Swing(Pilot,aim);
            if(firing && !Pilot.Cloaked)Shoot(Pilot,from,aim,true);
            view.Display(Pilot,dt);
        }

        internal void BeginBlade()
        {
            if(Pilot.Blade())sounds.Swing();
        }

        internal void BladeContact(bool connected,Vector3 aim)
        {
            if(connected)Sound("mechk_hit2",.01f);
            else if(Physics.Raycast(Pilot.Center,aim,out var wall,Pilot.Profile.Spec.bladeReach*Pilot.Unit,1<<10,QueryTriggerInteraction.Ignore))
            {
                Sound("mechk_hitwall",.01f);
                effects.Contact(wall.point+wall.normal*.05f,FieldEffects.Surface.Blade,Pilot.Center);
            }
        }
        internal void Swing(Mech source,Vector3 aim)
        {
            if(!source.ConsumeStrike())return;
            var spec=source.Profile.Spec;
            var origin=source.Center;
            bool connected=false;
            // A sword takes the first enemy inside its reach and half its fan. All 48 mech entries list 180 degrees.
            foreach(var target in units)
            {
                if(!target.Alive || target.Protected || target.Team==source.Team ||
                    !Reach(source,target.transform.position,target.Eye,aim,out var part))continue;
                connected=true;
                Flinch(target,target.Center,origin,target.Blocks(origin,target.Center));
                HurtMech(source,target,new Hit{Live=source.BladePower,Through=spec.BladeThrough,By=Means.Blade,
                    Part=target.Blocks(origin,target.Center)?HitPart.Shield:part,From=origin});
                break;
            }
            if(!connected)foreach(var target in turrets)
            {
                if(!target.Standing || target.Team==source.Team ||
                    !Reach(source,target.transform.position,target.Center,aim,out var part))continue;
                connected=true;
                HurtTurret(source,target,new Hit{Live=source.BladePower,Through=spec.BladeThrough,Part=part,From=origin});
                effects.Contact(target.Center,FieldEffects.Surface.Hull,origin);
                break;
            }
            if(source.Pilot)BladeContact(connected,aim);
        }

        // The part of the body follows from how closely the blow is aimed at the head: five degrees for the head
        // itself, fifteen for the chest, twenty-five for the belly.
        private static bool Reach(Mech source,Vector3 feet,Vector3 head,Vector3 aim,out HitPart part)
        {
            part=HitPart.Leg;
            Vector3 delta=feet-source.transform.position;
            if(delta.magnitude>source.Profile.Spec.bladeReach*source.Unit)return false;
            float side=Vector3.Angle(new Vector3(aim.x,0,aim.z),new Vector3(delta.x,0,delta.z));
            if(side>=90)return false;
            float off=Vector3.Angle(aim,head-source.Eye);
            part=side<5 && off<5?HitPart.Head:off<15?HitPart.Chest:off<25?HitPart.Belly:HitPart.Leg;
            return true;
        }

        private void UpdateCamera(float dt)
        {
            kick.Advance(dt);
            cabinMotion.Update(Pilot,yaw,pitch,kick,dt);
            var view=Quaternion.Euler(pitch,yaw,0)*Quaternion.Euler(kick.View.x,kick.View.y,0);
            var joggle=kick.Joggle*Pilot.Unit;
            eye.transform.SetPositionAndRotation(Pilot.Eye+view*Vector3.right*joggle.x+Vector3.up*joggle.y,view);
            eye.fieldOfView=Angle;
            Listen();
        }

        internal void ShowCabin(bool visible)=>view.Show(visible);
        internal List<Material> Lava=>arena.Lava;

        // The ears stay with the pilot while a film shows another place.
        private Transform ears;
        private void Listen()
        {
            if(Raid!=null && Raid.Cinematic && Pilot)ears.SetPositionAndRotation(Pilot.Eye,Quaternion.Euler(pitch,yaw,0));
            else ears.SetPositionAndRotation(eye.transform.position,eye.transform.rotation);
        }
        private void LateUpdate()=>Listen();

        // Who comes back in the mission keeps his heading and looks straight ahead.
        internal void ResetPilotView()=>Seat(Raid==null ? arena.StartYaw(Pilot.transform.position) : Raid.Returned?yaw:DragonRaid.Heading,
            Raid==null || Raid.Returned?0:1.8f);
        private void Seat(float heading,float height)
        {
            yaw=heading;
            pitch=height;
            cabinMotion.Bind(Pilot.Profile.Spec,view,yaw,pitch);
            Pilot.transform.rotation=Quaternion.Euler(0,yaw,0);
            kick.Reset();
            eye.fieldOfView=Angle;
            eye.transform.SetPositionAndRotation(Pilot.Eye, Quaternion.Euler(pitch, yaw, 0));
            eye.cullingMask&=~(1<<MechModel.OwnLayer);
            view.Show(true);
            view.Select(Pilot.Profile.Spec);
            sounds.Landing(false);
            sounds.Equip(Pilot.Profile.Spec);
            UpdateCamera(0);
            view.Display(Pilot,0);
        }

        private sealed class Deployment
        {
            public Mech owner;
            public SuitSpec spec;
            public Transform model;
            public float left,delay,place;
            public int remaining;
            public Vector3 aim;
        }
        private readonly List<Deployment> deployments=new();

        internal void Deploy(Mech owner,Vector3 from,Vector3 aim)
        {
            var spec=owner.Profile.Spec;
            switch(spec.skillType)
            {
                // MechFloatTask and MechFadeBegin: flight and camouflage sound for as long as the energy lasts. For others
                // the client reckons with a full charge.
                case 1:if(owner.Floating)sounds.Skill(owner,"mech_fly",(owner.Pilot?owner.Energy:1)*spec.maxEn/spec.lossEnPerSec);return;
                case 3:if(owner.Guarding)sounds.Skill(owner,"shield_launch");return;
                case 6:DeployFloating(owner,spec);return;
                case 4:if(owner.Cloaked)sounds.Skill(owner,"mech_fade",(owner.Pilot?owner.Energy:1)*spec.maxEn/spec.lossEnPerSec);return;
                case 8:ThrowTurret(owner,spec,aim);return;
            }
            // The first rocket leaves as soon as the launcher is up.
            var item=new Deployment{owner=owner,spec=spec,aim=aim,left=spec.maintain,remaining=spec.rocketNum,
                delay=spec.skillType==2?Mech.PodRise:0};
            if(spec.skillType==2)
            {
                deployments.Add(item);
                return;
            }
            if(!Installs(owner,from,aim,out var at))at=Arena.Floor(owner.transform.position+owner.transform.forward*1.7f);
            item.model=FieldArt.Node(arena.Root,"Proximity mine",at);
            item.delay=.7f;
            var original=art.Models.Equipment(item.model,"RW_Mine_A01");
            // Mine.minescale is 1.
            original.localScale=Vector3.one*owner.Unit;
            original.localRotation=Quaternion.Euler(-90,0,0);
            original.localPosition=Vector3.up*(.1f*owner.Unit);
            // Hand off the device to the floor when the pilot finishes the placement animation.
            item.place=owner.SwitchLeft;
            Mark(item);
            item.model.gameObject.SetActive(false);
            int count=0;
            for(int i=deployments.Count-1;i>=0;i--)
            {
                var old=deployments[i];
                if(old.owner!=owner || old.spec!=spec || old.model==null)continue;
                if(++count<Mathf.Max(1,spec.maxNum)) continue;
                Destroy(old.model.gameObject);
                deployments.RemoveAt(i);
            }
            deployments.Add(item);
            sounds.Skill(owner,"mine_install");
        }

        // AMine.CanDistribute and Distribute: the mine goes to the floor under the crosshair, up to Mine.install = 25
        // metres away. Mine.mineDistribution moves it by up to a metre.
        private const float InstallRange=25;
        private bool Installs(Mech owner,Vector3 from,Vector3 aim,out Vector3 spot)
        {
            spot=default;
            if(!Physics.Raycast(from,aim,out var floor,InstallRange*owner.Unit,1<<10,QueryTriggerInteraction.Ignore) || floor.normal.y<=.9f)return false;
            var drift=UnityEngine.Random.insideUnitSphere*(owner.Profile.Spec.mineDistribution*owner.Unit);
            drift.y=0;
            spot=Physics.Linecast(floor.point+Vector3.up*.3f,floor.point+drift+Vector3.up*.3f,1<<10,QueryTriggerInteraction.Ignore)?floor.point:Arena.Floor(floor.point+drift);
            return true;
        }
        // AMine.OnSideChanged hangs the green lamps P_Mine on the mines of the own side and nothing on the others. The red
        // lamps of the enemy are an addition of this version, asked for by its player.
        private void Mark(Deployment item)
        {
            bool ours=item.owner.Team==Pilot.Team;
            var lamp=Effects.Make("P_Mine",item.model,0);
            lamp.name=ours?"Own mine":"Enemy mine";
            // The lamps must clear the rim of the plate. Its mesh came without the place it has in the original prefab.
            bool plate=item.spec.skillType==7;
            lamp.localScale=Vector3.one*(item.owner.Unit*(plate?1.35f:1));
            lamp.localPosition=Vector3.up*(plate?.12f*item.owner.Unit:0);
            if(ours)return;
            foreach(var part in lamp.GetComponentsInChildren<Renderer>(true))
            {
                if(!hostile.TryGetValue(part.sharedMaterial,out var red))
                {
                    red=new Material(part.sharedMaterial);
                    Color tint=red.GetColor("_TintColor");
                    red.SetColor("_TintColor",new Color(Mathf.Max(tint.r,tint.g),Mathf.Min(tint.r,tint.g)*.5f,tint.b*.4f,tint.a));
                    hostile[part.sharedMaterial]=red;
                }
                part.sharedMaterial=red;
            }
        }
        private readonly Dictionary<Material,Material> hostile=new();

        // AHPItem: mines are things with health, so guns can clear them. The server keeps the number. Here one hit does.
        private const float MineGirth=.7f;
        private void Disarm(Deployment item)
        {
            var at=item.model.position;
            effects.Blast(at,item.spec.SkillBlast);
            SoundAt(item.spec.skillType==6?"float_blast":"mine_blast",at);
            Destroy(item.model.gameObject);
            deployments.Remove(item);
        }
        private bool Mined(Deployment item,Team side)=>item.model && item.model.gameObject.activeSelf && item.spec.skillType is 6 or 7 && item.owner.Team!=side;
        private void ShootMines(Mech shooter,Vector3 from,Vector3 ray,float reach)
        {
            for(int i=deployments.Count-1;i>=0;i--)
            {
                var item=deployments[i];
                if(!Mined(item,shooter.Team))continue;
                Vector3 to=item.model.position+Vector3.up*.05f-from;
                float along=Vector3.Dot(to,ray);
                // A mine on the floor still counts when the round ends on the floor right beside it.
                if(along<0 || along>reach+MineGirth*shooter.Unit || (to-ray*along).magnitude>MineGirth*shooter.Unit)continue;
                Disarm(item);
                return;
            }
        }
        private void BlastMines(Mech owner,Vector3 at,float radius)
        {
            for(int i=deployments.Count-1;i>=0;i--)
                if(i<deployments.Count && Mined(deployments[i],owner.Team) && (deployments[i].model.position-at).sqrMagnitude<radius*radius)Disarm(deployments[i]);
        }

        private void DeployFloating(Mech owner,SuitSpec spec)
        {
            int quantity=Mathf.Clamp(spec.mineNum,1,spec.maxNum);
            int total=quantity;
            for(int i=deployments.Count-1;i>=0;i--)
            {
                var old=deployments[i];
                if(old.owner!=owner || old.spec!=spec || !old.model || ++total<=spec.maxNum)continue;
                Destroy(old.model.gameObject);
                deployments.RemoveAt(i);
            }
            for(int i=0;i<quantity;i++)
            {
                // Anywhere in the upper half of a ball around the feet.
                Vector3 place=UnityEngine.Random.insideUnitSphere*(spec.mineDistribution*owner.Unit);
                place.y=Mathf.Abs(place.y)+.3f;
                Vector3 centre=owner.transform.position;
                float radius=place.magnitude;
                if(Physics.Raycast(centre+Vector3.up*.3f,place/radius,out var wall,radius,1<<10,QueryTriggerInteraction.Ignore))
                    radius=Mathf.Max(0,wall.distance-.45f*owner.Unit);
                var at=centre+place.normalized*radius;
                Transform pod=FieldArt.Node(arena.Root,"Floating grenade",at);
                var mesh=art.Models.Equipment(pod,spec.skillGen==2?"RW_Floating_A02":"RW_Floating_A01");
                mesh.localScale=Vector3.one*owner.Unit;
                var grenade=new Deployment{owner=owner,spec=spec,model=pod,place=owner.SwitchLeft,
                    left=spec.maintain,delay=owner.SwitchLeft,aim=at,remaining=i};
                Mark(grenade);
                pod.gameObject.SetActive(false);
                deployments.Add(grenade);
            }
            sounds.Skill(owner,"float_install");
        }

        private void AdvanceDeployments(float dt)
        {
            for(int i=volleys.Count-1;i>=0;i--)
            {
                var burst=volleys[i];
                var gunner=burst.owner;
                if(!gunner.Alive || gunner.Profile.Spec!=burst.spec || gunner.BladeEquipped || gunner.UsingSkill || gunner.Broken(Module.Weapon))
                {
                    volleys.RemoveAt(i);
                    continue;
                }
                if((burst.delay-=dt)>0)continue;
                FireRound(gunner,gunner.Pilot?eye.transform.position:gunner.Eye,
                    gunner.Pilot?eye.transform.forward:burst.aim,gunner.Cone);
                burst.delay+=burst.spec.shootInterval;
                if(--burst.remaining<=0)volleys.RemoveAt(i);
            }
            for(int i=deployments.Count-1;i>=0;i--)
            {
                var item=deployments[i];
                var owner=item.owner;
                var spec=item.spec;
                item.delay-=dt;
                if(spec.skillType==2)
                {
                    if(!owner.Alive || owner.Profile.Spec!=spec){deployments.RemoveAt(i);continue;}
                    if(item.delay>0)continue;
                    item.delay+=spec.rocketFreq;
                    Vector3 aim=owner.Pilot?eye.transform.forward:item.aim;
                    var from=owner.Pilot?eye.transform.position:owner.Eye;
                    var point=Sight(owner,from,Scatter(aim,spec.rocketDistribution),spec.FlightRange(owner.Unit,true));
                    effects.Launch(owner,Origin(owner,from,true),point,true);
                    sounds.Shot(owner,"rocket_fire");
                    if(owner.Pilot)view.Shot(true);
                    if(--item.remaining<=0)deployments.RemoveAt(i);
                    continue;
                }
                if(!item.model.gameObject.activeSelf && (item.place-=dt)<=0)
                    item.model.gameObject.SetActive(true);
                if((item.left-=dt)<=0)
                {
                    Destroy(item.model.gameObject);
                    deployments.RemoveAt(i);
                    continue;
                }
                if(item.delay>0 || !item.model.gameObject.activeSelf)continue;
                if(spec.skillType==6)
                    item.model.position=item.aim+Vector3.up*(.18f*Mathf.Sin(item.left*2.8f+item.remaining));
                Vector3 at=item.model.position+Vector3.up*(spec.skillType==6?0:.45f);
                float radius=spec.radar*owner.Unit;
                if(Raid!=null)
                {
                    if(!Raid.DeviceTarget(at,radius).HasValue)continue;
                    Raid.TriggerMine(at,spec);
                    SoundAt(spec.skillType==6?"float_blast":"mine_blast",at);
                    Destroy(item.model.gameObject);
                    deployments.RemoveAt(i);
                    continue;
                }
                Mech nearest=null;
                foreach(var target in units)
                {
                    if(!target.Alive || target.Team==owner.Team || target.Cloaked || target.Protected)continue;
                    float d=Vector3.Distance(target.Center,at);
                    if(d>=radius || Physics.Linecast(at,target.Center,1<<10))continue;
                    nearest=target;
                    radius=d;
                }
                if(!nearest)continue;
                SoundAt(spec.skillType==6?"float_blast":"mine_blast",at);
                Explosion(owner,at,null,spec.skillPower,spec.skillMin,spec.skillRadius,at,Means.Skill,spec.SkillBlast,spec.Ability.emp);
                Destroy(item.model.gameObject);
                deployments.RemoveAt(i);
            }
        }

        private void BuildCockpit()
        {
            cockpit=FieldArt.Node(eye.transform,"Pilot rig",Vector3.zero);
            view=new PilotView(art,eye,cockpit);
        }

        internal void RaidKill()
        {
            Kills++;
            Sound("effect_kill");
        }
        internal void RaidImpact(int damage,bool critical,Vector3 at)
        {
            hitFlash=HitMark;
            coreHit=critical;
            hud.DamageNumber(damage,critical,at);
            // Role.metal is 1 for every machine of the raid.
            effects.Contact(at,FieldEffects.Surface.Metal,eye.transform.position);
        }

        internal void RaidTrace(bool secondary,Vector3 target,System.Action onImpact)
        {
            var start=view.Origin(secondary);
            view.Shot(secondary);
            if(secondary || Pilot.Profile.Spec.shellSpeed>0)effects.Launch(Pilot,start,target,secondary,onImpact);
            else
            {
                Vector3 from=eye.transform.position;
                Picture(Pilot,from,(target-from).normalized,start,Pilot.Profile.Spec.FlightRange(Pilot.Unit));
                onImpact();
            }
            if(!secondary)kick.Shot(Pilot.Profile.Spec.Arms,Pilot.Profile.Spec.shootSpeed);
            Sound(secondary?"rocket_fire":Pilot.Profile.Spec.shot);
        }

        private void UpdateHunt(float dt)
        {
            bool flying=Raid.DragonBorn && !Dragon.Defeated;
            sounds.Flight(flying?Dragon.Root:null,Pilot.Unit);
            if(flying)Dragon.Update(this,Pilot,dt);
        }

        private void UpdateControl(float dt)
        {
            int blue = 0, amber = 0, blueWorking = 0, amberWorking = 0;
            foreach (Mech mech in units)
            {
                if (!mech.Alive)
                {
                    mech.RespawnDelay -= dt;
                    if (mech.RespawnDelay > 0f)
                        continue;
                    if(mech==Pilot && !Chosen(dt))continue;
                    Redeploy(mech);
                    if (mech == Pilot)
                    {
                        ResetPilotView();
                        Boot();
                    }
                    else
                    {
                        BotPilot bot = bots.Find(item => item.Body == mech);
                        bot?.Reset();
                    }
                }
                if (!InZone(mech))
                    continue;
                bool working=mech.HitAge>=Rule.Hit_pause;
                if (mech.Team == Team.Blue)
                {
                    blue++;
                    if(working)blueWorking++;
                }
                else
                {
                    amber++;
                    if(working)amberWorking++;
                }
            }
            IsInPoint = Pilot.Alive && InZone(Pilot);
            if(ActiveMode==Mode.TeamBattle)
            {
                if(BlueKills>=Rule.winKillCount || AmberKills>=Rule.winKillCount || Clock<=0)
                    Conclude(ControlRules.Compare(BlueKills,AmberKills));
                return;
            }
            if(ActiveMode==Mode.Crystal)
            {
                Verdict relay=Bases.Advance(units,dt,Clock<=0,this);
                if(relay!=Verdict.InProgress)
                {
                    Award(relay,Mathf.Max(Bases.Blue.Score,Bases.Amber.Score)>=Rule.CTF_Goal?RelayPoints:LeadPoints);
                    Conclude(relay);
                }
                return;
            }
            float locked=Control.Locked;
            bool overtime=Control.Overtime,barred=locked>0;
            Verdict result = Control.Advance(dt, blue, amber, blueWorking, amberWorking, Clock <= 0f);
            // The server sends the notice five seconds ahead, and the client counts four and a half.
            if(barred && locked>5 && Control.Locked<=5)Sound("countdown");
            if(barred && locked>.5f && Control.Locked<=.5f)Announce("Target Point is activated, occupy now!");
            if(!overtime && Control.Overtime)sounds.Announce("addtime_start");
            foreach(var mech in units)
                mech.Toil((Control.Claiming(mech.Team) || Control.Guarding(mech.Team)) && mech.HitAge>=Rule.Hit_pause && mech.Alive && InZone(mech)?dt:0);
            HearPoint();
            arena.MarkControl(Control.Owner,Control.Contested,Control.Locked>0);
            if(result==Verdict.InProgress)return;
            laurels.Point(result==Verdict.Victory,Control.AmberScore);
            RoundEnd(Elimination.ResolveRound(result==Verdict.Victory?1:0,result==Verdict.Defeat?1:0,true));
        }

        private void UpdateElimination()
        {
            CountTeams();
            Verdict baseStatus=Bases.Advance(units,Mathf.Min(Time.deltaTime,.068f),false,this);
            Verdict roundResult = Elimination.ResolveRound(baseStatus==Verdict.Defeat?0:BlueAlive,baseStatus==Verdict.Victory?0:AmberAlive, Clock <= 0f);
            RoundEnd(roundResult);
        }

        private void RoundEnd(Verdict roundResult)
        {
            if (roundResult == Verdict.InProgress)
                return;
            Award(roundResult,RoundPoints);
            Verdict matchResult = Elimination.ResolveMatch();
            if (matchResult != Verdict.InProgress)
            {
                Conclude(matchResult,roundResult);
                return;
            }
            roundDelay = RoundBreak;
            RoundBannerFor(roundResult);
        }
        private void RoundBannerFor(Verdict result)
        {
            hud.Banner(result==Verdict.Victory?"RoundWin":result==Verdict.Defeat?"RoundLose":"RoundDraw",RoundBanner);
            sounds.Status(null);
            sounds.CloseRound();
            if(result!=Verdict.Draw)Sound(result==Verdict.Victory?"round_win":"round_lose");
        }
        // A lost mission has no rounds, only the banner of the end.
        internal void Fail()
        {
            if(ending>0)return;
            SetShop(false);
            outcome=Verdict.Defeat;
            ending=MatchBanner;
            saluted=false;
        }
        // Matches of a single round show the round banner as well.
        private void Conclude(Verdict result,Verdict? round=null)
        {
            if(ending>0)return;
            if(Picking)SetPicker(false);
            outcome=result;
            ending=RoundBanner+MatchBanner;
            saluted=false;
            RoundBannerFor(round??result);
        }

        // --- What the pilot hears of the match
        // FrontSight.HitDuration.
        private const float HitMark=.5f;
        // FrontSight.onTipInjure: the mark that points to the attacker comes in a tenth of a second, stays for six and is
        // gone after another four. Blows of more than fifty to sixty points get the large one.
        private float blowAge=9;
        private float Blow=>blowAge<.1f?blowAge/.1f:blowAge<.7f?1:Mathf.Max(0,1-(blowAge-.7f)/.4f);
        internal bool HardBlow {get;private set;}
        private bool urgent,cracked;
        // The modes with a score board of their own: capture and hunt.
        private bool Scored=>ActiveMode is Mode.Control or Mode.Elimination;
        private void Hear(float dt)
        {
            sounds.Advance(dt);
            bool film=Raid!=null && Raid.Cinematic;
            foreach(var mech in units)if(!film || !mech.Pilot)sounds.Walk(mech);
            sounds.Carry(Pilot.Alive && Bases!=null && Bases.Carrying(Pilot));
            // The display that breaks when the health runs low has this sound inside its prefab.
            bool failing=Pilot.Alive && Pilot.Failing;
            if(failing && !cracked)Sound("headshootmech");
            cracked=failing;
            // The last thirty seconds, or a base that is four fifths lost, change the music for the rest of the round.
            if(urgent || !Scored || ReadyTime>0 || roundDelay>0 || ending>0)return;
            urgent=Clock<30 || (ActiveMode==Mode.Control?Mathf.Max(Control.BlueScore,Control.AmberScore)>80:Bases.Threat>.8f);
            if(urgent)Music("bgm_addtime");
        }
        // MechaOccupyScoreBoard.AudioByStatus: every message about the marker or the holder is judged anew. A holder hears
        // the success once more each time, and the warning needs a message while the enemy is past the middle. Once the
        // enemy holds the point the marker counts as nought and the warning ends (youtube gpXDsHxml4o, 2:09).
        private float heardPace;
        private Team? heardOwner;
        private void HearPoint()
        {
            if(Control.Pace==heardPace && Control.Owner==heardOwner)return;
            heardPace=Control.Pace;
            heardOwner=Control.Owner;
            if(Control.Owner==Team.Blue)sounds.Announce("occ_success");
            sounds.Status(heardPace>0?"occupy":Control.Capture is <0 and >-1?"warning":null);
        }

        private void CountTeams()
        {
            BlueAlive = AmberAlive = 0;
            foreach (Mech mech in units)
            {
                if (!mech.Alive)
                    continue;
                if (mech.Team == Team.Blue)
                    BlueAlive++;
                else
                    AmberAlive++;
            }
        }

        private void NextRound()
        {
            Elimination.NextRound();
            laurels.NextRound();
            Bases?.ResetRound();
            Control=new ControlRules(Rule);
            foreach(var item in deployments) if(item.model!=null)Destroy(item.model.gameObject);
            deployments.Clear();
            ClearTurrets();
            volleys.Clear();
            foreach (Mech mech in units)
                Redeploy(mech,true);
            foreach (BotPilot bot in bots)
                bot.Reset();
            effects.Clear();
            Clock=Rule.roundTime;
            ResetPilotView();
            CountTeams();
            Muster();
        }

        internal Mech NearEnemy(Mech source)
        {
            Mech nearest = null;
            float min = float.MaxValue;
            foreach (Mech mech in units)
            {
                if (!mech.Alive || mech.Cloaked || mech.Team == source.Team)
                    continue;
                float distance = (mech.Center - source.Center).sqrMagnitude;
                if (distance >= min)
                    continue;
                min = distance;
                nearest = mech;
            }
            return nearest;
        }

        internal bool InZone(Mech mech)=>arena.Covers(arena.Point,mech.transform.position);
        internal float PointDistance(Vector3 point) => PlanarDistance(point, arena.Point);
        internal Vector3 ZoneDirection(Vector3 point) => Vector3.ProjectOnPlane(arena.Point - point, Vector3.up).normalized;
        private static float PlanarDistance(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private readonly List<Deployment> volleys=new();

        // Pixels of a view with 768 lines and 45 degrees, the canvas that also draws the crosshair.
        private const float Focus=927;
        private static Vector3 Scatter(Vector3 aim,float spread)=>Bend(aim,UnityEngine.Random.insideUnitCircle*spread);
        private static Vector3 Bend(Vector3 aim,Vector2 pixels)=>
            Quaternion.LookRotation(aim)*new Vector3(pixels.x/Focus,pixels.y/Focus,1).normalized;
        // Every pellet has its own slice of the circle and any distance from the middle.
        private static Vector2 Pellet(int index,int count,float radius)
        {
            float turn=UnityEngine.Random.Range(index,index+1f)*2*Mathf.PI/count,far=UnityEngine.Random.Range(0,radius);
            return new Vector2(Mathf.Cos(turn),Mathf.Sin(turn))*far;
        }

        private Vector3 Origin(Mech shooter,Vector3 from,bool secondary)
        {
            Vector3 muzzle=shooter.Pilot?view.Origin(secondary):shooter.LaunchPoint;
            return Physics.Linecast(from,muzzle,1<<10,QueryTriggerInteraction.Ignore)?from:muzzle;
        }

        private static Vector3 Sight(Mech shooter,Vector3 from,Vector3 aim,float range)=>
            CombatTrace.Attack(from,aim,range,shooter,out var hit)?hit.point:from+aim*range;

        internal void Shoot(Mech shooter,Vector3 from,Vector3 aim,bool pilot)
        {
            float spread=shooter.Cone;
            if(!shooter.Alive || !shooter.Primary())return;
            var spec=shooter.Profile.Spec;
            FireRound(shooter,from,aim,spread);
            if(spec.firePerShoot>1)
                volleys.Add(new Deployment{owner=shooter,spec=spec,remaining=spec.firePerShoot-1,delay=spec.shootInterval,aim=aim});
            if(pilot && shooter.Overheated)Sound(spec.shot.Replace("_fire","_overheat"),.3f);
        }

        private void FireRound(Mech shooter,Vector3 from,Vector3 aim,float spread)
        {
            var spec=shooter.Profile.Spec;
            Vector3 muzzle=Origin(shooter,from,false);
            if(shooter.Pilot)view.Shot(false);
            else if((muzzle-from).sqrMagnitude>.02f)effects.Fire(muzzle,aim,spec.Flash);
            Vector2 centre=UnityEngine.Random.insideUnitCircle*spread;
            for(int i=0;i<spec.bulletPerShoot;i++)
            {
                Vector3 ray=Bend(aim,spec.bulletPerShoot>1?centre+Pellet(i,spec.bulletPerShoot,spec.Arms.grape):centre);
                if(spec.shellSpeed>0)
                {
                    // ACannon.GetSendDir: shells do not scatter. They fly to the scene under the crosshair, or to the point
                    // a hundred metres ahead.
                    float far=100*shooter.Unit;
                    effects.Launch(shooter,muzzle,Physics.Raycast(from,aim,out var scene,far,1<<10,QueryTriggerInteraction.Ignore)?scene.point:from+aim*far,false);
                    continue;
                }
                Vector3 end=Sight(shooter,from,ray,spec.FlightRange(shooter.Unit));
                ShootMines(shooter,from,ray,Vector3.Distance(from,end));
                if(i<FieldEffects.TracersPerShot)Picture(shooter,from,ray,muzzle,spec.FlightRange(shooter.Unit));
                Vector3 delta=end-muzzle;
                if(CombatTrace.Attack(muzzle,delta.normalized,delta.magnitude+.04f,shooter,out var hit))
                    Impact(shooter,hit,from,spec);
            }
            if(shooter.Pilot)
            {
                kick.Shot(spec.Arms,spec.shootSpeed);
            }
            sounds.Shot(shooter,spec.shot);
        }

        // AAmmo.Trigger, the visible half of a round. It searches the scene alone, as far as the gun reaches, so the
        // wall behind a mech is marked even when the mech took the round. Rounds of others are drawn when the option asks
        // for them and they land in view within a hundred metres. Only they have tracers, never those of the cockpit.
        private void Picture(Mech shooter,Vector3 from,Vector3 ray,Vector3 muzzle,float range)
        {
            if(!shooter.Pilot && !Options.Trail)return;
            float reach=FieldEffects.TracerReach*shooter.Unit;
            var view=eye.transform;
            bool Seen(Vector3 point)=>Vector3.Dot(view.forward,point-view.position)>0 && (point-view.position).sqrMagnitude<reach*reach;
            bool met=Physics.Raycast(from,ray,out var wall,range,1<<10,QueryTriggerInteraction.Ignore);
            if(met && (shooter.Pilot || Seen(wall.point)) &&
                !Physics.Linecast(wall.point+wall.normal*.03f,view.position,1<<10,QueryTriggerInteraction.Ignore))effects.Scar(wall.point,wall.normal);
            if(shooter.Pilot || met && Vector3.Dot(ray,wall.point-muzzle)<0)return;
            effects.Trace(muzzle,from+ray*reach);
        }

        private void Impact(Mech shooter,RaycastHit hit,Vector3 from,SuitSpec spec)
        {
            float fade=spec.Fade(Vector3.Distance(from,hit.point)/shooter.Unit);
            var arms=spec.Arms;
            Strike(shooter,hit,from,new Hit{Live=shooter.Profile.ShotDamage*fade,Blast=arms.bomb*fade,Through=arms.through,From=from});
        }
        // A shell or a rocket bursts, on something or at the end of its fuse.
        internal void Impact(Mech owner,Vector3 at,Collider contact,Vector3 from,SuitSpec spec,bool rocket)
        {
            if(!owner)return;
            if(rocket)
            {
                SoundAt("rocket_bomb",at);
                Explosion(owner,at,contact,spec.skillPower,spec.skillMin,spec.skillRadius,from,Means.Skill,spec.SkillBlast);
                return;
            }
            // Shells carry their whole effect in the explosion. Recorded cannon hits never touch the armour bar.
            Explosion(owner,at,contact,spec.maxDamage,spec.minDamage,spec.blastRange,from,Means.Gun,spec.Blast);
            // Field guns fire shells of the second kind, howitzers and automatic guns those of the first.
            SoundAt(spec.shellType==2?"cannon_blast":"autocannon_blast",at);
        }
        // TipInjure: the picture of a blow on anybody but the pilot.
        private void Flinch(Mech victim,Vector3 at,Vector3 from,bool stopped)
        {
            if(victim==Pilot)return;
            effects.Contact(at,stopped?FieldEffects.Surface.Shield:victim.Armor>=1?FieldEffects.Surface.Plate:FieldEffects.Surface.Hull,from);
        }

        // A round of a mech or of its turret arrives at a collider.
        private void Strike(Mech shooter,RaycastHit hit,Vector3 from,Hit strike)
        {
            var at=hit.point+hit.normal*.035f;
            var turret=hit.collider.GetComponent<Turret>();
            if(turret){if(turret.Team!=shooter.Team)effects.Contact(at,FieldEffects.Surface.Hull,from);HurtTurret(shooter,turret,strike);return;}
            var victim=hit.collider.GetComponentInParent<Mech>();
            if(!victim || victim.Team==shooter.Team || victim.Protected)return;
            strike.Part=victim.Blocks(from,hit.point)?HitPart.Shield:Section(hit.collider,victim,hit.point);
            Flinch(victim,at,from,strike.Part==HitPart.Shield);
            HurtMech(shooter,victim,strike);
            if(strike.Part==HitPart.Head && shooter.Pilot)coreHit=true;
        }

        // Volumes are children of the animated joints, so the parent carries the bone name.
        private static HitPart Section(Collider collider,Mech victim,Vector3 point)=>
            collider.gameObject.layer==HitVolumes.MechLayer?Hit.Locate(collider.transform.parent.name):victim.Facing(point);

        private void Explosion(Mech owner,Vector3 at,Collider contact,float power,float minimum,float radius,Vector3 from,Means by,string look,float drain=0)
        {
            radius*=owner.Unit;
            // PresentBlast leaves out whatever is not within two hundred metres ahead.
            Vector3 way=at-eye.transform.position;
            if(way.sqrMagnitude<200*200*owner.Unit*owner.Unit && Vector3.Dot(way,eye.transform.forward)>-radius)effects.Blast(at,look);
            if(by!=Means.Skill || look=="P_HuojiandanBomb")BlastMines(owner,at,radius);
            var direct=contact?contact.GetComponentInParent<Mech>():null;
            int kills=owner.Kills;
            foreach(var target in units)
            {
                if(!target.Alive || target.Team==owner.Team)continue;
                bool struck=target==direct;
                // Recorded rockets of 650 points took 492 to 546 from a Titan they hit head-on, and 618 from one that
                // burst at its feet. The distance therefore runs to the foot point, even for a direct hit.
                float distance=Vector3.Distance(at,target.transform.position);
                if(!struck && (distance>=radius ||
                    Physics.Linecast(at+(target.Center-at).normalized*.15f,target.Center,1<<10,QueryTriggerInteraction.Ignore)))continue;
                bool stopped=target.Blocks(struck?from:at,struck?at:target.Center);
                // Without a part the client shows the blow three metres above the ground.
                Flinch(target,target.transform.position+Vector3.up*(3*owner.Unit),at,stopped);
                HurtMech(owner,target,new Hit{Blast=Mathf.Lerp(power,minimum,distance/Mathf.Max(.01f,radius)),Drain=drain,From=from,By=by,
                    Part=stopped?HitPart.Shield:struck?Section(contact,target,at):target.Facing(at)});
            }
            if(owner==Pilot)laurels.Blast(Pilot,by,owner.Kills-kills);
            var gun=contact?contact.GetComponent<Turret>():null;
            foreach(var target in turrets)
            {
                float distance=target==gun?0:Vector3.Distance(at,target.Surface(at));
                if(distance>=radius && target!=gun || target!=gun &&
                    Physics.Linecast(at+(target.Center-at).normalized*.15f,target.Center,1<<10,QueryTriggerInteraction.Ignore))continue;
                HurtTurret(owner,target,new Hit{Blast=Mathf.Lerp(power,minimum,distance/Mathf.Max(.01f,radius)),From=from});
            }
        }

        private void HurtMech(Mech source, Mech target, Hit hit)
        {
            if(!target.Alive || target.Protected || ending>0 || roundDelay>0)return;
            float strength=target.Hp+target.Armor;
            if(hit.Part==HitPart.Shield && hit.By!=Means.Blade)SoundAt("shield_hit",target.Chest);
            string blow=hit.Part==HitPart.Head?"headshootmech":"hitmech";
            float hp=target.Hp;
            if (target == Pilot)
            {
                float armor=Pilot.Armor;
                Pilot.Take(hit);
                if(Pilot.Hp<hp)Sound(blow);
                PilotHit(source,hit.From,hp,armor,hit.Part==HitPart.Shield,hit.Blast>hit.Live);
            }
            else
            {
                target.Take(hit);
                // Warrior.OnHurt: every blow that reaches the hull is heard where it lands.
                if(target.Hp<hp)SoundAt(blow,target.Chest,.85f);
            }
            if (source == Pilot)
                HitMarker(false);
            target.Attackers[source]=target.Attackers.GetValueOrDefault(source)+strength-target.Hp-target.Armor;
            if (target.Alive)
                return;
            if(source.Team==Team.Blue)BlueKills++;else AmberKills++;
            source.Scored();
            bool assisted=false;
            foreach(var helper in target.Attackers)
            {
                if(helper.Key==source || helper.Key.Team!=source.Team || helper.Value<AssistShare*(target.MaxHp+target.MaxArmor))continue;
                helper.Key.Assists++;
                assisted|=helper.Key==Pilot;
            }
            target.Attackers.Clear();
            target.Deaths++;
            target.Streak=0;
            bool first=BlueKills+AmberKills==1;
            hud.Kill(source,target,hit.By,assisted);
            // ClientManager.KillAudio: everybody hears every kill, counted by the run of the one who made it.
            sounds.Announce(source.Streak<=1?"kill":"kill_"+Mathf.Min(8,source.Streak));
            if(first)Call("first_blood");
            if(target==Pilot)laurels.Lost(source);
            if (source == Pilot)
            {
                Kills++;
                laurels.Kill(Pilot,target);
                Sound("effect_kill");
            }
        }

        // Raid actors and the dragon.
        internal void DamagePilot(float damage,Vector3 from,Vector3? attacker=null)
        {
            if (!Pilot.Alive || Pilot.Protected)
                return;
            float hp=Pilot.Hp,armor=Pilot.Armor;
            Pilot.Absorb(damage, from);
            PilotHit(null,Pilot.Alive?from:attacker??from,hp,armor,false,false);
        }

        private void PilotHit(Mech source,Vector3 from,float hp,float armor,bool shielded,bool blast)
        {
            Vector3 local=Pilot.transform.InverseTransformPoint(from);
            IncomingAngle=-Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
            float lost=(hp-Pilot.Hp)/Mathf.Max(1,Pilot.Profile.Hp);
            if(shielded)view.Guarded(from);
            else if(Pilot.Alive)view.Struck(local,armor>0,blast,armor>0 && Pilot.Armor<=0);
            if(Pilot.Hp<hp)
            {
                blowAge=0;
                HardBlow=hp-Pilot.Hp>UnityEngine.Random.Range(50,60);
            }
            // Only explosions joggle the view, by their damage.
            if(blast && !shielded)kick.Blast(hp-Pilot.Hp);
            if (Pilot.Alive)
                return;
            Losses++;
            Serve(DeployedChassis).deaths++;
            BeginLoss(source,source?source.Eye:from);
        }

        private void HitMarker(bool weak)
        {
            hitFlash = HitMark;
            coreHit = weak;
        }

        internal void ApplyVolume()=>sounds.Level();
        internal void Music(string name)=>sounds.Music(name);
        // Heard flat, at the volume of its table.
        internal void Sound(string name,float delay=0)=>sounds.Play(name,delay);
        internal void SoundAt(string name,Vector3 at,float gain=1,float reach=30)=>sounds.At(name,at,Pilot.Unit,gain,reach);
        internal void Shout(string name)=>sounds.Announce(name);
        internal void Film(Transform dragon)=>sounds.Film(dragon,Pilot.Unit);
        // AudioEffects.AudioSystem: the announcer stands at the origin of the map and is lost in the distance.
        internal void Call(string name)=>sounds.At(name,Arena.Crier(Stage),Pilot.Unit,1,500,true);
        internal void Tap(string name,float level=1,float pitch=1)=>sounds.Tap(name,level,pitch);
        internal void Burst(Vector3 at,float radius,float most=4.3f)=>effects.Grenade(at,radius,most);
        internal void Burst(Vector3 at,string name)=>effects.Blast(at,name);

        internal void Announce(string message,float duration=2.4f)=>Notify(message,duration);
        internal void Post(string message)=>hud.Post(message);
        internal void Trophy(bool ours)=>hud.Trophy(ours);
        private void Notify(string message, float duration)
        {
            notice = message;
            noticeLeft = duration;
        }

        private void Finish(Verdict result)
        {
            sounds.Stop();
            Picking=Shopping=false;
            state = ScreenState.Results;
            // The loan mech neither learns nor wears.
            if(UsingRaidKit)service.Clear();
            else if(service.Count==0)Serve(DeployedChassis);
            var spoils=Raid!=null?Profile.Reward(Raid,result==Verdict.Victory,service):
                Profile.Reward(result,Rule,span,Pilot,BlueKills,service);
            if(Raid==null)
            {
                laurels.Close();
                spoils.medals.AddRange(laurels.Earned);
                Profile.Decorate(spoils.medals);
                Profile.Save();
            }
            // The client goes back to its hall first and opens the windows there.
            hud.Report(result,this,spoils);
            Hangar();
            state=ScreenState.Results;
            hud.ShowResult();
        }

        private void Pause()
        {
            sounds.Paused(true);
            Tap("ui_close");
            Picking=false;
            SetShop(false);
            // Particles and clips stand still as well.
            Time.timeScale=0;
            state = ScreenState.Pause;
            LockInput(false);
            hud.ShowPause();
        }

        internal void Resume()
        {
            Time.timeScale=1;
            sounds.Paused(false);
            state = ScreenState.Match;
            LockInput(true);
            // The interface is built anew here. Without this it would show its blank state for a frame.
            hud.ShowMatch();
            hud.Refresh(hitFlash,coreHit,Blow);
        }

        private static void LockInput(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && hud != null && state == ScreenState.Match)
                Pause();
        }

        private void OnDestroy()
        {
            LockInput(false);
            arena?.Dispose();
            if (Preview!=null) {Preview.Release(); Destroy(Preview);}
            art?.Dispose();
            sounds?.Dispose();
        }
    }
}
