using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using MechFront;
// Compares the combat rules with the client screens and match recordings listed in Logs/Mechanics-0.15.0.md.
var field=UnityEngine.Object.FindAnyObjectByType<FieldGame>();
AudioListener.volume=0f;
var asm=field.GetType().Assembly;
BindingFlags flags=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
Type T(string n)=>asm.GetType("MechFront."+n);
object Get(object owner,string key)
{
 var type=owner as Type ?? owner.GetType();
 object target=owner is Type?null:owner;
 var f=type.GetField(key,flags);
 if(f!=null)return f.GetValue(target);
 var p=type.GetProperty(key,flags) ?? throw new Exception("No member "+key+" on "+type.Name);
 return p.GetValue(target);
}
void Set(object owner,string key,object val)
{
 var f=owner.GetType().GetField(key,flags);
 if(f!=null)f.SetValue(owner,val);
 else owner.GetType().GetProperty(key,flags).SetValue(owner,val);
}
object Call(object owner,string key,params object[] args)
{
 var type=owner as Type ?? owner.GetType();
 var m=type.GetMethods(flags).First(x=>x.Name==key && x.GetParameters().Length==args.Length);
 return m.Invoke(owner is Type?null:owner,args);
}
var log=new List<string>();
int failed=0;
// The figures belong to mechs of the first level.
Set(Get(field,"Profile"),"xp",new int[8]);
void Check(string name,bool ok,string detail){log.Add((ok?"PASS  ":"FAIL  ")+name+"   "+detail);if(!ok)failed++;}
void Near(string name,double actual,double expected,double tolerance)=>
 Check(name,Math.Abs(actual-expected)<=tolerance,$"{actual:0.###}   expected {expected:0.###} ± {tolerance:0.###}");
float F(object o)=>Convert.ToSingle(o);

var rules=T("MechRules");
var data=Get(rules,"Data");
var suits=(Array)Get(Get(T("Archive49"),"Data"),"roster");
var plans=(Array)Get(Get(T("Archive49"),"Data"),"plans");
object Suit(int id,int level)
{
 for(int i=0;i<suits.Length;i++)
  if((int)Get(suits.GetValue(i),"id")==id)
   return Call(suits.GetValue(i),"WithParts",((Array)Get(plans.GetValue(i),"levels")).GetValue(level-1));
 throw new Exception("suit "+id);
}
object Hit(float live,float blast,int through,string part)
{
 object hit=Activator.CreateInstance(T("Hit"));
 Set(hit,"Live",live);Set(hit,"Blast",blast);Set(hit,"Through",through);
 Set(hit,"Part",Enum.Parse(T("HitPart"),part));
 return hit;
}
(float ap,float hp) Resolve(object hit,object suit,float armor)
{
 var args=new object[]{hit,suit,armor,0f,0f};
 rules.GetMethod("Resolve",flags).Invoke(null,args);
 return ((float)args[3],(float)args[4]);
}
// Only the plate matters: its share of live fire, its share of explosions and its thickness.
object Target(float live,float blast,float thickness)
{
 var suit=Call(Suit(11001,1),"MemberwiseClone");
 Set(suit,"armorLive",live);Set(suit,"armorBlast",blast);Set(suit,"defence",thickness);Set(suit,"extraDefence",0f);
 return suit;
}

// The attribute page of the mobile client, read on 24 December 2026.
var hunter=Suit(11001,3);
var kit=((int[])Get(((Array)Get(plans.GetValue(4),"levels")).GetValue(2),"parts")).Select(i=>Call(T("UpgradeGear"),"Part",i)).ToArray();
var typed=Array.CreateInstance(T("GearPart"),kit.Length);
Array.Copy(kit,typed,kit.Length);
int Proof(Array parts,string key)
{
 int sum=0;
 foreach(var p in parts){int slot=(int)Get(p,"slot"),share=(int)Get(p,key);if((slot==0||slot==1||slot==8)&&share>0)sum+=3000/share;}
 return sum;
}
var sheet=new (string,double,double)[]{
 ("Body HP",F(Get(hunter,"hp")),2000),("Body Armor",F(Get(hunter,"armor")),1000),("Armor Thickness",F(Get(hunter,"Thickness")),50),
 ("Move Speed",F(Get(hunter,"velocity_base"))/20,44),("Max Energy",F(Get(hunter,"maxEn")),500),("Energy Regain",F(Get(hunter,"enRecover")),10),
 ("Live fire Defence",Proof(typed,"ATKResistance"),160),("Blast Proof",Proof(typed,"BombResistance"),99),
 ("Cockpit Durability",F(Get(hunter,"cabinProtect")),400),("Weapon Durability",F(Get(hunter,"weaponProtect")),800),
 ("Legs Durability",F(Get(hunter,"legProtect")),700),("SkillSet Durability",F(Get(hunter,"skillProtect")),900),("Parts Repair",F(Get(hunter,"repairSpeed")),100)};
