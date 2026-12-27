using System;
using System.Linq;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using MechFront;
// Replays the crystal events read from the recorded "Fight for Energy" matches Zp4gmePZYag and WjhQOoGO9bA.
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
 return f!=null?f.GetValue(target):type.GetProperty(key,flags).GetValue(target);
}
void Set(object owner,string key,object val)
{
 var f=owner.GetType().GetField(key,flags);
 if(f!=null)f.SetValue(owner,val);else owner.GetType().GetProperty(key,flags).SetValue(owner,val);
}
object Call(object owner,string key,params object[] args)
{
 var m=owner.GetType().GetMethods(flags).Where(x=>x.Name==key && x.GetParameters().Length>=args.Length).OrderBy(x=>x.GetParameters().Length).First();
 return m.Invoke(owner,args.Concat(m.GetParameters().Skip(args.Length).Select(x=>x.DefaultValue)).ToArray());
}
var log=new List<string>();
int failed=0;
void Check(string name,bool ok,string detail=""){log.Add((ok?"PASS  ":"FAIL  ")+name+"   "+detail);if(!ok)failed++;}
void Near(string name,double actual,double expected,double tolerance)=>
 Check(name,Math.Abs(actual-expected)<=tolerance,$"{actual:0.##}   expected {expected:0.##}");
float F(object o)=>Convert.ToSingle(o);
Call(field,"Hangar");Call(field,"ChooseChassis",2);Set(Get(field,"Profile"),"map",0);
Call(field,"Select",Enum.Parse(T("Mode"),"Crystal"));Call(field,"Begin");Set(field,"ReadyTime",0f);
Physics.SyncTransforms();
var units=(IList)Get(field,"units");
var bases=Get(field,"Bases");
var blue=Get(bases,"Blue");var red=Get(bases,"Amber");
var rule=Get(field,"Rule");
var parked=new Vector3(150,40,0);
void Place(object mech,Vector3 at){var c=((Mech)mech).GetComponent<CharacterController>();c.enabled=false;((Mech)mech).transform.position=at;c.enabled=true;Physics.SyncTransforms();}
for(int i=0;i<units.Count;i++){Place(units[i],parked+Vector3.right*4*i);Set(units[i],"protection",0f);}
void Step(float t){for(float left=t;left>.0001f;left-=.02f)Call(bases,"Advance",units,Mathf.Min(.02f,left),false,field);}
var runner=(Mech)units[1];
var chaser=(Mech)units[6];
var spec=Get(runner,"Profile");
Vector3 home=(Vector3)Get(blue,"Home"),away=(Vector3)Get(red,"Home");
bool Carrying()=>object.ReferenceEquals(Get(red,"Carrier"),runner);
// Give the runner the gauges of the recorded Hunter.
var suit=Get(spec,"Spec");
Type chassis=spec.GetType();
foreach(var (name,value) in new[]{("Hp",2897f),("Armor",1300f)})
{
 var f=chassis.GetFields(flags).FirstOrDefault(x=>x.Name==name || x.Name=="<"+name+">k__BackingField");
 if(f!=null)f.SetValue(spec,Convert.ChangeType(value,f.FieldType));
 else log.Add("      no settable "+name+" on "+chassis.Name);
}
Set(runner,"Hp",2897f);Set(runner,"Armor",1300f);
Place(runner,away+Vector3.up*.1f);
Step(.9f);
Check("The crystal is not taken before one second",!Carrying(),$"progress {F(Get(red,"Progress")):0.00}");
Step(.14f);
Check("The crystal is taken after one second",Carrying());
Near("Armour with a crystal",F(Get(runner,"Armor")),1430,1);
Near("Health with a crystal",F(Get(runner,"Hp")),3186,1);
int jets=(int)Get(runner,"Jets");
Call(runner,"Drive",Vector3.forward,0f,0f,true,false,.02f);
Check("Jets are locked for the carrier",(int)Get(runner,"Jets")==jets && !(bool)Get(runner,"Boosting"));
Set(runner,"Armor",1390f);
Call(runner,"Carry",false);
Near("Armour after letting go",F(Get(runner,"Armor")),1263,1);
Set(runner,"Armor",252f);Set(runner,"Hp",2067f);
Call(runner,"Carry",true);
Near("Armour of a damaged carrier",F(Get(runner,"Armor")),382,1);
Near("Health of a damaged carrier",F(Get(runner,"Hp")),2356,1);
Call(runner,"Restore",Enum.Parse(T("SupplyType"),"Health"),35f);
Near("A health box fills up to the raised maximum",F(Get(runner,"Hp")),3186,1);

// Own crystal stolen: no score at the home pedestal.
Place(chaser,home+Vector3.up*.1f);
Step(1.06f);
Check("A rival takes the home crystal",object.ReferenceEquals(Get(blue,"Carrier"),chaser));
Place(chaser,parked+Vector3.forward*30);
Place(runner,home+Vector3.up*.1f);
Step(9);
Check("No score while the home crystal is away",(int)Get(blue,"Score")==0 && Carrying(),"nine seconds on the pedestal, as recorded from 204 to 213 s");
// The thief is destroyed. A teammate touches the fallen crystal.
Place(chaser,(home+away)*.5f+Vector3.up);
Step(.02f);
Set(chaser,"Hp",0f);
Step(.04f);
Check("A destroyed carrier drops the crystal",(bool)Get(blue,"Fallen") && Get(blue,"Carrier")==null);
var lying=(Vector3)Get(Get(blue,"Crystal"),"position");
Step(34);
Check("A fallen crystal stays where it fell",(bool)Get(blue,"Fallen") && (lying-(Vector3)Get(Get(blue,"Crystal"),"position")).magnitude<.01f,"33.7 seconds recorded");
Place(units[2],lying-Vector3.up*1.5f);
Step(.02f);
Check("A teammate returns it on contact",!(bool)Get(blue,"Fallen"));
Step(.02f);
Check("The waiting carrier scores at once",(int)Get(blue,"Score")==1);
Near("Health after the score",F(Get(runner,"Hp")),2897,1);
Check("Both pedestals are empty",!((Transform)Get(blue,"Crystal")).gameObject.activeSelf && !((Transform)Get(red,"Crystal")).gameObject.activeSelf);
Place(runner,away+Vector3.up*.1f);
float wait=0;
while(F(Get(bases,"Refresh"))>0 && wait<60){Step(.1f);wait+=.1f;}
Near("Seconds until both crystals return",wait,30,.2);
// Whoever let go of the crystal waits for CTF_SaveTime. Nobody else does.
Step(1.06f);
Check("The new crystal can be taken",Carrying());
Set(red,"Carrier",null);Set(red,"Fallen",true);Set(red,"Lock",F(Get(rule,"CTF_SaveTime")));Set(red,"Dropper",runner);Call(runner,"Carry",false);
float locked=0;
while(!Carrying() && locked<12){Step(.02f);locked+=.02f;}
Near("Three seconds of waiting plus one of collecting",locked,4,.05);
Call(field,"Hangar");
log.Add($"{log.Count(x=>x.StartsWith("PASS"))} passed, {failed} failed");
File.WriteAllLines(Path.GetFullPath("../CrystalChecks.txt"),log);
string.Join("\n",log)
