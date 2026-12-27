using System;
using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // Only serialized data from the installed game is imported. Motion evaluation is local.
#pragma warning disable 0649
    [Serializable] internal sealed class CabinProfile
    {
        public int mech,id,texid,effectid;
        public string model;
        public float walk_offet_x,walk_offet_y,walk_recover;
        public float start_delay,start_offet,start_time,start_recover;
        public float stop_delay,stop_offet,stop_time,stop_recover;
        public float acc_delay,acc_offet,acc_time,acc_recover;
        public float roll_delay,roll_range,roll_time,roll_recover;
        public float orient_lerp_in,orient_lerp_out,orient_scope,orient_recover;
    }

    [Serializable] internal sealed class CombatLibrary
    {
        [Serializable] internal sealed class Socket
        {
            public string socket,mesh;
            public float[] matrix;
            public int vertices;

            internal Matrix4x4 Bind()
            {
                var bind=new Matrix4x4();
                for(int row=0;row<4;row++)
                    for(int col=0;col<4;col++)bind[row,col]=matrix[4*row+col];
                return bind;
            }

            public void Attach(ModelLibrary models,ModelLibrary.Rig rig)
            {
                var joint=rig.Joint(socket);
                if(!joint)throw new InvalidOperationException("Missing deployment socket "+socket);
                var part=models.Mount(joint,"Combat760/"+mesh);
                var bind=Bind();
                part.localPosition=bind.GetColumn(3);
                part.localRotation=bind.rotation;
                part.localScale=bind.lossyScale;
            }
        }
        [Serializable] internal sealed class Cue
        {
            public int weapon;
            public string take;
            public float gain,delay;
        }
        [Serializable] internal struct CurvePoint { public float time,value,inSlope,outSlope; }
        [Serializable] internal struct ColorPoint { public float time,r,g,b; }
        [Serializable] internal sealed class Tail
        {
            public string texture;
            public float lifetime,width,spacing;
            public Color tint;
            public CurvePoint[] widthKeys,alpha;
            public ColorPoint[] colors;

            public void Configure(LineRenderer line)
            {
                line.numCapVertices=0;
                line.widthMultiplier=width;
                line.widthCurve=new AnimationCurve(Array.ConvertAll(widthKeys,
                    k=>new Keyframe(k.time,k.value,k.inSlope,k.outSlope)));
                var gradient=new Gradient();
                gradient.SetKeys(Array.ConvertAll(colors,k=>new GradientColorKey(new Color(k.r,k.g,k.b),k.time)),
                                 Array.ConvertAll(alpha,k=>new GradientAlphaKey(k.value,k.time)));
                line.colorGradient=gradient;
                line.positionCount=9;
            }
        }
        public CabinProfile[] profiles;
        public Socket[] landing;
        public Cue[] guns;
        public Tail trail;
        public string glass;
        public Color glassTint;
        private static CombatLibrary data;
        private static readonly Dictionary<int,Cue> byWeapon=new();
        public static CombatLibrary Data
        {
            get
            {
                if(data!=null)return data;
                data=JsonUtility.FromJson<CombatLibrary>(Resources.Load<TextAsset>("Combat760/Profile").text);
                byWeapon.Clear();
                foreach(var cue in data.guns)byWeapon.Add(cue.weapon,cue);
                return data;
            }
        }
        public Cue GetCue(int id)=>byWeapon.TryGetValue(id,out var result)?result:null;
        public CabinProfile GetCabin(SuitSpec suit)
        {
            foreach(var profile in profiles)
                if(profile.mech==suit.id && profile.model==suit.cabin)return profile;
            throw new InvalidOperationException("Unknown cabin mapping for "+suit.id+" / "+suit.cabin);
        }
    }
#pragma warning restore 0649
}
