using System;
using System.Linq;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using MechFront;
// Plays complete matches with the nine bots at several times real speed and writes one line per match.
// The piloted mech gets no input. The solo raid is covered by RaidRun and OwnedRaidRun.
var field=UnityEngine.Object.FindAnyObjectByType<FieldGame>();
AudioListener.volume=0f;
var asm=field.GetType().Assembly;
BindingFlags flags=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
Type T(string n)=>asm.GetType("MechFront."+n);
var cache=new Dictionary<(Type,string),Func<object,object>>();
object Get(object owner,string key)
{
 var type=owner as Type ?? owner.GetType();
 if(!cache.TryGetValue((type,key),out var read))
 {
  var f=type.GetField(key,flags);
  var p=type.GetProperty(key,flags);
  if(f==null && p==null)throw new Exception("No member "+key+" on "+type.Name);
  read=f!=null?o=>f.GetValue(o):o=>p.GetValue(o);
  cache[(type,key)]=read;
 }
 return read(owner is Type?null:owner);
}
void Set(object owner,string key,object val)
{
 var f=owner.GetType().GetField(key,flags);
 if(f!=null)f.SetValue(owner,val);
 else owner.GetType().GetProperty(key,flags).SetValue(owner,val);
}
object Call(object owner,string key,params object[] args)=>
 owner.GetType().GetMethods(flags).First(x=>x.Name==key && x.GetParameters().Length==args.Length).Invoke(owner,args);
var profile=Get(field,"Profile");
var saved=JsonUtility.ToJson(profile);
var report=Path.GetFullPath("../MatchRuns.txt");
File.WriteAllText(report,"Bot matches, "+DateTime.Now.ToString("yyyy-MM-dd HH:mm")+"\n");
void Log(string line)=>File.AppendAllText(report,line+"\n");
var tick=typeof(FieldGame).GetMethod("Update",flags);
var matches=new (string mode,int map,int suit)[]{("Control",0,2),("Control",4,3),("Elimination",1,5),("Elimination",2,0),("Elimination",3,7),
 ("Crystal",0,1),("TeamBattle",0,4),("TeamBattle",1,6),("TeamBattle",2,2),("TeamBattle",3,3),("TeamBattle",4,5)};
