using UnityEngine;

namespace MechFront
{
    // What the pilot sees after a loss, step by step as the 4.9.18 client moves its camera. It backs away from the wreck
    // for a quarter of a second and stays for two. Then it flies to the mech that fired last, looks into its face from
    // three metres for a second, and stops there. The selection screen opens when the countdown is over and gives
    // fifteen seconds.
    public sealed partial class FieldGame
    {
        private const float PullBack=.25f,Rest=2,TurnToKiller=PullBack+Rest,Follow=1,PickTime=15,Spectate=5;
        private float lossAge,pickLeft,flight,lossHeight;
        private bool confirmed;
        private Mech killer;
        private Vector3 lossFrom,lossTo;
        private Quaternion lossView;
        internal Mech Watched {get;private set;}
        internal bool Lost=>Pilot && !Pilot.Alive && Raid==null;
        internal float PickLeft=>ReadyTime>0?ReadyTime:pickLeft;
        // The number stays one below the limit during the first two seconds.
        internal int RespawnCount=>Mathf.Clamp(Mathf.CeilToInt(Pilot.RespawnDelay),0,Mathf.Max(0,Mathf.RoundToInt(Rule.rebornTime)-1));
        // The mark of the last hit stays on the screen until the camera turns away.
        internal bool LastHit=>Lost && lossAge<TurnToKiller && Watched==Pilot;
        // The name plate of the killer, for as long as the camera follows and rests.
        internal Mech Avenge=>Lost && Watched==Pilot && flight>=0 && lossAge>=TurnToKiller+flight && lossAge<TurnToKiller+flight+Follow+1?killer:null;

        private void BeginLoss(Mech source,Vector3 from)
        {
            lossAge=pickLeft=0;
            confirmed=false;
            killer=source;
            flight=-1;
            Watched=Pilot;
            view.Show(false);
            eye.cullingMask|=1<<MechModel.OwnLayer;
            eye.fieldOfView=Angle;
            // Away from the killer and down, three to two.
            Vector3 away=Vector3.forward;
            if(source!=Pilot)
            {
                away=Pilot.transform.position-from;
                away.y=0;
                if(away.sqrMagnitude>1e-6f)away.Normalize();
            }
            lossView=Quaternion.LookRotation(away*3+Vector3.down*2);
            lossFrom=Pilot.Eye;
            lossHeight=lossFrom.y-Pilot.transform.position.y;
            lossTo=lossFrom-lossView*Vector3.forward*(4*Pilot.Unit);
            eye.transform.SetPositionAndRotation(lossFrom,lossView);
        }

        // Three metres ahead of the killer and .6 above the height of the lost cockpit, ten degrees further down than the
        // line to its feet.
        private void FacePose(Mech mech,out Vector3 at,out Quaternion turn)
        {
            Vector3 ahead=mech.transform.forward*3+Vector3.up*.6f;
            at=mech.transform.position+ahead*mech.Unit+Vector3.up*lossHeight;
            turn=Quaternion.LookRotation(-ahead)*Quaternion.Euler(10,0,0);
        }

        private void WatchLoss(float dt)
        {
            lossAge+=dt;
            // Nobody else is in the mission, and there the camera stays with the wreck.
            int step=Raid!=null?0:(Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)?1:0)-
                (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)?1:0);
            if(step!=0)Watch(step);
            if(Watched==Pilot)
            {
                if(lossAge<TurnToKiller)
                    eye.transform.SetPositionAndRotation(Vector3.Lerp(lossFrom,lossTo,lossAge/PullBack),lossView);
                else if(flight<0)
                {
                    // A dead killer, or one more than a hundred metres away, is not shown.
                    if(killer && killer!=Pilot && killer.Alive && Vector3.Distance(killer.transform.position,Pilot.transform.position)<100*Pilot.Unit)
                    {
                        lossFrom=eye.transform.position;
                        lossView=eye.transform.rotation;
                        FacePose(killer,out lossTo,out _);
                        flight=Vector3.Distance(lossFrom,lossTo)/(50*Pilot.Unit);
                    }
                }
                else if(lossAge<TurnToKiller+flight+Follow)
                {
                    FacePose(killer,out var at,out var turn);
                    float t=flight>0?(lossAge-TurnToKiller)/flight:1;
                    eye.transform.SetPositionAndRotation(t<1?Vector3.Lerp(lossFrom,lossTo,t):at,t<1?Quaternion.Lerp(lossView,turn,t):turn);
                }
                // Nobody returns before the next round of a hunt, so the view moves on to the team.
                if(ActiveMode==Mode.Elimination && lossAge>=Spectate)Watch(1);
                return;
            }
            if(!Watched.Alive)Watch(1);
            if(Watched!=Pilot)Chase(Watched,dt);
        }
        // The arrows of the plate walk through the living team mates.
        private void Watch(int step)
        {
            int count=0;
            for(int i=0;i<units.Count;i++)if(units[i].Team==Pilot.Team)count++;
            int at=units.IndexOf(Watched);
            for(int i=1;i<count;i++)
            {
                var next=units[((at+step*i)%count+count)%count];
                if(!next.Alive)continue;
                Watched=next;
                Chase(next,1);
                return;
            }
        }

        private void Chase(Mech mate,float dt)
        {
            // The Mech table places the outside camera 10 metres back and 4.6 metres up.
            Vector3 focus=mate.Center+Vector3.up*.81f;
            Vector3 offset=mate.transform.position+(Vector3.up*4.6f-mate.transform.forward*10f)*mate.Unit-focus;
            if(CombatTrace.Find(focus,offset.normalized,offset.magnitude,mate.transform,out RaycastHit hit))
                offset=offset.normalized*Mathf.Max(.8f,hit.distance-.3f);
            Vector3 shot=Vector3.Lerp(eye.transform.position,focus+offset,dt*6.2f);
            eye.transform.SetPositionAndRotation(shot,Quaternion.LookRotation(focus+mate.transform.forward*5f-shot));
        }

        // Called while the pilot is out of the match and the countdown is over. True once a mech is chosen.
        private bool Chosen(float dt)
        {
            if(!Picking && !confirmed){pickLeft=PickTime;SetPicker(true);}
            pickLeft-=dt;
            return confirmed || pickLeft<=0;
        }

        // Every scene keeps a camera called Seeker for the time without a mech.
        private void Survey()
        {
            view.Show(false);
            if(!arena.Overlook)return;
            eye.transform.SetPositionAndRotation(arena.Overlook.position,arena.Overlook.rotation);
            eye.fieldOfView=60;
        }
    }
}
