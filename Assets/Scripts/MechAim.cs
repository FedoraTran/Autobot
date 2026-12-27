using UnityEngine;

namespace MechFront
{
    // Crosshair, heat and recoil, step by step as the 4.9.18 client works them out for its own player.
    public sealed partial class Mech
    {
        // The crosshair rests two pixels wider than the cone of the rounds.
        private const float Rim=2;
        // The heat bar of the crosshair stays hidden below this share.
        internal const float Warm=.18f;
        private bool shaken,fired;
        // Opening of the crosshair in pixels of a screen of 768 lines.
        internal float Sight {get;private set;}
        internal float Cone=>Mathf.Max(0,Sight-Rim);

        private float Narrow=>Rim+(Moving?Profile.Spec.minDistributionRun:Profile.Spec.minDistributionStand);
        private float Wide=>Rim+(Moving?Profile.Spec.maxDistributionRun:Profile.Spec.maxDistributionStand);
        // A jet throws the crosshair wide open.
        private void Unsettle()=>shaken=true;
        private void ResetSight()
        {
            shaken=fired=false;
            Sight=Rim+Profile.Spec.minDistributionStand;
        }
        private void AdvanceSight(float dt)
        {
            float narrow=Narrow,wide=Wide;
            if(shaken)Sight=wide;
            else if(fired)Sight=Mathf.Min(wide,Sight+(Moving?Profile.Spec.distributionPlusPerBulletRun:Profile.Spec.distributionPlusPerBulletStand));
            shaken=fired=false;
            // Jets, hovering and the shield keep it open.
            Sight=Boosting || Floating || Guarding?wide:Mathf.Clamp(Sight,narrow,wide);
            Open=Sight;
            if(Sight>narrow)Sight=Mathf.Max(narrow,Sight-Profile.Spec.distributionRecovery*dt);
        }
        // What the crosshair shows in this frame.
        internal float Open {get;private set;}

        // A running skill stops the gun from heating up. Hovering only slows it down.
        private float HeatShare=>Floating?abilityMotion?.hotRatio??1:skillOn?0:1;
        private void Warmed()
        {
            fired=true;
            // Some guns have no heat at all.
            if(Profile.Spec.hot<=0)return;
            Heat=Mathf.Min(1,Heat+Mathf.Floor(Profile.Spec.hotPerAtk*HeatShare)/Profile.Spec.hot);
            if(Heat>=1)Overheated=true;
            coolingDelay=Profile.Spec.hotRecoverWait;
        }
        private void AdvanceHeat(float dt)
        {
            coolingDelay-=dt;
            if(Profile.Spec.hot<=0)return;
            if(coolingDelay<=0)Heat=Mathf.Max(0,Heat-Profile.Spec.hotRecover/Profile.Spec.hot/Mathf.Max(1,Profile.Spec.Arms.gap)*dt);
            if(Overheated && Heat<Profile.Spec.Arms.cool)Overheated=false;
        }
        internal float CoolShare=>Overheated?Mathf.Max(Warm,Profile.Spec.Arms.cool):Warm;
    }

    // The kick of the pilot's own view, the gun sliding back in its mount, and the joggle of a blast nearby.
    internal sealed class Kick
    {
        private Vector2 from,to;
        private float age,span=-1;
        private MechRules.Weapon arms;
        private float slide,back,stay;
        private Vector2 tremble;
        private float joggle,joggleSpan,scope;
        private int loops;
        // Degrees: x lifts the view when negative, y turns it.
        internal Vector2 View {get;private set;}
        internal float Slide=>slide;
        internal Vector3 Mount=>new(tremble.x,tremble.y,0);
        internal Vector2 Joggle
        {
            get
            {
                if(joggle<=0)return Vector2.zero;
                float t=1-joggle/joggleSpan,turn=t*loops*2*Mathf.PI,reach=scope*(1-t);
                return new Vector2(Mathf.Cos(turn),Mathf.Sin(turn))*reach;
            }
        }

        internal void Reset()
        {
            View=tremble=Vector2.zero;
            span=-1;
            slide=back=stay=joggle=0;
        }

        internal void Shot(MechRules.Weapon weapon,float interval)
        {
            arms=weapon;
            var next=View+new Vector2(-weapon.jumpY,Random.value<.5f?-weapon.jumpX:weapon.jumpX);
            bool over=next.x<-weapon.boxH;
            next.x=Mathf.Clamp(next.x,-weapon.boxH,weapon.boxH);
            next.y=Mathf.Clamp(next.y,-weapon.boxL*.5f,weapon.boxL*.5f);
            // The box narrows to a point at the bottom. Outside of it the client always falls back to the left edge.
            if(weapon.boxH*2*Mathf.Abs(next.y)>weapon.boxL*Mathf.Abs(next.x))next.y=weapon.boxL*next.x/weapon.boxH*.5f;
            View=over?next+Vector2.left*weapon.jumpY:next;
            if(!weapon.burst)Settle(Vector2.zero,float.PositiveInfinity);
            else if(over)Settle(next,interval*.8f);
            else span=-1;

            if(weapon.retract>0)
            {
                back=Mathf.Min(weapon.retract,.1f-slide);
                stay=.1f;
            }
            tremble=new Vector2(-.5f,Mathf.Clamp(tremble.y+Random.Range(-.2f,.2f),-1,1));
        }
        // The trigger is up.
        internal void Release()
        {
            if(arms!=null && arms.burst && View!=Vector2.zero && !(span>0 && to==Vector2.zero))Settle(Vector2.zero,float.PositiveInfinity);
        }
        private void Settle(Vector2 goal,float limit)
        {
            from=View;
            to=goal;
            age=0;
            span=Mathf.Max(.0001f,Mathf.Min(View.magnitude/Mathf.Max(.1f,arms.settle),limit));
        }

        internal void Blast(float damage)
        {
            if(damage<=0)return;
            float t=Mathf.Clamp01(damage*.01f);
            joggle=joggleSpan=Mathf.Lerp(1,1.1f,t);
            scope=Mathf.Lerp(.03f,.05f,t);
            loops=Mathf.FloorToInt(Mathf.Lerp(6,8,t));
        }

        internal void Advance(float dt)
        {
            if(span>0)
            {
                age+=dt;
                View=Vector2.Lerp(from,to,age/span);
                if(age>=span)span=-1;
            }
            // Back at one metre per second, a tenth of a second there, and forward at half the speed.
            if(back>0){float step=Mathf.Min(back,dt);slide+=step;back-=step;}
            else if(stay>0)stay-=dt;
            else slide=Mathf.Max(0,slide-.5f*dt);
            tremble=Vector2.Lerp(tremble,Vector2.zero,2*dt);
            joggle=Mathf.Max(0,joggle-dt);
        }
    }
}
