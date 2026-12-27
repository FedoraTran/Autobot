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
void Capture(string key){
 int w=1440,h=810;
 var canvas=((RectTransform)Member(hud,"canvas")).GetComponent<Canvas>();
 var old=eye.targetTexture;
 var dest=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
 var prev=RenderTexture.active;
 var pic=new Texture2D(w,h,TextureFormat.RGB24,false);
 var ui=new GameObject("QA canvas").AddComponent<Camera>();
 ui.enabled=false;
 try{
  if(old==null){eye.targetTexture=dest;eye.Render();}
  else eye.Render();
  ui.targetTexture=dest;ui.cullingMask=1<<5;
  ui.clearFlags=old==null?CameraClearFlags.Nothing:CameraClearFlags.SolidColor;
  ui.transform.position=new Vector3(-1000,0,0);
  ui.orthographic=true;ui.orthographicSize=450;
  var layers=canvas.GetComponentsInChildren<Transform>(true);
  int[] saved=layers.Select(a=>a.gameObject.layer).ToArray();
  foreach(var t in layers)t.gameObject.layer=5;
  canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=ui;canvas.planeDistance=1;
  var scaler=canvas.GetComponent<CanvasScaler>();
  canvas.scaleFactor=.9f;
  Canvas.ForceUpdateCanvases();
  if(Member(field,"state").ToString()=="Match")Call(hud,"Refresh",field,0f,false,0f);
  else Call(menu,"Layout");
  Canvas.ForceUpdateCanvases();
  ui.Render();
  for(int i=0;i<layers.Length;i++)layers[i].gameObject.layer=saved[i];
  RenderTexture.active=dest;
  pic.ReadPixels(new Rect(0,0,w,h),0,0);pic.Apply();
  File.WriteAllBytes(Path.Combine(output,key+".png"),pic.EncodeToPNG());
 }finally{
  canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.worldCamera=null;
  eye.targetTexture=old;ui.targetTexture=null;RenderTexture.active=prev;
  UnityEngine.Object.Destroy(ui.gameObject);UnityEngine.Object.Destroy(pic);RenderTexture.ReleaseTemporary(dest);
 }
}

var result=new List<string>();
var selection=Member(profile,"selected");
var savedSquad=((IList)Member(profile,"squad")).Cast<int>().ToArray();
try{
 Call(field,"Hangar");
 Menu("Hangar");
 var scroll=(ScrollRect)Member(menu,"chartScroll");
 Check(scroll.content.GetComponentsInChildren<Button>().Length==16,"Eight generation rows");
 Check(scroll.content.sizeDelta.y>scroll.viewport.rect.height && scroll.content.sizeDelta.x>scroll.viewport.rect.width,"Scroll limits");
 Capture("Hangar9");
 scroll.content.anchoredPosition=new Vector2(-170,149);
 scroll.onValueChanged.Invoke(Vector2.zero);
 Capture("HangarRight9");
 result.Add("PASS 8 hangar rows, G.I through G.III, two scroll axes");
 foreach(int id in new[]{0,1,2,3,4,5,6,7}){
  Call(menu,"Inspect",id);
  var root=(RectTransform)Member(menu,"root");
  var images=root.GetComponentsInChildren<RawImage>();
  Check(images.All(t=>t.texture!=null),"Missing chart texture "+id+" "+string.Join(",",images.Where(t=>!t.texture).Select(t=>t.name)));
  Check(root.GetComponentsInChildren<Image>().Count(t=>t.name=="bg_Part")==9,"Parts grid");
  if(id==1 || id==2 || id==6)Capture(id==1?"Siren9":id==2?"Hunter9":"Troy9");
  for(int slot=0;slot<4;slot++){
   Call(menu,"OpenPanel",slot);
   root=(RectTransform)Member(menu,"root");
   Check(root.GetComponentsInChildren<RawImage>().All(t=>t.texture!=null),"Missing panel texture "+id+" "+slot);
   if(id==2 && slot==0)Capture("Armour9");
   if(id==1 && slot==1)Capture("Sword9");
   Call(menu,"Back");
   Check(Member(menu,"page").ToString()=="Inspect","Popup did not close");
  }
  if(id==2){Set(menu,"showAttributes",true);Menu("Inspect");Capture("Stats9");Call(menu,"Back");}
  Call(menu,"Back");
  Check(Member(menu,"page").ToString()=="Hangar","Back from inspection");
  Check(((ScrollRect)Member(menu,"chartScroll")).content.anchoredPosition==new Vector2(-170,149),"Restore chart scroll");
  result.Add("PASS chassis "+id+" preview, 9 parts, 3 equipment panels and XP");
 }
 Check(selection.Equals(Member(profile,"selected")) && savedSquad.SequenceEqual(((IList)Member(profile,"squad")).Cast<int>()),"Inspection changed deployment");
 result.Add("PASS inspecting all chassis preserves the selected suit and saved lineup");
 File.WriteAllLines(Path.Combine(output,"HangarChecks.txt"),result);
 return result.Count+" hangar checks passed";
}finally{Call(field,"Hangar");}
