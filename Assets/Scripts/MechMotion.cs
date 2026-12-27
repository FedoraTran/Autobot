using UnityEngine;

namespace MechFront
{
    // Walking, jets and hovering, step by step as the 4.9.18 client moves its own player.
    public sealed partial class Mech
    {
        // The engine parts list 100 for both, in metres per second squared.
        private const float Push=100,Brake=100;
        // The cockpit takes a second to enter and a second to log in. The legs stay locked until then.
        private const float BootTime=2;
        // A carried crystal costs a tenth of the speed, the figure of the MechFlag table.
        internal const float Burden=.9f;
        // Below this height the hover control only keeps the feet off the floor.
        private const float Skim=.2f,Probe=.5f;

        private Vector3 heading,opening;
        private bool underway;
        private float runUp,boot,rise,probe,hold,climb;
        // The flattest surface that the last step came to rest on, and the last one of all.
        private Vector3 sole,slope=Vector3.up;
        // Animation, spread and cockpit all ask whether the mech is on the move, which includes slowing down.
        internal bool Moving=>underway || Boosting;
        internal bool Booting=>boot>0;
        // Metres per second over the floor.
        internal float Pace=>velocity.magnitude/Unit;
        internal Vector3 Velocity=>velocity;

        private void HaltMotion()
        {
            velocity=heading=opening=Vector3.zero;
            underway=false;
            runUp=0;
        }
        private void ResetMotion()
        {
            HaltMotion();
            boot=BootTime;
            rise=probe=hold=climb=gravity=0;
            sole=slope=Vector3.up;
            jetTimer=0;
            Boosting=false;
        }

        private float TopSpeed
        {
            get
            {
                var spec=Profile.Spec;
                float speed=Boosting?spec.jetSpeed:(Floating || Cloaked) && abilityMotion!=null?abilityMotion.boostVelocity_base:Profile.Speed;
                return Guarding?Mathf.Max(0,speed-spec.shieldReduceVelocity):speed;
            }
        }

        // The direction the pilot asks for. Broken legs, a running jet and a starting cockpit take no orders.
        private float Order(Vector3 desired)
        {
            desired.y=0;
            float rate=Mathf.Min(1,desired.magnitude);
            if(boot>0 || Boosting)return rate;
            Vector3 toward=rate<.001f || Broken(Module.Legs)?Vector3.zero:desired/desired.magnitude;
            if(toward==heading)return rate;
            heading=toward;
            underway=true;
            if(velocity==Vector3.zero){runUp=0;opening=toward;}
            return rate;
        }

        private void Accelerate(float rate,float dt)
        {
            if(!underway)return;
            float top=TopSpeed*(Boosting?1:rate)*(Laden?Burden:1)*Unit;
            // Hovering and stealth double the push of the engine.
            float push=(Floating || Cloaked?Mathf.Max(2*Push,Profile.Spec.Ability.thrust):Push)*Unit*dt,brake=Brake*Unit*dt;
            runUp+=dt;
            // The first half step after a halt keeps its direction.
            if(runUp<Profile.Spec.stepSeconds*.5f)
            {
                velocity=Vector3.ClampMagnitude(velocity+opening*push,top);
                return;
            }
            float speed=velocity.magnitude;
            if(heading==Vector3.zero || speed>top)
            {
                velocity=Vector3.MoveTowards(velocity,Vector3.zero,brake);
                if(heading==Vector3.zero && velocity.magnitude<.001f*Unit)HaltMotion();
                return;
            }
            float along=speed>1e-5f?Vector3.Dot(heading,velocity/speed):0;
            if(Mathf.Abs(along)<.95f)velocity=Vector3.MoveTowards(velocity,Vector3.zero,brake);
            else if(speed>=top)return;
            velocity=Vector3.ClampMagnitude(velocity+heading*push,top);
        }

