using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using MechFront;
// Walks, jets, hovers, fires and strikes with real mechs and compares every step with the formulas of the 4.9.18
// client listed in Logs/Mechanics-0.14.0.md.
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

const float dt=1/60f;
Mech pilot=null;object spec=null;float unit=1;
void Begin(string mode,int chassis,int map)
{
 Call(field,"Hangar");
 Call(field,"ChooseChassis",chassis);
 Set(Get(field,"Profile"),"map",map);
 Call(field,"Select",Enum.Parse(T("Mode"),mode));
 Call(field,"Begin");
 Set(field,"ReadyTime",0f);
 pilot=(Mech)Get(field,"Pilot");
 unit=F(Get(pilot,"Unit"));
 spec=Get(Get(pilot,"Profile"),"Spec");
 Set(pilot,"protection",0f);
}
void Drive(Vector3 move,bool boost=false,bool guard=false,float yaw=0)=>Call(pilot,"Drive",move,yaw,0f,boost,guard,dt);
Vector3 V()=>(Vector3)Get(pilot,"velocity")/unit;
void Rest(){for(int i=0;i<200;i++)Drive(Vector3.zero);}
float S(string key)=>F(Get(spec,key));
float top=0;

// Walking.
Begin("Control",2,0);
top=F(Get(Get(pilot,"Profile"),"Speed"));
for(int i=0;i<116;i++)Drive(Vector3.forward);
Near("The legs are locked while the cockpit starts",V().magnitude,0,0);
Rest();
for(int i=0;i<3;i++)Drive(Vector3.forward);
Near("Three frames at 100 metres per second squared",V().magnitude,5,.01);
for(int i=0;i<40;i++)Drive(Vector3.forward);
Near("Top speed",V().magnitude,top,.01);
Drive(Vector3.zero);
Near("Braking takes the same 100",V().magnitude,top-100*dt,.02);
Rest();
Near("The mech comes to rest",V().magnitude,0,0);
Drive(Vector3.forward);
int kept=0;
for(int i=0;i<40 && Mathf.Abs(V().x)<.001f;i++){Drive(Vector3.right);kept++;}
Near("The first half step keeps its direction, seconds",kept*dt,S("stepSeconds")*.5f,2*dt);
Rest();
for(int i=0;i<60;i++)Drive(Vector3.forward);
Drive(Vector3.right);
Near("A sharp turn first loses forward speed",V().z,(top-100*dt)*top/Mathf.Sqrt(Mathf.Pow(Mathf.Max(top,Mathf.Sqrt((top-100*dt)*(top-100*dt)+100*dt*100*dt)),2)),.12);
Near("and gains the same to the side",V().x,100*dt,.12);

// Jets.
Rest();
int jets=(int)Get(pilot,"Jets");
Call(pilot,"Drive",Vector3.zero,90f,0f,true,false,dt);
Near("A jet from a standstill goes where the pilot looks",V().x,S("jetSpeed"),.05);
for(int i=0;i<5;i++)Call(pilot,"Drive",Vector3.forward,0f,0f,false,false,dt);
Near("A running jet cannot be steered",V().x,S("jetSpeed"),.05);
int frames=6;
while((bool)Get(pilot,"Boosting") && frames<200){Call(pilot,"Drive",Vector3.zero,0f,0f,false,false,dt);frames++;}
Near("Length of the jet, seconds",frames*dt,S("jetDuration"),1.5*dt);
Near("The mech stands still after it",V().magnitude,0,0);
Near("One charge is gone",(int)Get(pilot,"Jets"),jets-1,0);

// Broken legs.
Rest();
for(int i=0;i<60;i++)Drive(Vector3.forward);
var modules=(float[])Get(pilot,"modules");modules[1]=0;((bool[])Get(pilot,"broken"))[1]=true;
Drive(Vector3.forward);
Near("Broken legs brake instead of stopping dead",V().magnitude,top-100*dt,.02);
for(int i=0;i<30;i++)Drive(Vector3.forward);
Near("Broken legs hold the mech",V().magnitude,0,0);
Check("and keep the jets down",!(bool)Get(pilot,"CanJet"),"");

