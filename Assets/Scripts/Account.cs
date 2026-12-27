using System;
using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
#pragma warning disable 0649
    [Serializable] internal sealed class RankRow { public int exp; public string name,icon; }
    [Serializable] internal sealed class Stranger { public string name,head; public int rank; }
    // Table Rank with the levels of the player, and table RobotDesc with the players that the client invents.
    [Serializable] internal sealed class Account
    {
        public string portrait;
        public RankRow[] ranks;
        public Stranger[] bots;
        private static Account data;
        internal static Account Data=>data??=JsonUtility.FromJson<Account>(Resources.Load<TextAsset>("Combat760/Account").text);
        internal static RankRow Rank(int level)=>Data.ranks[Mathf.Clamp(level,1,Data.ranks.Length)-1];

        // The offline game of the client draws its bots from the same list. Nobody joins a match twice.
        internal static Stranger[] Guests(int count)
        {
            var pool=(Stranger[])Data.bots.Clone();
            var guests=new Stranger[count];
            for(int i=0;i<count;i++)
            {
                int at=UnityEngine.Random.Range(i,pool.Length);
                guests[i]=pool[at];
                pool[at]=pool[i];
            }
            return guests;
        }
    }
#pragma warning restore 0649

    internal sealed partial class HangarProfile
    {
        // The account of the reference photos: its name and title, level 25, and an experience bar at 57 percent.
        internal const string Nick="Fedora",Title="Platinum";
        public int rank=25,exp=22177;
        // Set by a new level until the menu has shown its window.
        [NonSerialized] internal bool promoted;

        internal RankRow Grade=>Account.Rank(rank);
        // Every row holds the experience that leads to it from the level before.
        internal int NextExp=>rank<Account.Data.ranks.Length?Account.Rank(rank+1).exp:0;
        // UserInfo.Render never shows less than 15 percent of the bar.
        internal float ExpShare=>NextExp==0?1:Mathf.Clamp01(.15f+.85f*exp/NextExp);
        internal void Learn(int points)
        {
            exp+=Math.Max(0,points);
            while(NextExp>0 && exp>=NextExp)
            {
                exp-=NextExp;
                rank++;
                promoted=true;
            }
            if(NextExp==0)exp=0;
        }

        // The board of a lost mech counts three medals. The server of the client awards them and no file tells for what, here they
        // go to the best three of the own team.
        public int[] medals=new int[3];
        internal void Decorate(int place)
        {
            if(place<medals.Length)medals[place]++;
        }

        // "Frequently-used" in the hall: the two classes with the most experience in battle, the lighter one first.
        internal List<int> Favourites()
        {
            var earned=new int[4];
            for(int i=0;i<xp.Length;i++)earned[DB.roster[Record(i)].tier]+=xp[i];
            var tiers=new List<int>{1,2,3};
            tiers.RemoveAll(t=>earned[t]==0);
            if(tiers.Count==0)tiers.Add(DB.roster[Record(selected)].tier);
            tiers.Sort((a,b)=>earned[b]!=earned[a]?earned[b].CompareTo(earned[a]):a.CompareTo(b));
            if(tiers.Count>2)tiers.RemoveRange(2,tiers.Count-2);
            tiers.Sort();
            return tiers;
        }
    }
}
