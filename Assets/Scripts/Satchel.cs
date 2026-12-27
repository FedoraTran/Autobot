using System;
using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // What the pilot carries for the mission, and what the mission pays.
    internal sealed partial class HangarProfile
    {
        // First-aid kits, revival coins and the prizes of the cards. Most prizes belong to the infantry of the game and only lie here.
        public List<Stack> satchel=new();
        internal const int RevivalCoin=1004;
        internal int Count(int id)=>satchel?.Find(row=>row.id==id)?.quantity??0;
        internal void Stow(int id,int count)
        {
            satchel??=new List<Stack>();
            var row=satchel.Find(s=>s.id==id);
            if(row==null)satchel.Add(row=new Stack{id=id});
            row.quantity=Mathf.Min(999999,row.quantity+count);
        }
        internal bool Spend(int id,int count)
        {
            var row=satchel?.Find(s=>s.id==id);
            if(row==null || row.quantity<count)return false;
            row.quantity-=count;
            if(row.quantity==0)satchel.Remove(row);
            return true;
        }
        // One of the cards after a mission. Prizes that are roles count below zero.
        internal void Take(RewardCard card)
        {
            Stow(card.role!=0?-card.role:card.item,card.count);
            Save();
        }

        // Two recorded lobbies show three rewarded missions left at the first one of the day. They have a count of their own.
        internal const int DailyRaids=3;
        public int raided;
        public string raidDay="";
        internal int RaidsLeft=>raidDay==Today?Mathf.Max(0,DailyRaids-raided):DailyRaids;
        // The shield that a won mission brings along. The shop of the infantry takes it, so here it is only counted.
        public int honour;

        public long careerBest,weekBest;
        public string week="";
        private static string ThisWeek
        {
            get
            {
                var today=DateTime.Now.Date;
                return today.AddDays(-(((int)today.DayOfWeek+6)%7)).ToString("yyyyMMdd");
            }
        }
        // The mission pays by the grade of its score, table ChallengeMode. That table gives no experience to the mechs. The free
        // cards and the research points count against the rewarded rounds of the day.
        internal Spoils Reward(DragonRaid raid,bool won,Dictionary<int,Duty> service)
        {
            var pay=raid.Purse;
            long score=raid.Total;
            int grade=pay.Grade(score);
            matches++;
            // The window still shows the count before this mission.
            var spoils=new Spoils{gold=pay.gold[grade],xp=pay.xp[grade],grade=grade,left=RaidsLeft,honour=won?20:0};
            if(spoils.left>0)
            {
                raided=DailyRaids-spoils.left+1;
                raidDay=Today;
                spoils.rewarded=true;
                spoils.research=pay.research[grade];
                spoils.cards=grade;
            }
            if(week!=ThisWeek){week=ThisWeek;weekBest=0;}
            spoils.careerBest=score>careerBest;
            spoils.weekBest=score>weekBest;
            careerBest=Math.Max(careerBest,score);
            weekBest=Math.Max(weekBest,score);
            Wear(spoils,0,service);
            honour+=spoils.honour;
            gold+=spoils.gold;
            Learn(spoils.xp);
            enhancement=(int)Math.Min(999_999_999L,(long)enhancement+spoils.research);
            Save();
            return spoils;
        }
    }
}
