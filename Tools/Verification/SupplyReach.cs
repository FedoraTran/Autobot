using System;
using System.Linq;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using MechFront;
// Walks a real mech from both spawns to every supply box along the bot routes, then straight in from four sides.
var field=UnityEngine.Object.FindAnyObjectByType<FieldGame>();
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
object Call(object owner,string key,params object[] args)=>
 owner.GetType().GetMethods(flags).First(x=>x.Name==key && x.GetParameters().Length==args.Length).Invoke(owner,args);
var log=new List<string>();
int failed=0;
foreach(var (mode,map) in new[]{("Control",0),("Elimination",1),("Elimination",2),("Control",4),("Crystal",0)})
{
 Call(field,"Hangar");
 // The heavy frame has the widest body.
 Call(field,"ChooseChassis",7);
 Set(Get(field,"Profile"),"map",map);
 Call(field,"Select",Enum.Parse(T("Mode"),mode));
 Call(field,"Begin");
 // The gates stay shut during the countdown.
 if(Get(Get(field,"arena"),"Doors") is {} gates)Call(gates,"Set",false);
 Physics.SyncTransforms();
 var pilot=(Mech)Get(field,"Pilot");
 var body=pilot.GetComponent<CharacterController>();
 float unit=Convert.ToSingle(Get(pilot,"Unit"));
 var units=(IList)Get(field,"units");
 var starts=new[]{((Mech)units[0]).transform.position,((Mech)units[5]).transform.position};
 foreach(Mech m in units)if(m!=pilot)m.gameObject.SetActive(false);
 var spots=(IList)Get(Get(field,"Supplies"),"spots");
 float reach=2.8f*unit;
 void Move(Vector3 at){body.enabled=false;pilot.transform.position=at;body.enabled=true;Physics.SyncTransforms();}
 bool Inside(Vector3 goal){var d=pilot.transform.position-goal;return Mathf.Abs(d.y)<=1.6f && d.x*d.x+d.z*d.z<=reach*reach;}
 for(int i=0;i<spots.Count;i++)
 {
  var goal=(Vector3)Get(spots[i],"At");
  bool bots=(bool)Get(spots[i],"Reachable");
  string line="";
  bool ok=true;
  foreach(var start in starts)
  {
   Move(start);
   int n=0;
   for(;n<2400 && !Inside(goal);n++)
   {
    var way=(Vector3)Call(field,"Route",pilot.transform.position,goal,true);way.y=0;
    Call(pilot,"Drive",way.normalized,0f,0f,false,false,.05f);
   }
   bool there=Inside(goal);
   if(bots && !there)ok=false;
   line+=there?$" route {n*.05f:0.0} s":$" route STUCK at {pilot.transform.position:0.0}";
   if(bots && !there)for(int k=0;k<8;k++)
   {
    var at=pilot.transform.position;
    var way=(Vector3)Call(field,"Route",at,goal,true);
    log.Add($"      at {at:0.00} way {way:0.00} flags {body.collisionFlags}");
    way.y=0;
    Call(pilot,"Drive",way.normalized,0f,0f,false,false,.05f);
   }
  }
  int open=0;
  for(int a=0;a<360;a+=30)
  {
   var dir=Quaternion.Euler(0,a,0)*Vector3.forward;
   var from=goal+dir*4.5f;
   if(!Physics.Raycast(from+Vector3.up*1.5f,Vector3.down,out var ground,6,1<<10))continue;
   Move(ground.point+Vector3.up*.1f);
   for(int n=0;n<80 && !Inside(goal);n++){var way=goal-pilot.transform.position;way.y=0;Call(pilot,"Drive",way.normalized,0f,0f,false,false,.05f);}
   if(Inside(goal))open++;
  }
  if(open==0 && !bots)ok=false;
  if(!ok)failed++;
  log.Add($"{(ok?"PASS":"FAIL")}  {mode} {Get(field,"StageName")} box {i} at {goal:0.0}: bots {bots},{line}, straight in from {open} of 12 sides");
 }
}
Call(field,"Hangar");
log.Add($"{failed} failed");
File.WriteAllLines(Path.GetFullPath("../SupplyReach.txt"),log);
string.Join("\n",log)
