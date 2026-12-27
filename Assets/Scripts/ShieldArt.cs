using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MechFront
{
    // The mech pack has no file for the shield. This dish follows close frames of a recorded Titan, which show
    // its inner side: a thin outer rim, a raised curved beam, struts with bolts and the arm in the dark middle.
    internal static class ShieldArt
    {
        private const int Sides=11;
        private static Mesh mesh;
        private static Material metal;

        internal static Transform Build(FieldArt art,Transform parent)
        {
            var node=FieldArt.Node(parent,"Shield arm",Vector3.zero);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh?mesh:mesh=Shape();
            var renderer=node.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=metal?metal:metal=art.Armory.Plain(Paint());
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            Pose(node,1);
            node.gameObject.SetActive(false);
            return node;
        }
        // Rests at the left of the lens. It rises from below in the time of the original shield clip.
        internal static void Pose(Transform node,float up)
        {
            node.localPosition=Vector3.Lerp(new Vector3(-.52f,-.78f,.55f),new Vector3(-.405f,-.165f,.8f),up);
            node.localRotation=Quaternion.Slerp(Quaternion.Euler(-52,20,34),Quaternion.Euler(-4,13,0),up);
            node.localScale=Vector3.one*.292f;
        }

        // Three tones of worn steel: panels, hollows and bright edges.
        private static Texture2D Paint()
        {
            const int size=96;
            var image=new Texture2D(size,size,TextureFormat.RGB24,true){name="Shield steel",wrapMode=TextureWrapMode.Clamp};
            var state=Random.state;
            Random.InitState(4918);
            float shift=Random.value*40;
            Random.state=state;
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                int band=y*3/size;
                float tone=band==0?.09f:band==1?.27f:.38f;
                float wear=Mathf.PerlinNoise(x*.09f+shift,y*.13f)*.62f+Mathf.PerlinNoise(x*.41f,y*.37f+shift)*.38f;
                tone*=.8f+wear*.42f;
                pixels[y*size+x]=new Color(tone,tone*.95f,tone*.87f);
            }
            image.SetPixels(pixels);
            image.Apply();
            return image;
        }

        private sealed class Builder
        {
            private readonly List<Vector3> points=new();
            private readonly List<Vector2> uv=new();
            private readonly List<int> faces=new();
            internal Mesh Bake()
            {
                var made=new Mesh{name="Shield arm"};
                made.SetVertices(points);
                made.SetUVs(0,uv);
                made.SetTriangles(faces,0);
                made.RecalculateNormals();
                return made;
            }
            internal void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int band)
            {
                int first=points.Count;
                points.Add(a);points.Add(b);points.Add(c);points.Add(d);
                float x=(first*37%64)/96f,low=(band+.12f)/3,high=(band+.88f)/3;
                uv.Add(new Vector2(x,low));uv.Add(new Vector2(x+.3f,low));uv.Add(new Vector2(x+.3f,high));uv.Add(new Vector2(x,high));
                // Both windings, so the dish stays closed from every side.
                faces.AddRange(new[]{first,first+1,first+2,first,first+2,first+3});
                points.Add(a);points.Add(b);points.Add(c);points.Add(d);
                for(int i=0;i<4;i++)uv.Add(uv[first+i]);
                faces.AddRange(new[]{first+4,first+6,first+5,first+4,first+7,first+6});
            }
            // A closed bar between two profiles of the same corner count.
            internal void Loft(Vector3[] from,Vector3[] to,int[] bands,bool caps)
            {
                int n=from.Length;
                for(int i=0;i<n;i++)Quad(from[i],from[(i+1)%n],to[(i+1)%n],to[i],bands[i%bands.Length]);
                if(!caps)return;
                Quad(from[0],from[1],from[2],from[3],1);
                Quad(to[3],to[2],to[1],to[0],1);
            }
        }

        private static Vector3 Rim(float angle,float radius,float z)
        {
            float a=angle*Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a)*radius,Mathf.Cos(a)*radius,z);
        }
        private static Mesh Shape()
        {
            var b=new Builder();
            float step=360f/Sides;
            // The dish opens towards the pilot. The rim is nearest, the middle deepest.
            for(int i=0;i<Sides;i++)
            {
                float a=i*step,c=a+step,wide=i%2==0?1f:.965f,next=i%2==0?.965f:1f;
                if(i==Sides-1)next=1;
                b.Quad(Rim(a,wide,-.02f),Rim(c,next,-.02f),Rim(c,next*.93f,-.075f),Rim(a,wide*.93f,-.075f),2);
                b.Quad(Rim(a,wide*.93f,-.075f),Rim(c,next*.93f,-.075f),Rim(c,.84f,.05f),Rim(a,.84f,.05f),1);
                b.Quad(Rim(a,.84f,.05f),Rim(c,.84f,.05f),Rim(c,.5f,.17f),Rim(a,.5f,.17f),1);
                b.Quad(Rim(a,.5f,.17f),Rim(c,.5f,.17f),Rim(c,.02f,.22f),Rim(a,.02f,.22f),0);
            }
            // Raised beams on the inner side: a long one on the right, a short one on the lower left.
            void Beam(float from,float to,float inner,float outer,float height)
            {
                int parts=Mathf.Max(2,Mathf.RoundToInt((to-from)/17));
                Vector3[] Cut(float angle,float shrink)=>new[]
                {
                    Rim(angle,inner,.11f),Rim(angle,Mathf.Lerp(inner,outer,.2f),-height*shrink),
                    Rim(angle,Mathf.Lerp(inner,outer,.8f),-height*shrink),Rim(angle,outer,.05f)
                };
                for(int i=0;i<parts;i++)
                {
                    float p=Mathf.Lerp(from,to,i/(float)parts),q=Mathf.Lerp(from,to,(i+1f)/parts);
                    b.Loft(Cut(p,i==0?.55f:1),Cut(q,i==parts-1?.55f:1),new[]{1,2,1,0},i==0 || i==parts-1);
                }
            }
            // Broad plates close the space between the struts. Only the lower middle stays open.
            void Plate(float from,float to,float inner,float outer,float near,float far)
            {
                int parts=Mathf.Max(2,Mathf.RoundToInt((to-from)/14));
                for(int i=0;i<parts;i++)
                {
                    float p=Mathf.Lerp(from,to,i/(float)parts),q=Mathf.Lerp(from,to,(i+1f)/parts);
                    b.Quad(Rim(p,outer,far),Rim(q,outer,far),Rim(q,inner,near),Rim(p,inner,near),1);
                    b.Quad(Rim(p,inner,near),Rim(q,inner,near),Rim(q,inner-.02f,near+.12f),Rim(p,inner-.02f,near+.12f),0);
                }
            }
            Plate(6,112,.36f,.68f,-.03f,.02f);
            Plate(-82,-12,.26f,.92f,.02f,-.05f);
            Beam(12,98,.66f,.86f,.16f);
            Beam(112,158,.62f,.84f,.12f);
            Beam(-72,-24,.74f,.86f,.1f);
            void Strut(float angle,float width,float from,float to,float height)
            {
                Vector3 side=Rim(angle+90,width,0);
                Vector3[] Cut(float radius,float z)=>new[]
                {
                    Rim(angle,radius,z+.1f)-side,Rim(angle,radius,z)-side*.7f,
                    Rim(angle,radius,z)+side*.7f,Rim(angle,radius,z+.1f)+side
                };
                b.Loft(Cut(from,-height*.4f),Cut(to,-height),new[]{1,2,1,0},true);
            }
            Strut(-9,.1f,.14f,.88f,.13f);
            Strut(104,.08f,.16f,.86f,.1f);
            Strut(-128,.09f,.16f,.88f,.11f);
            void Drum(Vector3 from,Vector3 to,float radius,int band)
            {
                Vector3 axis=(to-from).normalized,u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.8f?Vector3.right:Vector3.up).normalized,v=Vector3.Cross(axis,u);
                const int count=10;
                for(int i=0;i<count;i++)
                {
                    float p=i*Mathf.PI*2/count,q=(i+1)*Mathf.PI*2/count;
                    Vector3 a=(u*Mathf.Cos(p)+v*Mathf.Sin(p))*radius,c=(u*Mathf.Cos(q)+v*Mathf.Sin(q))*radius;
                    b.Quad(from+a,from+c,to+c,to+a,band);
                    b.Quad(to,to+a,to+c,to,Mathf.Min(2,band+1));
                }
            }
            Drum(Rim(-9,.72f,-.1f),Rim(-9,.72f,-.19f),.065f,1);
            Drum(Rim(104,.72f,-.08f),Rim(104,.72f,-.15f),.05f,1);
            // The forearm behind the dish, its piston and the grip.
            Drum(new Vector3(-.55f,-.62f,-.22f),new Vector3(.08f,-.05f,-.02f),.15f,0);
            Drum(new Vector3(-.42f,-.16f,-.16f),new Vector3(.24f,.04f,-.05f),.045f,2);
            Drum(new Vector3(-.1f,-.52f,-.2f),new Vector3(.4f,-.24f,-.06f),.085f,1);
            Drum(new Vector3(0,0,.1f),new Vector3(0,0,-.1f),.17f,1);
            return b.Bake();
        }
    }
}