        // A jet leaves along the present movement, or straight ahead from a standstill. It cannot be steered.
        private void Launch()
        {
            var spec=Profile.Spec;
            Vector3 toward=velocity.sqrMagnitude>=.01f*Unit*Unit?velocity.normalized:Quaternion.Euler(0,transform.eulerAngles.y,0)*Vector3.forward;
            if(Jets==spec.jetCount || Jets==1)jetRecovery=spec.jetDelay;
            if(--Jets==0)jetWait=MechRules.JetRecover(spec.id);
            Launches++;
            jetTimer=spec.jetDuration;
            Boosting=underway=true;
            heading=toward;
            velocity=toward*(TopSpeed*Unit);
            Unsettle();
        }
        // Nothing stops a second press during a jet, it starts over in the direction of the first.
        internal bool CanJet=>Alive && Jets>0 && boot<=0 && !Floating && !Guarding && !Laden && !Broken(Module.Legs);
        private void AdvanceJets(bool wanted,float dt)
        {
            var spec=Profile.Spec;
            if(Boosting && (jetTimer-=dt)<=0)
            {
                // The mech stands still for a moment at the end of every jet.
                Boosting=false;
                HaltMotion();
            }
            // A charge refills over the refresh time. The recover time comes on top only after the last one is spent.
            if(jetWait>0)jetWait-=dt;
            else if(Jets<spec.jetCount && (jetRecovery-=dt)<=0){Jets++;jetRecovery=spec.jetDelay;}
            // The bots hold their button down and wait for the end of a jet.
            if(wanted && CanJet && (Pilot || !Boosting))Launch();
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if(hit.normal.y>Mathf.Max(.01f,sole.y) && hit.moveDirection.y<0)sole=hit.normal;
        }
        // Something under the feet, ten centimetres down at most.
        private bool Footing=>sole.y>.1f ||
            Physics.Raycast(transform.position+Vector3.up*Unit,Vector3.down,1.1f*Unit,1<<10,QueryTriggerInteraction.Ignore);

        // Nothing holds the feet down: a mech leaves the floor at every ledge and at the top of every ramp.
        private void Travel(float dt)
        {
            if(Floating)gravity=Lift(dt);
            else
            {
                rise=hold=probe=0;
                gravity=(Footing?0:Mathf.Min(0,gravity))-MechRules.Gravity*Unit*dt;
                // Half a metre per frame is the limit of a fall.
                gravity=Mathf.Max(gravity,-.5f*Unit/dt);
            }
            Vector3 way=velocity*dt;
            if(slope.y<=.8f)
            {
                // Anything steeper than 37 degrees pushes a mech down again, one metre per second.
                Vector3 push=new Vector3(slope.x,0,slope.z).normalized*(Unit*dt);
                way=way==Vector3.zero?push:new Vector3(Slip(way.x,push.x),0,Slip(way.z,push.z));
            }
            sole=Vector3.zero;
            body.Move(way+Vector3.up*(gravity*dt));
            if(sole.y>.1f)slope=sole;
        }
        private static float Slip(float way,float push)=>way*(way+push)<=0?0:way+push;

        // Metres that the hovering hull rises or falls in this frame, as a speed.
        private float Lift(float dt)
        {
            float summit=abilityMotion?.boostRise??3,span=Mathf.Max(.1f,Profile.Spec.Ability.lift),pace=summit/span;
            bool rising=rise<summit;
            rise=Mathf.Min(summit,rise+pace*dt);
            probe-=dt;
            if(probe<=0 || rising)
            {
                // The floor is probed twice a second once the mech is up.
                probe=Probe;
                float gap=Mathf.Max(rise,Skim)+(Arena.Below(transform.position).y-transform.position.y)/Unit;
                climb=gap>0?pace:-pace;
                hold=Mathf.Abs(gap)/pace;
            }
            if(hold<=0)return 0;
            float share=Mathf.Min(1,hold/dt);
            hold-=dt;
            return climb*share*Unit;
        }
        // The hovering cockpit bobs seven centimetres up and down.
        internal float Bob=>Floating && rise>=(abilityMotion?.boostRise??3)?(1-Mathf.Abs(Mathf.Repeat(Time.time*3,4)-2))*.07f*Unit:0;
    }
}