int index=-1;
float first=0,lastHits=0;
int hits=0,taken=0,guards=0,cloaks=0,floats=0,heats=0,boosts=0,steps=0,stuck=0;
int[] broken=new int[4];
var life=new Dictionary<object,(float hp,float ap,bool[] parts,bool guard,bool cloak,bool fly,bool hot,bool jet,Vector3 at,float since)>();
int boxes=0,available=0;
var watch=new System.Diagnostics.Stopwatch();
// The world is cleared when the result opens, so the numbers are kept from the last step of the match.
string place="",tally="";
UnityEditor.EditorApplication.CallbackFunction callback=null;
void Stop(string why)
{
 Time.captureDeltaTime=0;
 UnityEditor.EditorApplication.update-=callback;
 JsonUtility.FromJsonOverwrite(saved,profile);
 Call(profile,"Save");
 Call(field,"Hangar");
 Log(why);
}
void Next()
{
 if(index>=0)
 {
  Log($"{place}: {Get(field,"state")} {tally}, "+
   $"first hit {first:0.0} s, hits {hits}, supplies {taken}/{boxes}, broken weapon/legs/skill/cockpit {string.Join("/",broken)}, shields {guards}, cloaks {cloaks}, hovers {floats}, overheats {heats}, jets {boosts}, stalls {stuck}, cpu {watch.Elapsed.TotalSeconds:0} s");
 }
 if(++index>=matches.Length){Stop("DONE");return;}
 var m=matches[index];
 Call(field,"Hangar");
 Call(field,"ChooseChassis",m.suit);
 Set(profile,"map",m.map);
 Call(field,"Select",Enum.Parse(T("Mode"),m.mode));
 Call(field,"Begin");
 // The countdown has to run out by itself, otherwise the gates of the start rooms stay shut.
 Call(field,"SetPicker",false);
 Set(field,"ReadyTime",.05f);
 first=0;hits=taken=guards=cloaks=floats=heats=boosts=steps=stuck=0;broken=new int[4];life.Clear();
 boxes=available=Convert.ToInt32(Get(Get(field,"Supplies"),"Count"));
 watch.Restart();
}
var modules=Enum.GetValues(T("Module"));
callback=()=>
{
 try
 {
  if(index<0){Next();return;}
  for(int n=0;n<40;n++)
  {
   if(Get(field,"state").ToString()!="Match"){Next();return;}
   var el=Get(field,"Elimination");var homes=Get(field,"Bases");
   place=Get(field,"ActiveMode")+" "+Get(field,"StageName");
   string sheet=string.Join(" ",((IList)Get(field,"units")).Cast<Mech>().OrderBy(m=>Get(m,"Team").ToString()).Select(m=>Get(m,"Score")+"("+Get(m,"Kills")+"k"+Get(m,"Assists")+"a)"));
   tally=$"after {(float)Get(field,"PlayTime"):0} s, rounds {Get(el,"BlueRounds")}-{Get(el,"AmberRounds")}, kills {Get(field,"BlueKills")}-{Get(field,"AmberKills")}, crystals {(homes==null?"-":Get(Get(homes,"Blue"),"Score")+"-"+Get(Get(homes,"Amber"),"Score"))}, scores {sheet}";
   tick.Invoke(field,null);
   if(Get(field,"state").ToString()!="Match"){Next();return;}
   if(++steps>40000){Log("TIMEOUT");Next();return;}
   float now=(float)Get(field,"PlayTime");
   foreach(Mech unit in (IList)Get(field,"units"))
   {
    float hp=(float)Get(unit,"Hp"),ap=(float)Get(unit,"Armor");
    var parts=(bool[])((bool[])Get(unit,"broken")).Clone();
    bool guard=(bool)Get(unit,"Guarding"),cloak=(bool)Get(unit,"Cloaked"),fly=(bool)Get(unit,"Floating"),hot=(bool)Get(unit,"Overheated"),jet=(bool)Get(unit,"Boosting");
    var at=unit.transform.position;
    float since=now;
    if(life.TryGetValue(unit,out var old))
    {
     if(hp<old.hp || ap<old.ap){hits++;if(first==0)first=now;}
     for(int i=0;i<4;i++)if(parts[i] && !old.parts[i])broken[i]++;
     if(guard && !old.guard)guards++;
     if(cloak && !old.cloak)cloaks++;
     if(fly && !old.fly)floats++;
     if(hot && !old.hot)heats++;
     if(jet && !old.jet)boosts++;
     bool still=(at-old.at).sqrMagnitude<2.25f;
     if(still){at=old.at;since=old.since;}
     bool idle=!(bool)Get(unit,"Pilot") && hp>0 && !(bool)Call(field,"InZone",unit) && !(bool)Call(unit,"Broken",modules.GetValue(1));
     if(still && idle && now-since>12 && (float)Get(unit,"HitAge")>12 && Get(field,"Bases")==null){stuck++;Log($"  stall {unit.name} {Get(Get(unit,"Profile"),"Name")} at {at:0.0} t={now:0}");since=now;}
    }
    life[unit]=(hp,ap,parts,guard,cloak,fly,hot,jet,at,since);
   }
   int left=0;
   foreach(var _ in (IEnumerable)Call(Get(field,"Supplies"),"Available"))left++;
   if(left<available)taken+=available-left;
   available=left;
  }
 }
 catch(Exception ex){Stop("ERROR "+ex);}
};
Time.captureDeltaTime=.05f;
UnityEditor.EditorApplication.update+=callback;
"started"
