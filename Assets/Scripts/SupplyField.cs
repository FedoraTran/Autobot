using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // Health, armour and energy boxes. The scenes supply the positions, and the PropMap rows supply
    // the mix, the respawn interval and the two extra boxes of Powerstation.
    internal sealed class SupplyField
    {
        private sealed class Spot
        {
            public Vector3 At;
            public float Interval,Wait,Life;
            public bool Reachable;
            public int[] Kinds,Rates;
            public MechRules.Box Box;
            public Transform Node;
            public readonly Transform[] Shapes=new Transform[3];
        }
        internal static readonly Color[] Tints={new(.22f,1f,.36f),new(.26f,.62f,1f),new(1f,.74f,.13f)};
        private readonly List<Spot> spots=new();
        private readonly FieldArt art;
        private readonly Transform root;
        private readonly Material[] glow=new Material[3],beam=new Material[3];
        private readonly float unit;
        internal int Count=>spots.Count;

        public SupplyField(FieldArt art,Arena arena,int rule)
        {
            var supply=MechRules.Supplies(rule);
            if(supply==null || arena.Field==null)return;
            this.art=art;
            unit=arena.Field.unit;
            root=FieldArt.Node(arena.Root,"Field supplies",Vector3.zero);
            for(int i=0;i<3;i++)
            {
                glow[i]=art.Signal(Tints[i]);
                beam[i]=art.Emission(null);
                beam[i].color=Tints[i];
            }
            void Add(Vector3 at,float interval,int[] kinds,int[] rates)
            {
                var spot=new Spot{At=Arena.Below(at+Vector3.up),Interval=interval,Kinds=kinds,Rates=rates};
                spot.Reachable=arena.Walkable(spot.At);
                spot.Node=FieldArt.Node(root,"Supply "+spots.Count,spot.At);
                spots.Add(spot);
                Roll(spot);
            }
            foreach(var at in arena.Field.supplies)Add(at,supply.interval,supply.kinds,supply.rates);
            foreach(var extra in supply.specials)Add(extra.at,extra.interval,extra.kinds,extra.rates);
        }

        private void Roll(Spot spot)
        {
            int total=0,choice=0;
            foreach(int rate in spot.Rates)total+=rate;
            int pick=Random.Range(0,total);
            while(choice<spot.Kinds.Length-1 && (pick-=spot.Rates[choice])>=0)choice++;
            spot.Box=MechRules.Crate(spot.Kinds[choice]);
            spot.Life=spot.Box.life;
            Show(spot);
        }

        private void Show(Spot spot)
        {
            int type=spot.Box?.type??-1;
            if(type>=0 && !spot.Shapes[type])spot.Shapes[type]=Build(spot.Node,type);
            for(int i=0;i<3;i++)if(spot.Shapes[i])spot.Shapes[i].gameObject.SetActive(i==type);
            // The 50 percent boxes are visibly larger than the 35 percent boxes.
            if(type>=0)spot.Shapes[type].localScale=Vector3.one*(unit*(type<2 && spot.Box.value>=50?1.22f:1));
        }

        // The box bundles are streamed during a mobile match and are absent from the archive. These shapes
        // follow match footage: a strapped steel cube for health, a lit canister for armour and a dark
        // crystal for energy, each under a narrow column of light.
        private Transform Build(Transform parent,int type)
        {
            var node=FieldArt.Node(parent,((SupplyType)type)+" box",Vector3.zero);
            var ray=new GameObject("Light").transform;
            ray.SetParent(node,false);
            ray.localPosition=Vector3.up*(type==0?1.9f:type==1?1.2f:.2f);
            ray.gameObject.AddComponent<MeshFilter>().sharedMesh=art.Models.Plate("Supply beam",Beam);
            ray.gameObject.AddComponent<MeshRenderer>().sharedMaterial=beam[type];
            void Block(string name,float x,float y,float z,float wide,float high,float deep,Material skin)=>
                FieldArt.Shape(node,name,new Vector3(x,y,z),new Vector3(wide,high,deep),skin);
            // Square edges, so the straps sit flush on the corners.
            void Solid(string name,float x,float y,float z,float wide,float high,float deep,Material skin)=>
                FieldArt.Shape(node,name,new Vector3(x,y,z),new Vector3(wide,high,deep),skin)
                    .GetComponent<MeshFilter>().sharedMesh=art.Models.Plate("Supply cube",Cube);
            if(type==0)
            {
                const float half=.9f,middle=1.02f,rim=half+.02f;
                Solid("Panels",0,middle,0,half*2,half*2,half*2,art.Dark);
                Solid("Seam",0,middle,0,half*2+.06f,.1f,half*2+.06f,glow[type]);
                Solid("Hatch",0,middle+half,0,.6f,.08f,.6f,glow[type]);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        // Two corner posts per edge leave the seam open. The bars frame the top and the bottom.
                        foreach(float y in new[]{middle+.5f,middle-.5f})
                            Solid("Corner",sign*(half-.07f),y,side*(half-.07f),.24f,.84f,.24f,art.LightSteel);
                        Solid("Bar",0,middle+side*(half-.06f),sign*(half-.02f),half*2+.1f,.17f,.14f,art.LightSteel);
                        Solid("Bar",sign*(half-.02f),middle+side*(half-.06f),0,.14f,.17f,half*2+.1f,art.LightSteel);
                        Solid("Rail",0,middle+side*.12f,sign*rim,1.4f,.07f,.09f,art.LightSteel);
                        Solid("Rail",sign*rim,middle+side*.12f,0,.09f,.07f,1.4f,art.LightSteel);
                    }
                    Solid("Strap",sign*.4f,middle+half,0,.12f,.12f,half*2,art.LightSteel);
                    Solid("Strap",0,middle+half,sign*.4f,half*2,.12f,.12f,art.LightSteel);
                    Solid("Cross",0,middle,sign*rim,.12f,.74f,.09f,glow[type]);
                    Solid("Cross",sign*rim,middle,0,.09f,.74f,.12f,glow[type]);
                }
                return node;
            }
            if(type==1)
            {
                Block("Canister",0,.72f,0,2.05f,.98f,1.12f,art.Dark);
                Block("Cells",0,.72f,0,1.34f,.66f,1.2f,glow[type]);
                Block("Lid",0,1.2f,0,1.2f,.1f,.46f,glow[type]);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Block("Cap",sign*.98f,.72f,0,.3f,1.14f,1.28f,art.LightSteel);
                    Block("Rib",sign*.4f,.72f,0,.1f,1.06f,1.24f,art.LightSteel);
                    Block("Foot",sign*.78f,.13f,0,.34f,.2f,1.2f,art.Dark);
                }
                return node;
            }
            var gem=FieldArt.Node(node,"Cell",Vector3.up*1.55f);
            void Half(float sign)
            {
                var half=new GameObject("Facet").transform;
                half.SetParent(gem,false);
                half.localScale=new Vector3(1.15f,1.5f*sign,1.15f);
                half.gameObject.AddComponent<MeshFilter>().sharedMesh=art.Models.Plate("Supply crystal",Pyramid);
                half.gameObject.AddComponent<MeshRenderer>().sharedMaterial=art.Dark;
            }
            Half(1);Half(-1);
            for(int i=0;i<4;i++)
            {
                var bolt=FieldArt.Shape(gem,"Bolt",Quaternion.Euler(0,90*i,0)*new Vector3(0,0,.42f),new Vector3(.2f,1.05f,.05f),glow[type]);
                bolt.localRotation=Quaternion.Euler(0,90*i,16);
            }
            return node;
        }
        private static Mesh Cube()
        {
            var points=new List<Vector3>();
            var faces=new List<int>();
            foreach(var n in new[]{Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back})
            {
                Vector3 u=n.y==0?Vector3.up:Vector3.forward,v=Vector3.Cross(n,u);
                int k=points.Count;
                points.AddRange(new[]{(n-u-v)*.5f,(n-u+v)*.5f,(n+u+v)*.5f,(n+u-v)*.5f});
                faces.AddRange(new[]{k,k+2,k+1,k,k+3,k+2});
            }
            var mesh=new Mesh{name="Supply cube"};
            mesh.SetVertices(points);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
        // Crossed sheets that fade out toward their sides and top.
        private static Mesh Beam()
        {
            const int sheets=4,rows=6;
            const float tall=3.4f;
            var points=new List<Vector3>();
            var colors=new List<Color>();
            var faces=new List<int>();
            for(int sheet=0;sheet<sheets;sheet++)
            {
                var side=Quaternion.Euler(0,180f*sheet/sheets,0)*Vector3.right;
                int first=points.Count;
                for(int row=0;row<=rows;row++)
                for(int column=-1;column<=1;column++)
                {
                    float t=(float)row/rows;
                    points.Add(side*(column*Mathf.Lerp(.42f,.24f,t))+Vector3.up*(t*tall));
                    colors.Add(new Color(1,1,1,column==0?.62f*(1-t)*(1-t):0));
                    if(row==0 || column==1)continue;
                    int k=first+row*3+column+1;
                    faces.AddRange(new[]{k,k+1,k-2,k,k-2,k-3});
                }
            }
            var mesh=new Mesh{name="Supply beam"};
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateBounds();
            return mesh;
        }
        private static Mesh Pyramid()
        {
            var tip=Vector3.up*.5f;
            var rim=new[]{new Vector3(.5f,0,0),new Vector3(0,0,-.5f),new Vector3(-.5f,0,0),new Vector3(0,0,.5f)};
            var points=new List<Vector3>();
            var faces=new List<int>();
            for(int i=0;i<4;i++)
            {
                // Both windings keep the mirrored lower half visible.
                foreach(var p in new[]{tip,rim[i],rim[(i+1)%4],tip,rim[(i+1)%4],rim[i]}){faces.Add(points.Count);points.Add(p);}
            }
            var mesh=new Mesh{name="Supply crystal"};
            mesh.SetVertices(points);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            return mesh;
        }

        public void Advance(List<Mech> units,float dt,FieldGame game)
        {
            foreach(var spot in spots)
            {
                if(spot.Box==null)
                {
                    if((spot.Wait-=dt)<=0)Roll(spot);
                    continue;
                }
                if((spot.Life-=dt)<=0){Roll(spot);continue;}
                var shape=spot.Shapes[spot.Box.type];
                if(spot.Box.type==2)shape.GetChild(1).localRotation=Quaternion.Euler(0,game.PlayTime*70,0);
                float reach=(spot.Box.reach+.8f)*unit;
                foreach(var mech in units)
                {
                    var type=(SupplyType)spot.Box.type;
                    if(!mech.Needs(type))continue;
                    Vector3 delta=mech.transform.position-spot.At;
                    if(Mathf.Abs(delta.y)>1.6f || delta.x*delta.x+delta.z*delta.z>reach*reach)continue;
                    mech.Restore(type,spot.Box.value);
                    game.Supplied(mech,type);
                    spot.Box=null;
                    spot.Wait=spot.Interval;
                    Show(spot);
                    break;
                }
            }
        }

        // Bots detour for a box only when the matching gauge is low.
        internal Vector3? Nearest(Mech mech)
        {
            bool hurt=mech.Hp<mech.Profile.Hp*.45f,bare=mech.Armor<mech.Profile.Armor*.15f;
            if(!hurt && !bare)return null;
            Vector3? found=null;
            float best=75*unit;
            best*=best;
            foreach(var spot in spots)
            {
                if(spot.Box==null || !spot.Reachable || !(spot.Box.type==0 && hurt || spot.Box.type==1 && bare))continue;
                float distance=(spot.At-mech.transform.position).sqrMagnitude;
                if(distance>=best)continue;
                best=distance;
                found=spot.At;
            }
            return found;
        }
        internal IEnumerable<(Vector3 at,SupplyType type)> Available()
        {
            foreach(var spot in spots)if(spot.Box!=null)yield return (spot.At,(SupplyType)spot.Box.type);
        }
    }
}