foreach(var (name,value,expected) in sheet)Near("Hunter-E Lv.3 "+name,value,expected,.01);
var arms=Get(hunter,"Arms");
Near("Hunter-E Gatling-3 AP",(int)Get(arms,"through"),35,0);
Near("Hunter-E sword AP",(int)Get(hunter,"BladeThrough"),85,0);
var siren=Suit(10003,1);
Near("Siren shotgun blast",(int)Get(Call(rules,"Arms",881701),"bomb")*12,480,0);
Near("Siren sword AP",(int)Get(siren,"BladeThrough"),105,0);

// Recorded rounds, read frame by frame. Every row: what fired, the plate it met, then the armour and the
// health lost per round and the health lost once the armour was gone.
foreach(var (name,live,through,part,share,thick,ap,hp,bare) in new (string,float,int,string,float,float,double,double,double)[]{
 ("Gatling-3 T35 on a stock Titan",63,35,"Chest",100,85,56.0,8.56,69.3),
 ("Gatling-3 T35 on a Titan M.A1",63,35,"Chest",100,88,55.0,8.38,69.3),
 ("Gatling-6 T25 on a Titan M.A1",53,25,"Chest",100,88,43.8,5.0,58.3),
 ("Gatling-3 T35 on a stock Hunter",63,35,"Chest",75,50,49.0,11.0,52.0),
 ("Gatling-6 T25 on a stock Hunter",53,25,"Chest",75,50,39.7,6.5,43.7),
 ("Rifle T110 on a 60 mm plate, chest",145,110,"Chest",68.5f,60,129,82,109.2),
 ("Rifle T110 on a 60 mm plate, arm",145,110,"Arm",68.5f,60,124,79,104.4),
 ("Rifle T125 on a 35 mm plate, chest",159,125,"Chest",121.7f,35,286,160,213.2),
 ("Rifle T125 on a 35 mm plate, arm",159,125,"Arm",121.7f,35,273,152.5,203.6),
 ("Gatling-6 T25 on a 122 mm plate",54,25,"Arm",98,122.7f,35,3.4,55.7)})
{
 var plate=Target(share,100,thick);
 var round=Resolve(Hit(live,0,through,part),plate,1000);
 Near(name+", armour",round.ap,ap,ap*.016);
 Near(name+", health",round.hp,hp,Math.Max(.12,hp*.016));
 Near(name+", bare hull",Resolve(Hit(live,0,through,part),plate,0).hp,bare,bare*.012);
}
var pellet=Resolve(Hit(39,40,30,"Chest"),Target(69,118,60),1000);
Near("Shotgun pellet, armour",pellet.ap,26,.8);
Near("Shotgun pellet, health with its explosive share",pellet.hp,51,1);
var shell=Resolve(Hit(0,170,0,"Chest"),Target(100,100,85),1600);
Near("37 mm shell on a stock Titan",shell.hp,170,.5);
Near("Shell explosion leaves the armour",shell.ap,0,0);
Near("40 mm shell on a stock Hunter, within the recorded two percent",Resolve(Hit(0,200,0,"Leg"),Target(75,120,50),1000).hp,235.3,5);
var stock=Suit(12001,1);
Near("Stock Titan plate, thickness",F(Get(stock,"Thickness")),85,0);
Near("Stock Titan plate, live share",F(Get(stock,"armorLive")),100,0);
var last=Resolve(Hit(145,0,110,"Chest"),Target(68.5f,118,60),39);
Near("The last armour points still count as a plate",last.hp,82,1.2);
Near("Shield energy per Gatling-6 round",(float)Call(rules,"ShieldCost",Hit(53,0,25,"Shield"),Call(rules,"Ability",525302)),6.28,.12);

// Live simulation.
void Begin(string mode,int chassis,int map)
{
 Call(field,"Hangar");
 Call(field,"ChooseChassis",chassis);
 Set(Get(field,"Profile"),"map",map);
 Call(field,"Select",Enum.Parse(T("Mode"),mode));
 Call(field,"Begin");
 Set(field,"ReadyTime",0f);
}
const float dt=1/60f;
Begin("Control",2,0);
var pilot=(Mech)Get(field,"Pilot");
float unit=F(Get(pilot,"Unit"));
var spec=Get(Get(pilot,"Profile"),"Spec");
void Drive(Vector3 move,bool boost=false,bool guard=false)=>Call(pilot,"Drive",move,0f,0f,boost,guard,dt);
void Strike(object hit)=>pilot.GetType().GetMethod("Take",flags).Invoke(pilot,new[]{hit});
Near("Powerstation scale",unit,.45,.0001);
Near("Match opening energy",F(Get(pilot,"Energy")),1,0);
Check("Spawn protection",(bool)Get(pilot,"Protected"),"five seconds");
for(int i=0;i<310;i++)Drive(Vector3.zero);
Check("Protection expires",!(bool)Get(pilot,"Protected"),"after 5.1 s");
var body=pilot.GetComponent<CharacterController>();
// Drive along a clear stretch and read the commanded speed.
float Speed()=>((Vector3)Get(pilot,"velocity")).magnitude/unit;
for(int i=0;i<60;i++)Drive(Vector3.forward);
Near("Walking speed in metres per second",Speed(),F(Get(Get(pilot,"Profile"),"Speed")),.05);
Drive(Vector3.forward,true);
for(int i=0;i<20;i++)Drive(Vector3.forward);
Near("Jet speed in metres per second",Speed(),F(Get(spec,"jetSpeed")),.05);
int frames=21;
while((int)Get(pilot,"Jets")==0 && frames<900){Drive(Vector3.zero);frames++;}
Near("Jet ready after recover and refresh",frames*dt,5,.06);

