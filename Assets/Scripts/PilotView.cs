using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MechFront
{
    // The pilot's own cockpit and weapons, built like the prefab fpsrole/m01 of the client: one camera of 50
    // degrees draws the weapons over the world, another of 45 degrees draws the cockpit over the weapons.
    internal sealed class PilotView
    {
        private const int CabinLayer=24;
        private readonly FieldArt art;
        private readonly Camera eye;
        internal readonly Camera Lens;
        private readonly Camera window;
        private readonly Transform rig;
        // The cockpit turns inside a frame that slides and rolls. The weapons hang on a rack of their own.
        internal readonly Transform Frame,Hull,Rack;
        // The prefab hangs a grey light on the camera for the weapon layer, 50 degrees above the horizon. Nine
        // recorded frames give its strength. It keeps its place in the world while the pilot turns, and its script
        // lists 20 as the factor for movement, read here as degrees per metre.
        private static readonly Vector3 HandLight=new(-.641f,.767f,.033f);
        private const float HandPower=1.3f,HandTurn=20;
        private float swing;
        private Vector3 lastPlace;
        private readonly Dictionary<string,Armory.Arm> arms=new();
        private readonly Dictionary<string,MeshRenderer> rooms=new();
        private readonly Dictionary<string,CabinScreen> screens=new();
        private readonly Transform shield,spark,field,slash;
        private readonly MeshRenderer sparkSurface;
        private Armory.Arm gun,pod,sword;
        private MeshRenderer room;
        private CabinScreen screen;
        private bool away,guarding,hot,slashing,dashing;
        private float flash,lift;
        private int flashFrame;

        private readonly MaterialPropertyBlock paint=new(),glow=new();
        private readonly Vector4[] probe=new Vector4[7];
        private int cell=-1;
        private static readonly int Heat=Shader.PropertyToID("_Heat"),HeatAt=Shader.PropertyToID("_HeatAt"),
            Sun=Shader.PropertyToID("_Sun");

        internal PilotView(FieldArt art,Camera eye,Transform rig)
        {
            this.art=art;
            this.eye=eye;
            this.rig=rig;
            Frame=FieldArt.Node(rig,"Cabin frame",Vector3.zero);
            Hull=FieldArt.Node(Frame,"Cabin",Vector3.zero);
            Rack=FieldArt.Node(rig,"Weapon rack",Vector3.zero);
            eye.cullingMask&=~(1<<Armory.HandLayer | 1<<CabinLayer);
            Camera Layer(string name,int layer,float angle,int order)
            {
                var made=FieldArt.Node(eye.transform,name,Vector3.zero).gameObject.AddComponent<Camera>();
                made.clearFlags=CameraClearFlags.Depth;
                made.allowHDR=false;
                made.cullingMask=1<<layer;
                made.depth=eye.depth+order;
                made.fieldOfView=angle;
                made.nearClipPlane=.01f;
                made.farClipPlane=20;
                return made;
            }
            Lens=Layer("Weapon camera",Armory.HandLayer,50,1);
            window=Layer("Cabin camera",CabinLayer,45,2);
            shield=ShieldArt.Build(art,Rack);
            spark=GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
            spark.name="Muzzle flash";
            spark.SetParent(Rack,false);
            Object.Destroy(spark.GetComponent<Collider>());
            sparkSurface=spark.GetComponent<MeshRenderer>();
            sparkSurface.sharedMaterial=art.FlashSheet;
            sparkSurface.shadowCastingMode=ShadowCastingMode.Off;
            sparkSurface.enabled=false;
            // One prefab of the pack holds the arc of light that the Melee table lists for every sword.
            foreach(var (_,_,part) in Effects.Fit("RW_Dao01_A01_HeavyShock",Rack,Armory.HandLayer,_=>Rack))slash=part;
            Effects.Show(slash,false);
            // The force field stands ahead of the cockpit and tints everything behind it. Eight samples around the
            // moment it disappears give the colour and the cover.
            field=GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
            field.name="Force field";
            field.SetParent(Lens.transform,false);
            Object.Destroy(field.GetComponent<Collider>());
            field.localPosition=Vector3.forward*15;
            field.localScale=new Vector3(60,20,1);
            fieldSurface=field.GetComponent<MeshRenderer>();
            fieldSurface.sharedMaterial=art.Signal(new Color(.313f,.473f,.729f,.245f));
            fieldSurface.shadowCastingMode=ShadowCastingMode.Off;
            field.gameObject.layer=Armory.HandLayer;
            field.gameObject.SetActive(false);
            FieldArt.ResetLayer(rig,Armory.HandLayer);
        }
        private readonly MeshRenderer fieldSurface;
        private float charge;
        private static readonly int Tint=Shader.PropertyToID("_Tint");

        private Armory.Arm Arm(string name)
        {
            if(arms.TryGetValue(name,out var found))return found;
            var made=art.Armory.View(Rack,name);
            FieldArt.ResetLayer(made.Root,Armory.HandLayer);
            if(!name.StartsWith("RW_Dao",System.StringComparison.Ordinal))Effects.Fit(name,made.Root,Armory.HandLayer,made.Bone);
            made.Show(false);
            return arms[name]=made;
        }

        internal void Select(SuitSpec spec)
        {
            foreach(var arm in arms.Values)arm.Show(false);
            foreach(var old in rooms.Values)old.enabled=false;
            foreach(var old in screens.Values)old.Open(false);
            var cabin=Armory.Cabin(spec);
            if(!screens.TryGetValue(cabin.view,out screen))
                screens[cabin.view]=screen=new CabinScreen(cabin.view,Hull,CabinLayer,window.transform);
            screen.Open(true);
            if(!rooms.TryGetValue(cabin.held,out room))
            {
                rooms[cabin.held]=room=art.Armory.Room(Hull,cabin);
                room.gameObject.layer=CabinLayer;
            }
            room.enabled=true;
            gun=Arm(Armory.Gun(spec).view);
            var launcher=Armory.Launcher(spec);
            pod=launcher!=null?Arm(launcher.view):null;
            sword=Arm(Armory.Sword(spec).view);
            shield.gameObject.SetActive(false);
            field.gameObject.SetActive(false);
            sparkSurface.enabled=false;
            Effects.Show(slash,false);
            away=guarding=hot=slashing=dashing=false;
            flash=lift=0;
            cell=-1;
            gun.Show(true);
            gun.Play("TakeIn");
        }

        internal void Show(bool visible)
        {
            rig.gameObject.SetActive(visible);
            Lens.enabled=window.enabled=visible;
        }
        // The cockpit starts dark, shows the crest of its maker and opens its windows one by one.
        internal void Boot()=>screen?.Boot();
        internal void Restore(SupplyType type)=>screen?.Restore(type);
        // A hit in the space of the mech. Plated means that armour was left to take it.
        internal void Struck(Vector3 from,bool plated,bool explosion,bool shattered)
        {
            if(shattered)screen?.Shatter();
            screen?.Hit(from,plated,explosion);
        }
        internal void Guarded(Vector3 source)=>screen?.Guard(eye.transform.InverseTransformPoint(source));

        internal void Shot(bool special)
        {
            var arm=special?pod:gun;
            if(arm==null)return;
            // Rounds fired while the gun is still coming in do not interrupt that movement.
            if(arm.Playing!="TakeIn" || arm.Done)arm.Play(guarding && !special && arm.Has("Fire_HSL")?"Fire_HSL":"Fire");
            flash=.066f;
            flashFrame++;
            Place(arm);
        }
        private void Place(Armory.Arm arm)
        {
            // The flash sits behind the front ring of the barrels and faces the lens.
            var at=arm.Flash?arm.Flash:arm.Fire;
            float depth=Mathf.Max(.2f,Lens.transform.InverseTransformPoint(at.position).z);
            spark.position=at.position;
            spark.rotation=Lens.transform.rotation*Quaternion.Euler(0,0,flashFrame*137.5f);
            spark.localScale=Vector3.one*(depth*(arm==pod?.36f:.235f));
            int tile=flashFrame%4;
            glow.Clear();
            glow.SetVector("_MainTex_ST",new Vector4(.5f,.5f,tile%2*.5f,tile/2*.5f));
            sparkSurface.SetPropertyBlock(glow);
        }

        // The muzzle on the screen, moved to the matching depth of the world camera. Tracers start there.
        internal Vector3 Origin(bool special)
        {
            var arm=special && pod!=null?pod:gun;
            if(arm==null)return eye.transform.position;
            Vector3 view=Lens.WorldToViewportPoint(arm.Fire.position);
            view.z=Mathf.Clamp(view.z,.6f,2.4f);
            return eye.ViewportToWorldPoint(view);
        }

        internal void Display(Mech pilot,float dt)
        {
            float swing=pilot.SwingAge;
            bool cutting=swing>=0 && swing<sword.Length("Fire");
            float salvo=pod!=null?pilot.SalvoAge:-1;
            bool gone=pilot.GunAway;
            if(gone!=away)
            {
                away=gone;
                gun.Show(!gone);
                if(!gone)gun.Play("TakeIn");
                guarding=hot=false;
            }
            else if(!away)
            {
                gun.Advance(dt);
                bool drawing=gun.Playing=="TakeIn";
                if(pilot.Guarding!=guarding && !(drawing && !gun.Done))
                {
                    guarding=pilot.Guarding;
                    // A shield that outlasted a sword attack is simply there again once the gun is in place.
                    if(drawing && guarding && gun.Has("Idle_HSL")){gun.Play("Idle_HSL");lift=1;}
                    else if(gun.Has("On"))gun.Play(guarding?"On":"Off_HSL");
                }
                if(pilot.Overheated!=hot)
                {
                    hot=pilot.Overheated;
                    if(hot && gun.Has("Heat"))gun.Play("Heat");
                }
                if(gun.Done && gun.Playing is not ("Idle" or "Idle_HSL"))
                    gun.Play(guarding && gun.Has("Idle_HSL")?"Idle_HSL":"Idle");
            }
            sword.Show(cutting);
            if(cutting)
            {
                if(sword.Playing!="Fire")sword.Play("Fire");
                sword.Sample(swing);
            }
            bool begun=pilot.BladeEquipped;
            if(begun && !slashing)
            {
                // The light waits half a second on its own, counted from the moment the gun goes away.
                Effects.Burst(slash);
                if(pilot.Cloaked)foreach(var part in slash.GetComponentsInChildren<ParticleSystem>())
                {
                    part.Simulate(Mech.BladeOut,false,true);
                    part.Play(false);
                }
            }
            slashing=begun;
            if(pilot.Boosting && !dashing)screen.Jet();
            dashing=pilot.Boosting;
            screen.Advance(pilot.Failing,dt);
            if(pod!=null)
            {
                float last=pilot.SalvoEnd;
                bool shown=salvo>=0 && salvo<last+pod.Length("TakeOut");
                pod.Show(shown);
                if(shown)
                {
                    if(salvo<pod.Length("TakeIn")){pod.Play("TakeIn");pod.Sample(salvo);}
                    else if(salvo>=last){pod.Play("TakeOut");pod.Sample(salvo-last);}
                    else if(pod.Playing=="Fire" && !pod.Done)pod.Advance(dt);
                    else if(pod.Playing!="Idle")pod.Play("Idle");
                }
            }
            // A sword attack hides the arm and the field, although the shield stays on. The field returns with the gun,
            // the arm once the gun is in place.
            Raise(guarding && !away,dt);
            Cover(pilot.Guarding && !away,dt);
            flash=Mathf.Max(0,flash-dt);
            var source=salvo>=0?pod:gun;
            sparkSurface.enabled=flash>0 && source!=null && source.Root.gameObject.activeSelf;
            if(sparkSurface.enabled)Place(source);
            Shade(pilot);
        }

        private void Cover(bool on,float dt)
        {
            if(on && !field.gameObject.activeSelf)charge=.12f;
            field.gameObject.SetActive(on);
            if(!on)return;
            charge=Mathf.Max(0,charge-dt);
            glow.Clear();
            glow.SetColor(Tint,new Color(.313f,.473f,.729f,.245f+charge*1.6f));
            fieldSurface.SetPropertyBlock(glow);
        }
        private void Raise(bool up,float dt)
        {
            lift=Mathf.MoveTowards(lift,up?1:0,dt/.267f);
            shield.gameObject.SetActive(lift>0);
            if(lift>0)ShieldArt.Pose(shield,Mathf.SmoothStep(0,1,lift));
        }

        private void Shade(Mech pilot)
        {
            if(art.Light!=null)art.Light.Sample(eye.transform.position,ref cell,probe);
            else System.Array.Copy(art.Still,probe,7);
            Vector3 place=eye.transform.position,step=place-lastPlace;
            lastPlace=place;
            step.y=0;
            // A respawn is not a walk.
            if(step.sqrMagnitude<9)swing=Mathf.Repeat(swing+step.magnitude/pilot.Unit*HandTurn,360);
            Vector3 sun=Quaternion.Euler(0,swing,0)*HandLight;
            paint.Clear();
            paint.SetVectorArray(Armory.Probe,probe);
            paint.SetVector(Sun,new Vector4(sun.x,sun.y,sun.z,HandPower));
            shield.GetComponent<MeshRenderer>().SetPropertyBlock(paint);
            if(pod!=null)pod.Skin.SetPropertyBlock(paint);
            sword.Skin.SetPropertyBlock(paint);
            if(gun.Hot && !away)
            {
                // The red lamp under the barrels grows with the heat of the gun.
                float heat=pilot.Overheated?1:Mathf.InverseLerp(.25f,1,pilot.Heat);
                Vector3 at=gun.Hot.position;
                paint.SetVector(Heat,new Vector4(1,0,0,16*heat));
                paint.SetVector(HeatAt,new Vector4(at.x,at.y,at.z,.6f*gun.Hot.lossyScale.x));
            }
            gun.Skin.SetPropertyBlock(paint);
            paint.Clear();
            paint.SetVectorArray(Armory.Probe,StageLight.Flat(art.Ambient));
            room.SetPropertyBlock(paint);
        }
    }
}
