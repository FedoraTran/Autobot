using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace MechFront
{
    // The tables of client 4.9.18 name the fight effects of the mech guns, but the packs that hold them are not
    // installed: P_JijiaHit, P_JiJiaHit01, P_JiJiaHujiaHit, P_JJShieldHit01, P_JipaoBomb, P_JipaoBomb01,
    // P_RpgBombHigh, P_ElectricBallBOMB, P_HuojiandanBomb, the shell trails and the flashes 19 to 23.
    // This file builds them again. The pictures come from the packs. Numbers marked "pack" are those of pieces that
    // survive inside other effects: GrenadeBomb04, 09, 10 and RpgBombHigh04 (dynamic/p_12th_01), XuanfuBomb
    // (preload/fightpreload) and the lightning of dynamic/p_maxdnsk04bomb. Everything else follows recorded frames.
    public static class EffectForge
    {
        private const string Place="Assets/Effects/Combat/",Output="Assets/Resources/Combat760/Fx/";
        private const float Turn=2*Mathf.PI;

        private readonly struct Span
        {
            public readonly float From,To;
            public Span(float from,float to){From=from;To=to;}
            public static implicit operator Span(float v)=>new(v,v);
            public static implicit operator Span((float a,float b) v)=>new(v.a,v.b);
            public ParticleSystem.MinMaxCurve Curve(float gain=1)=>From==To?new(From*gain):new(From*gain,To*gain);
        }

        private sealed class Layer
        {
            public Material look;
            public Span life=1,size=1,speed=0,roll=0,count=1;
            public Span? length;                        // a second size along the flight, for stretched parts
            public bool spin=true,loop,world=true,flat,held;
            public (float t,float v)[] grow,widen;
            public Color tint=Color.white;
            public Color? other;
            public (float t,Color c)[] fade;
            public (float t,float v)[] alpha;
            public float rate,gravity,drag,order;
            public float? cone;                         // opening in degrees, with radius as the size of the mouth
            public float radius;
            public bool ball,disc;
            public (int x,int y)? sheet;
            public (float from,float to)? film;         // plays this share of the sheet, otherwise one picture at random
            public float cycles=1;
            public (float length,float speed)? stretch;
            public Vector3 at,aim;                      // place and Euler angles
        }

        private static Color C(float r,float g,float b,float a=1)=>new(r,g,b,a);

        private static Material Look(string name,string picture,bool glowing,Color? tint=null)
        {
            string path=Place+"Materials/"+name+".mat";
            var made=AssetDatabase.LoadAssetAtPath<Material>(path);
            bool fresh=!made;
            if(fresh)made=new Material(Shader.Find("MechFront/Effect"));
            made.SetTexture("_MainTex",Picture(picture));
            made.SetFloat("_Kind",tint.HasValue?2:0);
            made.SetFloat("_Src",5);
            made.SetFloat("_Dst",glowing?1:10);
            made.SetColor("_TintColor",tint??Color.white);
            made.renderQueue=3000;
            if(fresh)AssetDatabase.CreateAsset(made,path);
            else EditorUtility.SetDirty(made);
            return made;
        }
        private static Texture2D Picture(string name)
        {
            string path=Place+"Textures/"+name+".png";
            var settings=(TextureImporter)AssetImporter.GetAtPath(path);
            if(settings.wrapMode!=TextureWrapMode.Clamp || settings.textureCompression!=TextureImporterCompression.CompressedHQ)
            {
                settings.wrapMode=TextureWrapMode.Clamp;
                settings.mipmapEnabled=true;
                settings.npotScale=TextureImporterNPOTScale.None;
                settings.alphaSource=TextureImporterAlphaSource.FromInput;
                settings.alphaIsTransparency=false;
                settings.textureCompression=TextureImporterCompression.CompressedHQ;
                settings.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static AnimationCurve Line((float t,float v)[] keys)
        {
            var curve=new AnimationCurve();
            foreach(var (t,v) in keys)curve.AddKey(new Keyframe(t,v));
            for(int i=0;i<curve.length;i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve,i,AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve,i,AnimationUtility.TangentMode.Linear);
            }
            return curve;
        }

        private static void Add(Transform root,string name,Layer part)
        {
            var node=new GameObject(name).transform;
            node.SetParent(root,false);
            node.localPosition=part.at;
            node.localRotation=Quaternion.Euler(part.aim);
            var system=node.gameObject.AddComponent<ParticleSystem>();
            system.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=system.main;
            main.duration=1;
            main.loop=part.loop;
            main.playOnAwake=part.loop;
            main.prewarm=part.loop;
            main.startLifetime=part.life.Curve();
            main.startSpeed=part.speed.Curve();
            main.scalingMode=ParticleSystemScalingMode.Hierarchy;
            main.simulationSpace=part.world?ParticleSystemSimulationSpace.World:ParticleSystemSimulationSpace.Local;
            main.maxParticles=part.loop?40:900;
            main.gravityModifier=part.gravity;
            if(part.length.HasValue)
            {
                main.startSize3D=true;
                main.startSizeX=part.size.Curve();
                main.startSizeY=part.length.Value.Curve();
                main.startSizeZ=part.size.Curve();
            }
            else main.startSize=part.size.Curve();
            main.startRotation=part.spin && !part.stretch.HasValue?new ParticleSystem.MinMaxCurve(-Turn,Turn):new ParticleSystem.MinMaxCurve(0);
            main.startColor=part.other.HasValue?new ParticleSystem.MinMaxGradient(part.tint,part.other.Value):new ParticleSystem.MinMaxGradient(part.tint);

            var emission=system.emission;
            emission.rateOverTime=part.loop?part.rate:0;
            if(!part.loop)emission.SetBursts(new[]{new ParticleSystem.Burst(0,part.count.Curve())});
            var shape=system.shape;
            shape.enabled=part.cone.HasValue || part.ball || part.disc;
            if(shape.enabled)
            {
                shape.shapeType=part.ball?ParticleSystemShapeType.Sphere:part.disc?ParticleSystemShapeType.Circle:ParticleSystemShapeType.Cone;
                shape.radius=Mathf.Max(.001f,part.radius);
                if(part.cone.HasValue && !part.ball && !part.disc)shape.angle=part.cone.Value;
            }
            if(part.grow!=null || part.widen!=null)
            {
                var size=system.sizeOverLifetime;
                size.enabled=true;
                if(part.widen!=null)
                {
                    size.separateAxes=true;
                    size.x=size.z=new ParticleSystem.MinMaxCurve(1,Line(part.widen));
                    size.y=new ParticleSystem.MinMaxCurve(1,Line(part.grow??new[]{(0f,1f),(1f,1f)}));
                }
                else size.size=new ParticleSystem.MinMaxCurve(1,Line(part.grow));
            }
            if(part.fade!=null || part.alpha!=null)
            {
                var paint=system.colorOverLifetime;
                paint.enabled=true;
                var gradient=new Gradient();
                gradient.SetKeys(Array.ConvertAll(part.fade??new[]{(0f,Color.white),(1f,Color.white)},k=>new GradientColorKey(k.Item2,k.Item1)),
                    Array.ConvertAll(part.alpha??new[]{(0f,1f),(1f,1f)},k=>new GradientAlphaKey(k.Item2,k.Item1)));
                paint.color=gradient;
            }
            if(part.roll.From!=0 || part.roll.To!=0)
            {
                var turn=system.rotationOverLifetime;
                turn.enabled=true;
                turn.z=part.roll.Curve(Mathf.Deg2Rad);
            }
            if(part.drag>0)
            {
                var brake=system.limitVelocityOverLifetime;
                brake.enabled=true;
                brake.limit=0;
                brake.dampen=part.drag;
            }
            if(part.sheet.HasValue)
            {
                var film=system.textureSheetAnimation;
                film.enabled=true;
                film.numTilesX=part.sheet.Value.x;
                film.numTilesY=part.sheet.Value.y;
                film.cycleCount=(int)part.cycles;
                film.frameOverTime=part.film.HasValue?new ParticleSystem.MinMaxCurve(1,Line(new[]{(0f,part.film.Value.from),(1f,part.film.Value.to)})):
                    new ParticleSystem.MinMaxCurve(0,.9999f);
            }
            var face=system.GetComponent<ParticleSystemRenderer>();
            face.sharedMaterial=part.look;
            face.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            face.receiveShadows=false;
            face.sortingFudge=part.order;
            face.maxParticleSize=5;
            face.renderMode=part.stretch.HasValue?ParticleSystemRenderMode.Stretch:part.flat?ParticleSystemRenderMode.HorizontalBillboard:ParticleSystemRenderMode.Billboard;
            if(part.stretch.HasValue)
            {
                face.lengthScale=part.stretch.Value.length;
                face.velocityScale=part.stretch.Value.speed;
                face.cameraVelocityScale=0;
            }
        }

        private static void Prefab(string name,params (string name,Layer part)[] layers)
        {
            var root=new GameObject(name);
            try
            {
                foreach(var (part,layer) in layers)Add(root.transform,part,layer);
                PrefabUtility.SaveAsPrefabAsset(root,Output+name+".prefab");
            }
            finally{Object.DestroyImmediate(root);}
        }
        private static void Trail(string name,Material look,float time,(float t,float v)[] width,(float t,Color c)[] fade,(float t,float v)[] alpha,Layer head=null)
        {
            var root=new GameObject(name);
            try
            {
                var line=root.AddComponent<TrailRenderer>();
                line.time=time;
                line.minVertexDistance=.05f;
                line.sharedMaterial=look;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows=false;
                line.widthCurve=Line(width);
                var gradient=new Gradient();
                gradient.SetKeys(Array.ConvertAll(fade,k=>new GradientColorKey(k.c,k.t)),Array.ConvertAll(alpha,k=>new GradientAlphaKey(k.v,k.t)));
                line.colorGradient=gradient;
                line.emitting=false;
                if(head!=null)Add(root.transform,"Glow",head);
                PrefabUtility.SaveAsPrefabAsset(root,Output+name+".prefab");
            }
            finally{Object.DestroyImmediate(root);}
        }

        [MenuItem("Mech Front/Forge the fight effects")]
        public static void Run()
        {
            foreach(var folder in new[]{Place+"Materials",Output})Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            Material fire=Look("M_JijiaHit03","T_JijiaHit003_cx",true),spike=Look("M_Spike","Spike",true),
                smoke=Look("M_Smoke","T_Smoke005_cx",false,C(.85f,.85f,.85f,1)),flash=Look("M_Flash","faisca_1",false),glow=Look("M_Glow","T_11Explosin004_cx",true),
                orb=Look("M_Orb","T_NoviceArrow013_cx",true),burn=Look("M_AtomicBomb","T_AtomicBomb006_cx",false),
                burst=Look("M_fire_bz01","T_fire_bz002_cx",false),streak=Look("M_Streak","path_00268",false),
                plate=Look("M_JiJiaHJsuilie","T_JiJiaHJsuilie001_cx",true),net=Look("M_HexBurst","HexBurst",true),bolt=Look("M_ElectricBall","T_AKM_MOD009_cx",true),
                mist=Look("M_LightningSmoke","LightningSmoke",true),spark=Look("M_LightningSpark","LightningSpark",true),
                bubble=Look("M_Bubble","Bubble",true),muzzle=Look("M_Gunfire","gunfire_05",false),
                trail=Look("M_SmokeTrail","SmokeTrail",false),chips=Look("M_WormDead","T_WormDead003_cx",true);
            var print=GameObject.CreatePrimitive(PrimitiveType.Quad);
            print.name="BulletHole";
            Object.DestroyImmediate(print.GetComponent<Collider>());
            print.GetComponent<MeshRenderer>().sharedMaterial=Look("M_BulletHole","BulletHole",false);
            print.transform.localScale=Vector3.one*.2f;
            PrefabUtility.SaveAsPrefabAsset(print,Output+"BulletHole.prefab");
            Object.DestroyImmediate(print);

            Color cream=C(1,.97f,.82f),straw=C(1,.93f,.62f),ember=C(1,.42f,.16f),ice=C(.62f,.88f,1),blue=C(.16f,.36f,1);

            // ---- hits. Forward is away from the surface.
            Layer Needles(float length,float life)=>new(){look=spike,life=life,size=(.05f,.08f),length=(length*.7f,length),speed=.01f,count=2,
                cone=7,radius=.1f,stretch=(-1,0),alpha=new[]{(0f,1f),(1f,.9f)},order=-20};
            Layer Spikes(float length,float life,Span count,float angle)=>new(){look=spike,life=life,size=(.34f,.58f),length=(length*.62f,length),
                speed=.01f,count=count,cone=angle,radius=.14f,stretch=(-1,0),tint=cream,widen=new[]{(0f,.12f),(.3f,1f),(1f,.8f)},
                fade=new[]{(0f,Color.white),(.55f,C(1,.95f,.8f)),(1f,C(1,.6f,.45f))},alpha=new[]{(0f,1f),(.55f,.95f),(1f,0f)},order=-20};
            Prefab("P_JijiaHit",
                ("Needles",Needles(2.5f,.045f)),
                ("Spikes",Spikes(2.6f,.125f,(2f,4f),9)),
                ("Fire",new Layer{look=fire,life=.17f,size=(.62f,.85f),count=2,at=Vector3.forward*.18f,sheet=(2,2),grow=new[]{(0f,.35f),(.3f,1f),(1f,1.3f)},
                    fade=new[]{(0f,C(1,1,.86f)),(.45f,straw),(1f,ember)},alpha=new[]{(0f,1f),(.5f,1f),(1f,0f)},order=-10}),
                ("Smoke",new Layer{look=smoke,life=(.24f,.34f),size=(.8f,1.15f),speed=(1.5f,3f),count=2,cone=16,radius=.1f,sheet=(2,2),drag=.12f,
                    grow=new[]{(0f,.35f),(.3f,1f),(1f,1.5f)},tint=C(.86f,.74f,.68f,.75f),other=C(.72f,.66f,.64f,.6f),
                    alpha=new[]{(0f,0f),(.25f,.95f),(.55f,.7f),(1f,0f)},roll=(-40f,40f),order=20}));
            // Sparks pour down from the hull. Down is set by the game, which turns this part against gravity.
            Prefab("P_JiJiaHit01",
                ("Fire",new Layer{look=fire,life=.2f,size=(.95f,1.3f),count=2,at=Vector3.forward*.12f,sheet=(2,2),grow=new[]{(0f,.3f),(.35f,1f),(1f,1.2f)},
                    fade=new[]{(0f,C(1,.95f,.72f)),(.5f,C(1,.8f,.42f)),(1f,C(1,.48f,.18f))},alpha=new[]{(0f,1f),(.5f,.9f),(1f,0f)},order=-10}),
                ("Down",new Layer{look=spike,life=(.17f,.24f),size=(.36f,.56f),length=(1.6f,2.6f),speed=(5f,9f),count=(3f,4f),cone=8,radius=.16f,aim=new Vector3(90,0,0),
                    stretch=(-1,0),tint=C(1,.95f,.7f),widen=new[]{(0f,.1f),(.3f,1f),(1f,.75f)},grow=new[]{(0f,.15f),(.35f,1f),(1f,1f)},
                    fade=new[]{(0f,Color.white),(.6f,C(1,.88f,.6f)),(1f,C(1,.6f,.25f))},alpha=new[]{(0f,0f),(.15f,1f),(.65f,.9f),(1f,0f)},order=-20}),
                ("Chips",new Layer{look=streak,life=(.15f,.28f),size=(.05f,.08f),speed=(4f,9f),count=3,cone=45,radius=.05f,gravity=1.6f,stretch=(-3,-.02f),
                    alpha=new[]{(0f,1f),(.6f,1f),(1f,0f)},order=-15}));
            // Armour answers with blue light behind a net of hexagons that outlasts it.
            Layer Net(Span size,float life,Span count,float spread)=>new(){look=net,life=life,size=size,count=count,ball=true,radius=spread,tint=C(.42f,.74f,1),
                grow=new[]{(0f,.4f),(.22f,1f),(1f,1.28f)},fade=new[]{(0f,C(.85f,1,1)),(.35f,C(.72f,.82f,1)),(1f,C(.5f,.42f,1))},
                alpha=new[]{(0f,.35f),(.16f,1f),(.72f,.85f),(1f,0f)},order=-10};
            Layer Arc(Span size,Span life,Span count,float spread)=>new(){look=bolt,life=life,size=size,count=count,ball=true,radius=spread,sheet=(2,2),film=(0,1),cycles=2,
                grow=new[]{(0f,0f),(.2f,.73f),(1f,1f)},fade=new[]{(0f,C(.8f,.95f,1)),(.4f,C(.45f,.72f,1)),(1f,C(.03f,.11f,.87f))},
                alpha=new[]{(0f,1f),(.54f,1f),(1f,0f)},order=-20};
            Prefab("P_JiJiaHujiaHit",
                ("Mist",new Layer{look=mist,life=.12f,size=(.9f,1.3f),count=2,ball=true,radius=.15f,tint=C(.72f,.97f,1),grow=new[]{(0f,.4f),(1f,1.1f)},
                    alpha=new[]{(0f,1f),(1f,0f)},order=-5}),
                ("Net",Net((1.7f,2.2f),.33f,1,.05f)),
                ("Glow",new Layer{look=orb,life=.3f,size=(1.1f,1.4f),spin=false,tint=C(.2f,.62f,1),grow=new[]{(0f,.4f),(.25f,1f),(1f,1.1f)},
                    fade=new[]{(0f,C(1,1,1)),(1f,C(.45f,.4f,1))},alpha=new[]{(0f,.4f),(.2f,.85f),(.6f,.5f),(1f,0f)},order=0}),
                ("Arc",Arc((.9f,1.4f),(.22f,.3f),2,.25f)));
            Prefab("P_JJShieldHit01",
                ("Net",Net((2f,2.5f),.36f,2,.12f)),
                ("Mist",new Layer{look=mist,life=.16f,size=(1.2f,1.7f),count=1,tint=C(.72f,.97f,1),grow=new[]{(0f,.5f),(1f,1.1f)},alpha=new[]{(0f,1f),(1f,0f)},order=-5}),
                ("Arc",Arc((1.1f,1.6f),(.24f,.34f),3,.35f)));

            // ---- explosions. AProjectile.PresentBlast gives every one of them one second, whatever it still shows.
            Prefab("P_JipaoBomb01",
                ("Flash",new Layer{look=flash,life=.06f,size=(1.5f,1.8f),grow=new[]{(0f,.5f),(1f,1f)},tint=C(1,.97f,.8f),alpha=new[]{(0f,1f),(.5f,1f),(1f,0f)},order=-5}),
                ("GrenadeBomb09",new Layer{look=fire,life=(.2f,.28f),size=(1.25f,1.6f),count=3,sheet=(2,2),grow=new[]{(0f,.2f),(.25f,1.326f),(1f,1.874f)},
                    tint=C(1,.98f,.79f),alpha=new[]{(0f,1f),(.3f,1f),(.6f,.45f),(1f,0f)},order=-10}),
                ("Streaks",new Layer{look=spike,life=(.16f,.26f),size=(.08f,.13f),length=(1.4f,2.4f),speed=(9f,16f),count=(2f,4f),ball=true,radius=.15f,stretch=(-1,0),
                    tint=C(1,.95f,.72f),alpha=new[]{(0f,1f),(.55f,1f),(1f,0f)},order=-15}),
                ("Smoke",new Layer{look=smoke,life=(.35f,.5f),size=(1.4f,1.9f),count=2,sheet=(2,2),grow=new[]{(0f,.4f),(.25f,1f),(1f,1.4f)},tint=C(.62f,.5f,.47f,.5f),
                    fade=new[]{(0f,C(1,.8f,.6f)),(1f,C(.7f,.7f,.75f))},alpha=new[]{(0f,0f),(.3f,1f),(1f,0f)},order=30}));
            // pack: GrenadeBomb09 as it is.
            Prefab("P_JipaoBomb",
                ("Flash",new Layer{look=flash,life=.1f,size=(6f,6.8f),count=2,grow=new[]{(0f,.35f),(.3f,1f),(1f,1.1f)},tint=C(1,1,.95f),alpha=new[]{(0f,1f),(.7f,.95f),(1f,0f)},order=-5}),
                ("GrenadeBomb09",new Layer{look=fire,life=.5f,size=(3f,4f),count=2,sheet=(2,2),grow=new[]{(0f,0f),(.25f,1.326f),(1f,1.874f)},tint=C(1,.98f,.79f),
                    alpha=new[]{(0f,1f),(.18f,1f),(.51f,.31f),(1f,0f)},order=-10}),
                ("Smoke",new Layer{look=smoke,life=(.55f,.7f),size=(3.6f,4.8f),count=4,ball=true,radius=1f,sheet=(2,2),grow=new[]{(0f,.3f),(.25f,1f),(1f,1.35f)},
                    tint=C(.9f,.78f,.78f,.62f),fade=new[]{(0f,C(1,.62f,.5f)),(.4f,C(.95f,.5f,.47f)),(1f,C(.5f,.48f,.56f))},
                    alpha=new[]{(0f,0f),(.2f,.9f),(.5f,.65f),(1f,0f)},roll=(-25f,25f),order=30}),
                ("Streaks",new Layer{look=streak,life=(.18f,.3f),size=(.22f,.4f),speed=(9f,20f),count=(3f,5f),ball=true,radius=.3f,stretch=(-1,-.1f),
                    alpha=new[]{(0f,1f),(.38f,1f),(1f,0f)},order=-15}));
            // pack: RpgBombHigh04 twice, the sheet of GrenadeBomb10.
            Prefab("P_RpgBombHigh",
                ("GrenadeBomb04",new Layer{look=flash,life=.12f,size=4.4f,grow=new[]{(0f,.25f),(.22f,1.15f),(1f,1f)},tint=C(1,.9f,.6f),
                    fade=new[]{(.24f,C(.99f,.96f,.78f)),(1f,C(.95f,.4f,.2f))},alpha=new[]{(0f,1f),(.35f,1f),(.7f,.4f),(1f,0f)},order=-15}),
                ("Ball",new Layer{look=burn,life=1,size=(5f,5.8f),count=2,sheet=(6,6),film=(0,.6f),grow=new[]{(0f,.28f),(.05f,.72f),(.14f,1f),(1f,1.12f)},order=-10}),
                ("Lumps",new Layer{look=burn,life=1,size=(2.8f,3.6f),count=5,ball=true,radius=1.1f,speed=(.4f,1.2f),drag=.05f,sheet=(6,6),film=(.02f,.62f),
                    grow=new[]{(0f,.2f),(.06f,.7f),(.16f,1f),(1f,1.15f)},order=0}),
                ("RpgBombHigh04",new Layer{look=streak,life=.3f,size=(.5f,1f),speed=(10f,30f),count=7,ball=true,radius=.2f,stretch=(-1,-.1f),grow=new[]{(0f,0f),(.4f,1f),(1f,1f)},
                    fade=new[]{(0f,C(1,.84f,.64f)),(1f,C(1,.84f,.64f))},alpha=new[]{(0f,1f),(.38f,1f),(1f,0f)},order=-12}),
                ("RpgBombHigh04 glow",new Layer{look=orb,life=.6f,size=7,spin=false,grow=new[]{(0f,.219f),(1f,.842f)},tint=C(1,.58f,.27f,.78f),
                    fade=new[]{(0f,C(1,.84f,.64f)),(1f,C(1,.84f,.64f))},alpha=new[]{(0f,1f),(.38f,.6f),(1f,0f)},order=50}),
                ("Embers",new Layer{look=fire,life=1,size=(.35f,.7f),count=4,ball=true,radius=1.5f,speed=(.2f,1f),sheet=(2,2),grow=new[]{(0f,0f),(.3f,1f),(1f,.8f)},
                    tint=C(1,.75f,.5f),alpha=new[]{(0f,0f),(.3f,.9f),(1f,.55f)},order=-14}));
            // The howitzer fires a ball of lightning that ends in a dome of light.
            Prefab("P_ElectricBallBOMB",
                ("Flash",new Layer{look=orb,life=.16f,size=5.4f,spin=false,grow=new[]{(0f,.3f),(.4f,1f),(1f,1.1f)},tint=C(.72f,.88f,1),alpha=new[]{(0f,1f),(.4f,.9f),(1f,0f)},order=-5}),
                ("Dome",new Layer{look=bubble,life=.34f,size=8.4f,spin=false,grow=new[]{(0f,.35f),(.3f,.8f),(1f,1.08f)},fade=new[]{(0f,Color.white),(.4f,C(.62f,.78f,1)),(1f,C(.3f,.42f,1))},
                    alpha=new[]{(0f,1f),(.45f,.85f),(1f,0f)},order=-10}),
                ("Net",new Layer{look=plate,life=.3f,size=(4.4f,5.2f),grow=new[]{(0f,.4f),(.3f,1f),(1f,1.3f)},tint=C(.3f,.55f,1),alpha=new[]{(0f,.6f),(.3f,.6f),(1f,0f)},order=0}),
                ("Core",new Layer{look=spark,life=.3f,size=(2f,2.6f),count=1,grow=new[]{(0f,.5f),(.2f,1f),(1f,.9f)},fade=new[]{(0f,Color.white),(.4f,C(.55f,.75f,1)),(1f,blue)},
                    alpha=new[]{(0f,1f),(.5f,.9f),(1f,0f)},order=-20}),
                ("05",new Layer{look=bolt,life=(.4f,1f),size=(1.8f,3.6f),count=7,ball=true,radius=1.3f,sheet=(2,2),film=(0,1),cycles=3,grow=new[]{(0f,0f),(.15f,.8f),(1f,1f)},
                    fade=new[]{(0f,Color.white),(.5f,C(.5f,.66f,1)),(1f,C(.03f,.11f,.87f))},alpha=new[]{(0f,1f),(.54f,1f),(1f,0f)},order=-30}),
                ("Mist",new Layer{look=mist,life=(.7f,1f),size=(2.6f,3.4f),count=2,ball=true,radius=.5f,tint=C(.3f,.42f,.95f,.8f),grow=new[]{(0f,.4f),(.3f,1f),(1f,1.2f)},
                    alpha=new[]{(0f,0f),(.25f,.8f),(1f,0f)},order=20}));
            Prefab("P_HuojiandanBomb",
                ("Flash",new Layer{look=flash,life=.13f,size=3.6f,grow=new[]{(0f,.3f),(.3f,1f),(1f,1.05f)},tint=C(1,.97f,.86f),alpha=new[]{(0f,1f),(.6f,.9f),(1f,0f)},order=-10}),
                ("GrenadeBomb09",new Layer{look=fire,life=.38f,size=(1.9f,2.4f),count=3,ball=true,radius=.3f,sheet=(2,2),grow=new[]{(0f,0f),(.25f,1.326f),(1f,1.874f)},tint=C(1,.95f,.76f),
                    alpha=new[]{(0f,1f),(.18f,1f),(.51f,.31f),(1f,0f)},order=-5}),
                ("RpgBombHigh04",new Layer{look=streak,life=.3f,size=(.3f,.6f),speed=(10f,24f),count=6,ball=true,radius=.2f,stretch=(-1,-.1f),grow=new[]{(0f,0f),(.4f,1f),(1f,1f)},
                    alpha=new[]{(0f,1f),(.38f,1f),(1f,0f)},order=-12}),
                ("Smoke",new Layer{look=smoke,life=1,size=(2.6f,3.4f),count=4,ball=true,radius=.8f,speed=(.3f,.9f),sheet=(2,2),grow=new[]{(0f,0f),(.1f,.82f),(1f,1.25f)},
                    tint=C(.93f,.9f,.88f),other=C(.62f,.6f,.6f),fade=new[]{(0f,C(1,.8f,.55f)),(.14f,Color.white),(1f,C(.72f,.72f,.74f))},
                    alpha=new[]{(0f,.9f),(.4f,.9f),(1f,.16f)},roll=(-25f,25f),order=40}));
            // pack: XuanfuBomb, both parts called XuanfuBomb02 and the flash above them.
            Prefab("P_XuanfuBomb",
                ("Flash",new Layer{look=glow,life=.08f,size=(3f,4f),grow=new[]{(0f,.791f),(1f,2.5f)},fade=new[]{(0f,C(1,.9f,.65f)),(1f,C(1,.44f,.44f))},alpha=new[]{(0f,1f),(.58f,1f),(1f,0f)}}),
                ("XuanfuBomb",new Layer{look=smoke,life=.8f,size=(2f,3f),count=2,gravity=.02f,sheet=(2,2),grow=new[]{(0f,0f),(.08f,.88f),(1f,1.096f)},tint=Color.white,other=C(.24f,.24f,.24f),
                    alpha=new[]{(0f,0f),(.04f,1f),(.36f,1f),(1f,0f)},roll=(12f,50f),order=100}),
                ("XuanfuBomb02",new Layer{look=chips,life=.3f,size=(.8f,1f),grow=new[]{(0f,.479f),(1f,2.5f)},fade=new[]{(.12f,C(1,.77f,.4f)),(1f,C(1,0,0))},alpha=new[]{(0f,1f),(.17f,1f),(1f,0f)}}),
                ("XuanfuBomb02 fire",new Layer{look=burst,life=.4f,size=(.8f,1.1f),sheet=(8,4),film=(0,.75f),grow=new[]{(0f,.615f),(.23f,2.5f),(1f,2.252f)},alpha=new[]{(0f,1f),(.17f,1f),(1f,0f)},order=50}));

            // ---- what flies. The howitzer shell PaoDan_LiuDan is a ball of light, the others keep their models.
            Prefab("PaoDan_LiuDan",
                ("Ball",new Layer{look=orb,loop=true,world=false,rate=14,life=.14f,size=(1.1f,1.35f),spin=false,tint=C(.75f,.93f,1),alpha=new[]{(0f,.7f),(.5f,1f),(1f,.7f)}}),
                ("Halo",new Layer{look=glow,loop=true,world=false,rate=12,life=.17f,size=(2.2f,2.7f),tint=C(.18f,.55f,1),alpha=new[]{(0f,.6f),(.5f,1f),(1f,.6f)},order=10}),
                ("Rays",new Layer{look=spark,loop=true,world=false,rate=18,life=.11f,size=(1.5f,2.1f),tint=C(.35f,.78f,1),alpha=new[]{(0f,.2f),(.4f,.9f),(1f,0f)},order=-5}),
                ("Arc",new Layer{look=bolt,loop=true,world=false,rate=26,life=.12f,size=(1.7f,2.6f),sheet=(2,2),tint=C(.6f,.9f,1),alpha=new[]{(0f,1f),(.6f,1f),(1f,0f)},order=-10}));
            Color grey=C(.93f,.95f,1);
            Trail("P_JianongDandao",trail,.38f,new[]{(0f,.3f),(.25f,.75f),(1f,1.35f)},new[]{(0f,Color.white),(1f,grey)},new[]{(0f,.95f),(.3f,.9f),(.65f,.6f),(1f,0f)},
                new Layer{look=orb,loop=true,world=false,rate=14,life=.14f,size=(.85f,1.05f),spin=false,tint=C(1,.62f,.25f,.9f),alpha=new[]{(0f,.6f),(.5f,1f),(1f,.6f)}});
            Trail("P_JipaoDandao",spike,.055f,new[]{(0f,.2f),(1f,.1f)},new[]{(0f,C(1,.95f,.7f)),(1f,C(1,.6f,.25f))},new[]{(0f,1f),(1f,0f)});
            Trail("P_JipaoDandao01",spike,.07f,new[]{(0f,.28f),(1f,.14f)},new[]{(0f,C(1,.97f,.82f)),(1f,C(1,.7f,.4f))},new[]{(0f,1f),(1f,0f)});

            // ---- flashes. Sizes in metres of the cockpit rig for FP, in metres of the field for TP.
            Layer Glow(float size,float life,Color tint)=>new(){look=orb,world=false,spin=false,life=life,size=size,tint=tint,grow=new[]{(0f,.8f),(1f,1.1f)},alpha=new[]{(0f,1f),(.5f,.9f),(1f,0f)},order=10};
            Layer Ball(float size,float life)=>new(){look=flash,world=false,life=life,size=size,count=2,tint=C(1,.99f,.9f),grow=new[]{(0f,.7f),(.5f,1f),(1f,1.15f)},alpha=new[]{(0f,1f),(.6f,1f),(1f,0f)},order=-10};
            Layer Clump(float size,float life,Span count)=>new(){look=fire,world=false,life=life,size=(size*.8f,size),count=count,sheet=(2,2),disc=true,radius=size*.1f,
                grow=new[]{(0f,.75f),(1f,1.15f)},tint=Color.white,fade=new[]{(0f,Color.white),(1f,C(1,.88f,.7f))},alpha=new[]{(0f,1f),(.7f,1f),(1f,0f)},order=-20};
            Layer Haze(float size,float life,Span count,float shade)=>new(){look=smoke,world=false,life=(life*.7f,life),size=(size*.7f,size),speed=(size*.4f,size*1.1f),count=count,cone=38,radius=size*.1f,
                sheet=(2,2),drag=.06f,grow=new[]{(0f,.35f),(.25f,.8f),(1f,1.5f)},tint=C(shade,shade*.97f,shade*.93f,.42f),alpha=new[]{(0f,0f),(.12f,1f),(.4f,.55f),(1f,0f)},roll=(-30f,30f),order=30};
            // The cloud of a big gun: pale at first, brown where it thins out.
            Layer Puff(float size,float life)=>new(){look=fire,world=false,life=life,size=(size*.8f,size),count=3,disc=true,radius=size*.1f,sheet=(2,2),grow=new[]{(0f,.45f),(.4f,1f),(1f,1.25f)},
                fade=new[]{(0f,C(1,1,.95f)),(.5f,C(1,.94f,.8f)),(1f,C(.9f,.72f,.56f))},alpha=new[]{(0f,1f),(.5f,.9f),(1f,0f)},order=-5};
            Layer Flame(float size,float life)=>new(){look=burst,world=false,life=life,size=(size*.9f,size),count=2,disc=true,radius=size*.12f,sheet=(8,4),film=(0,.45f),grow=new[]{(0f,.6f),(.5f,1f),(1f,1.2f)},
                fade=new[]{(0f,C(1,1,.95f)),(1f,C(1,.6f,.45f))},alpha=new[]{(0f,1f),(.6f,.9f),(1f,0f)},order=-5};
            Color warm=C(1,.72f,.34f,.9f);
            foreach(var (kind,m) in new[]{("FP",1f),("TP",3f)})
            {
                Prefab("MuzzleFlash_"+kind+"_19",("Glow",Glow(1f*m,.1f,C(1,.8f,.5f,.8f))),("Ball",Ball(.46f*m,.07f)),("Puff",Puff(.58f*m,.115f)),("Haze",Haze(.62f*m,.6f,(4f,5f),.95f)));
                Prefab("MuzzleFlash_"+kind+"_20",("Glow",Glow(.78f*m,.075f,warm)),("Ball",Ball(.3f*m,.06f)),("Clump",Clump(.42f*m,.07f,2)),("Haze",Haze(.42f*m,.34f,2,.9f)));
                Prefab("MuzzleFlash_"+kind+"_21",("Glow",Glow(.56f*m,.08f,C(1,.6f,.22f,.85f))),("Core",Ball(.14f*m,.07f)),("Clump",Clump(.37f*m,.08f,(2f,3f))));
                Prefab("MuzzleFlash_"+kind+"_22",("Glow",Glow(1.5f*m,.13f,warm)),("Ball",Ball(.85f*m,.09f)),("Flame",Flame(1f*m,.2f)),("Haze",Haze(.8f*m,.5f,3,.9f)));
                Prefab("MuzzleFlash_"+kind+"_23",("Glow",Glow(.62f*m,.09f,warm)),("Ball",Ball(.25f*m,.06f)),("Clump",Clump(.37f*m,.085f,2)),("Haze",Haze(.36f*m,.36f,2,.9f)));
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Forged the fight effects.");
        }
    }
}