Call(pilot,"Respawn",false);
Near("Respawn energy",F(Get(pilot,"Energy")),.3,.0001);
Set(pilot,"protection",0f);
float hp=pilot.GetType().GetProperty("Hp",flags)!=null?F(Get(pilot,"Hp")):0,ap=F(Get(pilot,"Armor"));
Strike(Hit(0,650,0,"Leg"));
var legs=Enum.Parse(T("Module"),"Legs");
Check("First rocket leaves the legs working",!(bool)Call(pilot,"Broken",legs),$"durability {F(Call(pilot,"Durability",legs)):0.##}");
Strike(Hit(0,583,0,"Leg"));
Check("Second rocket breaks the legs",(bool)Call(pilot,"Broken",legs),"as recorded at 10:32");
Near("Rocket health loss",hp-F(Get(pilot,"Hp")),(650+583)*1.2,.5);
Near("Rocket armour loss",ap-F(Get(pilot,"Armor")),0,0);
frames=0;
while((bool)Call(pilot,"Broken",legs) && frames<1200)
{
 Drive(Vector3.forward);
 if(frames==60)Near("Broken legs hold the mech",Speed(),0,0);
 frames++;
}
Near("Leg repair time",frames*dt,F(Get(spec,"legProtect"))/F(Get(spec,"repairSpeed")),.05);
float worn=F(Get(pilot,"Armor"));
Strike(Hit(63,0,35,"Chest"));
worn=F(Get(pilot,"Armor"));
for(int i=0;i<900;i++)Drive(Vector3.zero);
Near("Armour does not recover on its own",F(Get(pilot,"Armor")),worn,0);
Call(pilot,"Restore",Enum.Parse(T("SupplyType"),"Health"),35f);
Check("Health box restores 35 percent",F(Get(pilot,"Hp"))>hp*.35f,$"{F(Get(pilot,"Hp")):0} of {hp:0}");

// Field supplies and objectives on every map.
foreach(var (mode,map,count,scale) in new[]{("Control",0,8,.45f),("Elimination",1,6,.46f),("Elimination",2,4,.45f),("Elimination",3,0,.45f),("Control",4,8,.43f),("Crystal",0,10,.43f),("TeamBattle",0,0,.45f)})
{
 Begin(mode,2,map);
 pilot=(Mech)Get(field,"Pilot");
 string name=mode+" on "+Get(field,"StageName");
 Near(name+" supplies",(int)Get(Get(field,"Supplies"),"Count"),count,0);
 Near(name+" scale",F(Get(pilot,"Unit")),scale,.0001);
 var arena=Get(field,"arena");
 if(mode=="Elimination")
 {
  var bases=Get(field,"Bases");
  foreach(string side in new[]{"Blue","Amber"})
  {
   var home=(Vector3)Get(Get(bases,side),"Home");
   float half=map==1?20*.46f:12*.45f;
   Check(name+" "+side+" pad",(bool)Call(arena,"Covers",home,home+Vector3.up*.2f) && !(bool)Call(arena,"Covers",home,home+new Vector3(half*1.5f,0,half*1.5f)),home.ToString("0.0"));
  }
 }
}

// Capture interruption, idle decay and the overtime fuse.
var rule=Get(field,"Rule");
Begin("Control",2,0);
rule=Get(field,"Rule");
var control=Activator.CreateInstance(T("ControlRules"),flags,null,new[]{rule},null);
Set(control,"Locked",0f);
var advance=T("ControlRules").GetMethods(flags).First(m=>m.Name=="Advance" && m.GetParameters().Length==6);
void Step(float t,int blue,int amber,int blueWork,int amberWork,bool end=false)=>advance.Invoke(control,new object[]{t,blue,amber,blueWork,amberWork,end});
Step(50/12f,1,0,1,0);
Near("One mech moves the marker by twelve percent a second",F(Get(control,"Capture")),.5,.001);
Step(6,1,0,0,0);
Near("A mech under fire does no capture work",F(Get(control,"Capture")),.5,.001);
for(int i=0;i<49;i++)Step(.1f,0,0,0,0);
Near("Work is kept for five seconds",F(Get(control,"Capture")),.5,.001);
for(int i=0;i<21;i++)Step(.1f,0,0,0,0);
Near("Then the marker runs back by twelve percent a second",F(Get(control,"Capture")),.5-.24,.013);
Step(30,1,0,1,0);
Step(.1f,1,1,1,1,true);
Check("Contested time-out starts overtime",(bool)Get(control,"Overtime"),"fuse "+F(Get(control,"Fuse")).ToString("0.0"));
frames=0;
while((bool)Get(control,"Overtime") && frames<200){Step(.1f,1,0,1,0,true);frames++;}
Near("Overtime fuse",frames*.1,8,.25);