// Crystal.
Begin("Control",2,0);
Rest();Rest();
Call(pilot,"Carry",true);
for(int i=0;i<60;i++)Drive(Vector3.forward);
Near("A carrier walks at nine tenths",V().magnitude,top*.9,.02);
Call(pilot,"Carry",false);

// Hovering: the Scout class carries the booster.
int flyer=-1,guard=-1;
var roster=(Array)Get(T("Chassis"),"Standard");
for(int i=0;i<roster.Length;i++)
{
 int type=(int)Get(Get(roster.GetValue(i),"Spec"),"skillType");
 if(type==1 && flyer<0)flyer=i;
 if(type==3 && guard<0 && F(Get(Get(roster.GetValue(i),"Spec"),"hotPerAtk"))>0)guard=i;
}
Begin("Control",flyer,0);
Rest();Rest();
for(int i=0;i<30;i++)Drive(Vector3.forward);
float floor=pilot.transform.position.y;
Check("The booster starts",(bool)Call(pilot,"Special"),"");
Near("from a standstill",V().magnitude,0,0);
var move=Get(pilot,"abilityMotion");
float seconds=0;
while((pilot.transform.position.y-floor)/unit<F(Get(move,"boostRise"))-.12f && seconds<3){Drive(Vector3.zero);seconds+=dt;}
Near("Seconds to the hovering height",seconds,F(Get(Get(spec,"Ability"),"lift")),.05);
for(int i=0;i<40;i++)Drive(Vector3.right*.0f);
Near("Hovering height in metres",(pilot.transform.position.y-floor)/unit,F(Get(move,"boostRise")),.12);
for(int i=0;i<30;i++)Drive(Vector3.back);
Near("Hovering speed",V().magnitude,F(Get(move,"boostVelocity_base")),.05);
bool jetFree=(bool)Get(pilot,"CanJet");
Check("No jet in the air",!jetFree,"");
float gain=S("hotPerAtk")*F(Get(move,"hotRatio"));
Set(pilot,"Heat",0f);Set(pilot,"shotCooldown",0f);Set(pilot,"draw",0f);
Call(pilot,"Primary");
Near("Heat of a shot in the air",F(Get(pilot,"Heat"))*S("hot"),Mathf.Floor(gain),.5);
Call(pilot,"Special");
seconds=0;
while((pilot.transform.position.y-floor)/unit>.1f && seconds<3){Drive(Vector3.zero);seconds+=dt;}
Near("Free fall to the floor, seconds",seconds,Math.Sqrt(2*F(Get(move,"boostRise"))/10),.09);

// Heat and crosshair.
Begin("Control",guard,0);
Rest();Rest();
float narrow=S("minDistributionStand")+2,wide=S("maxDistributionStand")+2;
Near("Crosshair at rest",F(Get(pilot,"Sight")),narrow,.01);
Set(pilot,"shotCooldown",0f);Set(pilot,"draw",0f);
Check("The gun fires",(bool)Call(pilot,"Primary"),"");
Near("Heat of a shot",F(Get(pilot,"Heat"))*S("hot"),S("hotPerAtk"),.5);
Drive(Vector3.zero);
Near("A shot opens the crosshair",F(Get(pilot,"Open")),Mathf.Min(wide,narrow+S("distributionPlusPerBulletStand")),.01);
Near("It closes by 18 pixels a second",F(Get(pilot,"Sight")),Mathf.Max(narrow,F(Get(pilot,"Open"))-18*dt),.01);
for(int i=0;i<60;i++)Drive(Vector3.forward);
Near("Crosshair on the move",F(Get(pilot,"Sight")),S("minDistributionRun")+2,.35);
Rest();
Check("The shield rises",(bool)Call(pilot,"Special"),"");
Drive(Vector3.zero);
Near("The shield holds the crosshair open",F(Get(pilot,"Open")),wide,.01);
for(int i=0;i<60;i++)Drive(Vector3.forward);
Near("Speed behind the shield",V().magnitude,F(Get(Get(pilot,"Profile"),"Speed"))-S("shieldReduceVelocity"),.02);
Set(pilot,"Heat",.2f);Set(pilot,"shotCooldown",0f);Set(pilot,"draw",0f);
Call(pilot,"Primary");
Near("A running skill adds no heat",F(Get(pilot,"Heat")),.2,.0001);
Call(pilot,"Special");
Set(pilot,"Heat",1f);Set(pilot,"Overheated",true);
float cool=F(Get(Get(spec,"Arms"),"cool"));
frames=0;
while((bool)Get(pilot,"Overheated") && frames<2000){Drive(Vector3.zero);frames++;}
Near("An overheated gun returns at the share of the table",F(Get(pilot,"Heat")),cool,.02);

