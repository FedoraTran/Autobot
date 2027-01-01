using System;

namespace MechFront
{
    internal enum Mode { Control, Elimination, Crystal, Dragon, TeamBattle }
    internal enum Team { Blue = 1, Amber = -1 }
    internal enum Verdict { InProgress, Victory, Defeat, Draw }

    internal sealed class ControlRules
    {
        // A meter waits at 99 percent for as long as the other team keeps a mech on the point.
        private const float Goal=100,Brink=99;
        private readonly MatchSpec match;
        public float Locked {get;private set;}
        public ControlRules(MatchSpec match){this.match=match;Locked=match.Locktime;}
        public float BlueScore { get; private set; }
        public float AmberScore { get; private set; }
        public float Capture { get; private set; }
        public Team? Owner { get; private set; }
        public bool Overtime {get;private set;}
        public bool Contested { get; private set; }
        private int push;
        internal bool Taking(Team team)=>push==(int)team;
        // What earns points: work on a point the team does not hold, and standing one's ground while a rival is on the own point.
        // Pushing the marker back to the own end earns nothing (youtube NuXK9J-8ROA: two such ways of 16 s without a point).
        internal bool Claiming(Team team)=>push==(int)team && Pace!=0 && Owner!=team;
        internal bool Guarding(Team team)=>Contested && Owner==team;
        // Occ_speed counts percent of the way a second: a single mech moves the marker from the middle to an end in 8.3 s, and a
        // hunting base falls at three percent a second (read frame by frame, youtube Wv6xxiuSkQA, qIxe4fFIlqQ and kSi41XHikEQ).
        // Every further mech adds Occ_inc of that.
        internal static float Speed(MatchSpec match,int working)=>
            match.Occ_speed*.01f*(1+match.Occ_inc*(Math.Min(match.Occ_max_mech,working)-1));
        // Signed speed of the marker, as the server reports it whenever it changes. Nobody moves a contested point.
        internal float Pace {get;private set;}
        private float idle,overtimeAge;
        // The overtime bar burns down once the attackers leave the point, and refills on their return.
        public float Fuse {get;private set;}
        // It shortens from Plus_max to Plus_min over Plus_dec seconds of overtime. A recorded second overtime of
        // the same round already burned in five seconds, so the age carries over until the round ends.
        private float FuseLength
        {
            get
            {
                float worn=match.Plus_dec>0?Math.Min(1,overtimeAge/match.Plus_dec):1;
                return match.Plus_max+(match.Plus_min-match.Plus_max)*worn;
            }
        }
        public float FuseShare=>FuseLength>0?Math.Max(0,Math.Min(1,Fuse/FuseLength)):0;

        public Verdict Advance(float dt, int blueOnPoint, int amberOnPoint, bool timerExpired)=>
            Advance(dt,blueOnPoint,amberOnPoint,blueOnPoint,amberOnPoint,timerExpired);