// A recorded round on Griffin Mansion: the meter ran evenly from 3 to 99 percent through every fight on the
// point, a mech took about 17 s to turn it, and the holder lost it only at the far end of the bar.
Begin("Control",2,4);
rule=Get(field,"Rule");
Near("Griffin meter, seconds to 100 percent",F(Get(rule,"Total_time")),180,0);
control=Activator.CreateInstance(T("ControlRules"),flags,null,new[]{rule},null);
Set(control,"Locked",0f);
string Holder()=>Get(control,"Owner")?.ToString()??"none";
Step(8.3f,1,0,1,0);
Check("A free point is not taken before 8.3 s",Holder()=="none","owner "+Holder());
Step(.05f,1,0,1,0);
Check("A single mech takes a free point in 8.33 s",Holder()=="Blue","owner "+Holder());
double before=F(Get(control,"BlueScore"));
for(int i=0;i<100;i++)Step(.1f,1,1,1,1);
Near("Meter gain in ten contested seconds",F(Get(control,"BlueScore"))-before,10/1.8,.02);
int turned=0;
before=F(Get(control,"BlueScore"));
while(Holder()=="Blue" && turned<4000)
{
 Step(.01f,0,1,0,1);turned++;
 if(turned==1000)Check("The holder keeps the point past the middle of the bar",Holder()=="Blue" && F(Get(control,"Capture"))<0,$"marker {F(Get(control,"Capture")):0.00}");
}
Near("A single mech turns the point",turned*.01,16.67,.03);
Near("The holder gains until the last moment",F(Get(control,"BlueScore"))-before,16.67/1.8,.05);
turned=0;
while(Holder()=="Amber" && turned<4000){Step(.01f,3,0,3,0);turned++;}
Near("Three mechs turn it",turned*.01,200/(12*1.4),.03);
Step(20,0,1,0,1);
Set(control,"AmberScore",98.9f);
for(int i=0;i<30;i++)Step(.1f,1,1,1,1);
Check("An attacker on the point holds the meter at 99",F(Get(control,"AmberScore"))==99 && (bool)Get(control,"Overtime"),$"{F(Get(control,"AmberScore")):0.0}");
for(int i=0;i<160;i++)Step(.1f,1,1,1,1);
Check("The fuse stays full while an attacker stands there",F(Get(control,"FuseShare"))>.99f,$"{F(Get(control,"FuseShare")):0.00}");
for(int i=0;i<400 && Holder()=="Amber";i++)Step(.1f,2,0,2,0);
Check("Taking the point ends the overtime",Holder()=="Blue" && !(bool)Get(control,"Overtime") && F(Get(control,"AmberScore"))==99,"owner "+Holder());
Set(control,"BlueScore",98.95f);
for(int i=0;i<4;i++)Step(.1f,1,1,1,1);
Check("Second overtime",(bool)Get(control,"Overtime") && F(Get(control,"AmberScore"))==99,$"{F(Get(control,"BlueScore")):0.0} to {F(Get(control,"AmberScore")):0.0}");
turned=0;
object verdict=null;
while((bool)Get(control,"Overtime") && turned<200){verdict=advance.Invoke(control,new object[]{.1f,0,0,0,0,false});turned++;}
Near("The second fuse burns down",turned*.1,5,.15);
Check("A burnt fuse gives the round to the holder",verdict?.ToString()=="Victory" && F(Get(control,"BlueScore"))==100,$"{verdict}");

