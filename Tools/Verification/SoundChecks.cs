using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using MechFront;
// Listens to short matches and compares what is heard with the rules of client 4.9.18 (Logs/Mechanics-0.14.0.md).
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
void Check(string name,bool ok,string detail){log.Add((ok?"PASS  ":"FAIL  ")+name+"   "+detail);if(!ok)failed++;}
void Near(string name,double actual,double expected,double tolerance)=>
 Check(name,Math.Abs(actual-expected)<=tolerance,$"{actual:0.###}   expected {expected:0.###} ± {tolerance:0.###}");
float F(object o)=>Convert.ToSingle(o);


var profile=Get(field,"Profile");
int keep=(int)Get(profile,"selected"),keepMap=(int)Get(profile,"map");
var sounds=Get(field,"sounds");
var heard=new List<string>();
Set(sounds,"Heard",(Action<string>)(s=>heard.Add(s)));
int Count(string s)=>heard.Count(x=>x==s);
void Start(string mode,int map,int id=2)
{
 Call(field,"Hangar");
 Call(field,"ChooseChassis",id);
 Set(profile,"map",map);
 Call(field,"Select",Enum.Parse(T("Mode"),mode));
 heard.Clear();
 Call(field,"Begin");
}
void Open(){Call(field,"SetPicker",false);Set(field,"ReadyTime",0f);Call(field,"Open");}
var units=(System.Collections.IList)Get(field,"units");
object Pilot()=>Get(field,"Pilot");
object Foe(int n)=>units.Cast<object>().Where(u=>Get(u,"Team").ToString()=="Amber").ElementAt(n);
object Friend(int n)=>units.Cast<object>().Where(u=>Get(u,"Team").ToString()=="Blue" && u!=Pilot()).ElementAt(n);
void Place(object mech,Vector3 at)
{
 var body=((Component)mech).GetComponent<CharacterController>();
 body.enabled=false;((Component)mech).transform.position=at;body.enabled=true;
 Physics.SyncTransforms();
}
object Hit(float live,string part)
{
 object hit=Activator.CreateInstance(T("Hit"));
 Set(hit,"Live",live);Set(hit,"Through",10000);
 Set(hit,"Part",Enum.Parse(T("HitPart"),part));
 return hit;
}
void Bare(object mech){Set(mech,"protection",0f);Set(mech,"Armor",0f);}