        // A mech that was just hit still contests the point but does no capture work until Hit_pause has passed.
        public Verdict Advance(float dt,int blueOnPoint,int amberOnPoint,int blueWorking,int amberWorking,bool timerExpired)
        {
            if(Locked>0){Locked=Math.Max(0,Locked-dt);return Verdict.InProgress;}
            Contested = blueOnPoint > 0 && amberOnPoint > 0;
            int working=blueOnPoint>0?blueWorking:amberWorking;
            Pace=0;
            if(blueOnPoint+amberOnPoint>0)idle=0;
            else if((idle+=dt)>match.Savetime)
            {
                // Unfinished work is kept for Savetime, then the marker runs back to the standing owner at the pace of one mech
                // (youtube q5Duk8KVx1A: the last rival fell at 3:00, the marker moved from 3:05 to 3:20).
                float rest=Owner.HasValue?(int)Owner.Value:0,step=dt*Speed(match,1);
                Pace=Math.Sign(rest-Capture);
                Capture=Capture<rest?Math.Min(rest,Capture+step):Math.Max(rest,Capture-step);
            }
            var holder=Owner;
            push=0;
            if (!Contested && working > 0)
            {
                push=blueOnPoint>0?1:-1;
                int side = blueOnPoint > 0 ? 1 : -1;
                float speed = Speed(match,working);
                if(Capture!=side)Pace=side*speed;
                Capture = Math.Max(-1f, Math.Min(1f, Capture + side * speed * dt));
                // Recorded points change hands only when the marker reaches the far end.
                if (Capture == 1f)
                    Owner = Team.Blue;
                if (Capture == -1f)
                    Owner = Team.Amber;
            }

            // The holder's meter keeps running while the point is contested or being taken.
            bool pressed=Owner==Team.Blue && amberOnPoint>0 || Owner==Team.Amber && blueOnPoint>0;
            float limit=pressed || Overtime && Owner==holder?Brink:Goal,gain=Goal*dt/match.Total_time;
            if (Owner == Team.Blue)
                BlueScore = Math.Max(BlueScore,Math.Min(limit,BlueScore+gain));
            if (Owner == Team.Amber)
                AmberScore = Math.Max(AmberScore,Math.Min(limit,AmberScore+gain));
            bool brink=Owner==Team.Blue && BlueScore>=Brink || Owner==Team.Amber && AmberScore>=Brink;
            if(brink && pressed ||
                timerExpired && (BlueScore>AmberScore && amberOnPoint>0 || AmberScore>BlueScore && blueOnPoint>0))
            {
                Overtime=true;
                Fuse=FuseLength;
            }
            else if(Overtime)
            {
                Fuse-=dt;
                // Taking the point ends the overtime. A burnt fuse hands the round to the holder.
                if(Owner!=holder)Overtime=false;
                else if(Fuse<=0)
                {
                    Overtime=false;
                    if(brink && Owner==Team.Blue)BlueScore=Goal;
                    else if(brink)AmberScore=Goal;
                }
            }
            if(Overtime){overtimeAge+=dt;return Verdict.InProgress;}
            if (BlueScore < Goal && AmberScore < Goal && !timerExpired)
                return Verdict.InProgress;
            return Compare(BlueScore, AmberScore);
        }

        internal static Verdict Compare(float blue, float amber)
        {
            if (Math.Abs(blue - amber) < 0.001f)
                return Verdict.Draw;
            return blue > amber ? Verdict.Victory : Verdict.Defeat;
        }
    }

    internal sealed class EliminationRules
    {
        private readonly int rounds;
        private int RoundsToWin=>rounds/2+1;
        public EliminationRules(int rounds){this.rounds=rounds;}
        public int BlueRounds { get; private set; }
        public int AmberRounds { get; private set; }
        public int Round { get; private set; } = 1;
        private Verdict roundWinner;

        public Verdict ResolveRound(int blueAlive, int amberAlive, bool timerExpired)
        {
            if (roundWinner != Verdict.InProgress)
                return roundWinner;
            if (!timerExpired && blueAlive > 0 && amberAlive > 0)
                return Verdict.InProgress;
            roundWinner = ControlRules.Compare(blueAlive, amberAlive);
            if (roundWinner == Verdict.Victory)
                BlueRounds++;
            if (roundWinner == Verdict.Defeat)
                AmberRounds++;
            return roundWinner;
        }

        public Verdict ResolveMatch()
        {
            if (BlueRounds == RoundsToWin)
                return Verdict.Victory;
            if (AmberRounds == RoundsToWin)
                return Verdict.Defeat;
            return Round >= rounds && roundWinner != Verdict.InProgress
                ? ControlRules.Compare(BlueRounds, AmberRounds) : Verdict.InProgress;
        }

        public void NextRound()
        {
            if (roundWinner == Verdict.InProgress || ResolveMatch() != Verdict.InProgress)
                return;
            Round++;
            roundWinner = Verdict.InProgress;
        }
    }


    internal sealed class DragonRules
    {
        private readonly RaidSpec spec;
        public float MaxHp=>spec.stages[0].hpBase;
        public float Hp {get;private set;}
        public DragonRules(int difficulty)
        {
            spec=Archive49.Data.raids[difficulty];
            Hp=MaxHp;
        }
        public int Phase
        {
            get
            {
                int i=0;
                while(i<spec.thresholds.Length && Hp<=spec.thresholds[i]) i++;
                return i+1;
            }
        }
        public ActorSpec Stage=>spec.stages[Phase-1];
        public ActionSpec Pick()=>Stage.Pick();

        public void Damage(float amount,bool hitCore)
        {
            float multiplier=hitCore?Archive49.Data.weakPoint:1f;
            Hp=Math.Max(0f,Hp-Math.Max(0f,amount)*multiplier);
        }
    }
}