// A hunting base as recorded in youtube kSi41XHikEQ (1:24 to 1:42): three percent a second from the first moment, a pause of two
// seconds after a hit, and whole again at one blow five seconds after the last rival has left.
Begin("Elimination",1,2);
rule=Get(field,"Rule");
var pads=Get(field,"Bases");
var amberPad=Get(pads,"Amber");
var crew=((System.Collections.IList)Get(field,"units")).Cast<object>().ToList();
var raider=crew.First(m=>Get(m,"Team").ToString()=="Blue" && !(bool)Get(m,"Pilot"));
Vector3 far=(Vector3)Get(Get(pads,"Blue"),"Home")+Vector3.up*400;
foreach(var m in crew)((Component)m).transform.position=far;
Vector3 pad=(Vector3)Get(amberPad,"Home");
void Hold(object mech,Vector3 at){((Component)mech).transform.position=at;Set(mech,"damageAge",9f);}
object Work(float seconds){object v=null;for(float t=0;t<seconds-.001f;t+=.05f)v=Call(pads,"Advance",Get(field,"units"),.05f,false,field);return v;}
Hold(raider,pad);
Work(10);
Near("A single mech takes three percent of a base every second",F(Get(amberPad,"Taken")),.3,.002);
Set(raider,"damageAge",0f);
Work(1.9f);
Near("A hit stops the work",F(Get(amberPad,"Taken")),.3,.002);
Hold(raider,far);
Work(4.9f);
Near("An abandoned base keeps its state for five seconds",F(Get(amberPad,"Taken")),.3,.002);
Work(.3f);
Near("Then it is whole again at one blow",F(Get(amberPad,"Taken")),0,0);
Hold(raider,pad);
Work(33.2f);
Check("The base stands for 33.2 s",F(Get(amberPad,"Taken"))<1,F(Get(amberPad,"Taken")).ToString("0.000"));
verdict=Work(.3f);
Check("It falls after 33.3 s and the round is won",verdict?.ToString()=="Victory",verdict+"");
Call(pads,"ResetRound");
var pack=crew.Where(m=>Get(m,"Team").ToString()=="Blue").Take(4).ToList();
foreach(var m in pack)Hold(m,pad);
Work(5);
Near("Three or more mechs take 5.4 percent",F(Get(amberPad,"Taken")),.27,.002);
var guard=crew.First(m=>Get(m,"Team").ToString()=="Amber");
Hold(guard,pad);
Work(3);
Near("A defender on the base stops them",F(Get(amberPad,"Taken")),.27,.002);
Call(pads,"ResetRound");

// The points besides the kills, from the sheets of the recorded matches: nine for a free point, seventeen for one the rivals held.
var worker=raider;
Set(worker,"Objective",0f);
for(float t=0;t<8.33f;t+=.01f)Call(worker,"Toil",.01f);
Near("Points for a free point",F(Get(worker,"Objective")),9,0);
Call(worker,"Toil",0f);
Set(worker,"Objective",0f);
for(float t=0;t<16.66f;t+=.01f)Call(worker,"Toil",.01f);
Near("Points for a point the rivals held",F(Get(worker,"Objective")),17,0);
Set(worker,"Objective",0f);
Call(field,"Award",Enum.Parse(T("Verdict"),"Victory"),(int)Get(T("FieldGame"),"RoundPoints"));
Check("A won round is worth thirty points to every winner and nothing to the losers",F(Get(worker,"Objective"))==30 && F(Get(guard,"Objective"))==0,
 F(Get(worker,"Objective"))+" and "+F(Get(guard,"Objective")));

// Twenty-seven result pages of one pilot (youtube playlist of AlphaSky, episodes 7 to 34) and four of team matches (youtube
// Zp4gmePZYag, WjhQOoGO9bA, td0i24S5TK0, A23S2VoOLRY, the last one joined 87 of 508 s late): rule, seconds, the decided share of the match, kills, assists, gold and experience. Matches the rival
// left early count only with the rounds won until then.
var sheets=new (int rule,float time,float share,int kills,int helped,int gold,int xp)[]{
 (25001,377,1,7,0,163,218),(27005,600,13/30f,13,0,98,177),(27001,370,8/30f,8,0,62,114),(25005,231,1,5,0,123,164),(25005,178,0,4,0,13,39),
 (25005,250,1,5,0,132,173),(25003,113,1,3,0,62,86),(25003,199,1,3,0,102,129),(25008,110,0,4,0,13,40),(27005,600,17/30f,17,0,126,223),
 (25001,216,.5f,4,0,63,93),(25005,204,0,7,0,22,67),(25003,87,1,3,0,50,73),(25003,192,2/3f,2,0,-1,84),(25008,212,1,3,0,-1,135),
 (25003,117,1,3,0,64,88),(25001,72,0,1,0,3,10),(25003,98,1,3,0,55,78),(25008,306,1,6,0,162,211),(25003,151,1,3,0,80,105),
 (25005,232,1,7,0,131,183),(25003,104,1,3,0,58,81),(25003,121,1,3,0,66,90),(25005,280,0,8,0,26,76),(25005,250,1,4,0,129,164),
 (25001,282,.5f,5,0,82,119),(27001,365,7/30f,7,0,54,101),(25008,480,1,17,4,189,291),(25008,480,1,15,8,185,279),
 (25001,480,1,15,4,185,278),(25001,508,.83f,8,2,143,202)};
int worst=0;string where="";
foreach(var s in sheets)
{
 var paid=((int gold,int xp))Call(T("HangarProfile"),"Purse",Call(T("Arsenal"),"Purse",s.rule),true,s.time,s.share,s.kills,s.helped);
 int off=Math.Max(s.gold<0?0:Math.Abs(paid.gold-s.gold),Math.Abs(paid.xp-s.xp));
 if(off>worst){worst=off;where=$"{s.kills} kills in {s.time} s: {paid} for {s.gold}, {s.xp}";}
}
Check("Gold and experience of "+sheets.Length+" recorded matches within a point",worst<=1,"worst "+worst+", "+where);
var lost=((int gold,int xp))Call(T("HangarProfile"),"Purse",Call(T("Arsenal"),"Purse",25005),false,422f,.7f,10,1);
Check("Gold and experience of the recorded loss",lost==(77,125),lost+"");