// Recoil of a rifle and of an automatic gun.
object Arms(int id)=>Call(T("MechRules"),"Arms",id);
var kick=Activator.CreateInstance(T("Kick"),true);
Vector2 View()=>(Vector2)Get(kick,"View");
Call(kick,"Shot",Arms(881301),.5f);
Near("Rifle, degrees up",View().x,-1.784,.001);
Near("Rifle, degrees to the side",View().y,-.446,.001);
frames=0;while(View().magnitude>.0001f && frames<400){Call(kick,"Advance",dt);frames++;}
Near("Rifle, seconds back to rest",frames*dt,1.839/3,2*dt);
Call(kick,"Reset");
for(int i=0;i<12;i++){Call(kick,"Shot",Arms(881101),.1f);for(int k=0;k<6;k++)Call(kick,"Advance",dt);}
Near("Gatling climbs to the edge of its box",View().x,-.63,.02);
Call(kick,"Release");
frames=0;while(View().magnitude>.0001f && frames<400){Call(kick,"Advance",dt);frames++;}
Near("and comes back at 20 degrees a second",frames*dt,.7/20,2*dt);

// Swords take one enemy, and the aim decides the part.
var reach=T("FieldGame").GetMethod("Reach",flags);
string Part(Vector3 aim,float far)
{
 var args=new object[]{pilot,pilot.transform.position+Vector3.forward*far*unit,(Vector3)Get(pilot,"Eye")+Vector3.forward*far*unit,aim.normalized,null};
 return (bool)reach.Invoke(null,args)?args[4].ToString():"miss";
}
Vector3 Turn(float pitch,float yaw)=>Quaternion.Euler(pitch,yaw,0)*Vector3.forward;
float edge=S("bladeReach");
Check("Straight at the head",Part(Turn(0,0),edge*.9f)=="Head",Part(Turn(0,0),edge*.9f));
Check("Ten degrees low",Part(Turn(10,0),edge*.9f)=="Chest",Part(Turn(10,0),edge*.9f));
Check("Twenty degrees low",Part(Turn(20,0),edge*.9f)=="Belly",Part(Turn(20,0),edge*.9f));
Check("Forty degrees off",Part(Turn(0,40),edge*.9f)=="Leg",Part(Turn(0,40),edge*.9f));
Check("Behind the back",Part(Turn(0,100),edge*.9f)=="miss",Part(Turn(0,100),edge*.9f));
Check("Out of reach",Part(Turn(0,0),edge*1.1f)=="miss",Part(Turn(0,0),edge*1.1f));

Call(field,"Hangar");
File.WriteAllLines(Path.Combine(Application.dataPath,"../MotionChecks.txt"),log);
return string.Join("\n",log.Where(l=>l.StartsWith("FAIL")).Concat(new[]{(log.Count-failed)+" passed, "+failed+" failed"}));
