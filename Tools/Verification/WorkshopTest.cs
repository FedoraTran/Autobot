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
 Choose(mode,id,map,diff);Call(field,"Begin");Physics.SyncTransforms();
}
void Menu(string page)=>Call(menu,"Show",Enum.Parse(menu.GetType().GetNestedType("Page",BindingFlags.NonPublic),page));
var stats=profile.GetType();
var load=stats.GetMethod("Load",BindingFlags.Public|BindingFlags.Static);
var db=stats.GetProperty("DB",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
var fits=((IEnumerable)Member(db,"fits")).Cast<object>().ToArray();
var roster=((IEnumerable)Member(db,"roster")).Cast<object>().ToArray();
var goods=((IEnumerable)Member(db,"goods")).Cast<object>().ToArray();
var old=JsonUtility.ToJson(profile);
var line=new List<string>();
try{
 Set(profile,"inventory",Activator.CreateInstance(Member(profile,"inventory").GetType()));
 Set(profile,"upgraded",0);
 Set(profile,"xp",new int[8]);
 Set(profile,"gold",0);Set(profile,"gems",0);Set(profile,"enhancement",0);
 Check(Call(profile,"Purchase",904,1).ToString()=="Insufficient gems","Wallet");
 Check((int)Call(profile,"Quantity",904)==0,"Stock");
 Check(Call(profile,"Purchase",904,0).ToString()=="Invalid order","Quantity");
 Check(!(bool)Call(profile,"Manufacture",2),"Gate");
 Set(profile,"gold",10000000);Set(profile,"gems",10000000);Set(profile,"enhancement",50000000);
 foreach(var good in goods){
  int id=(int)Member(good,"id");
  string result=Call(profile,"Purchase",id,1).ToString();
  Check(result.StartsWith("Received") || result.StartsWith("Pack opened"),"Order "+id+" "+result);
 }
 line.Add($"PASS {goods.Length} offers, insufficient currency and invalid quantity");
 Call(profile,"Purchase",904,15);Call(profile,"Consume",2,904,15);
 Check((int)Call(profile,"Level",2)==30,"Level cap");
 Call(profile,"Purchase",2001,3);
 int ep=(int)Member(profile,"enhancement");
 Call(profile,"Consume",2,2001,1);
 Check((int)Member(profile,"enhancement")>ep,"EP conversion");
 var recipe=Call(profile,"Recipe",2);
 int[] ids=(int[])Member(recipe,"needItem"),qty=(int[])Member(recipe,"needItemNum");
 for(int j=0;j<ids.Length;j++)Call(profile,"Add",ids[j],qty[j]);
 int[] before=ids.Select(n=>(int)Call(profile,"Quantity",n)).ToArray();
 int balance=(int)Member(profile,"enhancement");
 Check((bool)Call(profile,"Manufacture",2),"Recipe");
 Check(!(bool)Call(profile,"Manufacture",2),"Duplicate recipe");
 for(int j=0;j<ids.Length;j++)Check((int)Call(profile,"Quantity",ids[j])==before[j]-qty[j],"Ingredient "+j);
 var restored=load.Invoke(null,null);
 Check((int)Call(restored,"Level",2)==1 && (bool)Call(restored,"Advanced",2),"Advanced load");
 Check((int)Member(restored,"enhancement")==balance-(int)Member(recipe,"needEp"),"EP load");
 line.Add("PASS level, EP, materials, manufacture generation II and reload");
 int tested=0;
 foreach(var fit in fits){
  int idx=Array.FindIndex(roster,s=>(int)Member(s,"id")== (int)Member(fit,"id"));
  int i=idx/2;
  Set(profile,"upgraded",idx%2==1?1<<i:0);
  Set(profile,"xp",Enumerable.Repeat(1000000,8).ToArray());
  Check((bool)Call(profile,"Equip",i,fit),"Equip "+idx+" "+Member(fit,"weaponName"));
  var read=Call(profile,"Equipped",i);
  Check(new[]{"unlockWeapon","unlockSkill","id"}.All(n=>Member(read,n).Equals(Member(fit,n))),"Mismatch");
  tested++;
 }
 var last=load.Invoke(null,null);
 Check(((int[])Member(last,"primary")).SequenceEqual((int[])Member(profile,"primary")) && ((int[])Member(last,"ability")).SequenceEqual((int[])Member(profile,"ability")),"Loadout reload");
 line.Add($"PASS {tested} compatible combinations and persisted equipment across both generations");
}finally{JsonUtility.FromJsonOverwrite(old,profile);Call(profile,"Save");Call(field,"Hangar");}
File.WriteAllLines(Path.Combine(output,"WorkshopChecks.txt"),line);
return string.Join("\n",line);
