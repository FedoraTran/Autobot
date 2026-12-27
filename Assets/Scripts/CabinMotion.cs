using UnityEngine;

namespace MechFront
{
    // How the cockpit and the weapons lag behind the pilot, step by step as the 4.9.18 client moves them. Every figure
    // is a column of the MechCabin table. The sight, the world camera and the HUD stay still.
    internal sealed class CabinMotion
    {
        // Out to a goal, a pause, and back. A new push starts from wherever the last one is.
        private struct Push
        {
            private float goal,from,span,age,hold,back;
            private int step;
            internal float Value;
            internal bool Busy=>step>0;
            internal void Start(float to,float time,float pause,float recover)
            {
                if(to==0)return;
                goal=to;
                from=Value;
                span=time*Mathf.Abs((to-Value)/to);
                hold=pause;
                back=recover;
                age=0;
                step=1;
            }
            // The share of the way back, or 0 before it begins.
            internal float Return=>step==3?Mathf.Clamp01(age/Mathf.Max(.0001f,span)):0;
            internal bool Advance(float dt)
            {
                if(step==0)return false;
                age+=dt;
                if(step==1)
                {
                    Value=Mathf.Lerp(from,goal,age/Mathf.Max(.0001f,span));
                    if(age>=span){Value=goal;step=2;age=0;}
                }
                else if(step==2)
                {
                    if(age>=hold){step=3;age=0;from=Value;span=back*Mathf.Abs(Value/goal);}
                }
                else
                {
                    Value=Mathf.Lerp(from,0,age/Mathf.Max(.0001f,span));
                    if(age>=span){Value=0;step=0;return true;}
                }
                return false;
            }
        }
        private CabinProfile profile;
        private PilotView view;
        private Push slide,roll;
        private Vector2 sway,loose,total,lean,hang;
        private float previousYaw,previousPitch,swayAge;
        private bool swaying,boosting;
        private int side,ahead;

        public void Bind(SuitSpec suit,PilotView pilot,float yaw,float pitch)
        {
            profile=CombatLibrary.Data.GetCabin(suit);
            view=pilot;
            previousYaw=yaw;
            previousPitch=pitch;
            slide=roll=default;
            sway=loose=total=lean=hang=Vector2.zero;
            swayAge=0;
            swaying=boosting=false;
            side=ahead=0;
            Place(null);
        }

        private void StartSway()
        {
            swaying=true;
            swayAge=0;
        }

        public void Update(Mech pilot,float yaw,float pitch,Kick kick,float dt)
        {
            if(dt<=0 || view==null)return;
            var p=profile;
            Vector3 local=pilot.transform.InverseTransformDirection(pilot.Velocity);
            int x=!pilot.Moving || Mathf.Abs(local.x)<.2f*pilot.Pace*pilot.Unit?0:local.x>0?1:-1;
            int y=!pilot.Moving || Mathf.Abs(local.z)<.2f*pilot.Pace*pilot.Unit?0:local.z>0?1:-1;
            if(pilot.Boosting && !boosting)
            {
                Slide(y<0?-p.acc_offet:p.acc_offet,p.acc_time,p.acc_recover);
                if(x!=0)roll.Start(-1.5f*p.roll_range*x,p.roll_time/1.5f,p.roll_delay*1.5f,p.roll_recover/1.5f);
            }
            else if(!pilot.Boosting && (x!=0 || y!=0) && side==0)
            {
                if(ahead==0)
                {
                    if(y!=0)Slide(y>0?-p.start_offet:p.start_offet,p.start_time,p.start_recover);
                    else StartSway();
                }
                if(x!=0)roll.Start(-p.roll_range*x,p.roll_time,p.roll_delay,p.roll_recover);
            }
            boosting=pilot.Boosting;
            side=x;
            ahead=y;

            if(slide.Advance(dt) && pilot.Moving && p.walk_recover>0)StartSway();
            roll.Advance(dt);

            swayAge+=dt;
            float share=pilot.Floating?0:pilot.Pace/Mathf.Max(.1f,pilot.Profile.Speed),turn=Mathf.PI*swayAge/Mathf.Max(.01f,p.walk_recover);
            var swing=new Vector2(Mathf.Sin(turn*.5f)*share*p.walk_offet_x,Mathf.Sin(turn)*share*p.walk_offet_y);
            if(slide.Busy)
            {
                if(slide.Return>0)sway=Vector2.Lerp(loose,Vector2.zero,slide.Return);
            }
            else if(swaying)loose=sway=Vector2.Lerp(sway,swing,dt);
            hang=Vector2.Lerp(hang,swing,dt);

            // The cockpit follows four tenths of every turn of the view and drifts back afterwards.
            float dx=Mathf.DeltaAngle(previousYaw,yaw),dy=Mathf.DeltaAngle(pitch,previousPitch),limit=1.1f*p.orient_scope;
            previousYaw=yaw;
            previousPitch=pitch;
            bool turning=Mathf.Abs(dx)>=.0001f || Mathf.Abs(dy)>=.0001f;
            total.x=Mathf.Clamp(total.x+dy*.4f,-limit,limit);
            total.y=Mathf.Clamp(total.y-dx*.4f,-limit,limit);
            lean=Vector2.Lerp(lean,total,dt*(turning?p.orient_lerp_in:p.orient_lerp_out));
            total.x=Mathf.MoveTowards(total.x,0,dt*p.orient_recover);
            total.y=Mathf.MoveTowards(total.y,0,dt*p.orient_recover);
            aim=Vector2.Lerp(aim,lean,2*dt*p.orient_recover);
            Place(kick);
        }
        private Vector2 aim;

        private void Slide(float to,float time,float recover)
        {
            swaying=false;
            loose=sway;
            slide.Start(to,time,0,recover);
        }

        private void Place(Kick kick)
        {
            view.Frame.SetLocalPositionAndRotation(new Vector3(sway.x,sway.y,slide.Value),Quaternion.Euler(0,0,roll.Value));
            view.Hull.localRotation=Quaternion.Euler(lean.x,lean.y,0);
            var mount=kick?.Mount ?? Vector3.zero;
            view.Rack.SetLocalPositionAndRotation(new Vector3(hang.x,hang.y,-(kick?.Slide ?? 0)),Quaternion.Euler(aim.x+mount.x,aim.y+mount.y,0));
        }
    }
}
