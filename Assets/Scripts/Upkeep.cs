using System;
using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // Durability follows the original depot: 2,000 points per mech, three states, bays that work in
    // real time and an instant repair paid in gold or gems.
    internal sealed partial class HangarProfile
    {
        public int[] integrity;
        public List<int> bays=new();
        public int bayCount=1;
        public long bayClock;
        // MechRepair lists five bays. The first one is free.
        internal static readonly int[] BayPrices={0,350,700,1500,3000};
        // The original text says a damaged mech loses part of its attributes without giving a figure.
        internal const float WornShare=.9f;
        private static MechRules.Upkeep Care=>MechRules.Data.upkeep;

        // MechaManager.GetMechDurableStr and RefreshDurableUI.
        internal int Percent(int id)=>integrity[id]<=0?0:Mathf.Max(1,Mathf.FloorToInt(100f*integrity[id]/Care.max));
        internal string Condition(int id)=>integrity[id]<=0?"Damaged":Percent(id)+"%";
        internal Color Tone(int id)
        {
            float left=(float)integrity[id]/Care.max;
            return left>=.9f?new Color(.392f,.937f,.204f):left>=.3f?new Color(1,.898f,.208f):left>0?new Color(1,.459f,.024f):new Color(.592f,.243f,.267f);
        }
        internal bool Wrecked(int id)=>integrity[id]<Care.max*MechRules.Wrecked;
        internal bool Worn(int id)=>integrity[id]<Care.max*MechRules.Cracked;
        internal int Missing(int id,bool gem)=>Mathf.CeilToInt((Care.max-integrity[id])*(gem?Care.gems:Care.gold));
        internal int BayPoints
        {
            get
            {
                int points=Care.points;
                foreach(var chip in InstalledCores())points+=chip.rebuild;
                return points;
            }
        }
        internal TimeSpan BayTime(int id)=>TimeSpan.FromSeconds(Math.Ceiling((double)(Care.max-integrity[id])/BayPoints)*Care.seconds);

        private void PrepareUpkeep()
        {
            if(integrity==null || integrity.Length!=8)
            {
                // Earlier saves kept a percentage.
                integrity=new int[8];
                for(int i=0;i<8;i++)
                    integrity[i]=Mathf.Clamp((durability!=null && i<durability.Length?durability[i]:100)*Care.max/100,0,Care.max);
            }
            bays??=new List<int>();
            bays.RemoveAll(id=>id<0 || id>=8);
            bayCount=Mathf.Clamp(bayCount,1,BayPrices.Length);
            if(bays.Count>bayCount)bays.RemoveRange(bayCount,bays.Count-bayCount);
        }

        // Counts the time that passed while the game was closed as well.
        internal bool AdvanceBays()
        {
            long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if(bays.Count==0 || bayClock<=0 || bayClock>now){bayClock=now;return false;}
            long ticks=(now-bayClock)/Care.seconds;
            if(ticks<=0)return false;
            bayClock+=ticks*Care.seconds;
            int points=(int)Math.Min(Care.max,ticks*BayPoints);
            for(int i=bays.Count-1;i>=0;i--)
            {
                int id=bays[i];
                integrity[id]=Math.Min(Care.max,integrity[id]+points);
                if(integrity[id]>=Care.max)bays.RemoveAt(i);
            }
            Save();
            return true;
        }
        internal string ToggleBay(int id)
        {
            AdvanceBays();
            if(bays.Remove(id)){Save();return "Repair stopped";}
            if(integrity[id]>=Care.max)return "No repair needed";
            if(bays.Count>=bayCount)return "Every repair slot is busy";
            if(bays.Count==0)bayClock=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            bays.Add(id);
            Save();
            return "Repair started";
        }
        internal string UnlockBay()
        {
            if(bayCount>=BayPrices.Length)return "Every slot is open";
            int price=BayPrices[bayCount];
            if(gems<price)return "Not enough gems";
            gems-=price;
            bayCount++;
            Save();
            return "Repair slot unlocked";
        }
        internal string FastRepair(int id,bool gem)
        {
            AdvanceBays();
            int cost=Missing(id,gem);
            if(cost<=0)return "No repair needed";
            if(gem?gems<cost:gold<cost)return gem?"Not enough gems":"Insufficient gold";
            if(gem)gems-=cost;else gold-=cost;
            integrity[id]=Care.max;
            bays.Remove(id);
            Save();
            return "Mech ready";
        }

        // The purse of a match, worked out from the result pages of 31 recorded victories, which it meets within one point: the
        // table pays its gold and its experience for ten minutes, by the second and for five minutes at most (304 s fit best). Who
        // came late got the share of the match he was in, and a team battle pays the share of the goal the team has reached. A
        // kill adds ten experience, from the fourth on every one .31 less than the one before, an assist a quarter, and a third of
        // all that comes in gold as well. The only recorded loss (youtube znFRRv6s2QA: ten kills, 77 gold, 125 experience, 15
        // supply points for a score of 143) got the pay of a mere finish from the same table, .785 for the kills and half the
        // supply.
        internal const float Paid=304;
        internal static float Bounty(int kills,int assists)
        {
            float sum=.25f*assists;
            for(int i=1;i<=kills;i++)sum+=Mathf.Max(0,10-.31f*Mathf.Max(0,i-3));
            return sum;
        }
        internal static (int gold,int xp) Purse(Pay pay,bool win,float seconds,float share,int kills,int assists)
        {
            float worth=Mathf.Min(seconds,Paid)/600*share,bounty=Bounty(kills,assists)*(win?1:.785f);
            return (Mathf.FloorToInt((win?pay.winGold:pay.loseGold)*worth+bounty/3),Mathf.FloorToInt((win?pay.winExp:pay.loseExp)*worth+bounty));
        }
        internal Spoils Reward(Verdict result,MatchSpec rule,float seconds,Mech pilot,int teamKills,Dictionary<int,Duty> service)
        {
            int kills=pilot?pilot.Kills:0,score=pilot?pilot.Score:0;
            bool win=result==Verdict.Victory;
            matches++;
            var (coins,lesson)=Purse(Arsenal.Purse(rule.id),win,seconds,rule.winKillCount>0?Mathf.Clamp01((float)teamKills/rule.winKillCount):1,kills,pilot?pilot.Assists:0);
            var spoils=new Spoils{gold=coins,xp=lesson};
            if(NextRound())
            {
                spoils.rewarded=true;
                spoils.supply=Mathf.CeilToInt(score*(win?.2f:.1f));
                // One draw for a destroyed mech, one for a won match, from the list of the lineup's rating.
                int list=Mathf.Clamp(Rating(setting),1,Arsenal.All.chests.Length);
                if(kills>0)spoils.fighter=Arsenal.Draw(list);
                if(win)spoils.winner=Arsenal.Draw(list);
                if(spoils.fighter.count>0)Add(spoils.fighter.id,spoils.fighter.count);
                if(spoils.winner.count>0)Add(spoils.winner.id,spoils.winner.count);
            }
            spoils.left=RewardsLeft;
            Wear(spoils,spoils.xp,service);
            Learn(spoils.xp);
            gold+=spoils.gold;
            supply+=spoils.supply;
            points+=score;
            Save();
            return spoils;
        }
        private bool NextRound()
        {
            if(rewardDay!=Today){rewardDay=Today;rewarded=0;}
            if(rewarded>=DailyRewards)return false;
            rewarded++;
            return true;
        }
        // Every mech that fought takes its share of the experience and of the wear.
        private void Wear(Spoils spoils,int earned,Dictionary<int,Duty> service)
        {
            float total=0;
            foreach(var duty in service.Values)total+=duty.seconds;
            foreach(var pair in service)
            {
                int id=pair.Key;
                int limit=DB.plans[Record(id)].levels[^1].xp;
                int before=xp[id];
                xp[id]=Math.Min(Math.Max(limit,before),before+Mathf.RoundToInt(earned*(total>0?pair.Value.seconds/total:1f/service.Count)));
                spoils.learned[id]=xp[id]-before;
                int loss=Mathf.CeilToInt(pair.Value.seconds/60)*Care.perMinute+pair.Value.deaths*Care.perDeath;
                integrity[id]=Math.Max(0,integrity[id]-loss);
            }
        }
    }
}
