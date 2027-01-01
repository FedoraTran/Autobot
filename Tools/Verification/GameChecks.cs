using System;
using System.Linq;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using MechFront;
// Plays through the whole game without a hand on the keyboard: every window and every button of the hangar, a match in
// every mode on every map, a loss with its selection screen, and the dragon mission with both kinds of mech.
// The frames run inside one call, so Time.time stands still. The profile is restored at the end.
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
 return (type.GetProperty(key,flags) ?? throw new Exception("No member "+key+" on "+type.Name)).GetValue(target);
}
void Set(object owner,string key,object val)
{
 var f=owner.GetType().GetField(key,flags);
 if(f!=null)f.SetValue(owner,val);else owner.GetType().GetProperty(key,flags).SetValue(owner,val);
}
object Call(object owner,string key,params object[] args)
{
 var m=owner.GetType().GetMethods(flags).First(x=>x.Name==key && x.GetParameters().Length==args.Length);
 try{return m.Invoke(owner,args);}catch(TargetInvocationException e){throw new Exception(key+": "+e.InnerException.Message+"\n"+e.InnerException.StackTrace.Split('\n').FirstOrDefault());}
}
float F(object o)=>Convert.ToSingle(o);
var log=new List<string>();
var trouble=new List<string>();
int failed=0;
void Check(string name,bool ok,string detail=""){log.Add((ok?"PASS  ":"FAIL  ")+name+"   "+detail);if(!ok)failed++;}
void Listen(string text,string stack,LogType type){if(type!=LogType.Log && type!=LogType.Warning && trouble.Count<20)trouble.Add(text.Split('\n')[0]+" "+stack.Split('\n').FirstOrDefault());}
Application.logMessageReceived+=Listen;
var profile=Get(field,"Profile");
string kept=JsonUtility.ToJson(profile);
float step=Time.deltaTime;
((Behaviour)field).enabled=false;
void Restore(){JsonUtility.FromJsonOverwrite(kept,profile);}
string State()=>Get(field,"state").ToString();
void Run(float seconds){for(float t=0;t<seconds && State()=="Match";t+=step)Call(field,"Update");}
string only=Environment.GetEnvironmentVariable("MECH_CHECKS")??"";
bool Wanted(string part)=>only=="" || only.Contains(part);
try
{
 Check("Frames of the simulation",step>.01f && step<.05f,step.ToString("0.000")+" s, set Time.captureDeltaTime before this script");
 var menu=Get(Get(field,"hud"),"menu");
 if(Wanted("menu"))
 {
  // The lights of the client's interface: every one is there, has something to draw and draws it.
  var lamps=new List<string>();var dark=new List<string>();
  foreach(var prefab in Resources.LoadAll<GameObject>("Combat760/Fx/Interface"))
  {
   lamps.Add(prefab.name);
   var lamp=(Component)T("Flare").GetMethod("Put",flags).Invoke(null,new object[]{((Component)Get(Get(field,"hud"),"canvas")).transform,prefab.name,0f,0f});
   int most=0;
   for(int i=0;i<30;i++){Call(lamp,"Advance",.05f);most=Mathf.Max(most,((IEnumerable)Get(lamp,"parts")).Cast<object>().Sum(p=>((Mesh)Get(p,"shape")).vertexCount));}
   if(most==0)dark.Add(prefab.name);
   UnityEngine.Object.DestroyImmediate(lamp.gameObject);
  }
  Check("The lights of the interface",lamps.Count==26 && dark.Count==0,lamps.Count+" lights"+(dark.Count>0?", nothing to see in "+string.Join(" ",dark):""));
  var pages=Enum.GetValues(T("HangarView").GetNestedType("Page",flags));
  int clicks=0;var bad=new List<string>();
  foreach(var page in pages)
  {
   Restore();Call(field,"Hangar");
   try{Call(menu,"Show",page);}catch(Exception e){bad.Add(page+": "+e.Message);continue;}
   var root=(RectTransform)Get(menu,"container");
   int count=root.GetComponentsInChildren<Button>().Length;
   if(root.GetComponentsInChildren<Graphic>().Length<3)bad.Add(page+": empty");
   for(int i=0;i<count;i++)
   {
    Restore();
    if(State()!="Hangar")Call(field,"Hangar");
    try
    {
     Call(menu,"Show",page);
     var buttons=root.GetComponentsInChildren<Button>();
     if(i>=buttons.Length)break;
     string name=buttons[i].name;
     if(!buttons[i].interactable)continue;
     buttons[i].onClick.Invoke();clicks++;
     // A second click on the same spot confirms purchases and repairs.
     var again=root.GetComponentsInChildren<Button>();
     if(State()=="Hangar" && i<again.Length && again[i].name==name && again[i].interactable){again[i].onClick.Invoke();clicks++;}
    }
    catch(Exception e){bad.Add(page+" button "+i+": "+(e.InnerException??e).Message);}
   }
  }
  Restore();Call(field,"Hangar");
  var blank=new List<string>();var wares=(Array)Get(Get(T("Arsenal"),"All"),"labels");
  var icon=T("HangarView").GetMethod("Icon",flags,null,new[]{T("Listing")},null);
  foreach(var ware in wares)if((Texture2D)icon.Invoke(null,new[]{ware})==null)blank.Add(Get(ware,"id")+" "+Get(ware,"image"));
  Check("Every ware has its picture",blank.Count==0,wares.Length+" wares, without: "+blank.Count+" "+string.Join(", ",blank.Select(b=>b.Split(' ')[1]).Distinct().Take(20)));
  var kit=T("Kit");var gallery=kit.GetMethod("Picture",flags);
  var suits=(Array)Get(Get(T("Archive49"),"Data"),"roster");
  var unpainted=new List<string>();
  for(int i=0;i<suits.Length;i++)
  {
   string who=(string)Get(suits.GetValue(i),"portrait"),face=(string)kit.GetMethod("Face",flags).Invoke(null,new object[]{who,i%2==1});
   foreach(string key in new[]{"card_"+who,face,"generation_"+(1+i%2)})if((Texture2D)gallery.Invoke(null,new object[]{key})==null)unpainted.Add(key);
  }
  Check("Every mech has its painting, on snow in the first generation and on green in the second",unpainted.Count==0,suits.Length+" mechs, without: "+string.Join(", ",unpainted));
  Check("Every window opens and every button answers",bad.Count==0,clicks+" clicks on "+pages.Length+" windows "+string.Join(" | ",bad.Take(6)));
  // --- The account: table Rank, the bar of the header and the window for a new level
  Restore();
  var ranks=(Array)Get(Get(T("Account"),"Data"),"ranks");
  int Need(int level)=>(int)Get(ranks.GetValue(level-1),"exp");
  void Account(int level,int points){Set(profile,"rank",level);Set(profile,"exp",points);Set(profile,"promoted",false);}
  string Stand()=>Get(profile,"rank")+"/"+Get(profile,"exp")+"/"+Get(profile,"promoted");
  Account(25,0);
  float least=F(Get(profile,"ExpShare"));
  Call(profile,"Learn",Need(26)-1);string near=Stand();float full=F(Get(profile,"ExpShare"));
  Call(profile,"Learn",1);string next=Stand();
  Call(profile,"Learn",Need(27)+Need(28)+7);string far=Stand();
  Account(129,Need(130)-1);Call(profile,"Learn",50);Call(profile,"Learn",9900);string last=Stand();float over=F(Get(profile,"ExpShare"));
  Check("The levels of the account follow table Rank",ranks.Length==130 && Need(26)==45139 && near==$"25/{Need(26)-1}/False" && next=="26/0/True" && far=="28/7/True" && last=="130/0/True",$"{near}, {next}, {far}, {last}");
  Check("The experience bar never falls below 15 percent",Mathf.Abs(least-.15f)<.001f && full>.999f && full<=1 && over==1,$"{least:0.000} to {full:0.000}, last level {over}");
  var frame=(RectTransform)Get(menu,"container");
  bool Window()=>frame.GetComponentsInChildren<Image>().Any(i=>i.name=="BG_SmallwName");
  string Words()=>string.Join("|",frame.GetComponentsInChildren<Text>().Select(t=>t.text));
  Account(25,Need(26)-1);Call(profile,"Learn",1);
  Call(field,"Hangar");bool greets=Window() && Words().Contains("SFC 2") && Words().Contains("LV.26");
  Call(menu,"Back");bool gone=!Window();Call(menu,"Hall");
  Check("A new level opens its window once",greets && gone && !Window() && Words().Contains("LV.26") && Words().Contains("Platinum"),$"opens {greets}, closes {gone}, page {Get(menu,"page")}");
  // Every widget of the canvas takes its colour as it is, or decodes it on its own.
  var dyes=UnityEngine.Object.FindObjectsByType<Graphic>(FindObjectsInactive.Include,FindObjectsSortMode.None).Select(g=>g.material.shader.name).ToArray();
  var odd=dyes.Where(d=>d!="MechFront/Interface" && d!="MechFront/BloomSprite" && d!="MechFront/ScrollEdge").Distinct().ToArray();
  Check("The colours of the interface stay plain numbers",odd.Length==0 && ((RectTransform)Get(Get(field,"hud"),"canvas")).GetComponent<Canvas>().vertexColorAlwaysGammaSpace,dyes.Length+" widgets "+string.Join(", ",odd));
  Restore();Call(field,"Hangar");
  // Magcards: the preview, the purchase of missing ones and the experience that arrives.
  int Own(int id)=>(int)Call(profile,"Quantity",id);
  void Give(int id,int count){Call(profile,"Add",id,count-Own(id));}
  void Press(string words){var label=((RectTransform)Get(menu,"container")).GetComponentsInChildren<Text>().First(t=>t.text==words);var spot=label.rectTransform.position;
   ((RectTransform)Get(menu,"container")).GetComponentsInChildren<Button>().Where(b=>b.name.StartsWith("BTN_VS")).OrderBy(b=>Vector3.Distance(b.transform.position,spot)).First().onClick.Invoke();}
  Give(902,3);Give(903,0);Give(904,0);Set(profile,"gems",1000);
  ((int[])Get(profile,"xp"))[1]=0;int before=0;
  Call(menu,"Inspect",1);Call(menu,"OpenPanel",3);
  void Knob(string sprite,int place,int times){var knob=((RectTransform)Get(menu,"container")).GetComponentsInChildren<MonoBehaviour>().Where(b=>b.GetType().Name=="Repeater" && b.name==sprite).OrderBy(b=>b.transform.position.x).ToArray()[place];
   for(int i=0;i<times;i++)((Action)Get(knob,"Step"))();}
  Knob("BTN_Plus",2,3);Knob("BTN_Minus",2,1);Press("USE");
  int small=((int[])Get(profile,"xp"))[1]-before,rest=Own(902);
  Knob("BTN_Plus",1,1);Press("USE");int asked=Convert.ToInt32(Get(profile,"gems"));Press("USE");int paidGems=asked-Convert.ToInt32(Get(profile,"gems")),bought=Own(903);
  Press("USE");int middle=((int[])Get(profile,"xp"))[1]-before-small;
  Check("Magcards give their experience, missing ones are bought first",small==400 && rest==1 && asked==1000 && paidGems==176 && bought==1 && middle==800 && Own(903)==0,
   $"two small ones {small}, {rest} left, a medium one for {paidGems} diamonds {middle}");
  // Finishes: what they cost and what they add.
  Restore();Set(profile,"gems",1000);Set(profile,"enhancement",100000);
  int Row(string list,int id){int n=0;foreach(var row in (IEnumerable)T("Armory").GetProperty(list,flags).GetValue(null)){if((int)Get(row,"id")==id)return n;n++;}return -1;}
  int[] stuff={32001,32002,32003,31001,30101,32006};foreach(int id in stuff)Give(id,0);
  Call(profile,"Finish",0,false,0,0);Call(profile,"Finish",0,true,0,0);
  Set(profile,"ownedCoats",1);Set(profile,"ownedBadges",1);
  object bare=Call(profile,"Equipped",0);
  Give(32001,4);Give(32002,2);Give(32003,6);Give(31001,1);
  string camo=(string)Call(profile,"Finish",0,false,Row("Patterns",30111),0);
  object legs=Call(profile,"Equipped",0);int ep=100000-(int)Get(profile,"enhancement");
  bool used=stuff.All(id=>Own(id)==0);
  Give(30101,2);Call(profile,"Finish",1,false,Row("Patterns",30101),0);int cans=Own(30101);
  Set(profile,"enhancement",0);string poor=(string)Call(profile,"Finish",0,true,Row("Emblems",30207),0);
  Give(32006,6);Give(32003,6);string evil=(string)Call(profile,"Finish",0,true,Row("Emblems",30207),0);
  object cool=Call(profile,"Equipped",0);
  Call(profile,"Finish",0,false,0,0);Set(profile,"enhancement",100000);Call(profile,"Finish",0,false,Row("Patterns",30113),2);
  object thick=Call(profile,"Equipped",0);
  float quick=F(Get(cool,"hotRecover"))/F(Get(bare,"hotRecover"));
  Check("Finishes use up their materials and raise their attribute",camo=="" && ep==10000 && used && cans==1 && poor!="" && evil=="" &&
   F(Get(legs,"legProtect"))-F(Get(bare,"legProtect"))==10 && F(Get(thick,"Thickness"))-F(Get(bare,"Thickness"))==2 && quick>1.05f && quick<1.11f,
   $"legs +{F(Get(legs,"legProtect"))-F(Get(bare,"legProtect"))}, thickness +{F(Get(thick,"Thickness"))-F(Get(bare,"Thickness"))}, cooling x{quick:0.000}, a missing can {ep} EP, {cans} of two cans left");
  Restore();Call(field,"Hangar");
 }
 if(Wanted("arms"))
 {
  // Every gun and sword of the tables on every mech that may carry it: first-person model, carried model, picture.
  Restore();Call(field,"Hangar");
  Call(field,"Select",Enum.Parse(T("Mode"),"TeamBattle"));Call(field,"Begin");
  var view=Get(field,"view");
  var arsenal=Get(T("Arsenal"),"All");var armory=T("Armory");var kit=T("Kit");
  var shown=new HashSet<string>();var carried=new HashSet<string>();var bad=new List<string>();int fits=0;
  foreach(string kind in new[]{"guns","blades"})
  foreach(var arm in (Array)Get(arsenal,kind))
  {
   string art=(string)Get(arm,kind=="guns"?"weaponArt":"MeleeArt");
   if((Texture2D)kit.GetMethod("Picture",flags).Invoke(null,new object[]{art})==null)bad.Add("picture "+art);
   for(int n=0;n<16;n++)
   {
    int c=n%8;
    Set(profile,"upgraded",n<8?0:255);
    if(!(bool)Call(profile,"FitsGun",c,arm))continue;
    fits++;
    try
    {
     var spec=Call(Call(profile,"Equipped",c),kind=="guns"?"WithGun":"WithBlade",arm);
     var row=armory.GetMethod(kind=="guns"?"Gun":"Sword",flags).Invoke(null,new[]{spec});
     if(shown.Add((string)Get(row,"view"))){Call(view,"Select",spec);Call(view,"Display",Get(field,"Pilot"),.1f);}
     string held=(string)Get(row,"held");
     if(!string.IsNullOrEmpty(held) && carried.Add(held) && !Resources.Load<TextAsset>("Combat760/Arms/"+held))bad.Add("model "+held);
    }
    catch(Exception e){bad.Add(Get(arm,"unlockWeapon")+": "+(e.InnerException??e).Message);}
   }
  }
  // The barrels of a gatling turn by the same step from frame to frame and never leave their axis.
  var spin=new List<string>();int gatlings=0;
  foreach(string name in shown.Where(n=>n.Contains("Gatlin")).OrderBy(n=>n))
  {
   var arm=Call(view,"Arm",name);var nodes=((Array)Get(arm,"nodes")).Cast<Transform>().ToArray();gatlings++;
   Call(arm,"Play","Fire");
   var turn=new float[nodes.Length][];
   for(int k=0;k<nodes.Length;k++)turn[k]=new float[8];
   for(int f=0;f<8;f++)
   {
    Call(arm,"Sample",f/30f);var old=nodes.Select(n=>n.localRotation).ToArray();
    Call(arm,"Sample",(f+1)/30f);
    for(int k=0;k<nodes.Length;k++)turn[k][f]=Quaternion.Angle(old[k],nodes[k].localRotation);
   }
   float widest=turn.Max(t=>t.Max());
   if(widest<20 || widest>95)spin.Add(name+" "+widest.ToString("0"));
  }
  Check("The barrels of every gatling turn evenly",gatlings==24 && spin.Count==0,gatlings+" models "+string.Join(" | ",spin.Take(6)));
  Check("Guns and swords have their original models",bad.Count==0 && shown.Count>=80,$"{fits} combinations, {shown.Count} first-person models, {carried.Count} carried models {string.Join(" | ",bad.Take(5))}");
  Call(field,"Hangar");
 }
 if(Wanted("bodies"))
 {
  // The hit volumes of the original colliders on all bodies, then one use of the skill of every mech.
  var hits=((IEnumerable)Get(Get(T("UpgradeGear"),"All"),"hits")).Cast<object>().ToDictionary(t=>(string)Get(t,"body"),t=>((ICollection)Get(t,"shapes")).Count);
  int volumes=0;var bad=new List<string>();var skills=new List<string>();
  void Count(string body,Collider[] shapes){volumes+=shapes.Length;if(shapes.Length!=hits[body] || shapes.Any(v=>!v.isTrigger))bad.Add(body+" "+shapes.Length+"/"+hits[body]);}
  int coats=((ICollection)Get(T("Armory"),"Patterns")).Count,emblems=((ICollection)Get(T("Armory"),"Emblems")).Count;
  for(int n=0;n<16;n++)
  {
   int c=n%8;
   Restore();Set(profile,"upgraded",n<8?0:255);
   ((int[])Get(profile,"coat"))[c]=1+n%(coats-1);((int[])Get(profile,"badge"))[c]=1+n%(emblems-1);
   Call(field,"Hangar");Call(field,"ChooseChassis",c);Set(profile,"map",4);
   Call(field,"Select",Enum.Parse(T("Mode"),"TeamBattle"));Call(field,"Begin");Call(field,"SetPicker",false);Set(field,"ReadyTime",.05f);Run(2);
   var pilot=(Mech)Get(field,"Pilot");var spec=Get(Get(pilot,"Profile"),"Spec");
   Count((string)Get(spec,"body"),(Collider[])Get(Get(pilot,"model"),"Volumes"));
   Set(pilot,"Energy",1f);Set(pilot,"protection",30f);
   bool used=(bool)Call(pilot,"Special");
   if(used)Call(field,"Deploy",pilot,Get(pilot,"Eye"),pilot.transform.forward);
   Run(6);
   skills.Add(Get(spec,"skillName")+(used?"":" FAILED"));
   if(!used)bad.Add("skill "+Get(spec,"skillName"));
  }
  Restore();Call(field,"Hangar");Call(field,"Select",Enum.Parse(T("Mode"),"Dragon"));Call(field,"Begin");Run(12);
  var known=new HashSet<string>();
  foreach(var foe in (IEnumerable)Get(Get(field,"Raid"),"enemies"))
  {
   string body=(int)Get(Get(foe,"Spec"),"actorid") switch{5208=>"AI_Z_ZBFly",5206=>"AI_Z_ZBCrawl",5205=>"AI_Z_ZBCyborg",_=>"AI_Z_ZBsoldier"};
   if(known.Add(body))Count(body,(Collider[])Get(foe,"Volumes"));
  }
  Count("AI_L_Boss_FlyDragon",(Collider[])Get(Get(field,"Dragon"),"Volumes"));
  Check("Hit volumes and skills",bad.Count==0,$"{volumes} volumes on {17+known.Count} bodies, {coats-1} coats and {emblems-1} emblems, skills: {string.Join(", ",skills)} {string.Join(" | ",bad)}");
  Call(field,"Hangar");
 }
 if(Wanted("match"))
 {
  // Table Medal: what a pilot is decorated for.
  Restore();Call(field,"Hangar");Call(field,"Select",Enum.Parse(T("Mode"),"Control"));Set(profile,"map",0);Call(field,"Begin");
  var pilot=(Mech)Get(field,"Pilot");var rivals=((IEnumerable)Get(field,"units")).Cast<Mech>().Where(u=>Get(u,"Team").ToString()=="Amber").ToArray();
  int tier=(int)Get(Get(pilot,"Profile"),"Tier")+1;
  string Earn(Action<object> deeds){var l=Activator.CreateInstance(T("Laurels"),true);deeds(l);Call(l,"Close");return string.Join(" ",(List<int>)Get(l,"Earned"));}
  string Run_(int kills)=>Earn(l=>{for(int k=1;k<=kills;k++){Set(pilot,"Streak",k);Call(l,"Kill",pilot,rivals[0]);}});
  string senior=(22+3*tier).ToString(),elite=(23+3*tier).ToString(),ace=(24+3*tier).ToString();
  Check("Medals for a run without a loss",Run_(4)=="" && Run_(5)==senior && Run_(9)==senior && Run_(10)==elite && Run_(15)==ace && Run_(22)==ace,$"{Run_(4)}|{Run_(5)}|{Run_(9)}|{Run_(10)}|{Run_(15)}|{Run_(22)}");
  Set(pilot,"Streak",1);
  string back=Earn(l=>{Call(l,"Lost",rivals[1]);Call(l,"Kill",pilot,rivals[0]);Call(l,"Kill",pilot,rivals[1]);Call(l,"Kill",pilot,rivals[1]);});
  Check("Eye for An Eye once for the mech that was avenged",back=="36",back);
  string point=string.Join("|",new[]{(true,0f),(true,.7f),(true,1f),(true,98.9f),(true,99.4f),(false,0f)}.Select(p=>Earn(l=>Call(l,"Point",p.Item1,p.Item2))));
  string twice=Earn(l=>{Call(l,"Point",true,0f);Call(l,"Point",true,0f);Call(l,"NextRound");Call(l,"Point",true,0f);});
  Check("Invulnerable and Close Call for a won round over the point",point=="41|41|||40|" && twice=="41 41",point+"   two rounds "+twice);
  Check("Every medal has its picture",Enumerable.Range(25,17).All(id=>(Texture2D)T("Kit").GetMethod("Picture",flags).Invoke(null,new object[]{"medal_"+id})!=null));
  Set(pilot,"Streak",0);Call(field,"Hangar");
  // MechaManager.GetVernier and AItemPicker: the marks of the crystals and the button.
  Call(field,"Select",Enum.Parse(T("Mode"),"Crystal"));Set(profile,"map",0);Call(field,"Begin");Call(field,"SetPicker",false);Set(field,"ReadyTime",.05f);Run(.3f);
  pilot=(Mech)Get(field,"Pilot");((IList)Get(field,"bots")).Clear();
  var bases=Get(field,"Bases");var ours=Get(bases,"Blue");var theirs=Get(bases,"Amber");var battle=Get(Get(field,"hud"),"battle");
  void Stand(Vector3 at){var c=pilot.GetComponent<CharacterController>();c.enabled=false;pilot.transform.position=at;c.enabled=true;Physics.SyncTransforms();Set(pilot,"protection",9f);}
  Vector2 Mark(string name)=>((Graphic)((IDictionary)Get(battle,"elements"))["CrystalDistance/"+name]).rectTransform.anchoredPosition;
  Component Button()=>(Component)Get(battle,"crystal");
  void Draw()=>Call(battle,"Refresh",0f,false,0f);
  Draw();
  bool centred=Mathf.Abs(Mark("BlueIcon").x+137)<.01f && Mathf.Abs(Mark("RedIcon").x-137)<.01f,hidden=!((Graphic)Button()).enabled;
  Check("The crystals rest in the middle of their hexagons",centred,$"{Mark("BlueIcon").x:0.00} and {Mark("RedIcon").x:0.00}, hexagons at -137 and 137");
  Vector3 blueHome=(Vector3)Get(ours,"Home"),redHome=(Vector3)Get(theirs,"Home");
  Stand(redHome+Vector3.up*.3f);Draw();
  bool near=((Graphic)Button()).enabled;
  Stand(Vector3.Lerp(blueHome,redHome,.4f)+Vector3.up*.3f);Draw();
  bool gone=!((Graphic)Button()).enabled;
  Set(theirs,"Carrier",pilot);Draw();
  bool held=((Graphic)Button()).enabled;
  float share=.6f*.6f/(.6f*.6f+.4f*.4f);
  Check("The crystal button shows only beside the rival crystal and while it is carried",hidden && near && gone && held,$"far {!hidden}, beside {near}, on the way {!gone}, carried {held}");
  Check("A carried crystal moves along the line by the squares of the distances",Mathf.Abs(Mark("RedIcon").x-Mathf.Lerp(137,-137,share))<1.5f,$"{Mark("RedIcon").x:0.0}, expected {Mathf.Lerp(137,-137,share):0.0}");
  Set(theirs,"Carrier",null);
  Call(field,"Hangar");
 }
 if(Wanted("match"))
 foreach(string mode in new[]{"Control","Elimination","Crystal","TeamBattle"})
 {
  Restore();Call(field,"Hangar");
  Call(field,"Select",Enum.Parse(T("Mode"),mode));
  Set(profile,"map",0);
  var seen=new List<int>();
  for(int turn=0;turn<6;turn++)
  {
   Call(field,"NextStage");
   int map=(int)Get(profile,"map");
   if(seen.Contains(map))break;
   seen.Add(map);var had=(int[])((int[])Get(profile,"medals")).Clone();
   Call(field,"Begin");
   string place=mode+" on "+Get(field,"StageName");
   var units=((IEnumerable)Get(field,"units")).Cast<Mech>().ToArray();
   bool ready=(float)Get(field,"ReadyTime")>0 && (bool)Get(field,"Picking");
   if(turn==0)
   {
    var picture=T("Kit").GetMethod("Picture",flags);
    bool people=units.Select(u=>(string)Get(u,"Nick")).Distinct().Count()==10 && units.All(u=>(int)Get(u,"Rank")>=20 && (Texture2D)picture.Invoke(null,new[]{Get(u,"Portrait")})!=null);
    Check("Ten different players, "+mode,people,string.Join(", ",units.Select(u=>Get(u,"Nick")+" "+Get(u,"Rank"))));
   }
   Call(field,"SetPicker",false);
   Run((float)Get(field,"ReadyTime")+.2f);
   var doors=Get(Get(field,"arena"),"Doors");
   var from=units.Select(u=>u.transform.position).ToArray();
   float far=0;
   for(int k=0;k<9;k++){Run(5);for(int i=1;i<units.Length;i++)far=Mathf.Max(far,Vector3.Distance(from[i],units[i].transform.position));}
   bool inside=units.All(u=>Mathf.Abs(u.transform.position.x)<140 && Mathf.Abs(u.transform.position.z)<140 && u.transform.position.y>-20 && u.transform.position.y<60);
   int kills=(int)Get(field,"BlueKills")+(int)Get(field,"AmberKills");
   bool open=doors==null || !(bool)Get(doors,"Shut");
   // Then let the clock run out, with the round and match banners, to the result page.
   int guard=0;
   while(State()=="Match" && guard++<40){Set(field,"Clock",.4f);if((bool)Get(field,"Picking"))Call(field,"SetPicker",false);if((float)Get(field,"ReadyTime")>0)Set(field,"ReadyTime",.05f);Run(9);}
   var hudNow=Get(field,"hud");
   if(turn==0)
   {
    // Medals first, one page each, then the table, all of it over the hall.
    var won=((IEnumerable)Get(Get(hudNow,"spoils"),"medals")).Cast<int>().ToArray();var now=(int[])Get(profile,"medals");
    string first=Get(hudNow,"panel").ToString(),page=Get(Get(hudNow,"menu"),"page").ToString();int pages=0;
    while(Get(hudNow,"panel").ToString()=="Medal" && pages<20){Call(hudNow,"NextMedal");pages++;}
    Check("The result opens over the hall, "+mode,page=="Hall" && first==(won.Length>0?"Medal":"Result") && pages==won.Length && Get(hudNow,"panel").ToString()=="Result" && now.Sum()-had.Sum()==won.Length,
     $"page {page}, first {first}, medals {string.Join(" ",won)}, counted {now.Sum()-had.Sum()}");
   }
   Check(place,units.Length==10 && ready && open && inside && far>12 && State()=="Results",
    $"ready {ready}, gates open {open}, inside {inside}, widest way {far:0}, kills {kills}, end {State()} after {guard} rounds");
   Call(field,"Hangar");
  }
 }
 if(Wanted("loss"))
 {
  Restore();Call(field,"Hangar");
  Call(field,"Select",Enum.Parse(T("Mode"),"TeamBattle"));Set(profile,"map",4);
  Call(field,"Begin");Call(field,"SetPicker",false);Set(field,"ReadyTime",.05f);Run(.3f);
  var pilot=(Mech)Get(field,"Pilot");
  var bots=(IList)Get(field,"bots");bots.Clear();
  void Fell(){Set(pilot,"protection",0f);var hit=Activator.CreateInstance(T("Hit"));Set(hit,"Blast",99999f);var foe=((IEnumerable)Get(field,"units")).Cast<Mech>().First(u=>u.transform!=pilot.transform && Get(u,"Team").ToString()=="Amber");Call(field,"HurtMech",foe,pilot,hit);}
  Set(profile,"medals",new[]{209,74,102});
  Fell();
  bool down=!(bool)Get(pilot,"Alive") && (bool)Get(field,"Lost");
  Run(.3f);
  var plate=(IDictionary)Get(Get(Get(field,"hud"),"battle"),"elements");
  string Plate(string part)=>((Text)plate["Loss/PlayerBoard/PlayerInfo/"+part]).text;
  string board=string.Join(" ",new[]{"Name","LvValue","Title","Medals/Golds","Medals/Silvers","Medals/Brozens"}.Select(Plate));
  Check("The board of the lost mech names the player",board==$"Fedora LV.{Get(profile,"rank")} Platinum 209 74 102",board);
  Run(5.3f);bool picker=(bool)Get(field,"Picking");
  Call(field,"SetPicker",false);
  float wait=5.3f;while(!(bool)Get(pilot,"Alive") && wait<40){Run(.5f);wait+=.5f;}
  Check("A lost mech in the team battle",down && picker && wait<=F(Get(Get(field,"Rule"),"rebornTime"))+2,$"selection after five seconds {picker}, back after {wait:0.0} s, rule {Get(Get(field,"Rule"),"rebornTime")} s");
  // Building the interface anew after a pause must not show its blank state, not even for a frame.
  Set(pilot,"Hp",777f);Call(field,"Update");
  Call(field,"Pause");
  string[] row={"Lens Shift","Mini Map:","Details:","report","Vote","Quit game","Return game"};
  var written=((Component)Get(Get(field,"hud"),"sheetRoot")).GetComponentsInChildren<Text>().Select(t=>t.text).ToList();
  Check("The table lists all ten with their mech",written.Count(t=>t=="Fedora")==1 && ((IEnumerable)Get(field,"units")).Cast<Mech>().All(u=>written.Contains((string)Get(u,"Nick"))),written.Count+" words");
  Check("The options window has its switches and buttons",row.All(written.Contains),string.Join(", ",row.Where(r=>!written.Contains(r))));
  Call(field,"Resume");
  var options=T("Options");var flip=options.GetMethod("Flip",flags);
  Vector2 Swing()=>(Vector2)Call(field,"Swing",new Vector2(6,0),1/60f);
  bool lens=(bool)Get(options,"Lens");
  if(lens)flip.Invoke(null,new object[]{2});
  float plain=Swing().x;Call(field,"Swing",Vector2.zero,.2f);
  flip.Invoke(null,new object[]{2});
  float[] soft={Swing().x,Swing().x,Swing().x};
  if(!lens)flip.Invoke(null,new object[]{2});
  Check("The lens shift closes half of the gap sixty times a second",Mathf.Abs(plain-6)<.01f && Mathf.Abs(soft[0]-3)<.01f && Mathf.Abs(soft[1]-4.5f)<.01f && Mathf.Abs(soft[2]-5.25f)<.01f,$"without {plain:0.00}, with it {string.Join(" ",soft.Select(v=>v.ToString("0.00")))}");
  var shownNow=(IDictionary)Get(Get(Get(field,"hud"),"battle"),"elements");
  string health=((Text)shownNow["HP/Val"]).text;
  Check("The interface right after a pause",health=="777" && State()=="Match" && Time.timeScale==1,$"health {health}, {State()}");
  Call(field,"Hangar");
  Call(field,"Select",Enum.Parse(T("Mode"),"Elimination"));Call(field,"NextStage");
  Call(field,"Begin");Call(field,"SetPicker",false);Set(field,"ReadyTime",.05f);Run(.3f);
  pilot=(Mech)Get(field,"Pilot");((IList)Get(field,"bots")).Clear();
  Fell();Run(20);
  Check("A lost mech in the hunt stays out for the round",!(bool)Get(pilot,"Alive") && !(bool)Get(field,"Picking"),"alive "+Get(pilot,"Alive"));
  Call(field,"Hangar");
 }
 if(Wanted("mission"))
 foreach(bool own in new[]{false,true})
 for(int level=0;level<3;level+=2)
 {
  Restore();Call(field,"Hangar");
  Call(field,"Select",Enum.Parse(T("Mode"),"Control"));
  Call(field,"Select",Enum.Parse(T("Mode"),"Dragon"));
  Set(profile,"difficulty",level);Set(profile,"raidDay","");
  if(own)Call(field,"ToggleRaidKit");
  int gold=Convert.ToInt32(Get(profile,"gold"));
  Call(field,"Begin");
  var raid=Get(field,"Raid");var pilot=(Mech)Get(field,"Pilot");
  string suit=(string)Get(Get(Get(pilot,"Profile"),"Spec"),"name");
  Run(6);
  int most=0,killed=0;float t=0;
  var foes=(IList)Get(raid,"enemies");
  while(!(bool)Get(raid,"BossActive") && t<400)
  {
   Set(pilot,"protection",9f);
   Run(1);t+=1;most=Mathf.Max(most,foes.Count);
   while(foes.Count>0 && t>3){Call(raid,"Strike",foes[0],1e9f);killed++;}
  }
  int total=(int)Get(Get(raid,"spec"),"Count");
  bool boss=(bool)Get(raid,"BossActive");
  Run(12);
  float health=(float)Get(Get(field,"Dragon"),"Health");
  long points=(long)Get(raid,"Score");
  Call(raid,"HitDragon",2000000000,false,Vector3.zero);
  points=(long)Get(raid,"Score")-points;
  float left=F(Get(field,"Clock"));
  long quick=(long)Get(raid,"TimeScore"),whole=(long)Get(raid,"Total");
  Run(8);
  int won=Convert.ToInt32(Get(profile,"gold"))-gold;
  var pay=Get(raid,"Purse");int grade=(int)Call(pay,"Grade",whole);
  Check($"Mission {(own?"with an own mech":"with the loan mech")}, level {level}",boss && killed==total && State()=="Results" && won==((int[])Get(pay,"gold"))[grade] && Math.Abs(points-health)<2 &&
   quick==300*Mathf.FloorToInt(566+left) && (long)Get(profile,"careerBest")>=whole,
   $"{suit}, {killed}/{total} monsters, dragon after {t:0} s, {State()}, gold +{won}, dragon health {health:N0}, points for it {points:N0}, {quick:N0} for the time, {whole:N0} in all, grade {grade}");
  // The two windows after the mission.
  var hud=Get(field,"hud");var cards=Get(hud,"prizes");
  int free=(int)Get(cards,"Free"),goods=0;float wait=0;
  int Goods(){int n=0;foreach(var row in (IEnumerable)Get(profile,"satchel"))n+=(int)Get(row,"quantity");return n;}
  while(!(bool)Get(cards,"Ready") && wait<30){Call(cards,"Advance",1/30f);wait+=1/30f;}
  goods=Goods();
  var click=cards.GetType().GetMethod("Click",flags,null,new[]{typeof(int)},null);
  for(int i=0;i<free;i++){click.Invoke(cards,new object[]{i});for(int k=0;k<40;k++)Call(cards,"Advance",1/30f);Call(cards,"Close");}
  bool gave=Goods()>goods || free==0;
  Set(profile,"gems",100);
  bool finished=(bool)Get(cards,"Finished");
  click.Invoke(cards,new object[]{4});
  bool asks=(bool)Get(cards,"Asking") || grade==0;
  Call(cards,"Close");
  ((Action)Get(cards,"done"))();
  bool table=Get(hud,"panel").ToString()=="Mission";
  Call(hud,"Leave");
  Check($"   the cards and the result, level {level}",free==grade && wait>4 && gave && finished && asks && table && State()=="Hangar" && Convert.ToInt32(Get(profile,"gems"))==100,
   $"{wait:0.0} s to the cards, {free} free, something won {gave}, a fourth card asks {asks}, result {table}, then {State()}");
 }
 if(Wanted("mission"))
 {
  object raid=null;Mech pilot=null;
  void Mission(int level)
  {
   Restore();Call(field,"Hangar");
   Call(field,"Select",Enum.Parse(T("Mode"),"Control"));
   Call(field,"Select",Enum.Parse(T("Mode"),"Dragon"));
   Set(profile,"difficulty",level);
   Call(field,"Begin");
   raid=Get(field,"Raid");pilot=(Mech)Get(field,"Pilot");
   Run(6);
  }
  void Near(string name,float actual,float expected,float tolerance)=>
   Check(name,Mathf.Abs(actual-expected)<=tolerance,$"{actual:0.00} s, expected {expected:0.00}");
  // --- From the last kill to the dragon, against two recorded missions
  Mission(0);
  var foes=(IList)Get(raid,"enemies");
  for(int i=0;i<20000 && F(Get(raid,"transition"))<0;i++)
  {
   Set(pilot,"protection",9f);Call(field,"Update");
   while(foes.Count>0)Call(raid,"Strike",foes[0],1e9f);
  }
  Set(field,"yaw",-60f);Call(field,"Update");
  Vector3 spot=pilot.transform.position;int run=(int)Get(raid,"Combo");
  // 44 monsters pay ten or twenty thousand each, with up to a fifth on top, and the section three million.
  long earned=(long)Get(raid,"Score");
  string shown=((Text)Get(Get(Get(field,"hud"),"battle"),"teamScore")).text;
  Check("The points of the monsters",earned>=3000000+44*10000 && earned<=3000000+44*24000 && shown==earned/1000+"K",$"{earned:N0}, list shows {shown}");
  float clock=0,dark=-1,film=-1,fight=-1,born=-1,bar=-1;string title="";
  while(clock<30)
  {
   Set(pilot,"protection",9f);Call(field,"Update");clock+=step;
   if(dark<0 && F(Get(raid,"Darkness"))>=1)dark=clock;
   if(film<0 && (bool)Get(raid,"Cinematic"))film=clock;
   if(fight<0 && (bool)Get(raid,"BossActive")){fight=clock;title=((Text)((IDictionary)Get(Get(Get(field,"hud"),"battle"),"elements"))["Title"]).text;}
   if(born<0 && ((Component)Get(Get(field,"Dragon"),"Root")).gameObject.activeSelf)born=clock;
   if(bar<0 && F(Get(raid,"BarAge"))>=0)bar=clock;
  }
  Near("The screen is black after the two lines",dark,12.55f,.15f);
  Near("The film starts on the black screen",film,15.05f,.15f);
  Near("The fight cuts the film",fight-film,8.52f,.1f);
  Near("The dragon is born",born-fight,1.05f,.1f);
  Near("Its bar comes up",bar-fight,1.4f,.1f);
  Check("The film leaves the pilot alone",Vector3.Distance(spot,pilot.transform.position)<.2f && Mathf.Abs(Mathf.DeltaAngle(F(Get(field,"yaw")),-60))<.5f && run>0,
   $"{Vector3.Distance(spot,pilot.transform.position):0.00} m, heading {Get(field,"yaw")}, run of {run}");
  Check("The easy mission has its own title",title=="Defeat Yogda·Soto!",title);
  // --- A pilot on his own is the whole team
  Mission(1);
  int gems=Convert.ToInt32(Get(profile,"gems"));
  void Fell(){Set(pilot,"protection",0f);Set(pilot,"Armor",0f);Call(field,"DamagePilot",1e8f,pilot.transform.position+Vector3.forward,null);}
  // Seconds until the pilot stands again, or -1 if he does not. No diamond and no coin may be spent.
  float Back(float limit){for(float t=0;t<limit;t+=step){Call(field,"Update");if((bool)Get(pilot,"Alive"))return t+step;}return -1;}
  Set(field,"yaw",140f);Set(field,"pitch",-12f);
  Fell();Call(field,"Update");
  bool window=(bool)Get(raid,"Down");
  float gift=Back(3)+step;
  Check("The first loss of a mission is free and over at once",!window && gift>.1f && gift<.4f && F(Get(field,"yaw"))==140 && F(Get(field,"pitch"))==0 && Mathf.Abs(F(Get(raid,"Charge"))-150)<4,
   $"window {window}, back after {gift:0.00} s, heading {Get(field,"yaw")}, pitch {Get(field,"pitch")}, energy {Get(raid,"Charge"):0}");
  var pauses=new List<string>();bool free=true;string voice="";
  for(int i=0;i<3;i++)
  {
   Set(pilot,"protection",9f);Run(1);Fell();Call(field,"Update");
   bool page=(bool)Get(raid,"Down") && (bool)Get(raid,"Waits");
   voice=((AudioSource)Get(Get(field,"sounds"),"herald")).clip.name;
   float pause=Back(16)+step;
   free&=page && Mathf.Abs(pause-10)<.1f;pauses.Add(pause.ToString("0.0"));
  }
  Check("The next three losses heal themselves after ten seconds",free && Convert.ToInt32(Get(profile,"gems"))==gems,$"{string.Join(", ",pauses)} s, diamonds {gems}->{Get(profile,"gems")}");
  Check("The voice for the own loss, not the one for a team mate",voice=="guide_26",voice);
  Set(pilot,"protection",9f);Run(1);
  Fell();Run(14.7f);
  bool waits=F(Get(field,"ending"))<=0 && !(bool)Get(pilot,"Alive");
  Run(.6f);
  bool lost=F(Get(field,"ending"))>0;
  Run(6);
  Check("From the fifth on fifteen seconds to buy a way back, then the mission is lost",waits && lost && State()=="Results" && Get(field,"outcome").ToString()=="Defeat" && Convert.ToInt32(Get(profile,"gems"))==gems,
   $"waits {waits}, lost {lost}, {State()}, {Get(field,"outcome")}, diamonds {gems}->{Get(profile,"gems")}");
  Mission(1);
  Set(profile,"gems",1000);((IList)Get(profile,"satchel")).Clear();
  Set(raid,"gifts",0);
  Fell();Run(2);
  int price=(int)Get(raid,"RevivePrice");
  bool paid=(bool)Call(raid,"Pay");Call(raid,"Return");Run(2);
  Check("Five diamonds bring the pilot back",paid && price==5 && Convert.ToInt32(Get(profile,"gems"))==995 && (bool)Get(pilot,"Alive"),$"price {price}, {Get(profile,"gems")} left, alive {Get(pilot,"Alive")}");
  // --- Coins, first-aid kits and the shop of the landing area
  Mission(1);
  Set(profile,"gems",1000);Set(profile,"gold",5000);
  int Own(int id)=>(int)Call(profile,"Count",id);
  Call(profile,"Stow",1004,3);int coins=Own(1004);
  Set(raid,"gifts",0);
  Fell();Run(2);
  bool byCoin=(bool)Get(raid,"PaysCoins");price=(int)Get(raid,"RevivePrice");
  Call(raid,"Pay");Call(raid,"Return");Run(3);
  Check("Revival coins pay first",byCoin && price==1 && Own(1004)==coins-1 && Convert.ToInt32(Get(profile,"gems"))==1000,$"price {price}, coins {coins}->{Own(1004)}, diamonds {Get(profile,"gems")}");
  var stores=(Array)Get(Get(T("DragonScript"),"Data"),"stores");
  pilot.transform.position=new Vector3(0,pilot.transform.position.y,-8);Physics.SyncTransforms();Set(pilot,"protection",9f);Run(.1f);
  bool away=!(bool)Get(raid,"AtStore");
  pilot.transform.position=(Vector3)Get(stores.GetValue(0),"at")+new Vector3(2,1.2f,-3);Physics.SyncTransforms();Set(pilot,"protection",9f);Run(.3f);
  bool near=(bool)Get(raid,"AtStore");
  var shelf=(Array)raid.GetType().GetProperty("Goods",flags).GetValue(null);
  var bought=new List<string>();bool fits=true;int spent=0;
  foreach(var row in shelf)
  {
   int gem=(int)Get(row,"gems"),coin=(int)Get(row,"gold"),id=(int)Get(row,"suit");
   int g0=Convert.ToInt32(Get(profile,"gems")),c0=Convert.ToInt32(Get(profile,"gold")),k0=(int)Get(raid,"Kits"),before=(int)Call(raid,"Left",row);
   Call(field,"SetShop",true);bool open=(bool)Get(field,"Shopping") && Get(Get(field,"hud"),"panel").ToString()=="Store";
   Call(raid,"Buy",row);
   bool ok=open && !(bool)Get(field,"Shopping") && g0-Convert.ToInt32(Get(profile,"gems"))==gem && c0-Convert.ToInt32(Get(profile,"gold"))==coin && (int)Call(raid,"Left",row)==before-1;
   spent+=gem;
   if(id!=0)
   {
    // The mech comes three quarters of a second later.
    Set(pilot,"protection",9f);Run(.6f);
    bool late=(int)Get(Get(Get(pilot,"Profile"),"Spec"),"id")!=id;
    Run(.3f);
    var spec=Get(Get(pilot,"Profile"),"Spec");
    ok&=late && (int)Get(spec,"id")==id && F(Get(pilot,"Hp"))==F(Get(spec,"hp")) && Mathf.Abs(F(Get(raid,"Charge"))-150)<8 && !(bool)Get(pilot,"HasBlade");
    Set(pilot,"protection",9f);Run(2.2f);
    Set(raid,"classicCharge",500f);Set(pilot,"Energy",1f);
    // Every one of them uses its skill.
    float charge=F(Get(raid,"Charge"));
    Call(raid,"UseSkill",(Vector3)Get(pilot,"Eye"),pilot.transform.forward);Run(.4f);
    ok&=F(Get(raid,"Charge"))<charge-20;
   }
   else ok&=(int)Get(raid,"Kits")==k0+(int)Get(row,"count");
   bought.Add(Get(row,"name")+(ok?"":" FAILED"));
   fits&=ok;
  }
  Check("The shop of the mission sells its goods",away && near && fits,$"away from a store {!away}, near one {near}, {spent} diamonds: {string.Join(", ",bought)}");
  int had=(int)Get(raid,"Kits");
  Set(raid,"kitLeft",0f);Set(pilot,"Hp",100f);Call(raid,"UseKit");
  float healed=F(Get(pilot,"Hp"))/F(Get(pilot,"MaxHp"));
  Set(pilot,"Hp",100f);Call(raid,"UseKit");bool early=F(Get(pilot,"Hp"))>200;
  for(int i=0;i<11;i++){Set(pilot,"protection",9f);Run(1);}
  Set(pilot,"Hp",100f);Call(raid,"UseKit");
  Check("A first-aid kit heals once in ten seconds",healed==1 && !early && F(Get(pilot,"Hp"))>200 && (int)Get(raid,"Kits")==had-2,$"healed to {healed:P0}, a second one at once {early}, {had}->{Get(raid,"Kits")}");
  // --- The monsters of the tables
  Mission(1);
  var pack=(IList)Get(raid,"enemies");var acts=new HashSet<string>();
  for(int i=0;i<900;i++){Set(pilot,"protection",9f);Call(field,"Update");foreach(var foe in pack)acts.Add(Get(foe,"Act").ToString());}
  int alive=pack.Count;
  while(pack.Count>0)Call(raid,"Strike",pack[0],1e9f);
  var dead=(IEnumerable)Get(raid,"fallen");
  int lying=((ICollection)dead).Count;var mark=dead.Cast<object>().First();
  Run(2.8f);bool still=dead.Cast<object>().Contains(mark);Run(.4f);bool gone=!dead.Cast<object>().Contains(mark);
  Check("Monsters bite, throw, slam and dash, and lie for three seconds",acts.IsSupersetOf(new[]{"Run","Bite","Throw","Slam","Dash"}) && alive>5 && lying==alive && still && gone,
   $"{string.Join(" ",acts)}, {alive} killed, {lying} on the floor, there after 2.8 s {still}, gone after 3.2 s {gone}");
  for(int i=0;i<200 && !(bool)Get(raid,"DragonBorn");i++){Set(pilot,"protection",9f);Run(.5f);while(pack.Count>0)Call(raid,"Strike",pack[0],1e9f);}
  Run(1);Set(Get(field,"Dragon"),"nextAttack",1e9f);
  Call(raid,"Summon",1244,99);
  int balls=0;
  for(int i=0;i<21;i++){Set(pilot,"protection",9f);Run(1);int n=0;foreach(var foe in pack)if((bool)Get(foe,"Burning"))n++;balls=Mathf.Max(balls,n);}
  object first=pack[0];
  for(int i=pack.Count-1;i>0;i--)Call(raid,"Strike",pack[i],1e9f);
  ((Transform)Get(first,"Root")).position=pilot.transform.position+pilot.transform.forward*4;
  Set(pilot,"Armor",0f);Set(pilot,"Hp",20000f);
  for(int i=0;i<60 && F(Get(pilot,"Hp"))>=20000;i++){Set(pilot,"protection",0f);Call(field,"Update");}
  float loss=20000-F(Get(pilot,"Hp"));
  Check("The dragon calls eight fireballs that blow themselves up",balls>=6 && loss>=4500 && loss<=9000,$"{balls} at the same time, one takes {loss:0}");
  // --- Who falls to the dragon stands on the outer pad again
  Set(raid,"gifts",0);
  float off=0;
  for(int i=0;i<6;i++)
  {
   Fell();Run(.2f);Call(raid,"Return");
   var at=pilot.transform.position;off=Mathf.Max(off,Mathf.Max(Mathf.Abs(at.x-.2f),Mathf.Abs(at.z-22.6f)));
   Set(pilot,"protection",9f);Run(.2f);
  }
  Check("The dragon's pilot returns to the outer pad",off<=2.6f,$"at most {off*2:0.0} m from the middle of the ten metres of Dragon_Fight");
  // --- What a rocket does to the dragon: no weak spot, and less than its full 20,000
  var beast=Get(field,"Dragon");
  float Lost(bool rocket)
  {
   Set(raid,"<AutoFire>k__BackingField",false);
   for(int i=0;i<40;i++){Set(pilot,"protection",9f);Call(field,"Update");}
   Set(raid,"contactPoint",((Transform)Get(beast,"Root")).position);Set(raid,"onBoss",true);Set(raid,"critical",true);Set(raid,"locked",null);
   float from=F(Get(beast,"Health"));
   Call(raid,"Fire",(Vector3)Get(pilot,"Eye"),pilot.transform.forward,rocket);
   for(int i=0;i<60 && F(Get(beast,"Health"))==from;i++){Set(pilot,"protection",9f);Call(field,"Update");}
   return from-F(Get(beast,"Health"));
  }
  Set(raid,"rage",0f);
  float shot=Lost(false),missile=Lost(true);
  Check("Rounds and rockets against the dragon",Mathf.Abs(shot-3200)<2 && Mathf.Abs(missile-18400)<2,$"a round on the weak spot {shot:0}, a rocket {missile:0}");
  // --- Rage: the 25th, 55th and 95th kill of a run give fifteen seconds of stronger rounds
  var mad=new List<int>();
  Set(raid,"<Combo>k__BackingField",0);
  for(int i=1;i<=100;i++){Set(raid,"rage",0f);Call(raid,"Tally");if((bool)Get(raid,"Raging"))mad.Add(i);}
  Set(raid,"rage",15f);
  float angry=Lost(false),stillRocket=Lost(true);
  Set(raid,"rage",15f);float lasted=0;
  while((bool)Get(raid,"Raging") && lasted<20){Set(pilot,"protection",9f);Call(field,"Update");lasted+=step;}
  Check("Rage after 25, 55 and 95 kills",string.Join(" ",mad)=="25 55 95" && Mathf.Abs(angry-4160)<2 && Mathf.Abs(stillRocket-18400)<2 && Mathf.Abs(lasted-15)<.1f,
   $"at {string.Join(", ",mad)}, a round does {angry:0}, a rocket {stillRocket:0}, for {lasted:0.0} s");
  Call(field,"Hangar");
 }
}
catch(Exception e){Check("The script ran to its end",false,e.Message+" "+e.StackTrace?.Split('\n').FirstOrDefault(l=>l.Contains("MechFront")));}
finally
{
 Application.logMessageReceived-=Listen;
 Restore();Call(profile,"Save");
 try{Call(field,"Hangar");}catch(Exception e){log.Add("hangar "+e.Message);}
 ((Behaviour)field).enabled=true;
}
Check("No error in the console",trouble.Count==0,string.Join(" | ",trouble.Take(5)));
log.Add($"{log.Count(l=>l.StartsWith("PASS"))} passed, {failed} failed");
File.WriteAllLines("../GameChecks.txt",log);
return string.Join("\n",log);
