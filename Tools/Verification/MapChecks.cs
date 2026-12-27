using System;
using System.Linq;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using MechFront;
var field=UnityEngine.Object.FindAnyObjectByType<FieldGame>();
AudioListener.volume=0f;
BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
object Member(object owner,string key)=>owner.GetType().GetField(key,flags)?.GetValue(owner) ?? owner.GetType().GetProperty(key,flags)?.GetValue(owner);
object Call(object owner,string key,params object[] args){var m=owner.GetType().GetMethods(flags).Where(x=>x.Name==key && x.GetParameters().Length>=args.Length).OrderBy(x=>x.GetParameters().Length).First();return m.Invoke(owner,args.Concat(m.GetParameters().Skip(args.Length).Select(x=>x.DefaultValue)).ToArray());}
void Set(object owner,string key,object val)=>owner.GetType().GetField(key,flags).SetValue(owner,val);
void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
var profile=Member(field,"Profile");
var hud=Member(field,"hud");
var menu=Member(hud,"menu");
var output=Path.GetFullPath("../");
var eye=(Camera)Member(field,"eye");
void Choose(string mode,int id,int map,int diff=1){
 File.WriteAllLines(Path.Combine(output,"StepDetails.txt"),misses);
Call(field,"Hangar");
 Set(profile,"integrity",Enumerable.Repeat(2000,8).ToArray());
 Call(field,"ChooseChassis",id);
 Set(profile,"map",map);
 Set(profile,"difficulty",diff);
 Call(field,"Select",Enum.Parse(field.GetType().Assembly.GetType("MechFront.Mode"),mode));
}
void Begin(string mode,int id,int map,int diff=1){
 Choose(mode,id,map,diff);Call(field,"Begin");Physics.SyncTransforms();
}
void Menu(string page)=>Call(menu,"Show",Enum.Parse(menu.GetType().GetNestedType("Page",BindingFlags.NonPublic),page));
var log=new List<string>();var misses=new List<string>();
string[] modes={"Control","Elimination","Elimination","Elimination","Control","Crystal","Dragon"};
int[] maps={0,1,2,3,4,6,5};
for(int m=0;m<maps.Length;m++){
 if(maps[m]==5)break;
 Begin(modes[m],5,maps[m]);
 foreach(var agent in UnityEngine.Object.FindObjectsByType<Mech>())agent.GetComponent<CharacterController>().enabled=false;
 var world=Member(field,"arena");var nav=Member(world,"navigation");
 var grid=(Vector3[])Member(nav,"points");var costs=(int[])Member(nav,"middle");
 var steps=(int[])nav.GetType().GetField("Steps",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
 var obj=new GameObject("Route tester");
 var controller=obj.AddComponent<CharacterController>();
 int passed=0,total=0;
 float unit=(float)world.GetType().GetMethod("BodyScale",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{maps[m]});
 world.GetType().GetMethod("ConfigureController",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{controller,maps[m]});
 // Walks from one cell to the next the way a mech does: six metres per second, and nothing but gravity holds it down.
 bool Traverse(Vector3 a,Vector3 b){
  controller.enabled=false;obj.transform.position=a+Vector3.up*.09f;controller.enabled=true;
  float fall=0,dt=1/60f;
  for(int i=0;i<60;i++){
   var delta=Vector3.ProjectOnPlane(b-obj.transform.position,Vector3.up);
   float gap=delta.magnitude,step=Mathf.Min(gap,6*unit*dt);
   fall=(controller.isGrounded?0:fall)-10*unit*dt;
   controller.Move((gap>.001f?delta/gap*step:Vector3.zero)+Vector3.up*fall*dt);
   if(gap<.06f)break;
  }
  var dif=obj.transform.position-b;
  return dif.x*dif.x+dif.z*dif.z<.105f && Mathf.Abs(dif.y)<.6f;
 }
 try{
  for(int i=0;i<grid.Length;i+=7){
   if(costs[i]<=0)continue;
   int j=-1;
   for(int s=0;s<steps.Length;s++)if(costs[i+steps[s]]>=0 && costs[i+steps[s]]+(s<4?5:7)==costs[i]){j=i+steps[s];break;}
   if(j<0)continue;
   total++;
   if(Traverse(grid[i],grid[j]))passed++;
   else misses.Add($"{maps[m]} {grid[i]:F2} to {grid[j]:F2} actual {obj.transform.position:F2}");
  }
 }finally{controller.enabled=false; UnityEngine.Object.Destroy(obj);}
 int homes=0;foreach(var at in (Vector3[])Member(world,"spawn"))if((bool)Call(nav,"Touches",at))homes++;
 log.Add($"{maps[m]} {Member(field,"StageName")}: connected cells {costs.Count(n=>n>=0)}, spawn points on the floor {homes}, {passed} of {total} sampled steps walked.");
 File.WriteAllLines(Path.Combine(output,"MapChecks.txt"),log);
}
Call(field,"Hangar");
return string.Join("\n",log);
