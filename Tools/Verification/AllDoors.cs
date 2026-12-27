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
 Call(field,"Hangar");
 Set(profile,"integrity",Enumerable.Repeat(2000,8).ToArray());
 Call(field,"ChooseChassis",id);
 Set(profile,"map",map);
 Set(profile,"difficulty",diff);
 Call(field,"Select",Enum.Parse(field.GetType().Assembly.GetType("MechFront.Mode"),mode));
}
void Begin(string mode,int id,int map,int diff=1){
 Choose(mode,id,map,diff);Call(field,"Begin");
 // The gates stay shut during the countdown.
 if(Member(Member(field,"arena"),"Doors") is {} gates)Call(gates,"Set",false);
 Physics.SyncTransforms();
}
void Menu(string page)=>Call(menu,"Show",Enum.Parse(menu.GetType().GetNestedType("Page",BindingFlags.NonPublic),page));
string[] modes={"Control","Elimination","Elimination","Elimination","Control","Dragon","Crystal"};
var lines=new List<string>();
int totalTests=0,failures=0;
var move=typeof(Mech).GetMethod("Drive",flags);
foreach(int m in new[]{0,1,2,3,4,5,6}){
 Begin(modes[m],5,m);
 var a=Member(field,"arena");
 var pilot=(Mech)Member(field,"Pilot");
 var controller=pilot.GetComponent<CharacterController>();
 foreach(var other in UnityEngine.Object.FindObjectsByType<Mech>())
  if(other!=pilot)other.GetComponent<CharacterController>().enabled=false;
 var sp=(Vector3[])Member(a,"spawn");
 if(m==0)Check(sp.All(p=>p.y>.9f && Mathf.Abs(p.z)>60),"Powerstation spawn outside hangar");
 lines.Add("Map "+m+" "+Member(field,"StageName")+" "+sp[0].ToString("F1")+" "+sp[5].ToString("F1"));
 void Passage(string tag,float x,float z,float dx,float dz,float length,float margin=0){
  var dir=new Vector3(dx,0,dz).normalized;
  var side=new Vector3(dir.z,0,-dir.x);
  int passed=0,total=0;
  var errors=new List<string>();
  foreach(int id in (m==5?new[]{3}:Enumerable.Range(0,8))){
  if(m!=5)Call(pilot,"Refit",Member(field,"art"),id,profile);
  foreach(float offset in (margin>0?new[]{-margin,0f,margin}:new[]{0f}))
  foreach(int sign in new[]{1,-1}){
    total++;
    var center=new Vector3(x,0,z)+side*offset;
    var start=center-dir*(length*sign);
    var end=center+dir*(length*sign);
    if(!Physics.Raycast(start+Vector3.up*3.28f,Vector3.down,out var floor,7f,1<<10)){errors.Add("no floor");continue;}
    controller.enabled=false;
    pilot.transform.position=floor.point+Vector3.up*.08f;
    controller.enabled=true;
    Set(pilot,"gravity",0f);Set(pilot,"velocity",Vector3.zero);
    var yaw=Quaternion.LookRotation(dir*sign).eulerAngles.y;
    bool ok=false;
    for(int i=0;i<560;i++){ // walking speeds follow the map scale since 0.12
      move.Invoke(pilot,new object[]{dir*sign,yaw,0f,false,false,.01667f});
      var drift=pilot.transform.position-end;
      if(Vector3.Dot(drift,dir*sign)>-.13f && Mathf.Abs(Vector3.Dot(drift,side))<.52f){ok=true;break;}
    }
    if(ok)passed++;
    else errors.Add($"{id}/{sign}/{offset:F1}@{pilot.transform.position:F2}");
  }
  }
  totalTests+=total;failures+=total-passed;
  lines.Add($" {tag} {passed}/{total} "+string.Join(" ",errors.Take(2)));
 }
 if(m==0){
   Passage("Blue east",-12.08f,-58.58f,.367f,.93f,3f,1.35f);
   Passage("Blue west",-45.64f,-55.07f,-.93f,.367f,3f,1.35f);
   Passage("Amber east",-12.08f,58.19f,.367f,-.93f,3f,1.35f);
   Passage("Amber west",-45.55f,54.48f,-.93f,-.367f,3f,1.35f);
   Passage("South ramp",-14,-24,1,0,3f,.85f);
   Passage("North ramp",-14,23.6f,1,0,3f,.85f);
   Passage("Bridge",-34,0,0,1,5,.75f);
 }
 if(m==1){Passage("East corridor",19,-35,0,1,6);Passage("Central aisle",-6,-1,0,1,6);Passage("West corridor",-31,-26,0,1,6);}
 if(m==2){Passage("Blue passage",-6.5f,-29,0,1,5,.55f);Passage("Amber passage",6.5f,29,0,1,5,.55f);}
 if(m==3){Passage("South slope",0,-13,.45f,.89f,6,.4f);Passage("North slope",1,10,0,1,2.5f);}
 if(m==4 || m==6){
    float shift=m==4?0:24.51f;
    Passage("Blue front",36.4f-shift,-47.3f,1,0,3,1.35f);
    Passage("Amber front",35.49f-shift,47.31f,1,0,3,1.35f);
    Passage("Blue side",29.37f-shift,-73.04f,1,0,3,1.35f);
    Passage("Amber side",29.38f-shift,73.1f,1,0,3,1.35f);
 }
 if(m==5){Passage("Landing to main",0,-14,0,1,3);Passage("Main to dock",0,19.3f,0,1,3);}
 File.WriteAllLines(Path.Combine(output,"Passages.txt"),lines);
}
Call(field,"Hangar");
lines.Add($"{totalTests-failures}/{totalTests} drives passed");
File.WriteAllLines(Path.Combine(output,"Passages.txt"),lines);
Check(failures==0,string.Join("\n",lines));
return $"{totalTests-failures}/{totalTests} drives passed\n"+string.Join("\n",lines);
