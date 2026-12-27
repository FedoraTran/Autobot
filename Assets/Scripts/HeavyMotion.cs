using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MechFront
{
    // Local bone tracks from the three combat and six hangar bundles.
    internal sealed class MechMotion
    {
        private sealed class Track
        {
            internal readonly string joint;
            private readonly float[] times;
            private readonly Vector3[] points;
            private readonly Quaternion[] rotations;
            public float End=>times[^1];
            public Track(BinaryReader b,bool rotate)
            {
                joint=b.ReadString();
                int n=b.ReadInt32();
                times=new float[n];
                if(rotate)rotations=new Quaternion[n];else points=new Vector3[n];
                for(int i=0;i<n;i++)
                {
                    times[i]=b.ReadSingle();
                    Vector3 v=ModelLibrary.Point(b);
                    if(rotate)rotations[i]=new Quaternion(v.x,v.y,v.z,b.ReadSingle());
                    else points[i]=v;
                }
            }
            // Both thighs are children of Spine in the supplied rigs. A waist-up
            // action therefore starts at Spine1, leaving Spine in the gait layer.
            public bool UpperBody => joint!="Bip01" && joint!="Bip01 Pelvis" && joint!="Bip01 Spine" &&
                !joint.EndsWith(" Thigh",StringComparison.Ordinal) && !joint.EndsWith(" Calf",StringComparison.Ordinal) &&
                !joint.EndsWith(" HorseLink",StringComparison.Ordinal) && !joint.EndsWith(" Foot",StringComparison.Ordinal) &&
                !joint.EndsWith(" Toe0",StringComparison.Ordinal);

            public void Sample(ModelLibrary.Rig rig,float time,float weight=1)
            {
                var t=rig.Joint(joint);
                if(!t)return;
                int i=Array.BinarySearch(times,time);
                if(i<0)i=Mathf.Clamp(~i-1,0,times.Length-1);
                int j=Mathf.Min(times.Length-1,i+1);
                float w=Mathf.InverseLerp(times[i],times[j],time);
                if(rotations!=null)
                {
                    var pose=Quaternion.Slerp(rotations[i],rotations[j],w);
                    t.localRotation=weight>=1?pose:Quaternion.Slerp(t.localRotation,pose,weight);
                }
                else
                {
                    var pose=Vector3.Lerp(points[i],points[j],w);
                    t.localPosition=weight>=1?pose:Vector3.Lerp(t.localPosition,pose,weight);
                }
            }
        }
        private sealed class Motion
        {
            public readonly List<Track> tracks=new();
            public readonly List<Track> upper=new();
            public readonly string name;
            public float duration;
            public Motion(BinaryReader b,string key)
            {
                name=key;
                for(int k=0;k<2;k++)
                {
                    int n=b.ReadInt32();
                    for(int i=0;i<n;i++)
                    {
                        var q=new Track(b,k==0);
                        tracks.Add(q);
                        if(q.UpperBody)upper.Add(q);
                        duration=Mathf.Max(duration,q.End);
                    }
                }
            }
            public void Sample(ModelLibrary.Rig rig,float time,float weight=1,bool torsoOnly=false)
            {
                if(weight<=0)return;
                foreach(var track in torsoOnly?upper:tracks)track.Sample(rig,time,weight);
            }
        }
        private static readonly Dictionary<int,Dictionary<string,Motion>> banks=new();
        private static Dictionary<string,Motion> Load(int tier)
        {
            if(banks.TryGetValue(tier,out var existing))return existing;
            using var b=ModelLibrary.Read("Archive49/Motion"+tier);
            int n=b.ReadInt32();
            var motions=new Dictionary<string,Motion>();
            for(int i=0;i<n;i++)
            {
                string key=b.ReadString();
                motions.Add(key,new Motion(b,key));
            }
            return banks[tier]=motions;
        }

        internal sealed class Lobby
        {
            private readonly ModelLibrary.Rig rig;
            private readonly Motion idle,stay;
            // The table MechAnim: the gesture comes after five to twelve seconds of rest, again and again.
            private float rested,gesture=float.NegativeInfinity,next;
            private static float Pause()=>UnityEngine.Random.Range(5,13);
            private readonly Camera preview;
            private readonly float restAngle;
            public Lobby(int tier,ModelLibrary.Rig rig,Camera camera)
            {
                this.rig=rig;
                if(tier==3 && camera)
                {
                    preview=camera;
                    restAngle=camera.fieldOfView;
                }
                var clips=Load(tier);
                idle=clips["UI_Idle"];
                stay=clips["UI_Stay"];
                rested=Time.time;
                next=rested+Pause();
            }
            public void Sample(float time)
            {
                if(time>=next)
                {
                    gesture=time;
                    rested=time+stay.duration;
                    next=rested+Pause();
                }
                bool alternate=time<rested && gesture>float.NegativeInfinity;
                // The heavy gesture raises both arms above the cockpit. Widen
                // the lens before the gesture and settle back as the hands lower.
                if(preview)
                {
                    float ramp=next-time<1?(1-next+time)/1.3f:
                        Mathf.Min((time-gesture+1)/1.3f,(rested+.65f-time)/1.05f);
                    preview.fieldOfView=restAngle*Mathf.Lerp(1f,1.44f,Mathf.SmoothStep(0,1,ramp));
                }
                float t=alternate?time-gesture:Mathf.Repeat(time-rested,idle.duration);
                foreach(var track in (alternate?stay:idle).tracks)track.Sample(rig,t);
            }
        }

        private readonly Dictionary<string,Motion> clips;
        private readonly string suffix;
        private readonly ModelLibrary.Rig rig;
        private static readonly string[] directions={"Front","Front_Right","Right","Back_Right","Back","Back_Left","Left","Front_Left"};
        private Motion action;
        private float started,bladePhase,launchLeft,launchLength;
        private bool airborne;
        internal void Stance(bool hovering,float phase,float remaining,float length)
        {
            airborne=hovering && clips.ContainsKey("Idle_FK");
            bladePhase=phase;
            launchLeft=remaining;
            launchLength=length;
        }
        public MechMotion(ModelLibrary.Rig rig,int tier,bool support)
        {
            this.rig=rig;
            clips=Load(tier);
            suffix=support?"_HSL":"_L";
        }
        public void Action(string key)
        {
            if(!clips.TryGetValue(key+(airborne?"_FK":suffix),out action))clips.TryGetValue(key+"_L",out action);
            started=Time.time;
        }
        private Motion fall;
        internal void BeginFall(bool front)
        {
            action=null;
            fall=clips[front?"Die_Front_L":"Die_Back_L"];
        }
        internal bool SampleFall(float age)
        {
            if(fall==null)return false;
            float time=Mathf.Min(age,fall.duration);
            foreach(var track in fall.tracks)track.Sample(rig,time);
            return age<fall.duration;
        }
        internal void Reset()
        {
            action=fall=null;
            Stance(false,0,0,0);
        }
        public void Play(Vector3 velocity,bool boosting,float pitch,bool guard)
        {
            int sector=(Mathf.RoundToInt(Mathf.Atan2(velocity.x,velocity.z)*Mathf.Rad2Deg/45)+8)%8;
            string key=velocity.sqrMagnitude<.16f?"Idle":(boosting?"Run_":"Walk_")+directions[sector];
            if(!clips.TryGetValue(key+(airborne?"_FK":suffix),out var gait))
                gait=airborne?clips["Idle_FK"]:clips[key+"_L"];
            gait.Sample(rig,Mathf.Repeat(Time.time,Mathf.Max(.001f,gait.duration)));
            if(launchLeft>0 && clips.ContainsKey("EXFire_L"))
            {
                float elapsed=launchLength-launchLeft,edge=Mathf.Min(.32f,launchLength*.25f);
                string pose=elapsed<edge?"EXFire_TakeOut_L":launchLeft<edge?"EXFire_TakeIn_L":"EXFire_L";
                var stage=clips[pose];
                float age=elapsed<edge?elapsed/edge*stage.duration:launchLeft<edge?
                    (1-launchLeft/edge)*stage.duration:Mathf.Repeat(elapsed-edge,stage.duration);
                stage.Sample(rig,age,1,true);
                action=null;
            }
            else if(action!=null)
            {
                float age=Time.time-started;
                if(action.name.StartsWith("MeleeAttack",StringComparison.Ordinal) && bladePhase>0)
                    age=bladePhase*action.duration;
                if(age>=action.duration)action=null;
                else
                {
                    bool upper=!action.name.StartsWith("Damage_Leg",StringComparison.Ordinal);
                    float blend=Mathf.Clamp01((action.duration-age)/.065f);
                    action.Sample(rig,age,blend,upper);
                }
            }
            var spine=rig.Joint("Bip01 Spine1");
            spine.rotation=Quaternion.AngleAxis(pitch*.38f,rig.Root.right)*spine.rotation;
            // Pitch the complete arm with the hand so the grip stays closed during aim.
            var shoulder=rig.Joint("Bip01 R UpperArm");
            if(shoulder && pitch!=0)
                shoulder.rotation=Quaternion.AngleAxis(pitch*.62f,rig.Root.right)*shoulder.rotation;
            if(guard)
            {
                var arm=rig.Joint("Bip01 L UpperArm");
                arm.rotation=Quaternion.AngleAxis(-57,rig.Root.right)*arm.rotation;
            }
        }
    }
}
