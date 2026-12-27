using System;
using System.IO;
using UnityEngine;

namespace MechFront
{
    // Light probes baked into the original scenes. Mechs and guns brighten and darken with their place.
    internal sealed class StageLight
    {
        private const int Terms=27;
        private readonly Vector3[] points;
        private readonly float[] light;
        // Four corners and four neighbours per cell. A cell on the hull has no fourth corner.
        private readonly int[] cells;
        private readonly float[] blend=new float[Terms];
        // Flat ambient colour of the scene. The cockpit ignores the probes and uses this instead.
        internal readonly Color Ambient;

        internal static StageLight Load(string directory)
        {
            var file=Resources.Load<TextAsset>(directory+"Probes");
            return file?new StageLight(file.bytes):null;
        }
        private StageLight(byte[] raw)
        {
            using var b=new BinaryReader(new MemoryStream(raw,false));
            Ambient=new Color(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            int count=b.ReadInt32();
            points=new Vector3[count];
            light=new float[count*Terms];
            for(int i=0;i<count;i++)
            {
                points[i]=ModelLibrary.Point(b);
                for(int k=0;k<Terms;k++)light[i*Terms+k]=b.ReadSingle();
            }
            cells=new int[b.ReadInt32()*8];
            Buffer.BlockCopy(b.ReadBytes(cells.Length*4),0,cells,0,cells.Length*4);
        }

        // Walks from the last cell to the one around the point and blends its corners, like the engine does.
        internal void Sample(Vector3 at,ref int cell,Vector4[] probe)
        {
            if(cells.Length==0)
            {
                Array.Copy(light,blend,Terms);
                Pack(blend,probe);
                return;
            }
            if(cell<0 || cell*8>=cells.Length)cell=0;
            Vector4 share=default;
            for(int step=0;step<400;step++)
            {
                share=Weights(cell,at,out int leave);
                if(leave<0)break;
                int next=cells[cell*8+4+leave];
                if(next<0)break;
                cell=next;
            }
            float sum=0;
            for(int i=0;i<4;i++){share[i]=Mathf.Max(0,share[i]);sum+=share[i];}
            Array.Clear(blend,0,Terms);
            for(int i=0;i<4;i++)
            {
                int corner=cells[cell*8+i];
                if(corner<0 || share[i]<=0)continue;
                float w=share[i]/sum;
                for(int k=0;k<Terms;k++)blend[k]+=light[corner*Terms+k]*w;
            }
            Pack(blend,probe);
        }
        private Vector4 Weights(int cell,Vector3 at,out int leave)
        {
            int k=cell*8;
            Vector3 a=points[cells[k]],b=points[cells[k+1]],c=points[cells[k+2]];
            leave=-1;
            Vector4 w;
            if(cells[k+3]<0)
            {
                // Past the hull the nearest face lights the point. The way back leads through that face.
                Vector3 normal=Vector3.Cross(b-a,c-a);
                float area=normal.sqrMagnitude;
                int inner=cells[k+7]*8;
                float side=0;
                for(int i=0;i<4 && inner>=0;i++)
                {
                    int corner=cells[inner+i];
                    if(corner==cells[k] || corner==cells[k+1] || corner==cells[k+2])continue;
                    side=Vector3.Dot(points[corner]-a,normal);
                }
                if(side*Vector3.Dot(at-a,normal)>0){leave=3;return new Vector4(1,1,1,0);}
                w=new Vector4(Vector3.Dot(Vector3.Cross(c-b,at-b),normal)/area,Vector3.Dot(Vector3.Cross(a-c,at-c),normal)/area,0,0);
                w.z=1-w.x-w.y;
                return w;
            }
            Vector3 d=points[cells[k+3]];
            Vector3 ea=a-d,eb=b-d,ec=c-d,p=at-d;
            float volume=Vector3.Dot(ea,Vector3.Cross(eb,ec));
            if(Mathf.Abs(volume)<1e-9f)return new Vector4(1,1,1,1);
            w=new Vector4(Vector3.Dot(p,Vector3.Cross(eb,ec)),Vector3.Dot(ea,Vector3.Cross(p,ec)),Vector3.Dot(ea,Vector3.Cross(eb,p)),0)/volume;
            w.w=1-w.x-w.y-w.z;
            float least=-.0005f;
            for(int i=0;i<4;i++)if(w[i]<least){least=w[i];leave=i;}
            return w;
        }

        // Shader order of the spherical harmonics: three linear rows, three quadratic rows and the last term.
        private static void Pack(float[] c,Vector4[] probe)
        {
            for(int i=0;i<3;i++)
            {
                int k=i*9;
                probe[i]=new Vector4(c[k+3],c[k+1],c[k+2],c[k]-c[k+6]);
                probe[i+3]=new Vector4(c[k+4],c[k+5],c[k+6]*3,c[k+7]);
            }
            probe[6]=new Vector4(c[8],c[17],c[26],1);
        }
        internal static Vector4[] Flat(Color ambient)
        {
            var probe=new Vector4[7];
            for(int i=0;i<3;i++)probe[i]=new Vector4(0,0,0,Mathf.GammaToLinearSpace(ambient[i]));
            return probe;
        }
        // A directional light folded into the probe, normalised like the engine: a facing surface receives its colour.
        private static void Add(float[] c,Vector3 travel,Color color,float intensity)
        {
            Vector3 l=-travel.normalized;
            const float unit=16f/17,quad=5f/32;
            for(int i=0;i<3;i++)
            {
                float tone=Mathf.Pow(color[i]*intensity,2.2f)*unit;
                int k=i*9;
                c[k]+=tone*.25f;
                c[k+1]+=tone*.5f*l.y;
                c[k+2]+=tone*.5f*l.z;
                c[k+3]+=tone*.5f*l.x;
                c[k+4]+=tone*quad*6*l.x*l.y;
                c[k+5]+=tone*quad*6*l.y*l.z;
                c[k+6]+=tone*quad*(3*l.z*l.z-1)*.5f;
                c[k+7]+=tone*quad*6*l.x*l.z;
                c[k+8]+=tone*quad*1.5f*(l.x*l.x-l.y*l.y);
            }
        }
        // MechHomeWindow/Gallery: ambient .2 and the two white front lights. The blue light from behind is the
        // main light of the window, which the body material ignores.
        private static Vector4[] lobby;
        internal static Vector4[] Lobby
        {
            get
            {
                if(lobby!=null)return lobby;
                var c=new float[Terms];
                for(int i=0;i<3;i++)c[i*9]=Mathf.GammaToLinearSpace(.2f);
                Add(c,new Vector3(.719f,0,.695f),Color.white,.906f);
                Add(c,new Vector3(-.225f,0,.974f),Color.white,.906f);
                Pack(c,lobby=new Vector4[7]);
                return lobby;
            }
        }
    }
}