try
{
 // --- The start of a round
 Start("Control",0);
 Check("The time before a round is silent",!heard.Any(s=>s.StartsWith("music") || s=="flat countdown"),string.Join(", ",heard.Distinct().Take(6)));
 heard.Clear();Open();
 Check("A capture round opens with the call and the opening bars",Count("call game_start")==1 && Count("music bgm_intro")==1,string.Join(", ",heard));
 for(int i=0;i<19;i++)Call(sounds,"Advance",.1f);
 bool early=heard.Contains("music bgm_loop");
 for(int i=0;i<3;i++)Call(sounds,"Advance",.1f);
 Check("The loop follows after two seconds",!early && Count("music bgm_loop")==1,"");
 // --- The lock of the point: 25 seconds, the countdown five seconds before its end
 var control=Get(field,"Control");
 float wait=F(Get(control,"Locked")),at=-1;
 for(int i=0;i<300 && at<0;i++){Call(field,"UpdateControl",.1f);if(heard.Contains("flat countdown"))at=wait-F(Get(control,"Locked"));}
 Near("The countdown sounds twenty seconds into the round",at,20,.11);
 // --- The point
 for(int i=0;i<80;i++)Call(field,"UpdateControl",.1f);
 foreach(var u in units)Place(u,(Vector3)Get(Get(field,"arena"),"BlueBase"));
 heard.Clear();
 var spot=(Vector3)Get(Get(field,"arena"),"Point");
 Place(Pilot(),spot+Vector3.up*.2f);
 for(int i=0;i<10;i++)Call(field,"UpdateControl",.1f);
 Check("Taking the point sounds for as long as it lasts",Count("loop occupy")>=1,string.Join(", ",heard.Distinct()));
 for(int i=0;i<200 && !heard.Contains("call occ_success");i++)Call(field,"UpdateControl",.1f);
 Check("The own side hears its success",Count("call occ_success")==1,string.Join(", ",heard.Distinct()));
 Place(Pilot(),(Vector3)Get(Get(field,"arena"),"BlueBase"));
 heard.Clear();
 var enemy=Foe(0);Place(enemy,spot+Vector3.up*.2f);
 for(int i=0;i<300 && F(Get(control,"Capture"))>-.3f;i++)Call(field,"UpdateControl",.1f);
 bool quiet=!heard.Contains("loop warning");
 Place(Pilot(),spot+Vector3.up*.2f+Vector3.right*3);
 Call(field,"UpdateControl",.1f);
 Check("The warning starts with the next change once the enemy is past the middle",quiet && Count("loop warning")==1,"marker at "+F(Get(control,"Capture")).ToString("0.00")+", "+string.Join(", ",heard.Distinct()));
 Place(enemy,(Vector3)Get(Get(field,"arena"),"AmberBase"));
 Call(field,"UpdateControl",.1f);
 Check("Pushing the marker back sounds like taking the point",heard.Contains("loop occupy"),"");
 // --- The last thirty seconds
 heard.Clear();
 Set(field,"Clock",30.5f);Call(field,"Hear",.01f);bool soon=heard.Contains("music bgm_addtime");
 Set(field,"Clock",29.9f);Call(field,"Hear",.01f);
 Check("The last thirty seconds have their own music",!soon && Count("music bgm_addtime")==1,"");

 // --- A team battle has no call and no music
 Start("TeamBattle",4);heard.Clear();Open();
 for(int i=0;i<30;i++)Call(sounds,"Advance",.1f);
 Check("A team battle opens without a call and without music",!heard.Any(s=>s.StartsWith("music") || s=="call game_start"),string.Join(", ",heard.Distinct().Take(8)));
 // --- Hits
 var pilot=Pilot();var foe=Foe(0);var other=Foe(1);var friend=Friend(0);
 var here=((Component)pilot).transform.position;
 Place(foe,here+((Component)pilot).transform.forward*4);Bare(foe);Bare(pilot);Bare(other);Bare(friend);
 heard.Clear();Call(field,"HurtMech",pilot,foe,Hit(20,"Chest"));
 Check("A hit on another mech is heard where it lands",Count("near hitmech")==1 && !heard.Contains("flat hitmech"),string.Join(", ",heard));
 heard.Clear();Call(field,"HurtMech",pilot,foe,Hit(20,"Head"));
 Check("A hit on its cockpit has a sound of its own",Count("near headshootmech")==1,string.Join(", ",heard));
 heard.Clear();Call(field,"HurtMech",foe,pilot,Hit(20,"Chest"));
 Check("The pilot hears the own hits flat",Count("flat hitmech")==1,string.Join(", ",heard));
 Place(other,here+Vector3.forward*200);
 heard.Clear();Call(field,"HurtMech",friend,other,Hit(20,"Chest"));
 Check("Nothing is heard from beyond thirty metres",heard.Count==0,string.Join(", ",heard));
 // --- Kills
 heard.Clear();Bare(other);Call(field,"HurtMech",friend,other,Hit(1e6f,"Chest"));
 Check("Everybody hears the kill of a comrade, however far",Count("call kill")==1 && !heard.Any(s=>s.Contains("effect_kill")),string.Join(", ",heard));
 heard.Clear();var third=Foe(2);Bare(third);Call(field,"HurtMech",friend,third,Hit(1e6f,"Chest"));
 Check("The run of the killer is counted aloud",Count("call kill_2")==1,string.Join(", ",heard));
 heard.Clear();var fourth=Foe(3);Bare(fourth);Call(field,"HurtMech",pilot,fourth,Hit(1e6f,"Chest"));
 Check("The own kill adds its short sound",Count("call kill")==1 && Count("flat effect_kill")==1,string.Join(", ",heard));
 heard.Clear();Call(field,"Update");
 Check("Other mechs break down without a sound",!heard.Contains("flat mech_death"),string.Join(", ",heard.Distinct()));
 heard.Clear();Bare(pilot);Call(field,"HurtMech",foe,pilot,Hit(1e6f,"Chest"));Call(field,"Update");
 Check("The own end is heard",Count("flat mech_death")==1 && Count("call kill")==1,string.Join(", ",heard.Distinct()));

 // --- Steps
 Start("TeamBattle",0);Open();
 pilot=Pilot();
 foreach(var u in units)if(u!=pilot)Place(u,new Vector3(0,-500,0));
 var spec=Get(Get(pilot,"Profile"),"Spec");float beat=F(Get(spec,"stepSeconds"));
 heard.Clear();
 float first=-1;int steps=0;
 for(int i=0;i<200;i++)
 {
  Set(pilot,"Stride",i<150?1f:0f);
  Call(sounds,"Advance",.02f);Call(sounds,"Walk",pilot);
  int now=Count("step own");
  if(now>steps && first<0)first=(i+1)*.02f;
  steps=now;
 }
 Near("The first step comes after one beat",first,beat,.05);
 Near("One step per beat, none while standing",steps,Math.Floor(3/beat),1);

 // --- Jets: Warrior.MechaJet plays the clip at the place of the launch, for the pilot too
 Set(pilot,"boot",0f);
 heard.Clear();
 Call(sounds,"Walk",pilot);
 bool calm=!heard.Contains("near mech_jet");
 int before=(int)Get(pilot,"Jets");
 Call(pilot,"Launch");
 Call(sounds,"Walk",pilot);Call(sounds,"Walk",pilot);
 Check("Every jet is heard once where it starts",calm && Count("near mech_jet")==1 && (int)Get(pilot,"Jets")==before-1,string.Join(", ",heard));
 Set(pilot,"Boosting",false);

 // --- The two skills that last
 foreach(var (name,type,clip) in new[]{("flight",1,"mech_fly"),("camouflage",4,"mech_fade")})
 {
  var frames=(Array)Get(T("Chassis"),"Standard");
  int frame=Enumerable.Range(0,frames.Length).First(i=>(int)Get(Get(frames.GetValue(i),"Spec"),"skillType")==type);
  Start("TeamBattle",0,frame);Open();
  pilot=Pilot();
  Set(pilot,"boot",0f);Set(pilot,"Energy",1f);
  var kit=Get(Get(pilot,"Profile"),"Spec");
  heard.Clear();
  bool on=(bool)Call(pilot,"Special");
  Call(field,"Deploy",pilot,Vector3.zero,Vector3.forward);
  float lasts=F(Get(pilot,"Energy"))*F(Get(kit,"maxEn"))/F(Get(kit,"lossEnPerSec"));
  bool began=on && Count("skill "+clip)==1;
  float ended=-1;
  // The pilot ends it after a second.
  for(int i=1;i<=900 && ended<0;i++)
  {
   if(i==50)Call(pilot,"StopSkill");
   Call(sounds,"Advance",.02f);Call(sounds,"Walk",pilot);
   if(heard.Contains("hush "+clip))ended=i*.02f;
  }
  if(type==1)Check("The booster falls silent as soon as it is switched off",began && Math.Abs(ended-1)<.05f,$"after {ended:0.00} s of {lasts:0.00}, {string.Join(", ",heard.Distinct())}");
  else Check("The camouflage hums on for the time of its energy",began && Math.Abs(ended-Math.Max(lasts,2.01f))<.1f,$"after {ended:0.00} s, energy for {lasts:0.00}, {string.Join(", ",heard.Distinct())}");
 }

 // --- Supplies
 heard.Clear();
 foreach(var kind in Enum.GetValues(T("SupplyType")))Call(field,"Supplied",pilot,kind);
 Check("Every supply box has the same sound",Count("flat pick_item")==Enum.GetValues(T("SupplyType")).Length && heard.Count==Count("flat pick_item"),string.Join(", ",heard));

 // --- Crystals
 Start("Crystal",6);Open();
 pilot=Pilot();
 var bases=Get(field,"Bases");
 var prize=Get(bases,"Amber");
 heard.Clear();
 Set(prize,"Carrier",pilot);Call(field,"Hear",.01f);
 Check("The crystal hums on the back of the pilot",heard.Contains("loop crystal_on"),string.Join(", ",heard));
 Set(prize,"Carrier",null);

 // --- The mission against the recording of March 2023 (youtube uIOk3ghnHEM)
 int level=(int)Get(profile,"difficulty");
 Set(profile,"difficulty",0);
 Start("Dragon",0);
 var raid=Get(field,"Raid");pilot=Pilot();
 var foes=(System.Collections.IList)Get(raid,"enemies");
 Check("The mission opens with its own music",heard.Contains("music bgm_dragon_combat"),string.Join(", ",heard));
 for(int i=0;i<200;i++)Call(raid,"Advance",.05f);
 for(int i=0;i<9000 && F(Get(raid,"transition"))<0;i++)
 {
  Set(pilot,"protection",9f);Call(raid,"Advance",.05f);
  while(foes.Count>0)Call(raid,"Strike",foes[0],1e9f);
 }
 heard.Clear();
 float film=-1,fight=-1,siren=-1;
 for(int i=1;i<=520;i++)
 {
  Set(pilot,"protection",9f);Call(raid,"Advance",.05f);
  if(film<0 && heard.Contains("film dragon_show"))film=i*.05f;
  if(fight<0 && heard.Contains("music bgm_dragon_boss"))fight=i*.05f;
  if(siren<0 && heard.Contains("call boss_warning"))siren=i*.05f;
 }
 Check("The battle music goes on through the film, the roar starts with it",Math.Abs(film-15.05)<.2 && fight>film,$"roar at {film:0.00} s, music at {fight:0.00} s");
 Near("The music of the dragon starts with the fight",fight-film,8.52,.12);
 Near("The siren comes with the birth of the dragon",siren-fight,1.05,.12);
 heard.Clear();
 var dragon=Get(field,"Dragon");
 var root=(Transform)Get(dragon,"Root");
 Call(sounds,"Flight",root,.5f);Call(sounds,"Flight",root,.5f);
 Check("Its wings beat in one unbroken loop",Count("loop dragon_flyidle")==1,string.Join(", ",heard));
 heard.Clear();
 var kinds=new List<int>();
 foreach(var skill in (Array)Get(Get(T("DragonScript"),"Data"),"skills"))
 {
  if(kinds.Contains((int)Get(skill,"kind")))continue;
  kinds.Add((int)Get(skill,"kind"));
  Call(dragon,"Begin",pilot,field,skill);
  for(int i=0;i<160;i++){Set(pilot,"protection",9f);Call(dragon,"Update",field,pilot,.05f);}
 }
 Check("Its attacks do not roar",!heard.Any(s=>s.Contains("dragon_")),kinds.Count+" kinds: "+string.Join(", ",heard.Distinct()));
 Set(profile,"difficulty",level);

 // --- Nothing of the table that the client never plays
 var dead=new[]{"pickhp","pickarmor","pickskill","engine_light","engine_middle","engine_heavy","danger_light","danger_middle","danger_heavy","mech_turn","shield_destroy","mech_assassin_start"};
 var clips=(System.Collections.IDictionary)Get(sounds,"clips");
 Check("Sounds that the client has but never plays stay silent",!heard.Any(s=>dead.Any(d=>s.EndsWith(d))),"");
}
catch(Exception e){Check("Script",false,(e.InnerException??e).ToString());}
Set(sounds,"Heard",null);
Set(profile,"map",keepMap);
Call(field,"Hangar");
Call(field,"ChooseChassis",keep);
log.Add((log.Count(x=>x.StartsWith("PASS")))+" passed, "+failed+" failed");
return string.Join("\n",log);
