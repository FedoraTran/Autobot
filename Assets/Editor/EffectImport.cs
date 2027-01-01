using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace MechFront
{
    // Opens the installed bundles of client 4.9.18 and stores their effects as prefabs, with every particle
    // setting, clip and mesh as it was. Only the shaders are replaced, by formulas read from the originals.
    // The scenes need Play Mode: Mech Front > Import original effects.
    public static class EffectImport
    {
        private const string Parts="Assets/Effects/",Output="Assets/Resources/Combat760/Fx/";
        private static readonly Dictionary<string,Material> materials=new();
        private static readonly Dictionary<Texture,Texture2D> pictures=new();
        private static readonly Dictionary<Mesh,Mesh> meshes=new();
        private static readonly Dictionary<AnimationClip,AnimationClip> clips=new();
        private static StringBuilder log;
        private static string place=Parts;

        // The dragon's fireball and its blast come down only at the start of a mission. The archive holds their blue twins from
        // the raid on the Sky Queen. With red and blue changed over they look like the recorded ones.
        [MenuItem("Mech Front/Import the fire of the dragon")]
        public static void RunFire()
        {
            log=new StringBuilder();
            place=Parts+"Fire/";
            foreach(var folder in new[]{"Textures","Materials","Meshes","Clips"})Directory.CreateDirectory(place+folder);
            materials.Clear();pictures.Clear();meshes.Clear();clips.Clear();same.Clear();used.Clear();
            string archive=Archive();
            var shelf=new Dictionary<string,GameObject>();
            var shared=AssetBundle.LoadFromFile(archive+"/BlueStacks-760/Raw/LiveGame/assets/bundles/preload/fightpreload");
            try
            {
                using var pieces=System.IO.Compression.ZipFile.OpenRead(archive+"/BlueStacks-760/split_assetpackqzdny.apk");
                foreach(var (name,made) in new[]{("p_hlhuoqiulan","P_HLHuoqiu_DA01"),("p_hlhuoqiubomb_lan","P_HLHuoqiuBomb_Da"),("p_grenadebombhigh","P_JijiaBomb")})
                {
                    using var from=pieces.Entries.First(e=>e.FullName.EndsWith("bundles/dynamic/"+name,StringComparison.Ordinal)).Open();
                    using var to=new MemoryStream();
                    from.CopyTo(to);
                    var bundle=AssetBundle.LoadFromMemory(to.ToArray());
                    var root=new GameObject(made);
                    var stock=bundle.LoadAllAssets<GameObject>()[0];
                    foreach(var piece in stock.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        var kept=Object.Instantiate(piece.gameObject);
                        while(kept.transform.childCount>0)Object.DestroyImmediate(kept.transform.GetChild(0).gameObject);
                        kept.SetActive(false);
                        // Its pictures leave together with the bundle.
                        Clean(kept.transform,true);
                        Heat(kept.transform);
                        if(shelf.TryGetValue(piece.name,out var before))Object.DestroyImmediate(before);
                        shelf[piece.name]=kept;
                    }
                    if(made=="P_JijiaBomb"){Ruin(root.transform,shelf);Store(root);Pillar(shelf);bundle.Unload(true);continue;}
                    var copy=Object.Instantiate(stock,root.transform,false).transform;
                    copy.name=made;
                    copy.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                    copy.gameObject.SetActive(true);
                    Clean(copy,true);
                    Heat(copy);
                    if(made=="P_HLHuoqiu_DA01")Forge(copy);
                    // The blue blast keeps its flames switched off, because their picture is orange. The recorded one is full of them.
                    foreach(var part in copy.GetComponentsInChildren<Transform>(true))part.gameObject.SetActive(true);
                    Store(root);
                    bundle.Unload(true);
                }
            }
            finally{foreach(var piece in shelf.Values)Object.DestroyImmediate(piece);if(shared)shared.Unload(true);place=Parts;}
            AssetDatabase.SaveAssets();
            Debug.Log(Report=log.ToString());
        }
        // P_JijiaBomb, the end of a mech, is not in the archive. This one follows a recording of the 4.9.18 client frame by
        // frame: two small fires on the shoulder and the waist, the blast after .7 seconds, and flames until 1.5 seconds.
        // It is put together from parts of the other blasts of the game.
        private static void Ruin(Transform root,Dictionary<string,GameObject> shelf)
        {
            ParticleSystem Take(string name,string called,Vector3 at,float delay,float life,float least,float most,int count)=>
                Piece(shelf,root,name,called,at,delay,life,least,most,count);
            void Spread(ParticleSystem system,float radius,float speed)
            {
                var shape=system.shape;
                shape.enabled=true;
                shape.shapeType=ParticleSystemShapeType.Sphere;
                shape.radius=radius;
                shape.scale=Vector3.one;
                shape.position=Vector3.zero;
                var main=system.main;
                main.startSpeed=speed;
            }
            Take("HLHuoqiuBomb01","Shoulder",new Vector3(1.3f,4.2f,.2f),.14f,.45f,1.3f,1.7f,1);
            Take("HLHuoqiuBomb01","Waist",new Vector3(1.1f,1.9f,.7f),.48f,.35f,1.1f,1.4f,1);
            var flash=Take("P_HLHuoqiuBomb","Flash",new Vector3(0,1.7f,.3f),.7f,.2f,5,6.5f,4);
            var tone=flash.main;tone.startColor=new Color(1,.96f,.82f);
            Spread(Take("HLHuoqiuBomb01","Blaze",new Vector3(0,1.3f,0),.72f,.8f,2.4f,3.6f,8),.9f,.7f);
            // White-hot bars and black plates fly off.
            ParticleSystem Scrap(string called,Color paint,Vector3 least,Vector3 most,int count,float life,float speed)
            {
                var system=Take("P_HLHuoqiuBomb",called,new Vector3(0,2.2f,0),.7f,life,1,1,count);
                Spread(system,.3f,speed);
                var main=system.main;
                main.startSize3D=true;
                main.startSizeX=new ParticleSystem.MinMaxCurve(least.x,most.x);
                main.startSizeY=new ParticleSystem.MinMaxCurve(least.y,most.y);
                main.startSizeZ=new ParticleSystem.MinMaxCurve(least.z,most.z);
                main.startRotation3D=true;
                main.startRotationX=main.startRotationY=main.startRotationZ=new ParticleSystem.MinMaxCurve(0,2*Mathf.PI);
                main.startColor=paint;
                var fade=system.colorOverLifetime;fade.enabled=false;
                var size=system.sizeOverLifetime;size.enabled=false;
                var spin=system.rotationOverLifetime;spin.enabled=true;spin.z=3;
                var path=Parts+"Fire/Materials/Scrap.mat";
                var plain=AssetDatabase.LoadAssetAtPath<Material>(path);
                bool fresh=!plain;
                if(fresh)plain=new Material(Shader.Find("MechFront/Effect"));
                plain.SetFloat("_Kind",0);plain.SetFloat("_Src",1);plain.SetFloat("_Dst",0);plain.SetFloat("_Painted",1);plain.SetFloat("_ZWrite",1);
                plain.renderQueue=2450;
                if(fresh)AssetDatabase.CreateAsset(plain,path);
                EditorUtility.SetDirty(plain);
                AssetDatabase.SaveAssetIfDirty(plain);
                var look=system.GetComponent<ParticleSystemRenderer>();
                look.renderMode=ParticleSystemRenderMode.Mesh;
                look.mesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                look.alignment=ParticleSystemRenderSpace.World;
                look.sharedMaterial=plain;
                return system;
            }
            Scrap("Bars",new Color(1,.97f,.86f),new Vector3(.9f,.22f,.05f),new Vector3(1.5f,.4f,.05f),7,.32f,9);
            Scrap("Plates",new Color(.07f,.06f,.05f),new Vector3(.8f,.6f,.05f),new Vector3(1.2f,.9f,.05f),4,.6f,5);
            foreach(Transform part in root)part.gameObject.SetActive(true);
        }
        // One system of another blast, reset to a single burst.
        private static ParticleSystem Piece(Dictionary<string,GameObject> shelf,Transform root,string name,string called,Vector3 at,float delay,float life,float least,float most,int count)
        {
            var part=Object.Instantiate(shelf[name],root,false);
            part.name=called;
            part.transform.SetLocalPositionAndRotation(at,Quaternion.identity);
            part.transform.localScale=Vector3.one;
            var system=part.GetComponent<ParticleSystem>();
            var main=system.main;
            main.playOnAwake=true;
            main.loop=false;
            main.duration=2;
            main.maxParticles=200;
            main.startDelay=delay;
            main.startLifetime=life;
            main.startSize=new ParticleSystem.MinMaxCurve(least,most);
            main.scalingMode=ParticleSystemScalingMode.Hierarchy;
            var emission=system.emission;
            emission.rateOverTime=0;
            emission.SetBursts(new[]{new ParticleSystem.Burst(0,(short)count)});
            return system;
        }
        // The pillar of fire, its warning and the burning ground are streamed as well. In youtube uIOk3ghnHEM at 599.3 and
        // 1253.5 s the warning is a low wall of orange light around the pilot with a lit floor and a golden rim. Then the whole
        // floor inside bursts into flames, and embers rise for most of a second. No recording shows the burning ground.
        private static void Pillar(Dictionary<string,GameObject> shelf)
        {
            void Flat(ParticleSystem system,Color paint,float spin)
            {
                var main=system.main;main.startColor=paint;main.startSpeed=0;
                system.GetComponent<ParticleSystemRenderer>().renderMode=ParticleSystemRenderMode.HorizontalBillboard;
                var shape=system.shape;shape.enabled=false;
                var fade=system.colorOverLifetime;fade.enabled=false;
                var size=system.sizeOverLifetime;size.enabled=false;
                var turn=system.rotationOverLifetime;turn.enabled=spin!=0;turn.z=spin;
            }
            void Bed(ParticleSystem system,float radius,float speed,bool cone)
            {
                var shape=system.shape;
                shape.enabled=true;
                shape.shapeType=ParticleSystemShapeType.Cone;
                shape.angle=cone?5:0;
                shape.radius=radius;
                shape.rotation=new Vector3(-90,0,0);
                shape.position=Vector3.zero;shape.scale=Vector3.one;
                var main=system.main;main.startSpeed=speed;
            }
            void Keep(GameObject made)
            {
                foreach(Transform part in made.transform)part.gameObject.SetActive(true);
                Store(made);
            }
            const float reach=14;
            var warning=new GameObject("P_HLHuoZhu_Yujing");
            Flat(Piece(shelf,warning.transform,"HLZhaohuan02","Rim",Vector3.up*.3f,0,3,2.1f*reach,2.1f*reach,2),new Color(1,.8f,.3f),0);
            // What the light adds to the grey of the deck in those frames.
            var light=new Color(1,.19f,.02f);
            Veil(warning.transform,"Floor",reach,(0,.2f,1),(1,.2f,1));
            Veil(warning.transform,"Wall",reach,(1,0,.75f),(1,1.5f,.55f),(1,3.5f,.22f),(1,6.5f,0));
            Keep(warning);
            var pillar=new GameObject("P_HLHuoZhu");
            Bed(Piece(shelf,pillar.transform,"HLHuoqiuBomb01","Blaze",Vector3.up*1.2f,0,.7f,5,8,26),.92f*reach,3.5f,false);
            var embers=Piece(shelf,pillar.transform,"P_HLHuoqiuBomb","Embers",Vector3.up*.6f,.05f,.9f,.7f,1.5f,90);
            Bed(embers,.95f*reach,12,false);
            var tone=embers.main;tone.startColor=new Color(1,.62f,.28f);
            var fade=embers.colorOverLifetime;fade.enabled=false;
            var shrink=embers.sizeOverLifetime;shrink.enabled=true;shrink.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,0));
            Keep(pillar);

            // Rings of points around the middle, given as share of the radius, height and strength of the light.
            void Veil(Transform root,string name,float radius,params (float share,float height,float force)[] rings)
            {
                const int parts=48;
                var points=new List<Vector3>();
                var tones=new List<Color>();
                var faces=new List<int>();
                for(int r=0;r<rings.Length;r++)
                    for(int i=0;i<=parts;i++)
                    {
                        float turn=2*Mathf.PI*i/parts;
                        points.Add(new Vector3(Mathf.Cos(turn)*radius*rings[r].share,rings[r].height,Mathf.Sin(turn)*radius*rings[r].share));
                        tones.Add(new Color(light.r,light.g,light.b,rings[r].force));
                        if(r==0 || i==0)continue;
                        int here=r*(parts+1)+i,below=here-parts-1;
                        faces.AddRange(new[]{below-1,below,here,below-1,here,here-1});
                    }
                string path=Parts+"Fire/Meshes/"+name+".asset";
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool fresh=!mesh;
                if(fresh)mesh=new Mesh();
                mesh.Clear();
                mesh.SetVertices(points);mesh.SetColors(tones);mesh.SetTriangles(faces,0);
                mesh.uv=new Vector2[points.Count];
                mesh.RecalculateBounds();
                if(fresh)AssetDatabase.CreateAsset(mesh,path);
                EditorUtility.SetDirty(mesh);
                AssetDatabase.SaveAssetIfDirty(mesh);
                path=Parts+"Fire/Materials/Veil.mat";
                var glass=AssetDatabase.LoadAssetAtPath<Material>(path);
                fresh=!glass;
                if(fresh)glass=new Material(Shader.Find("MechFront/Effect"));
                glass.SetFloat("_Kind",3);glass.SetFloat("_Src",5);glass.SetFloat("_Dst",1);glass.SetFloat("_Painted",1);glass.SetFloat("_ZWrite",0);
                glass.renderQueue=2990;
                if(fresh)AssetDatabase.CreateAsset(glass,path);
                EditorUtility.SetDirty(glass);
                AssetDatabase.SaveAssetIfDirty(glass);
                var node=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
                node.transform.SetParent(root,false);
                node.GetComponent<MeshFilter>().sharedMesh=mesh;
                var look=node.GetComponent<MeshRenderer>();
                look.sharedMaterial=glass;
                look.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                look.receiveShadows=false;
                node.AddComponent<Fade>();
            }
            var ground=new GameObject("P_HLDiHuo");
            var bed=Piece(shelf,ground.transform,"HLHuoqiuBomb01","Flames",Vector3.up*.9f,0,.9f,2.4f,4.2f,14);
            Bed(bed,14,1.2f,false);
            var burn=bed.main;burn.loop=true;
            var feed=bed.emission;feed.rateOverTime=26;
            Keep(ground);
        }
        // The colours of the ball in youtube uIOk3ghnHEM at 427.8 s: glowing rock, a pale rim and puffs of the colour of peaches.
        private static void Forge(Transform root)
        {
            foreach(var system in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                (Color from,Color to)? tone=system.name switch
                {
                    "HLHuoqiu01"=>(new Color(1,.55f,.08f),new Color(1,.42f,.05f)),
                    "HLHuoqiu02"=>(new Color(1,.84f,.5f),new Color(.95f,.5f,.27f)),
                    "HLHuoqiu03"=>(new Color(1,.86f,.5f),new Color(1,.6f,.3f)),
                    _=>null
                };
                if(tone==null)continue;
                var fade=system.colorOverLifetime;
                var made=new Gradient();
                made.SetKeys(new[]{new GradientColorKey(tone.Value.from,0),new GradientColorKey(tone.Value.to,1)},fade.color.gradient.alphaKeys);
                fade.color=made;
                var main=system.main;
                main.startColor=system.name=="HLHuoqiu01"?new ParticleSystem.MinMaxGradient(Color.white):main.startColor;
            }
        }
        private static void Heat(Transform root)
        {
            foreach(var system in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main=system.main;
                main.startColor=Warm(main.startColor);
                var fade=system.colorOverLifetime;
                fade.color=Warm(fade.color);
            }
        }
        private static Color Warm(Color c)=>c.b>c.r?new Color(c.b,c.g,c.r,c.a):c;
        private static Gradient Warm(Gradient g)
        {
            if(g==null)return null;
            var made=new Gradient{mode=g.mode};
            made.SetKeys(g.colorKeys.Select(k=>new GradientColorKey(Warm(k.color),k.time)).ToArray(),g.alphaKeys);
            return made;
        }
        private static ParticleSystem.MinMaxGradient Warm(ParticleSystem.MinMaxGradient c)=>c.mode switch
        {
            ParticleSystemGradientMode.Color=>new(Warm(c.color)),
            ParticleSystemGradientMode.TwoColors=>new(Warm(c.colorMin),Warm(c.colorMax)),
            ParticleSystemGradientMode.TwoGradients=>new(Warm(c.gradientMin),Warm(c.gradientMax)),
            _=>new(Warm(c.gradient)){mode=c.mode},
        };

        [MenuItem("Mech Front/Import original effects")]
        public static void Run()=>Debug.Log(Import());

        // Scene, stage folder, PC units per metre, turn from scene x toward z and shift in PC units. The values come
        // from Tools/import_mech_rules.py, which proves them against the spawn points.
        private static readonly (string scene,string stage,float unit,float turn,Vector3 shift)[] Fields={
            ("jijia_pvp_nengyuanzhan","Energy",.45f,0,new Vector3(-17.1f,12.6f,0)),
            ("mech_pvp_ow_test","Headquarters",.46f,0,new Vector3(-9.66f,0,0)),
            ("mech_pvp_junxieku","Depot",.45f,0,new Vector3(0,7.515f,0)),
            ("mech_pvp_iceworld","Service",.45f,60,new Vector3(-9.891343f,6.3f,9.86769f)),
            ("mech_pvp_city","Griffin",.43f,90,new Vector3(24.51f,3.44f,0)),
            ("mech_pvp_city_ctf","GriffinCTF",.43f,90,new Vector3(0,3.44f,0)),
            ("pve_mechkill_dragon","Dragon",.5f,90,new Vector3(0,-1.262f,-16.003f))};
        private static readonly string[] Marks={"PointEffect","PoliceEffect","RebelEffect","PoliceEffect_CTF","RebelEffect_CTF","shangdian1","shangdian2","Final_Light"};
        // Fire on the bones of the dragon, the last one is its breath.
        private static readonly string[] Flames={"P_HLEye","P_HLHands","P_HLHands01","P_HLJiZui","P_HLPenHuo"};
        private static readonly string[] Raid={"P_HLHuoqiu_Da"};
        public static string Report {get;private set;}="";

        [MenuItem("Mech Front/Import original stage effects")]
        public static async void RunStages()
        {
            Report="running";
            if(!Application.isPlaying){Report="The scenes only open in Play Mode.";Debug.LogError(Report);return;}
            log=new StringBuilder();
            string live=Archive()+"/BlueStacks-760/Raw/LiveGame/assets/bundles/";
            var shared=AssetBundle.LoadFromFile(live+"preload/fightpreload");
            try
            {
                foreach(var field in Fields)
                    await Open(live+"scene/"+field.scene,roots=>
                    {
                        var made=new GameObject("Stage_"+field.stage);
                        foreach(var fx in roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Where(t=>Marks.Contains(t.name)))
                        {
                            if(fx.name=="PointEffect" && field.stage=="GriffinCTF")continue;
                            var copy=Object.Instantiate(fx.gameObject,made.transform,false).transform;
                            copy.name=fx.name;
                            Vector3 at=Quaternion.Euler(0,-field.turn,0)*fx.position*field.unit+field.shift;
                            Quaternion turn=Quaternion.Euler(0,-field.turn,0)*fx.rotation;
                            copy.localScale=Vector3.one;
                            Clean(copy,true);
                            copy.SetPositionAndRotation(at,turn);
                            copy.localScale=Vector3.one*field.unit;
                        }
                        // The camera of the time without a mech.
                        if(roots.FirstOrDefault(r=>r.name=="Seeker") is {} seeker)
                        {
                            var spot=new GameObject("Seeker").transform;
                            spot.SetParent(made.transform,false);
                            spot.SetPositionAndRotation(Quaternion.Euler(0,-field.turn,0)*seeker.transform.position*field.unit+field.shift,
                                Quaternion.Euler(0,-field.turn,0)*seeker.transform.rotation);
                        }
                        Store(made);
                    });
                foreach(var scene in new[]{"pve_mechkill_dragon","jingjichang"})
                    await Open(live+"scene/"+scene,roots=>
                    {
                        foreach(var fx in roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Where(t=>Raid.Contains(t.name) && t.parent && t.parent.name!=t.name)
                            .GroupBy(t=>t.name).Select(g=>g.First()).ToArray())
                        {
                            var made=new GameObject(fx.name);
                            var copy=Object.Instantiate(fx.gameObject,made.transform,false).transform;
                            copy.name=fx.name;
                            copy.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                            copy.localScale=Vector3.one;
                            copy.gameObject.SetActive(true);
                            Clean(copy,true);
                            Store(made);
                        }
                    });
                foreach(var path in new[]{live+"dynamic/p_jijiatail",live+"dynamic/p_jijiaglass02"})Prefab(path,(root,made)=>
                {
                    var copy=Object.Instantiate(root.gameObject,made,false).transform;
                    copy.name=root.name;
                    Clean(copy,true);
                });
            }
            catch(Exception problem){log.AppendLine(problem.ToString());}
            finally{shared.Unload(true);}
            AssetDatabase.SaveAssets();
            log.AppendLine($"{materials.Count} materials, {meshes.Count} meshes");
            Debug.Log(Report=log.ToString());
        }
        // Fire on the bones of the dragon. The film before the fight shows some of it. The rest hangs on the Sky Queen, who
        // shares the skeleton: the red glow around the body, the fire that gathers in the mouth, the breath, the call and the
        // end. Recordings of the raid show the glow for as long as the dragon fights.
        private static readonly string[] Shared={"P_HLBody","P_HLZhaohuan01","P_HLTuhuo","P_HLZhaohuan","P_HLXinengliang","P_HLDie","P_HLDie02","P_HLZui"};
        [MenuItem("Mech Front/Import the dragon's effects")]
        public static async void RunDragon()
        {
            Report="running";
            if(!Application.isPlaying){Report="The scenes only open in Play Mode.";Debug.LogError(Report);return;}
            log=new StringBuilder();
            place=Parts+"Dragon/";
            foreach(var folder in new[]{"Textures","Materials","Meshes","Clips"})Directory.CreateDirectory(place+folder);
            materials.Clear();pictures.Clear();meshes.Clear();clips.Clear();same.Clear();used.Clear();
            string live=Archive()+"/BlueStacks-760/Raw/LiveGame/assets/bundles/";
            var shared=AssetBundle.LoadFromFile(live+"preload/fightpreload");
            var beast=new GameObject("Dragon");
            try
            {
                Awaitable Fetch(string scene,string[] names)=>Open(live+"scene/"+scene,roots=>
                {
                    foreach(var fx in roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Where(t=>names.Contains(t.name) && t.parent.name.StartsWith("Bip01",StringComparison.Ordinal)))
                        Attach(fx,beast.transform,true);
                });
                await Fetch("pve_mechkill_dragon",Flames);
                // Particles keep their size whatever the scale of the model, and this model is drawn at twice its size.
                foreach(var system in beast.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main=system.main;
                    ParticleSystem.MinMaxCurve Halve(ParticleSystem.MinMaxCurve c)
                    {
                        c.constantMin*=.5f;c.constantMax*=.5f;
                        if(c.mode is ParticleSystemCurveMode.Curve or ParticleSystemCurveMode.TwoCurves)c.curveMultiplier*=.5f;
                        return c;
                    }
                    if(main.startSize3D){main.startSizeX=Halve(main.startSizeX);main.startSizeY=Halve(main.startSizeY);main.startSizeZ=Halve(main.startSizeZ);}
                    else main.startSize=Halve(main.startSize);
                    main.startSpeed=Halve(main.startSpeed);
                }
                // The Sky Queen is half as large as the dragon of the raid. In recordings the ball of light around the dying dragon
                // has the same share of the wing span as hers, so her fire grows with the body. At half the scale it keeps its size.
                await Fetch("pve_queensky",Shared);
                Store(beast);
            }
            catch(Exception problem){log.AppendLine(problem.ToString());}
            finally{shared.Unload(true);place=Parts;}
            AssetDatabase.SaveAssets();
            Debug.Log(Report=log.ToString());
        }
        // The lights of the windows and of the battle interface. One unit of the interface is 1/384 of a metre there. Each effect
        // is stored in metres around its own place, and Flare puts it back on the canvas.
        private static readonly string[] Lights={
            "gameui CapturedScoreBoard/ProgressBoard/CapturedProgress/P_JijiaJiemian11","gameui CapturedScoreBoard/ProgressBoard/CapturedProgress/P_JijiaJiemian12",
            "gameui CapturedScoreBoard/ProgressBoard/OverTime/P_Overtime","gameui AnnihalationScoreBoard/Alliance/OccupyProgress/P_JijiaJiemian14",
            "gameui CrystalCollecting/ProgressBar/P_Caijizhong","gameui Opers/PickUp/P_JingtiKuang","gameui Opers/Skill/P_JijiaSkill",
            "gameui MechFx/P_Jingti_Hong","gameui MechFx/P_Jingti_Lv",
            "gameui DragonPVE/PVEShop/P_PVEShop1","gameui DragonPVE/PVEConsumeAid/P_PVECDOver","gameui DragonKillPanel/P_PVEKillALL",
            "gameui Reborn/P_ResurrectionButton","gameui Relive/Relive1/P_ResurrectionPlayer",
            "mainui EFF_WuQiGuang","mainui MechHomeWindow/Main/Fight/P_JiJiaZhandou","mainui Main/Shop/Store/P_JijiaJiemian07",
            "mainui BottomLeft/MechaShop/P_JijiaJiemian08","mainui MechSuiteListItem/InFight/P_JijiaJiemian04",
            "mainui NewPvEReward/FX/P_B_PVEHL","mainui NewPvEReward/FX/P_A_PVEHL","mainui NewPvEReward/FX/P_S_PVEHL","mainui NewPvEReward/FX/P_SS_PVEHL",
            "mainui Card1/Front/FX/P_PveChouKa_Hong","mainui Card1/Front/FX/P_PveChouKa_Huang","mainui Card1/Front/FX/P_PveChouKa_Lan"};
        [MenuItem("Mech Front/Import the lights of the interface")]
        public static async void RunInterface()
        {
            Report="running";
            if(!Application.isPlaying){Report="The scenes only open in Play Mode.";Debug.LogError(Report);return;}
            log=new StringBuilder();
            place=Parts+"Interface/";
            foreach(var folder in new[]{"Textures","Materials","Meshes","Clips"})Directory.CreateDirectory(place+folder);
            Directory.CreateDirectory(Output+"Interface");
            materials.Clear();pictures.Clear();meshes.Clear();clips.Clear();same.Clear();used.Clear();
            string live=Archive()+"/BlueStacks-760/Raw/LiveGame/assets/bundles/";
            var shared=AssetBundle.LoadFromFile(live+"preload/fightpreload");
            static string Way(Transform t)=>t.parent?Way(t.parent)+"/"+t.name:t.name;
            try
            {
                foreach(var scene in new[]{"gameui","mainui"})await Open(live+"scene/"+scene,_=>
                {
                    // Windows that the client copies while it runs are no part of the scene, only of its bundle.
                    var all=Resources.FindObjectsOfTypeAll<Transform>().Where(t=>t.name.StartsWith("P_",StringComparison.Ordinal) || t.name.StartsWith("EFF_",StringComparison.Ordinal))
                        .Where(t=>!EditorUtility.IsPersistent(t) || string.IsNullOrEmpty(AssetDatabase.GetAssetPath(t))).Select(t=>(node:t,way:Way(t))).ToArray();
                    foreach(var light in Lights.Where(l=>l.StartsWith(scene+" ",StringComparison.Ordinal)).Select(l=>l[(scene.Length+1)..]))
                    {
                        var fx=all.Where(t=>t.way==light || t.way.EndsWith("/"+light,StringComparison.Ordinal)).Select(t=>t.node)
                            .OrderByDescending(t=>t.GetComponentsInChildren<Renderer>(true).Length).FirstOrDefault();
                        if(!fx){log.AppendLine("MISSING "+light);continue;}
                        // Clips move the parts in units of the interface, so every scale stays where it is. The frame stands for the
                        // parent and puts the resting place of the effect into the middle.
                        var above=fx.parent;
                        float unit=(fx.root.name is "GameUI" or "MainUI"?fx.root.localScale.x:1)*384;
                        var made=new GameObject(fx.name);
                        var frame=new GameObject("Frame").transform;
                        frame.SetParent(made.transform,false);
                        frame.localRotation=above?above.rotation:Quaternion.identity;
                        frame.localScale=(above?above.lossyScale:Vector3.one)/unit;
                        frame.localPosition=-(frame.localRotation*Vector3.Scale(frame.localScale,fx.localPosition));
                        var copy=Object.Instantiate(fx.gameObject,frame,false).transform;
                        copy.name=fx.name;
                        copy.gameObject.SetActive(true);
                        Clean(copy,false);
                        Store(made,"Interface/");
                    }
                });
            }
            catch(Exception problem){log.AppendLine(problem.ToString());}
            finally{shared.Unload(true);place=Parts;}
            AssetDatabase.SaveAssets();
            log.AppendLine($"{materials.Count} materials, {pictures.Count} pictures, {meshes.Count} meshes, {clips.Count} clips");
            Debug.Log(Report=log.ToString());
        }
        private static async Awaitable Open(string path,Action<GameObject[]> read)
        {
            var bundle=AssetBundle.LoadFromFile(path);
            if(!bundle){log.AppendLine("CANNOT OPEN "+path);return;}
            string place=bundle.GetAllScenePaths()[0];
            await SceneManager.LoadSceneAsync(place,LoadSceneMode.Additive);
            var scene=SceneManager.GetSceneByPath(place);
            var roots=scene.GetRootGameObjects();
            foreach(var root in roots)root.SetActive(false);
            read(roots);
            await SceneManager.UnloadSceneAsync(scene);
            bundle.Unload(true);
        }

        private static string Archive()
        {
            for(var at=new DirectoryInfo(Application.dataPath);at!=null;at=at.Parent)
            {
                string path=Path.Combine(at.FullName,"Tu-lieu/DeviceImport/4.9.18");
                if(Directory.Exists(path))return path;
            }
            throw new DirectoryNotFoundException("Tu-lieu/DeviceImport/4.9.18");
        }

        public static string Import()
        {
            log=new StringBuilder();
            foreach(var folder in new[]{Parts+"Textures",Parts+"Materials",Parts+"Meshes",Parts+"Clips",Output})Directory.CreateDirectory(folder);
            materials.Clear();pictures.Clear();meshes.Clear();clips.Clear();same.Clear();used.Clear();
            string archive=Archive(),pack=archive+"/MechModule-0.1.1.1/Raw/model/",live=archive+"/BlueStacks-760/Raw/LiveGame/assets/bundles/";
            var shared=new[]{live+"preload/fightpreload"}.Select(AssetBundle.LoadFromFile).ToList();
            try
            {
                foreach(var path in Directory.GetFiles(pack+"tpsrole","rw_*"))
                    Prefab(path,(root,made)=>
                    {
                        foreach(var fx in Roots(root,"P_"))Attach(fx,made,true);
                    },"Body_");
                foreach(var path in Directory.GetFiles(pack+"cabin","cabin_*").Where(p=>!p.Contains("_tex_")))
                    Prefab(path,(root,made)=>
                    {
                        var frame=root.GetChild(0);
                        var node=Node(made,"Frame",frame);
                        foreach(var fx in Roots(root,"P_"))Attach(fx,node,false,false);
                        if(root.name!="Cabin_LightSpy")return;
                        // The shield flash also stands in for hits on the armour of other mechs. Its particles spread over
                        // a plane of 600 units, which belongs on a screen of pixels.
                        var flash=new GameObject("P_JJShieldHit");
                        var copy=Object.Instantiate(Roots(root,"P_JJShieldHit").First().gameObject,flash.transform,false).transform;
                        copy.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                        copy.localScale=Vector3.one;
                        copy.gameObject.SetActive(true);
                        Clean(copy,true);
                        foreach(var system in copy.GetComponentsInChildren<ParticleSystem>(true))
                        {
                            var shape=system.shape;
                            if(shape.shapeType==ParticleSystemShapeType.Mesh){shape.mesh=null;shape.enabled=false;}
                            else shape.scale*=.001f;
                        }
                        Store(flash);
                    });
                foreach(var path in Directory.GetFiles(pack+"gunfps","rw_*_fps"))
                    Prefab(path,(root,made)=>
                    {
                        foreach(var fx in Roots(root,"RWFX").Concat(Roots(root,"P_Jijia")))Attach(fx,made,false);
                    });
                foreach(var path in Directory.GetFiles(pack+"gun","rw_*").Where(p=>!p.Contains("_tex_")))
                    Prefab(path,(root,made)=>
                    {
                        // The guns other mechs carry are one rigid piece, so the strips keep their place inside it.
                        foreach(var fx in Roots(root,"RWFX"))
                        {
                            Attach(fx,made,true);
                            var copy=made.GetChild(made.childCount-1);
                            copy.name="RWFX@Gun";
                            copy.SetPositionAndRotation(root.InverseTransformPoint(fx.position),Quaternion.Inverse(root.rotation)*fx.rotation);
                        }
                    });
                // These sit in the asset pack of the installed application.
                using var pieces=System.IO.Compression.ZipFile.OpenRead(archive+"/BlueStacks-760/split_assetpackqzdny.apk");
                foreach(var name in Packed)
                {
                    var entry=pieces.Entries.First(e=>e.FullName.EndsWith("bundles/dynamic/"+name,StringComparison.Ordinal));
                    using var from=entry.Open();
                    using var to=new MemoryStream();
                    from.CopyTo(to);
                    Fill(AssetBundle.LoadFromMemory(to.ToArray()),name,(root,made)=>
                    {
                        var copy=Object.Instantiate(root.gameObject,made,false).transform;
                        copy.name=root.name;
                        copy.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                        Clean(copy,!name.Contains("_fp_"));
                    },"");
                }
            }
            finally{foreach(var bundle in shared)if(bundle)bundle.Unload(true);}
            AssetDatabase.SaveAssets();
            log.AppendLine($"{materials.Count} materials, {pictures.Count} pictures, {meshes.Count} meshes, {clips.Count} clips");
            return log.ToString();
        }

        // Topmost nodes whose name starts with the key.
        private static IEnumerable<Transform> Roots(Transform at,string key)
        {
            foreach(Transform child in at)
                if(child.name.StartsWith(key,StringComparison.Ordinal))yield return child;
                else foreach(var found in Roots(child,key))yield return found;
        }
        private static Transform Node(Transform parent,string name,Transform like)
        {
            var node=new GameObject(name).transform;
            node.SetParent(parent,false);
            node.SetLocalPositionAndRotation(like.localPosition,like.localRotation);
            node.localScale=like.localScale;
            return node;
        }
        // Children of the finished prefab are called effect@bone, because the bones themselves stay behind.
        private static void Attach(Transform fx,Transform made,bool scaled,bool bone=true)
        {
            var copy=Object.Instantiate(fx.gameObject,made,false).transform;
            copy.name=bone?fx.name+"@"+fx.parent.name:fx.name;
            copy.SetLocalPositionAndRotation(fx.localPosition,fx.localRotation);
            copy.localScale=fx.localScale;
            Clean(copy,scaled);
            if(bone)copy.gameObject.SetActive(fx.gameObject.activeSelf);
        }
        private static readonly string[] Packed={"muzzleflash_fp_2","muzzleflash_tp_2","p_mine","p_grenadebombhigh","p_hitmetal","p_invisible","p_knife001"};
        private static void Prefab(string path,Action<Transform,Transform> fill,string prefix="")=>Fill(AssetBundle.LoadFromFile(path),path,fill,prefix);
        private static void Fill(AssetBundle bundle,string path,Action<Transform,Transform> fill,string prefix)
        {
            if(!bundle){log.AppendLine("CANNOT OPEN "+path);return;}
            foreach(var source in bundle.LoadAllAssets<GameObject>())
            {
                var made=new GameObject(prefix+source.name);
                fill(source.transform,made.transform);
                Store(made);
            }
            bundle.Unload(true);
        }
        private static void Store(GameObject made,string folder="")
        {
            if(made.GetComponentsInChildren<Renderer>(true).Length==0)log.AppendLine("  nothing to draw in "+made.name);
            else
            {
                PrefabUtility.SaveAsPrefabAsset(made,Output+folder+made.name+".prefab",out bool done);
                log.AppendLine($"{(done?"":"FAILED ")}{made.name}: {made.GetComponentsInChildren<ParticleSystem>(true).Length} systems, {made.GetComponentsInChildren<MeshRenderer>(true).Length} meshes");
            }
            Object.DestroyImmediate(made);
        }

        private static void Clean(Transform root,bool scaled)
        {
            foreach(var node in root.GetComponentsInChildren<Transform>(true))
            {
                bool fade=node.GetComponents<MonoBehaviour>().Length>0;
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(node.gameObject);
                foreach(var part in node.GetComponents<Component>())
                    if(part is Collider or Rigidbody or AudioSource or UnityEngine.AI.NavMeshAgent)Object.DestroyImmediate(part);
                var renderer=node.GetComponent<Renderer>();
                if(renderer)
                {
                    renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>m?Paint(m):null).Where(m=>m).ToArray();
                    // The engine crashes on a particle that has nothing to be drawn with.
                    if(renderer.sharedMaterials.Length==0){renderer.enabled=false;log.AppendLine("  no material on "+node.name);}
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows=false;
                    renderer.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
                    renderer.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
                }
                if(renderer is ParticleSystemRenderer sprites && sprites.mesh)sprites.mesh=Shape(sprites.mesh);
                if(node.TryGetComponent<ParticleSystem>(out var system))
                {
                    var source=system.shape;
                    if(source.mesh)source.mesh=source.enabled && source.shapeType==ParticleSystemShapeType.Mesh?Shape(source.mesh):null;
                }
                if(node.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)filter.sharedMesh=Shape(filter.sharedMesh);
                if(node.TryGetComponent<Animation>(out var player))
                {
                    var old=player.Cast<AnimationState>().Select(s=>s.clip).Where(c=>c).Distinct().ToArray();
                    if(old.Length==0 && player.clip)old=new[]{player.clip};
                    var main=player.clip?player.clip:old.FirstOrDefault();
                    foreach(var clip in old)player.RemoveClip(clip);
                    if(main)
                    {
                        var made=Clip(main);
                        player.AddClip(made,made.name);
                        player.clip=made;
                        foreach(var binding in AnimationUtility.GetCurveBindings(made))
                            if(binding.type==typeof(Fade))
                            {
                                var target=node.Find(binding.path);
                                if(target && !target.GetComponent<Fade>())target.gameObject.AddComponent<Fade>();
                            }
                    }
                }
            }
            if(scaled)Rescale(root,Vector3.one);
        }

        // The client draws these particles at their own size, whatever the scale of the model. The PC models are
        // smaller than the originals, so the sizes follow the model. Scales inside an effect only ever moved the
        // particles apart, and are carried over into the shape.
        private static void Rescale(Transform node,Vector3 outer)
        {
            node.localPosition=Vector3.Scale(node.localPosition,outer);
            Vector3 full=Vector3.Scale(node.localScale,outer);
            if(node.TryGetComponent<ParticleSystem>(out var system))
            {
                var main=system.main;
                if(main.scalingMode==ParticleSystemScalingMode.Shape)
                {
                    var shape=system.shape;
                    if((full-Vector3.one).sqrMagnitude>1e-5f)
                    {
                        shape.scale=Vector3.Scale(shape.scale,full);
                        shape.position=Vector3.Scale(shape.position,full);
                    }
                    main.scalingMode=ParticleSystemScalingMode.Hierarchy;
                    node.localScale=Vector3.one;
                    foreach(Transform child in node)Rescale(child,full);
                    return;
                }
                if(main.scalingMode==ParticleSystemScalingMode.Local)
                {
                    main.scalingMode=ParticleSystemScalingMode.Hierarchy;
                    foreach(Transform child in node)Rescale(child,full);
                    return;
                }
            }
            if(node.GetComponent<MeshRenderer>())
            {
                node.localScale=full;
                foreach(Transform child in node)Rescale(child,Vector3.one);
                return;
            }
            node.localScale=Vector3.one;
            foreach(Transform child in node)Rescale(child,full);
        }

        private static string Free(string folder,string name,string end)
        {
            foreach(char c in Path.GetInvalidFileNameChars())name=name.Replace(c,'_');
            string path=place+folder+"/"+name+end;
            for(int i=2;used.Contains(path);i++)path=place+folder+"/"+name+"~"+i+end;
            used.Add(path);
            return path;
        }
        private static readonly HashSet<string> used=new();
        // Every bundle carries its own copy of the shared parts. Equal contents become one asset.
        private static readonly Dictionary<string,Object> same=new();
        private static string Sum(string text)=>Sum(Encoding.UTF8.GetBytes(text));
        private static string Sum(byte[] data)
        {
            using var md5=System.Security.Cryptography.MD5.Create();
            return Convert.ToBase64String(md5.ComputeHash(data));
        }

        private static T Save<T>(T asset,string path)where T:Object
        {
            var old=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!old){AssetDatabase.CreateAsset(asset,path);return asset;}
            string name=asset.name;
            EditorUtility.CopySerialized(asset,old);
            old.name=name;
            Object.DestroyImmediate(asset);
            return old;
        }
        private static Mesh Shape(Mesh source)
        {
            if(!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(source)))return source;
            if(meshes.TryGetValue(source,out var found))return found;
            var made=Object.Instantiate(source);
            // Particle systems read their mesh on the processor.
            var state=new SerializedObject(made);
            state.FindProperty("m_IsReadable").boolValue=true;
            state.ApplyModifiedPropertiesWithoutUndo();
            made.name=source.name;
            string key="mesh "+Sum(EditorJsonUtility.ToJson(made));
            if(same.TryGetValue(key,out var twin)){Object.DestroyImmediate(made);return meshes[source]=(Mesh)twin;}
            string path=Free("Meshes",source.name,".asset");
            made.name=Path.GetFileNameWithoutExtension(path);
            var kept=Save(made,path);
            same[key]=kept;
            return meshes[source]=kept;
        }
        private static AnimationClip Clip(AnimationClip source)
        {
            if(clips.TryGetValue(source,out var found))return found;
            var made=new AnimationClip{legacy=true,frameRate=source.frameRate,wrapMode=source.wrapMode};
            foreach(var binding in AnimationUtility.GetCurveBindings(source))
            {
                var to=binding;
                if(binding.type==null || typeof(MonoBehaviour).IsAssignableFrom(binding.type))
                {
                    if(binding.propertyName!="alpha"){log.AppendLine($"  clip {source.name}: skipped {binding.path} {binding.propertyName}");continue;}
                    to=EditorCurveBinding.FloatCurve(binding.path,typeof(Fade),"alpha");
                }
                AnimationUtility.SetEditorCurve(made,to,AnimationUtility.GetEditorCurve(source,binding));
            }
            made.name=source.name;
            string key="clip "+Sum(EditorJsonUtility.ToJson(made));
            if(same.TryGetValue(key,out var twin)){Object.DestroyImmediate(made);return clips[source]=(AnimationClip)twin;}
            string path=Free("Clips",source.name,".anim");
            made.name=Path.GetFileNameWithoutExtension(path);
            var kept=Save(made,path);
            same[key]=kept;
            return clips[source]=kept;
        }
        private static Texture2D Picture(Texture source)
        {
            if(!source)return null;
            if(pictures.TryGetValue(source,out var found))return found;
            var target=RenderTexture.GetTemporary(source.width,source.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var before=RenderTexture.active;
            Graphics.Blit(source,target);
            RenderTexture.active=target;
            var copy=new Texture2D(source.width,source.height,TextureFormat.RGBA32,false);
            copy.ReadPixels(new Rect(0,0,source.width,source.height),0,0);
            copy.Apply();
            RenderTexture.active=before;
            RenderTexture.ReleaseTemporary(target);
            string key=$"picture {source.name} {source.wrapModeU} {source.wrapModeV} {source.filterMode} "+Sum(copy.GetRawTextureData());
            if(same.TryGetValue(key,out var twin)){Object.DestroyImmediate(copy);return pictures[source]=(Texture2D)twin;}
            string path=Free("Textures",source.name,".png");
            File.WriteAllBytes(path,copy.EncodeToPNG());
            Object.DestroyImmediate(copy);
            AssetDatabase.ImportAsset(path);
            var settings=(TextureImporter)AssetImporter.GetAtPath(path);
            settings.wrapModeU=source.wrapModeU;
            settings.wrapModeV=source.wrapModeV;
            settings.filterMode=source.filterMode;
            settings.mipmapEnabled=source.mipmapCount>1;
            settings.npotScale=TextureImporterNPOTScale.None;
            settings.alphaSource=TextureImporterAlphaSource.FromInput;
            settings.textureCompression=TextureImporterCompression.CompressedHQ;
            settings.SaveAndReimport();
            var kept=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            same[key]=kept;
            return pictures[source]=kept;
        }

        private static Material Paint(Material source)
        {
            string shader=source.shader?source.shader.name:"";
            var saved=new SerializedObject(source).FindProperty("m_SavedProperties");
            var images=new Dictionary<string,(Texture art,Vector4 st)>();
            var numbers=new Dictionary<string,float>();
            var colors=new Dictionary<string,Color>();
            var list=saved.FindPropertyRelative("m_TexEnvs");
            for(int i=0;i<list.arraySize;i++)
            {
                var row=list.GetArrayElementAtIndex(i);
                var data=row.FindPropertyRelative("second");
                Vector2 scale=data.FindPropertyRelative("m_Scale").vector2Value,offset=data.FindPropertyRelative("m_Offset").vector2Value;
                images[row.FindPropertyRelative("first").stringValue]=((Texture)data.FindPropertyRelative("m_Texture").objectReferenceValue,new Vector4(scale.x,scale.y,offset.x,offset.y));
            }
            list=saved.FindPropertyRelative("m_Floats");
            for(int i=0;i<list.arraySize;i++)numbers[list.GetArrayElementAtIndex(i).FindPropertyRelative("first").stringValue]=list.GetArrayElementAtIndex(i).FindPropertyRelative("second").floatValue;
            list=saved.FindPropertyRelative("m_Colors");
            for(int i=0;i<list.arraySize;i++)colors[list.GetArrayElementAtIndex(i).FindPropertyRelative("first").stringValue]=list.GetArrayElementAtIndex(i).FindPropertyRelative("second").colorValue;
            float Number(string key,float other=0)=>numbers.TryGetValue(key,out float v)?v:other;
            Color Tone(string key,Color other)=>colors.TryGetValue(key,out var v)?v:other;

            var made=new Material(Shader.Find("MechFront/Effect"));
            void Blend(int from,int to,bool painted=true){made.SetFloat("_Src",from);made.SetFloat("_Dst",to);made.SetFloat("_Painted",painted?1:0);}
            void Layer(string key,string name){if(images.TryGetValue(name,out var image)){made.SetTexture(key,Picture(image.art));made.SetTextureScale(key,new Vector2(image.st.x,image.st.y));made.SetTextureOffset(key,new Vector2(image.st.z,image.st.w));}}
            Layer("_MainTex","_MainTex");
            var half=new Color(.5f,.5f,.5f,.5f);
            const int One=1,Alpha=5,Rest=10,RestOfColor=6;
            int kind=0;
            switch(shader)
            {
                case "Mobile/Particles/Additive":case "GWebtop/Mobile/Particles/Additive":Blend(Alpha,One);break;
                case "GWebtop/Alpha Add without Z":Blend(Alpha,One);made.SetFloat("_ZTest",8);break;
                case "Mobile/Particles/Alpha Blended":Blend(Alpha,Rest);break;
                case "GWebtop/Add without Z":Blend(Alpha,Rest);made.SetFloat("_ZTest",8);break;
                case "Legacy Shaders/Particles/Additive (Soft)":kind=1;Blend(One,RestOfColor);break;
                case "Legacy Shaders/Particles/Alpha Blended Premultiply":kind=7;Blend(One,Rest);break;
                case "Particles/Additive":case "Legacy Shaders/Particles/Additive":kind=2;Blend(Alpha,One);made.SetColor("_TintColor",Tone("_TintColor",half));break;
                case "Particles/Alpha Blended":case "Legacy Shaders/Particles/Alpha Blended":kind=2;Blend(Alpha,Rest);made.SetColor("_TintColor",Tone("_TintColor",half));break;
                case "GWebtop/Transparent/Tint Color Alpha Add":kind=2;Blend(Alpha,One);made.SetColor("_TintColor",Tone("_Color",half));break;
                case "GWebtop/Transparent/Tint Color Alpha Blend":kind=2;Blend(Alpha,Rest);made.SetColor("_TintColor",Tone("_Color",half));break;
                case "AngryBots/FX/Additive":kind=3;Blend(Alpha,One,false);made.SetColor("_TintColor",Tone("_TintColor",Color.white));break;
                case "AngryBots/FX/AlphaBlend":kind=3;Blend(Alpha,Rest,false);made.SetColor("_TintColor",Tone("_TintColor",new Color(1,1,1,.2f)));
                    // This one ignores the tiling of its picture.
                    made.SetTextureScale("_MainTex",Vector2.one);made.SetTextureOffset("_MainTex",Vector2.zero);break;
                case "CGwell FX/Displacement Map Add":case "CGwell FX/Displacement Map Add-3":
                    kind=4;Blend(Alpha,One,shader.EndsWith("-3"));made.SetColor("_TintColor",Tone("_TintColor",half));Layer("_DetailTex","_NoiseTex");
                    made.SetVector("_Force",new Vector4(Number("_ForceX",.1f),Number("_ForceY",.1f),Number("_HeatTime"),1));break;
                case "GWebtop/Environment/Scroll 2 Layers Blended":case "GWebtop/Environment/Scroll 2 Layers Sine AlphaBlended":
                    bool sine=shader.Contains("Sine");
                    kind=5;Blend(Alpha,sine?Rest:One,sine);made.SetColor("_TintColor",Tone("_Color",Color.white));Layer("_DetailTex","_DetailTex");
                    made.SetVector("_Scroll",new Vector4(Number("_ScrollX",1),Number("_ScrollY"),Number("_Scroll2X",1),Number("_Scroll2Y")));
                    if(!sine){made.SetFloat("_ZWrite",1);made.SetFloat("_Cull",2);break;}
                    made.SetVector("_Wave",new Vector4(Number("_SineAmplX",.5f),Number("_SineAmplY",.5f),Number("_SineAmplX2",.5f),Number("_SineAmplY2",.5f)));
                    made.SetVector("_Pace",new Vector4(Number("_SineFreqX",10),Number("_SineFreqY",10),Number("_SineFreqX2",10),Number("_SineFreqY2",10)));
                    made.SetVector("_Force",new Vector4(0,0,0,Number("_MMultiplier",2)));break;
                case "Self-Illumin/AngryBots/InterlacePatternAdditive":kind=6;Blend(One,One,false);Layer("_DetailTex","_InterlacePattern");
                    made.SetTextureScale("_MainTex",Vector2.one);made.SetTextureOffset("_MainTex",Vector2.zero);break;
                case "GWebtop/Environment/Self-illumination":
                    kind=8;Blend(One,0,false);made.SetColor("_TintColor",Tone("_Color",half));made.SetVector("_Force",new Vector4(0,0,0,1.3f));
                    made.SetFloat("_ZWrite",1);made.SetFloat("_Cull",2);break;
                default:
                    // Two pictures of the pack point to a shader that no installed file holds. The other parts of the
                    // same effects are additive.
                    if(shader!="Hidden/InternalErrorShader")log.AppendLine($"  {source.name}: no formula for {shader}");
                    Blend(Alpha,One);break;
            }
            made.SetFloat("_Kind",kind);
            // A mobile shader reports the queue of its missing desktop version. The tags of the originals say Transparent,
            // one of them Transparent1.
            int queue=new SerializedObject(source).FindProperty("m_CustomRenderQueue").intValue;
            made.renderQueue=queue>=0?queue:kind==8?2000:shader.EndsWith("Tint Color Alpha Blend")?3001:3000;
            made.name=source.name;
            string key=source.name+"|"+shader+"|"+string.Join("|",new[]{"_MainTex","_DetailTex"}.Select(n=>(made.GetTexture(n)?made.GetTexture(n).name:"-")+made.GetTextureScale(n).ToString("f3")+made.GetTextureOffset(n).ToString("f3")))+
                made.GetColor("_TintColor").ToString("f3")+made.GetVector("_Scroll").ToString("f3")+made.GetVector("_Force").ToString("f3")+made.renderQueue;
            if(materials.TryGetValue(key,out var old)){Object.DestroyImmediate(made);return old;}
            string path=Free("Materials",source.name,".mat");
            made.name=Path.GetFileNameWithoutExtension(path);
            return materials[key]=Save(made,path);
        }
    }
}
