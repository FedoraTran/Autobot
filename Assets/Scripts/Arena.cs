using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace MechFront
{
    internal sealed class Arena : IDisposable
    {
        public static readonly string[] Names={"Powerstation","Command Post","Frontline Post","Repair Center","Griffin Mansion","Lava Base","Griffin Mansion"};
        private static readonly string[] Stages={"Energy","Headquarters","Depot","Service","Griffin","Dragon","GriffinCTF"};
        public readonly Transform Root;
        public readonly Vector3 Point,BlueBase,AmberBase;
        public Vector3 Home(Team side)=>side==Team.Blue?BlueBase:AmberBase;
        // Half-size of the objective trigger. Griffin and the hunting bases use squares.
        private readonly float reach=8f;
        private readonly bool square;
        private readonly Vector3 across=Vector3.right,along=Vector3.forward;
        internal readonly MechRules.Stage Field;
        // Null on the three hunting maps and in the raid. The MechDoor table lists no doors for them.
        internal readonly Gates Doors;
        private readonly Vector3[] spawn=new Vector3[10];
        private readonly List<Object> objects=new();
        private readonly FieldArt art;
        // The walls of light and the signs over the objective: neutral, ours, theirs and locked.
        private readonly Transform[] signs=new Transform[4],walls=new Transform[3];
        private readonly List<Transform> marks=new();
        // Place of the scene camera that shows the map behind the selection screen.
        internal readonly Transform Overlook;
        private readonly Routes navigation;
        // Every level export has its own scale. The importer proves them against the source spawn points.
        // Kerbs that a route of the bots may climb.
        internal const float StepHeight=.51f;
        internal static float BodyScale(int map)=>MechRules.Unit(map);
        // The level object of every scene, where the announcer speaks. At the Command Post it lies three kilometres away.
        private static readonly Vector3[] Criers={new(-17.1f,13.9f,0),Vector3.one*1380,new(0,8.8f,0),new(-9.9f,7.6f,9.9f),
            new(24.5f,4.7f,0),new(0,-1.3f,-16),new(0,4.7f,0)};
        internal static Vector3 Crier(int map)=>Criers[map];
        // The client gives every mech the size of its Mech row, no step height and no slope limit. The round end of the
        // capsule carries it over kerbs. The skin is the default of the engine.
        internal static void ConfigureController(CharacterController body,int map)
        {
            float scale=BodyScale(map);
            body.stepOffset=0;
            body.height=Mech.Height*scale;
            body.radius=Mech.Girth*scale;
            body.center=Vector3.up*(body.height*.5f);
            body.slopeLimit=90;
            body.skinWidth=.08f*scale;
            body.minMoveDistance=0;
        }

        public Arena(Transform parent,FieldArt art,Mode mode,bool showroom,int map)
        {
            this.art=art;
            Root=FieldArt.Node(parent,showroom?"Hangar":Names[map],Vector3.zero);
            RenderSettings.fog=false;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.83f,.83f,.89f);
            var key=FieldArt.Node(Root,"Overhead light",Vector3.zero).gameObject.AddComponent<Light>();
            key.type=LightType.Directional;
            key.transform.rotation=Quaternion.Euler(45,-36,0);
            key.intensity=1.04f;
            art.Light=showroom?null:StageLight.Load("Stages/"+Stages[map]+"/");
            art.Ambient=art.Light?.Ambient??new Color(.2f,.2f,.2f);
            Haze(showroom?-1:map);
            if(showroom) return;
            Load(Stages[map]);
            Physics.SyncTransforms();
            if(mode==Mode.Dragon)
            {
                BuildLavaBase();
                Physics.SyncTransforms();
                // Among them the lights over two of the three shops, shangdian1 and shangdian2.
                Effects.Make("Stage_Dragon",Root,0);
                spawn[0]=Floor(new Vector3(0,0,-21.4f))+Vector3.up*.18f;
                return;
            }
            navigation=new Routes(spawn[0],BodyScale(map));
            Field=MechRules.Field(map);
            reach=Field.half;
            square=Field.square;
            float turn=map==3?Field.turn*Mathf.Deg2Rad:0;
            across=new Vector3(Mathf.Cos(turn),0,Mathf.Sin(turn));
            along=new Vector3(-Mathf.Sin(turn),0,Mathf.Cos(turn));
            Point=map==0?new Vector3(0,-1.64f,0):map==4?Below(Field.point+Vector3.up):navigation.Center;
            for(int k=0;k<10;k++)spawn[k]=navigation.SafeSpawn(spawn[k]);
            bool based=Field.blue!=Field.amber;
            BlueBase=based?Below(Field.blue+Vector3.up):spawn[0];
            AmberBase=based?Below(Field.amber+Vector3.up):spawn[5];
            navigation.SetBases(BlueBase,AmberBase);
            // The routes are measured with every gate open.
            Doors=Gates.Load(Root,"Stages/"+Stages[map]+"/",art.Ambient,objects);
            var scene=Effects.Make("Stage_"+Stages[map],Root,0);
            if(scene)Overlook=scene.Find("Seeker");
            Dress(scene,mode);
        }
        // Shows the effects of the scene that belong to the mode. The names are those of the client.
        private void Dress(Transform scene,Mode mode)
        {
            if(!scene)return;
            foreach(Transform part in scene)part.gameObject.SetActive(false);
            void Side(string side,string sign)
            {
                var part=scene.Find(side);
                if(!part)return;
                part.gameObject.SetActive(true);
                foreach(Transform child in part)child.gameObject.SetActive(child.name is "P_Fang" || child.name==sign);
            }
            void Pad(string side,string team)
            {
                var part=scene.Find(side);
                if(!part)return;
                part.gameObject.SetActive(true);
                foreach(Transform child in part)child.gameObject.SetActive(child.name=="FX_Base");
                foreach(Transform child in part.Find("FX_Base"))
                {
                    child.gameObject.SetActive(child.name==team);
                    // The sign follows the crystal and belongs to the interface.
                    foreach(Transform item in child)item.gameObject.SetActive(item.name.StartsWith("P_SJDZ",StringComparison.Ordinal));
                }
            }
            if(mode==Mode.Control && scene.Find("PointEffect") is {} point)
            {
                point.gameObject.SetActive(true);
                foreach(Transform child in point)
                {
                    child.gameObject.SetActive(false);
                    if(child.name.StartsWith("P_JijiaZhanling",StringComparison.Ordinal))signs[child.name[^1] is '1' or '2' or '3'?child.name[^1]-'0':0]=child;
                    else walls[child.name.EndsWith("Blue")?1:child.name.EndsWith("Red")?2:0]=child;
                }
            }
            else if(mode==Mode.Elimination)
            {
                Side("PoliceEffect","P_JijiaZhanling01");
                Side("RebelEffect","P_JijiaZhanling02");
            }
            else if(mode==Mode.Crystal)
            {
                Pad("PoliceEffect_CTF","Lv");
                Pad("RebelEffect_CTF","Hong");
            }
            foreach(var system in scene.GetComponentsInChildren<ParticleSystem>(true))
                if(system.transform.parent.name.StartsWith("P_JijiaZhanling",StringComparison.Ordinal))marks.Add(system.transform);
        }
        // A script of the client keeps the signs readable at any distance. Recorded ones measure 75 points of a 768 point
        // screen at 54 metres, a little more up close and never less than 54 points.
        internal void Face(Camera eye)
        {
            foreach(var mark in marks)
            {
                if(!mark.gameObject.activeInHierarchy)continue;
                float depth=Mathf.Max(.5f,eye.transform.InverseTransformPoint(mark.position).z);
                float size=75*Mathf.Clamp(24/depth,.72f,1.16f)/768*2*depth*Mathf.Tan(eye.fieldOfView*Mathf.Deg2Rad*.5f);
                mark.localScale=Vector3.one*(size/mark.parent.lossyScale.x);
            }
        }

        internal bool Covers(Vector3 center,Vector3 at)
        {
            Vector3 delta=at-center;
            if(Mathf.Abs(delta.y)>4)return false;
            delta.y=0;
            return square?Mathf.Abs(Vector3.Dot(delta,across))<=reach && Mathf.Abs(Vector3.Dot(delta,along))<=reach:
                delta.sqrMagnitude<=reach*reach;
        }
        // The surface under a point, for objects and hovering mechs on any storey.
        internal static Vector3 Below(Vector3 position)=>
            Physics.Raycast(position+Vector3.up*.6f,Vector3.down,out var hit,40f,1<<10,QueryTriggerInteraction.Ignore)?hit.point:position;

        private void BuildLavaBase()
        {
            // The animated deck is held in its deployed pose during the raid.
            void Hull(string name,Vector3 p,Vector3 size)
            {
                var node=FieldArt.Node(Root,name,p);
                // Invisible perimeter stops walking but must allow shots toward the waves outside the pad.
                node.gameObject.layer=name.EndsWith("boundary") || name=="Forward limit"?2:10;
                node.gameObject.AddComponent<BoxCollider>().size=size;
            }
            Hull("Landing pad",new Vector3(0,-.59f,-23.7f),new Vector3(17.4f,.94f,20.2f));
            Hull("Main span",new Vector3(0,-.82f,2.5f),new Vector3(61,1f,34f));
            Hull("Dock",new Vector3(0,-.63f,23.2f),new Vector3(9.3f,1f,8.4f));
            Hull("Tower",new Vector3(0,2,-33),new Vector3(22,6,1));
            Hull("Forward limit",new Vector3(0,1,27.1f),new Vector3(12,8,1));
            for(int sign=-1;sign<=1;sign+=2)
            {
                Hull("Pad boundary",new Vector3(sign*8.7f,1,-24),new Vector3(.8f,9,20));
                Hull("Outer boundary",new Vector3(sign*30.1f,1,2),new Vector3(.7f,9,35));
                Hull("Back boundary",new Vector3(sign*20,1,-14.3f),new Vector3(23.5f,8,.6f));
                Hull("Front boundary",new Vector3(sign*17.35f,1,19.3f),new Vector3(26.6f,8,.6f));
                Hull("Dock boundary",new Vector3(sign*4.4f,1,23.5f),new Vector3(.6f,8,9f));
            }
        }

        public float StartYaw(Vector3 at)
        {
            Vector3 toward=Vector3.ProjectOnPlane(Point-at,Vector3.up);
            float best=float.MinValue,chosen=0;
            for(int i=-8;i<=8;i++)
            {
                float yaw=Mathf.Atan2(toward.x,toward.z)*Mathf.Rad2Deg+i*11.25f;
                Vector3 aim=Quaternion.Euler(0,yaw,0)*Vector3.forward;
                float score=-Mathf.Abs(i)*1.45f;
                for(int k=-1;k<=1;k++)
                    score+=(Physics.Raycast(at+Vector3.up*2.3f,Quaternion.Euler(0,k*14,0)*aim,out var hit,25f,1<<10)?hit.distance:25)*(k==0?.55f:.225f);
                if(score>best){best=score;chosen=yaw;}
            }
            return chosen;
        }

        // Lava Base in PC units: half a unit per metre, scene z to the left and scene x ahead.
        internal static Vector3 LavaBase(float[] at)=>new(-at[2]*.5f,at[1]*.5f-1.262f,at[0]*.5f-16.003f);

        internal static Vector3 Floor(Vector3 position)
        {
            Vector3 ray=new(position.x,4.15f,position.z);
            return Physics.Raycast(ray,Vector3.down,out var hit,11f,1<<10) ? hit.point : position;
        }

        // Of all the mech maps only Command Post has its fog switched on in the files of 4.9.18. Lava Base lost the red fog
        // of older versions: its file has it off, nothing in the client turns it on, and a recording of 2023 is clear.
        private static void Haze(int map)
        {
            var (color,near,far)=map switch
            {
                1=>(new Color(.357f,.426f,.559f),10,350),
                _=>(Color.clear,0,1)
            };
            Color tone=color.linear;
            Shader.SetGlobalVector("_Haze",new Vector4(tone.r,tone.g,tone.b,color.a));
            Shader.SetGlobalVector("_HazeRange",new Vector4(near,far)*(map<0?1:BodyScale(map)));
        }

        // The moving materials of Lava Base in the order of its file: glow, pattern and stains of the falls, then of the canyon.
        internal readonly List<Material> Lava=new();
        private void Load(string map)
        {
            string directory="Stages/"+map+"/";
            using var b=ModelLibrary.Read(directory+"Geometry");
            for(int n=0;n<10;n++) spawn[n]=ModelLibrary.Point(b);
            using var looks=ModelLibrary.Read(directory+"Looks");
            int sections=b.ReadInt32();
            if(looks.ReadInt32()!=sections)throw new InvalidOperationException("Reimport the looks of "+map);
            for(int section=0;section<sections;section++)
            {
                string resource=b.ReadString();
                int lighting=b.ReadInt32();
                int kind=looks.ReadInt32();
                var mat=StageLook.Make(kind,Resources.Load<Texture2D>(directory+resource),StageLook.Four(looks),looks.ReadSingle(),
                    lighting>=0?Resources.Load<Texture2D>(directory+"Light"+lighting):null,art.Ambient);
                mat.name=resource;
                objects.Add(mat);
                if(StageLook.Moving(kind))StageLook.Layers(looks,mat,kind,directory);
                if(map=="Dragon" && StageLook.Moving(kind))Lava.Add(mat);
                int count=b.ReadInt32();
                Vector3[] positions=new Vector3[count];
                Vector2[] surface=new Vector2[count],uv2=new Vector2[count];
                for(int i=0;i<count;i++)
                {
                    positions[i]=ModelLibrary.Point(b);
                    surface[i]=ModelLibrary.UV(b);
                    uv2[i]=ModelLibrary.UV(b);
                }
                var mesh=new Mesh{name=resource,indexFormat=IndexFormat.UInt32,vertices=positions,uv=surface,uv2=uv2,triangles=ModelLibrary.Indices(b)};
                if(StageLook.Painted(kind))
                {
                    var tones=new Color32[count];
                    for(int i=0;i<count;i++)tones[i]=new Color32(looks.ReadByte(),looks.ReadByte(),looks.ReadByte(),looks.ReadByte());
                    mesh.colors32=tones;
                }
                objects.Add(mesh);
                var node=FieldArt.Node(Root,resource,Vector3.zero);
                node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=node.gameObject.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.sharedMaterial=mat;
            }
            Vector3[] hull=new Vector3[b.ReadInt32()];
            for(int i=0;i<hull.Length;i++) hull[i]=ModelLibrary.Point(b);
            if(map=="Dragon") return;
            var indices=ModelLibrary.Indices(b);
            if(map=="Energy" || map=="Griffin")
                indices=OpenGates(directory,indices);
            var collider=new Mesh{name="Level collision",indexFormat=IndexFormat.UInt32,vertices=hull,triangles=indices};
            objects.Add(collider);
            var space=FieldArt.Node(Root,"Walkable surface",Vector3.zero);
            space.gameObject.layer=10;
            space.gameObject.AddComponent<MeshCollider>().sharedMesh=collider;
        }

        // These gates have a separate moving collider in the mobile scene. The PC
        // map draws them open. Keep their static surrounds and the level floor.
        private static int[] OpenGates(string directory,int[] indices)
        {
            using var doors=ModelLibrary.Read(directory+"Doorways");
            if(doors.ReadInt32()!=indices.Length)
                throw new InvalidOperationException("Reimport doorways for "+directory);
            int count=doors.ReadInt32();
            const int box=12*3;
            var result=new int[indices.Length-count*box];
            int from=0,to=0;
            for(int i=0;i<count;i++)
            {
                int offset=doors.ReadInt32();
                int length=offset-from;
                Array.Copy(indices,from,result,to,length);
                to+=length;
                from=offset+box;
            }
            Array.Copy(indices,from,result,to,indices.Length-from);
            return result;
        }

        public Vector3 Spawn(Team team,int slot) => spawn[(team==Team.Blue?0:5)+slot];
        // An exact route ends at the goal itself. The default one ends at a base or at the centre.
        public Vector3 Path(Vector3 at,Vector3 goal,bool exact=false) => navigation.Direction(at,goal,exact);
        internal bool Walkable(Vector3 at)=>navigation==null || navigation.Touches(at);
        public void MarkControl(Team? team,bool contested,bool locked)
        {
            int state=locked?3:contested || team==null?0:team==Team.Blue?1:2;
            for(int i=0;i<signs.Length;i++)Effects.Show(signs[i],i==state);
            for(int i=0;i<walls.Length;i++)Effects.Show(walls[i],i==(state==3?0:state));
        }

        public void Dispose()
        {
            Root.gameObject.SetActive(false);
            Object.Destroy(Root.gameObject);
            foreach (var item in objects) Object.Destroy(item);
        }

        // Shared distance fields let the bots follow the actual floor around obstacles.
        private sealed class Routes
        {
            const int Size=183,Half=Size/2;
            const float Cell=1.04f;
            // Cost of a straight and a diagonal step.
            const int Straight=5,Diagonal=7;
            readonly bool[] clear=new bool[Size*Size];
            readonly Vector3[] points=new Vector3[Size*Size];
            // Walking cost to the centre. A negative value marks floor that is cut off from it.
            readonly int[] middle=new int[Size*Size];
            int[] home,away;
            Vector3 blue,amber;
            static readonly int[] Steps={1,-1,Size,-Size,Size+1,Size-1,-Size+1,-Size-1};
            // Result of the clearance sweep between two cells: 0 not tested, 1 open, 2 blocked.
            readonly byte[] links=new byte[Size*Size*8];
            readonly Dictionary<int,int[]> fields=new();
            readonly float[] scores=new float[25];
            readonly int[] choices=new int[25];
            public readonly Vector3 Center;

            private readonly float walkHeight,walkRadius;
            private bool RouteBlocked(Vector3 start,Vector3 delta)
            {
                return Physics.CapsuleCast(start+Vector3.up*(walkRadius+StepHeight),
                    start+Vector3.up*(walkHeight-walkRadius),walkRadius,delta.normalized,delta.magnitude,1<<10);
            }
            // The same sweep from a live position. It starts a little behind the mech, because a sweep
            // ignores any surface it already touches, such as the pillar that is holding the mech up.
            private bool Barred(Vector3 at,Vector3 delta)
            {
                Vector3 back=delta.normalized*.15f;
                float radius=walkRadius-.04f;
                return Physics.CapsuleCast(at-back+Vector3.up*(radius+StepHeight),
                    at-back+Vector3.up*(walkHeight-radius),radius,delta.normalized,delta.magnitude+.15f,1<<10);
            }

            // A ramp may rise as far as it likes. A kerb must stay within one step of the controller.
            private static bool Climbs(Vector3 from,Vector3 to)
            {
                float top=Mathf.Max(from.y,to.y)+.7f,last=from.y;
                int parts=Mathf.CeilToInt(new Vector2(to.x-from.x,to.z-from.z).magnitude/.13f);
                for(int i=1;i<=parts;i++)
                {
                    Vector3 at=Vector3.Lerp(from,to,(float)i/parts);
                    if(!Physics.Raycast(new Vector3(at.x,top,at.z),Vector3.down,out var floor,4f,1<<10) || floor.point.y-last>.45f)return false;
                    last=floor.point.y;
                }
                return true;
            }

            public Routes(Vector3 start,float scale)
            {
                // Include the contact skin and a margin, or a route may brush a corner that stops the controller.
                walkHeight=(Mech.Height+.16f)*scale;
                walkRadius=Mech.Girth*scale+.06f;
                int from=Half*Size+Half;
                float shortest=float.MaxValue;
                for(int z=1;z<Size-1;z++)
                for(int x=1;x<Size-1;x++)
                {
                    int i=z*Size+x;
                    Vector3 top=new((x-Half)*Cell,3.35f,(z-Half)*Cell);
                    if(!Physics.Raycast(top,Vector3.down,out var floor,7f,1<<10) || floor.normal.y<.61f) continue;
                    Vector3 p=points[i]=floor.point;
                    if(Physics.CheckCapsule(p+Vector3.up*(walkRadius+StepHeight),
                        p+Vector3.up*(walkHeight-walkRadius),walkRadius,1<<10))continue;
                    clear[i]=true;
                    float d=(p-start).sqrMagnitude;
                    if(d<shortest) { shortest=d;from=i; }
                }
                // Everything connected to the first spawn is part of the playfield, including one-way drops.
                Array.Fill(middle,-1);
                var queue=new Queue<int>();
                middle[from]=0;
                queue.Enqueue(from);
                while(queue.Count>0)
                {
                    int i=queue.Dequeue();
                    for(int step=0;step<Steps.Length;step++)
                    {
                        int j=i+Steps[step];
                        if(!clear[j] || middle[j]>=0 || Mathf.Abs(points[j].y-points[i].y)>.86f || !Open(i,step) && !Open(j,step^(step<4?1:3)))continue;
                        middle[j]=0;
                        queue.Enqueue(j);
                    }
                }
                from=Nearest(Vector3.zero);
                Trace(from,middle);
                Center=points[from];
            }
            // Fills the walking cost of every cell that can reach the goal. The ring of buckets keeps the
            // cells in order of cost, because no step costs more than seven.
            readonly Queue<(int cell,int cost)>[] ring={new(),new(),new(),new(),new(),new(),new(),new()};
            void Trace(int goal,int[] costs)
            {
                Array.Fill(costs,-1);
                int pending=1;
                costs[goal]=0;
                ring[0].Enqueue((goal,0));
                for(int now=0;pending>0;now++)
                {
                    var bucket=ring[now&7];
                    while(bucket.Count>0)
                    {
                        var (i,cost)=bucket.Dequeue();
                        pending--;
                        if(costs[i]!=cost)continue;
                        for(int step=0;step<Steps.Length;step++)
                        {
                            int j=i+Steps[step],next=cost+(step<4?Straight:Diagonal);
                            if(!clear[j] || costs[j]>=0 && costs[j]<=next || Mathf.Abs(points[j].y-points[i].y)>.86f || !Open(i,step)) continue;
                            costs[j]=next;
                            ring[next&7].Enqueue((j,next));
                            pending++;
                        }
                    }
                }
            }
            bool Open(int cell,int step)
            {
                // The walker comes from the farther cell toward this one.
                int link=cell*8+step;
                if(links[link]==0)
                {
                    Vector3 near=points[cell],far=points[cell+Steps[step]];
                    // Level neighbours need no profile. The sweep already stops at anything above one step.
                    links[link]=(byte)(!RouteBlocked(near,far-near) && (near.y-far.y<.2f || Climbs(far,near))?1:2);
                }
                return links[link]==1;
            }
            int[] Field(Vector3 goal)
            {
                int cell=Nearest(goal);
                if(fields.TryGetValue(cell,out var field))return field;
                if(fields.Count>=24)fields.Clear();
                Trace(cell,field=new int[Size*Size]);
                fields.Add(cell,field);
                return field;
            }
            public bool Touches(Vector3 at)
            {
                Vector3 from=points[Nearest(at)],delta=at-from;
                float gap=delta.x*delta.x+delta.z*delta.z;
                return Mathf.Abs(delta.y)<1.2f && (gap<1.5f || gap<11 && !Barred(from,delta) && Climbs(from,at));
            }
            public void SetBases(Vector3 a, Vector3 b)
            {
                blue=a; amber=b;
                home=new int[Size*Size]; away=new int[Size*Size];
                Trace(Nearest(a),home);
                Trace(Nearest(b),away);
            }
            int Nearest(Vector3 at)
            {
                int x=Mathf.Clamp(Half+Mathf.RoundToInt(at.x/Cell),1,Size-2), z=Mathf.Clamp(Half+Mathf.RoundToInt(at.z/Cell),1,Size-2);
                if(middle[z*Size+x]>=0) return z*Size+x;
                float best=float.MaxValue;
                int chosen=0;
                for(int i=0;i<points.Length;i++)
                {
                    if(middle[i]<0)continue;
                    float distance=(points[i]-at).sqrMagnitude;
                    if(distance<best) {chosen=i;best=distance;}
                }
                return chosen;
            }
            readonly List<Vector3> reserved=new();
            public Vector3 SafeSpawn(Vector3 requested)
            {
                Vector3 result=requested;
                float best=float.MaxValue;
                for(int j=0;j<points.Length;j++)
                {
                    if(middle[j]<0) continue;
                    float cost=(points[j]-requested).sqrMagnitude;
                    if(cost>=best) continue;
                    bool taken=false;
                    foreach(var other in reserved) if((points[j]-other).sqrMagnitude<6.4f){taken=true;break;}
                    if(taken) continue;
                    best=cost;result=points[j];
                }
                reserved.Add(result);
                return result+Vector3.up*.13f;
            }
            public Vector3 Direction(Vector3 at,Vector3 goal,bool exact)
            {
                if((at-goal).sqrMagnitude<44f && !Barred(at,goal-at) && Climbs(at,goal)) return goal-at;
                var route=(goal-blue).sqrMagnitude<16?home:(goal-amber).sqrMagnitude<16?away:exact?Field(goal):middle;
                int cell=Nearest(at),x=cell%Size,z=cell/Size,count=0;
                // The last stretch may lead into a gap narrower than the grid. The controller slides in on its own.
                if(route[cell]<0 || exact && route[cell]<=Diagonal) return goal-at;
                // Head for the cell with the shortest remaining walk among those in a straight clear line.
                for(int row=Mathf.Max(0,z-2);row<=Mathf.Min(Size-1,z+2);row++)
                for(int column=Mathf.Max(0,x-2);column<=Mathf.Min(Size-1,x+2);column++)
                {
                    int i=row*Size+column;
                    if(route[i]<0)continue;
                    Vector3 way=points[i]-at;
                    float distance=new Vector2(way.x,way.z).magnitude;
                    if(Mathf.Abs(way.y)>1.6f || distance<.6f && route[i]>0)continue;
                    scores[count]=route[i]*(Cell/Straight)+distance;
                    choices[count++]=i;
                }
                Array.Sort(scores,choices,0,count);
                for(int i=0;i<count;i++)
                {
                    Vector3 to=points[choices[i]];
                    if(!Barred(at,to-at) && Climbs(at,to))return to-at;
                }
                return points[cell]-at;
            }
        }
    }
}
