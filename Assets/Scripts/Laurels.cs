using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // What one match is decorated for, table Medal. The server of the client hands the medals out. How often follows from
    // recorded matches: a run of kills ends with the own mech (seven kills with three losses brought nothing, five without a
    // loss did), only the best run of a class counts, and the other deeds count once in every round.
    internal sealed class Laurels
    {
        private const int Legs=101,Gun=102,Revenge=103,Rocket=104,Shell=105,Flight=106,Brink=107,Clean=108;
        internal readonly List<int> Earned=new();
        private readonly HashSet<int> round=new();
        private readonly int[] runs=new int[4];
        private Mech killer;
        private int aloft;

        private static MedalRow Row(int deed)=>System.Array.Find(Account.Data.medals,m=>m.deed==deed);
        private void Give(MedalRow row)
        {
            if(row!=null && round.Add(row.id))Earned.Add(row.id);
        }
        internal void Kill(Mech pilot,Mech victim)
        {
            int tier=(int)pilot.Profile.Tier+1;
            runs[tier]=Mathf.Max(runs[tier],pilot.Streak);
            if(pilot.Broken(Module.Legs))Give(Row(Legs));
            if(pilot.Broken(Module.Weapon))Give(Row(Gun));
            if(victim==killer){killer=null;Give(Row(Revenge));}
            if(tier==1 && pilot.Floating && ++aloft>=Row(Flight).need)Give(Row(Flight));
        }
        // The mechs that a single rocket or shell has destroyed.
        internal void Blast(Mech pilot,Means by,int kills)
        {
            var row=by==Means.Skill && pilot.Profile.Tier==Weight.Medium?Row(Rocket):
                by==Means.Gun && pilot.Profile.Tier==Weight.Heavy?Row(Shell):null;
            if(row!=null && kills>=row.need)Give(row);
        }
        internal void Lost(Mech by)
        {
            killer=by;
            aloft=0;
        }
        // The end of a round over the point.
        internal void Point(bool won,float enemy)
        {
            if(!won)return;
            if((int)enemy==0)Give(Row(Clean));
            else if((int)enemy>=99)Give(Row(Brink));
        }
        internal void NextRound()=>round.Clear();
        internal void Close()
        {
            for(int tier=1;tier<=3;tier++)
            {
                MedalRow best=null;
                foreach(var row in Account.Data.medals)
                    if(row.deed==tier && runs[tier]>=row.need && (best==null || row.need>best.need))best=row;
                Give(best);
            }
        }
    }
}
