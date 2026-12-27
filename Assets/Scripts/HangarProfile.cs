using System;
using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    internal enum Weight { Light, Medium, Heavy }
    internal enum ShopCurrency { Gold, Gems, EP, All }

    internal sealed class Chassis
    {
        public const int RaidIndex=3;
        // The mission lends suits of its own: this one at the landing, the others from the shop there.
        internal static readonly Chassis Raid=new(Archive49.Data.raidSuit);
        private static readonly Chassis[] lent=Array.ConvertAll(Archive49.Data.storeSuits,s=>new Chassis(s));
        internal bool OnLoan=>this==Raid || Array.IndexOf(lent,this)>=0;
        internal static Chassis Loan(int id)=>id==Raid.Spec.id?Raid:Array.Find(lent,c=>c.Spec.id==id);
        internal int Body=>Array.FindIndex(Standard,c=>c.Spec.body==Spec.body);
        internal static readonly Chassis[] Standard=Array.ConvertAll(new[]{0,2,4,6,8,10,12,14},
            i=>new Chassis(Archive49.Data.roster[i].WithParts(Archive49.Data.plans[i].levels[0])));
        public readonly SuitSpec Spec;
        public string Name=>Spec.name;
        public Weight Tier=>(Weight)(Spec.tier-1);
        public readonly float Hp,Armor,Speed,ShotDamage,ShotInterval;
        public string Skill=>Spec.skillType switch
        {
            1=>"FLOAT",2=>"ROCKET "+Spec.rocketNum,3=>"SHIELD",4=>"CAMO",6=>"FLOATING GRENADE",7=>"MINE",8=>"TURRET",_=>Spec.skillName
        };
        private Chassis(SuitSpec data)
        {
            Spec=data;
            Hp=data.hp;
            Armor=data.armor;
            Speed=data.velocity_base*.01f;
            ShotDamage=data.basicDamage;
            ShotInterval=data.shootSpeed;
        }
        public Chassis Configure(HangarProfile pilot,int index)=>new Chassis(pilot.Equipped(index));
    }

    [Serializable]
    internal sealed partial class HangarProfile
    {
        public const string SaveId="MechFront.Hangar.v3";
        public int selected=2,map=0,difficulty=1;
        public int upgraded;
        public bool Advanced(int index)=>(upgraded & (1<<index))!=0;
        public string ModelName(int index)=>Archive49.Data.roster[index*2+(Advanced(index)?1:0)].name;
        public int gold=112855,gems=1183,supply=1550,matches=0;
        // Row of the original paint table, the colour picked for it and the emblem of every mech.
        public int[] coat=new int[8],tone=new int[8],badge=new int[8];
        // Owned rows as bits. The plain finish and the empty emblem are free.
        public int ownedCoats=1,ownedBadges=1;
        internal void Finish(MechModel model,int index)=>model.SetPaint(coat[index],tone[index],badge[index]);
        // Saves before 0.13 kept six plain tints. The three that share a name with an original coat carry over.
        public int coats=1;
        public bool repainted;
        // The client only queues for a mech battle and takes the mode and the map that it is given.
        public bool lottery=true;
        private void PrepareFinish()
        {
            if(repainted)return;
            repainted=true;
            int Row(int id)
            {
                for(int i=0;i<Armory.Patterns.Count;i++)if(Armory.Patterns[i].id==id)return i;
                return 0;
            }
            var rows=new[]{0,Row(30101),Row(30105),Row(30102),0,Row(30104)};
            for(int i=1;i<rows.Length;i++)if((coats&(1<<i))!=0)ownedCoats|=1<<rows[i];
            for(int i=0;i<coat.Length;i++)coat[i]=rows[Mathf.Clamp(paints[i],0,rows.Length-1)];
        }

        // Leave room for match rewards and depot conversions, even after repeated additions.
        internal int CreditSize(ShopCurrency currency)
        {
            var (balance,step)=currency switch
            {
                ShopCurrency.Gold=>(gold,250_000),
                ShopCurrency.Gems=>(gems,50_000),
                ShopCurrency.EP=>(enhancement,1_000_000),
                _=>throw new ArgumentOutOfRangeException(nameof(currency))
            };
            return (int)Math.Clamp(999_999_999L-balance,0L,step);
        }

        internal bool AddResources(ShopCurrency currency)
        {
            int coins=currency is ShopCurrency.Gold or ShopCurrency.All?CreditSize(ShopCurrency.Gold):0;
            int diamonds=currency is ShopCurrency.Gems or ShopCurrency.All?CreditSize(ShopCurrency.Gems):0;
            int points=currency is ShopCurrency.EP or ShopCurrency.All?CreditSize(ShopCurrency.EP):0;
            if(coins+diamonds+points==0)return false;
            gold+=coins;
            gems+=diamonds;
            enhancement+=points;
            Save();
            return true;
        }

        public int[] paints=new int[8],xp={0,600,200,0,0,0,0,0};
        // Percentage kept by saves before 0.12. Upkeep.cs converts it to points once.
        public int[] durability={100,100,100,100,100,100,100,100};
        public int[] stock={1,1,3,2,20,3,15,4};
        internal const int SlotCount=6;
        public List<int> squad=new(){2,1,3,0,4,5};

        // Complete a short saved lineup for this match without changing the player's saved order.
        internal void FillBattleSlots(List<int> slots)
        {
            slots.Clear();
            void Add(int id,bool damaged=false)
            {
                if(slots.Count==SlotCount || id<0 || id>=Chassis.Standard.Length || slots.Contains(id))return;
                if(!Wrecked(id) || damaged)slots.Add(id);
            }
            foreach(int id in squad)Add(id);
            Add(selected);
            for(int id=0;id<Chassis.Standard.Length;id++)Add(id);
            // Preserve the six positions even when fewer than six suits are serviceable.
            foreach(int id in squad)Add(id,true);
            for(int id=0;id<Chassis.Standard.Length;id++)Add(id,true);
        }


        public void Save()
        {
            PlayerPrefs.SetString(SaveId,JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        public static HangarProfile Load()
        {
            var result=new HangarProfile();
            string snapshot=PlayerPrefs.GetString(SaveId,PlayerPrefs.GetString("MechFront.Hangar.v2",""));
            if(!string.IsNullOrEmpty(snapshot))JsonUtility.FromJsonOverwrite(snapshot,result);
            result.Prepare();
            result.PrepareFinish();
            result.PrepareUpkeep();
            result.AdvanceBays();
            return result;
        }

        public void Select(int index)
        {
            selected=index;
            squad.Remove(index);
            squad.Insert(0,index);
            if(squad.Count>SlotCount) squad.RemoveAt(SlotCount);
            Save();
        }
    }
}