// Sheets of the two team matches of the crystals: kills, combo points, assists, delivered and returned crystals.
int Sheet(int kills,int combo,int helped,int own,int team,int back,bool won)
{
 Set(worker,"Kills",kills);Set(worker,"combo",combo);Set(worker,"Assists",helped);
 Set(worker,"Objective",(float)(20*own+10*team+15*back+(won?35:0)));
 return (int)Get(worker,"Score");
}
int[] sums={Sheet(3,1,1,0,0,0,false),Sheet(8,2,8,0,0,0,false),Sheet(5,1,5,0,0,1,false),Sheet(1,0,3,0,1,0,true),Sheet(7,1,5,0,1,0,true),Sheet(1,0,3,0,2,0,true)};
Check("Scores of six pilots of the team matches",sums.SequenceEqual(new[]{36,122,91,70,141,80}),string.Join(" ",sums));
Call(field,"Hangar");
// What a round leaves behind, after AAmmo, AAmmoTrail, ACannon, AMechLauncher and AProjectile of the client.
{
 Begin("TeamBattle",2,0);
 pilot=(Mech)Get(field,"Pilot");
 unit=F(Get(pilot,"Unit"));
 var effects=Get(field,"effects");
 var effectType=effects.GetType();
 var options=Get(T("Options"),"Now");
 bool trail=(bool)Get(options,"trail");
 var row=Get(pilot,"Profile");
 var before=Get(row,"Spec");
 var guns=((Array)Get(Get(T("Arsenal"),"All"),"guns")).Cast<object>().ToArray();
 object Gun(int family)=>guns.First(g=>(int)Get(g,"unlockWeapon")/100==family);
 var advance=effectType.GetMethods(flags).First(m=>m.Name=="Advance" && !m.IsStatic);
 void Step(float seconds)=>advance.Invoke(effects,new object[]{field,seconds});
 Near("Tracer speed",F(Get(effectType,"TracerSpeed")),366.667,.01);
 Near("A tracer runs 110 metres in .3 seconds",F(Get(effectType,"TracerSpeed"))*F(Get(effectType,"TracerTime")),110,.01);
 var table=new[]{(8811,21,"",""),(8812,20,"",""),(8817,19,"",""),(8820,23,"paodan_jipao","P_JipaoBomb01"),(8826,23,"paodan_jipao","P_JipaoBomb"),
  (8813,19,"paodan_jianong","P_RpgBombHigh"),(8839,19,"paodan_jianong","P_RpgBombHigh"),(8828,19,"PaoDan_LiuDan","P_ElectricBallBOMB")};
 Check("Every family of guns has its flash, shell and blast",table.All(r=>(int)Get(Gun(r.Item1),"Flash")==r.Item2 &&
  (r.Item3=="" || (string)Get(Gun(r.Item1),"Shell")==r.Item3 && (string)Get(Gun(r.Item1),"Blast")==r.Item4)),table.Length+" families");
 var lives=new List<string>();
 foreach(string name in new[]{"P_JipaoBomb01","P_JipaoBomb","P_RpgBombHigh","P_ElectricBallBOMB","P_HuojiandanBomb","P_XuanfuBomb"})
  foreach(var part in Resources.Load<GameObject>("Combat760/Fx/"+name).GetComponentsInChildren<ParticleSystem>(true))
   if(part.main.startLifetime.constantMax>1.0001f)lives.Add(name+"/"+part.name);
 Check("No blast outlives its second",lives.Count==0,string.Join(", ",lives));
 // Shells high above the map, where nothing stops them.
 var sky=pilot.transform.position+Vector3.up*500;
 void Fly(object spec,bool rocket,float seconds,out Vector3 place,out int flying)
 {
  Call(effects,"Clear");
  Set(row,"Spec",spec);
  Call(effects,"Launch",pilot,sky,sky+Vector3.forward*100,rocket,null);
  for(float t=0;t<seconds-.0001f;t+=.01f)Step(.01f);
  var shot=((System.Collections.IList)Get(effects,"missiles")).Cast<object>().First(q=>(string)Get(q,"Shape")==(rocket?"paodan_huojiandan":(string)Get(spec,"Shell")));
  place=(((Transform)Get(shot,"Model")).position-sky)/unit;
  flying=(int)Get(effects,"Flying");
 }
 Fly(Gun(8813),false,.5f,out var at,out _);
 double rise=.015/Math.Sqrt(1+.015*.015);
 Near("90 mm shell after half a second, metres ahead",at.z,95/Math.Sqrt(1+.015*.015),.1);
 Near("90 mm shell after half a second, metres above the line",at.y,rise*95-.5*9.8*.25,.01);
 Fly(Gun(8828),false,.5f,out at,out _);
 Check("The ball of the howitzer flies straight at 120 metres a second",Math.Abs(at.z-60)<.1 && Math.Abs(at.y)<.01,$"{at.z:0.00} ahead, {at.y:0.00} up");
 Fly(Gun(8820),false,1.4f,out at,out int still);
 Fly(Gun(8820),false,1.55f,out _,out int gone);
 Check("A shell bursts by itself after a second and a half",still==1 && gone==0 && Math.Abs(at.z-420)<1,$"{at.z:0} metres at 1.4 s");
 var carrier=Enumerable.Range(0,8).Select(c=>Call(Get(field,"Profile"),"Equipped",c)).First(q=>(int)Get(q,"skillType")==2);
 Fly(carrier,true,.5f,out at,out _);
 Near("Rocket after half a second",at.magnitude,75,.2);
 // Marks and tracers of a shotgun, from the cockpit and from another mech.
 int Holes()=>((Array)Get(effects,"holes")).Cast<object>().Count(h=>(float)h.GetType().GetField("Item2").GetValue(h)>0);
 var shotgun=Gun(8817);
 int pellets=(int)Get(shotgun,"bulletPerShoot");
 Call(effects,"Clear");
 Set(row,"Spec",shotgun);
 Set(options,"trail",true);
 var eyes=((Camera)Get(field,"eye")).transform;
 eyes.rotation=Quaternion.LookRotation(pilot.transform.forward+Vector3.down*.25f);
 Call(field,"FireRound",pilot,eyes.position,eyes.forward,0f);
 int marks=Holes(),own=(int)Get(effects,"Tracers");
 Check("Six of the pellets of a shotgun leave a mark",marks==6 && pellets>6,$"{marks} of {pellets}");
 Check("The own gun shows no tracers in the cockpit",own==0,own.ToString());
 var other=((System.Collections.IEnumerable)Get(field,"units")).Cast<Mech>().First(u=>u!=pilot);
 var theirs=Get(other,"Profile");
 var old=Get(theirs,"Spec");
 Set(theirs,"Spec",shotgun);
 Call(effects,"Clear");
 Call(field,"FireRound",other,(Vector3)Get(other,"Eye"),other.transform.forward,0f);
 int seen=(int)Get(effects,"Tracers");
 Set(options,"trail",false);
 Call(effects,"Clear");
 Call(field,"FireRound",other,(Vector3)Get(other,"Eye"),other.transform.forward,0f);
 int hidden=(int)Get(effects,"Tracers")+Holes();
 Check("Another mech draws up to six tracers when the option asks for them",seen>0 && seen<=6,seen.ToString());
 Check("Without the option the rounds of others leave nothing",hidden==0,hidden.ToString());
 Set(theirs,"Spec",old);
 Set(row,"Spec",before);
 Set(options,"trail",trail);
 Call(effects,"Clear");
 Call(field,"Hangar");
}
// Skills that the pilot ends at will, and mines.
{
 object Suited(int kind)
 {
  var skill=((Array)Get(Get(T("UpgradeGear"),"All"),"skills")).Cast<object>().First(q=>(int)Get(q,"skillType")==kind);
  var suit=((Array)Get(Get(T("Archive49"),"Data"),"fits")).Cast<object>().First(q=>(int)Get(q,"tier")==(int)Get(skill,"skillTier"));
  return Call(suit,"WithSkill",skill);
 }
 Begin("TeamBattle",2,0);
 pilot=(Mech)Get(field,"Pilot");
 unit=F(Get(pilot,"Unit"));
 var row=Get(pilot,"Profile");
 var before=Get(row,"Spec");
 foreach(var (kind,label) in new[]{(4,"Camouflage"),(1,"Flight"),(3,"Shield")})
 {
  Call(pilot,"Respawn",true);
  Set(pilot,"protection",0f);
  Set(row,"Spec",Suited(kind));
  Set(pilot,"Energy",1f);
  bool began=(bool)Call(pilot,"Special") && (bool)Get(pilot,"SkillActive");
  for(int i=0;i<30;i++)Drive(Vector3.zero);
  float left=F(Get(pilot,"Energy"));
  bool ended=(bool)Call(pilot,"Special") && !(bool)Get(pilot,"SkillActive");
  Check(label+" ends at the second press and keeps its energy",began && ended && F(Get(pilot,"Energy"))==left && left>.3f,$"{left:0.00} left");
  Set(pilot,"Energy",1f);
  Check(label+" can start again at once",(bool)Call(pilot,"Special") && (bool)Get(pilot,"SkillActive"),"");
  Call(pilot,"StopSkill");
 }
 // Mines under the crosshair.
 Call(pilot,"Respawn",true);
 var miner=Suited(7);
 Set(row,"Spec",miner);
 var effects=Get(field,"effects");
 var eyes=pilot.transform.position+Vector3.up*4.6f*unit;
 Vector3 Down(float metres,Vector3 way)=>(way*metres*unit+Vector3.down*4.6f*unit).normalized;
 Vector3 open=Enumerable.Range(0,36).Select(a=>Quaternion.Euler(0,a*10,0)*Vector3.forward)
  .OrderByDescending(d=>Physics.Raycast(eyes+Vector3.down*3*unit,d,out var w,60*unit,1<<10)?w.distance:60*unit).First();
 var laid=(System.Collections.IList)Get(field,"deployments");
 laid.Clear();
 Call(field,"Deploy",pilot,eyes,Down(12,open));
 var own=((Transform)Get(laid[0],"model"));
 float away=Vector3.ProjectOnPlane(own.position-eyes,Vector3.up).magnitude/unit;
 Check("A mine goes to the floor under the crosshair",Math.Abs(away-12)<1.6,$"{away:0.0} metres for 12");
 var probe=field.GetType().GetMethod("Installs",flags);
 Check("Nothing to install on a wall or in the air",!(bool)probe.Invoke(field,new object[]{pilot,eyes,Vector3.up,null}) && !(bool)probe.Invoke(field,new object[]{pilot,eyes,Down(40,open),null}),"up, and 40 metres away");
 var enemy=((System.Collections.IEnumerable)Get(field,"units")).Cast<Mech>().First(u=>!Get(u,"Team").Equals(Get(pilot,"Team")));
 var theirs=Get(enemy,"Profile");
 var old=Get(theirs,"Spec");
 Set(theirs,"Spec",miner);
 Call(field,"Deploy",enemy,eyes,Down(16,open));
 var foreign=(Transform)Get(laid[1],"model");
 Check("Own mines carry green lamps, enemy mines red ones",own.Find("Own mine") && foreign.Find("Enemy mine"),"");
 own.gameObject.SetActive(true);foreign.gameObject.SetActive(true);
 var shoot=field.GetType().GetMethod("ShootMines",flags);
 void At(Transform mine)=>shoot.Invoke(field,new object[]{pilot,eyes,(mine.position-eyes).normalized,Vector3.Distance(eyes,mine.position)});
 At(own);
 bool kept=laid.Count==2;
 At(foreign);
 Check("A round clears an enemy mine and spares the own one",kept && laid.Count==1 && Get(laid[0],"owner")==(object)pilot,laid.Count+" left");
 Set(theirs,"Spec",old);
 // Six floating grenades anywhere in the upper half of a ball of five metres.
 laid.Clear();
 Set(row,"Spec",Suited(6));
 Call(field,"Deploy",pilot,eyes,open);
 var spots=laid.Cast<object>().Select(d=>(((Transform)Get(d,"model")).position-pilot.transform.position)/unit).ToArray();
 Check("Floating grenades spread within five metres",spots.Length==6 && spots.All(v=>v.magnitude<5.5f && v.y>=-.05f),string.Join(" ",spots.Select(v=>v.magnitude.ToString("0.0"))));
 // Shells fly to the crosshair however wide it has opened.
 Call(effects,"Clear");
 Set(row,"Spec",((Array)Get(Get(T("Arsenal"),"All"),"guns")).Cast<object>().First(g=>(int)Get(g,"unlockWeapon")/100==8828));
 var ways=new List<Vector3>();
 for(int i=0;i<4;i++)Call(field,"FireRound",pilot,eyes,open,40f);
 foreach(var shot in (System.Collections.IList)Get(effects,"missiles"))if(F(Get(shot,"Left"))>0)ways.Add(((Vector3)Get(shot,"Velocity")).normalized);
 Check("Shells do not scatter",ways.Count==4 && ways.All(v=>Vector3.Angle(v,ways[0])<.01f),ways.Count+" shells");
 Call(effects,"Clear");
 Set(row,"Spec",before);
 Call(field,"Hangar");
}
// The wheel brings the other team into the score sheet.
{
 Begin("TeamBattle",2,0);
 var hud=Get(field,"hud");
 Call(hud,"Peek",true);
 var list=((RectTransform)Get(hud,"sheetRoot")).GetComponentInChildren<UnityEngine.UI.ScrollRect>();
 float top=list.content.anchoredPosition.y,most=list.content.rect.height-list.viewport.rect.height;
 Call(hud,"Roll",-1f);
 float notch=list.content.anchoredPosition.y;
 for(int i=0;i<6;i++)Call(hud,"Roll",-1f);
 float end=list.content.anchoredPosition.y;
 for(int i=0;i<9;i++)Call(hud,"Roll",1f);
 Check("The wheel moves the score sheet from team to team",top==0 && notch==120 && Math.Abs(end-most)<.5f && most>270 && list.content.anchoredPosition.y==0,$"{notch:0} a notch, {end:0} of {most:0}");
 Call(hud,"Peek",false);
 Call(field,"Hangar");
}
log.Add($"{log.Count(x=>x.StartsWith("PASS"))} passed, {failed} failed");
File.WriteAllLines(Path.GetFullPath("../MechanicsChecks.txt"),log);
string.Join("\n",log)
