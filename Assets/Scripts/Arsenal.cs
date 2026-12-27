using System;
using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // Guns and swords of the reward chest, the chest itself, labels, sale values and shop pages. The figures
    // come from the installed tables through Tools/import_arsenal.py.
#pragma warning disable 0649
    internal enum Ware { Other, Weapon, Skill, Part, Material, Experience, Pack, Paint }
    [Serializable] internal sealed class Listing
    {
        public int id,kind,quality,ep;
        public string title,image,sketch;
        public int[] tiers;
        internal Ware Kind=>(Ware)kind;
    }
    [Serializable] internal sealed class Offer { public int shop,id,page,gems,gold,count; }
    [Serializable] internal sealed class Chest { public int id; public int[] items,amounts,weights,shown; }
    [Serializable] internal sealed class Pay { public int rule,winGold,loseGold,winExp,loseExp; }
    [Serializable] internal sealed class Dial { public int id,damage,blast,rate,aim,steady,pierce,range; }
    [Serializable] internal sealed class Remark { public int id; public string text; }
    [Serializable] internal sealed class Arsenal
    {
        public SuitSpec[] guns,blades;
        public Listing[] labels;
        public Offer[] offers;
        public Chest[] chests;
        public Pay[] pay;
        public Dial[] dials;
        public int[] settings,combo;
        public Remark[] notes;

        private static Arsenal data;
        private static readonly Dictionary<int,SuitSpec> gunById=new(),bladeById=new();
        private static readonly Dictionary<int,Listing> labelById=new();
        private static readonly Dictionary<int,Dial> dialById=new();
        internal static Arsenal All
        {
            get
            {
                if(data!=null)return data;
                data=JsonUtility.FromJson<Arsenal>(Resources.Load<TextAsset>("Combat760/Arsenal").text);
                gunById.Clear();
                bladeById.Clear();
                labelById.Clear();
                dialById.Clear();
                foreach(var g in data.guns)gunById.Add(g.unlockWeapon,g);
                foreach(var b in data.blades)bladeById.Add(b.unlockMelee,b);
                foreach(var l in data.labels)labelById.Add(l.id,l);
                foreach(var d in data.dials)dialById.Add(d.id,d);
                return data;
            }
        }
        private static T Find<T>(Dictionary<int,T> rows,int id) where T:class=>All!=null && rows.TryGetValue(id,out var row)?row:null;
        // Only guns outside the level and shop lists live here.
        internal static SuitSpec Gun(int id)=>Find(gunById,id);
        internal static SuitSpec Blade(int id)=>Find(bladeById,id);
        internal static Listing Item(int id)=>Find(labelById,id);
        internal static Dial Reading(int arm)=>Find(dialById,arm);
        internal static Pay Purse(int rule)=>Array.Find(All.pay,p=>p.rule==rule);
        internal static string Note(int skill)=>Array.Find(All.notes,n=>n.id==skill)?.text??"";
        // Points for the n-th kill since the last loss, on top of the ten of every kill.
        internal static int Combo(int streak)=>All.combo[Mathf.Clamp(streak,0,All.combo.Length-1)];
        internal static Texture2D Sketch(int arm)
        {
            string key=Item(arm)?.sketch;
            return string.IsNullOrEmpty(key)?null:Resources.Load<Texture2D>("Combat760/UI/Sketch/"+key);
        }

        // One weighted draw. The weights of both lists add up to 50,000.
        internal static (int id,int count) Draw(int list)
        {
            var chest=Array.Find(All.chests,c=>c.id==list);
            int sum=0;
            foreach(int w in chest.weights)sum+=w;
            int roll=UnityEngine.Random.Range(0,sum);
            for(int i=0;i<chest.items.Length;i++)
                if((roll-=chest.weights[i])<0)return (chest.items[i],chest.amounts[i]);
            throw new InvalidOperationException("Empty reward list");
        }
    }
#pragma warning restore 0649

    // What the result page shows: the purse and up to two chest draws.
    internal sealed class Spoils
    {
        internal int gold,xp,supply,left;
        internal bool rewarded;
        // Of the mission: the grade of the score, the free cards, the research points and the records.
        internal int grade,cards,research,honour;
        internal bool careerBest,weekBest;
        internal (int id,int count) fighter,winner;
        // Experience of every mech that fought.
        internal readonly Dictionary<int,int> learned=new();
    }
    // Time and losses of one mech in the match.
    internal sealed class Duty { internal float seconds; internal int deaths; }

    internal sealed partial class HangarProfile
    {
        // Every setting holds six mechs and three cores. The first one is free.
        [Serializable] public sealed class Setting
        {
            public List<int> mechs=new();
            public int[] cores=new int[3];
        }
        public List<Setting> settings=new();
        public int setting;
        public int[] edge=new int[16];
        public int points;
        // The match hall counts twelve rewarded rounds a day.
        internal const int DailyRewards=12;
        public int rewarded;
        public string rewardDay="";
        private static string Today=>DateTime.Now.ToString("yyyyMMdd");
        internal int RewardsLeft=>rewardDay==Today?Mathf.Max(0,DailyRewards-rewarded):DailyRewards;

        private void PrepareArsenal()
        {
            if(edge==null || edge.Length!=16)Array.Resize(ref edge,16);
            settings??=new List<Setting>();
            if(settings.Count==0)settings.Add(new Setting());
            if(settings.Count>Arsenal.All.settings.Length)settings.RemoveRange(Arsenal.All.settings.Length,settings.Count-Arsenal.All.settings.Length);
            foreach(var row in settings)
            {
                row.mechs??=new List<int>();
                row.mechs.RemoveAll(id=>id<0 || id>=Chassis.Standard.Length);
                if(row.cores==null || row.cores.Length!=3)Array.Resize(ref row.cores,3);
            }
            setting=Mathf.Clamp(setting,0,settings.Count-1);
            StoreSetting();
        }
        // The lineup and the cores in use stay in their own fields. A setting is a copy of both.
        private void StoreSetting()
        {
            settings[setting].mechs=new List<int>(squad);
            settings[setting].cores=(int[])coreSockets.Clone();
        }
        internal List<int> Lineup(int index)=>index==setting?squad:settings[index].mechs;
        internal int[] Sockets(int index)=>index==setting?coreSockets:settings[index].cores;
        internal void SetLineup(int index,List<int> mechs)
        {
            var target=Lineup(index);
            var copy=new List<int>(mechs);
            target.Clear();
            target.AddRange(copy);
            Save();
        }
        internal string UnlockSetting()
        {
            var prices=Arsenal.All.settings;
            if(settings.Count>=prices.Length)return "Every setting is open";
            int price=prices[settings.Count];
            if(gems<price)return "Not enough diamonds";
            gems-=price;
            settings.Add(new Setting());
            Save();
            return "Setting "+settings.Count+" unlocked";
        }
        internal bool UseSetting(int index)
        {
            if(index==setting || index<0 || index>=settings.Count || settings[index].mechs.Count==0)return false;
            StoreSetting();
            setting=index;
            squad=new List<int>(settings[index].mechs);
            coreSockets=(int[])settings[index].cores.Clone();
            selected=squad[0];
            Save();
            return true;
        }

        // The reward lists are named after the generation of their items, and a lineup of first-generation
        // mechs shows a rating of 1 in the client.
        internal int Rating(int index)
        {
            var mechs=Lineup(index);
            if(mechs.Count==0)return 1;
            int sum=0;
            foreach(int id in mechs)sum+=Advanced(id)?2:1;
            return Mathf.Max(1,sum/mechs.Count);
        }

        // The mechs that may carry an item of the depot, and the reason if one of them cannot mount it yet.
        internal List<int> Carriers(int id)
        {
            var list=new List<int>();
            var arm=Arsenal.Gun(id)??Arsenal.Blade(id);
            var ability=UpgradeGear.Skill(id);
            var part=UpgradeGear.Part(id);
            for(int i=0;i<Chassis.Standard.Length;i++)
                if(FitsGun(i,arm) || FitsSkill(i,ability) || part!=null && Compatible(i,part.tier,part.gen) ||
                    Array.Exists(DB.fits,s=>s.id==DB.roster[Record(i)].id && s.unlockWeapon==id))list.Add(i);
            return list;
        }
        internal string Mount(int i,int id)
        {
            var part=UpgradeGear.Part(id);
            if(part!=null)return FitPart(i,part.slot,id)?"":"Requires Lv."+PartLevel(i,part);
            var worn=Equipped(i);
            bool blade=Arsenal.Blade(id)!=null,skill=UpgradeGear.Skill(id)!=null;
            var spec=Resolve(i,blade || skill?worn.unlockWeapon:id,skill?id:worn.unlockSkill,blade?id:worn.unlockMelee);
            if(spec==null)return "This mech cannot carry it";
            return Equip(i,spec)?"":"Requires Lv."+(blade?spec.meleeLevel:skill?spec.skillLevel:spec.weaponLevel);
        }
        internal bool FitsGun(int i,SuitSpec gun)=>gun!=null && Compatible(i,gun.armsTier,gun.armsGen);
        internal List<SuitSpec> Blades(int i)
        {
            var worn=Equipped(i);
            var original=DB.roster[Record(i)];
            var list=new List<SuitSpec>{Resolve(i,worn.unlockWeapon,worn.unlockSkill,original.unlockMelee)};
            foreach(var blade in Arsenal.All.blades)
                if(blade.unlockMelee!=original.unlockMelee && FitsGun(i,blade) && Quantity(blade.unlockMelee)>0)
                    list.Add(Resolve(i,worn.unlockWeapon,worn.unlockSkill,blade.unlockMelee));
            return list;
        }

        // Pays for a row of the shop pages.
        internal string Buy(Offer offer,int copies=1)
        {
            var item=Arsenal.Item(offer.id);
            bool single=item.Kind is Ware.Weapon or Ware.Skill or Ware.Paint;
            if(single)copies=1;
            if(single && Owned(offer.id))return "Already owned";
            if(!single && DB.Item(offer.id)!=null)return Purchase(offer.id,copies);
            if(gold<offer.gold*copies)return "Not enough gold";
            if(gems<offer.gems*copies)return "Not enough diamonds";
            gold-=offer.gold*copies;
            gems-=offer.gems*copies;
            if(item.Kind==Ware.Paint)OwnPaint(offer.id);
            else Add(offer.id,offer.count*copies);
            Save();
            return "Received   /   "+item.title;
        }
        internal bool Owned(int id)
        {
            for(int i=0;i<Armory.Patterns.Count;i++)if(Armory.Patterns[i].id==id)return (ownedCoats&(1<<i))!=0;
            for(int i=0;i<Armory.Emblems.Count;i++)if(Armory.Emblems[i].id==id)return (ownedBadges&(1<<i))!=0;
            return Quantity(id)>0;
        }
        private void OwnPaint(int id)
        {
            for(int i=0;i<Armory.Patterns.Count;i++)if(Armory.Patterns[i].id==id)ownedCoats|=1<<i;
            for(int i=0;i<Armory.Emblems.Count;i++)if(Armory.Emblems[i].id==id)ownedBadges|=1<<i;
        }

        // The depot pays the table's exchange points for every piece.
        internal int Sell(Dictionary<int,int> lots)
        {
            long sum=0;
            foreach(var lot in lots)
            {
                int count=Mathf.Min(lot.Value,Quantity(lot.Key));
                if(count<=0)continue;
                Add(lot.Key,-count);
                sum+=(long)count*(Arsenal.Item(lot.Key)?.ep??0);
            }
            int earned=(int)Math.Min(sum,999_999_999-enhancement);
            enhancement+=earned;
            Save();
            return earned;
        }
        internal bool Fitted(int part)=>Array.IndexOf(chosenParts,part)>=0;
        internal bool Mounted(int arm)=>Array.IndexOf(primary,arm)>=0 || Array.IndexOf(ability,arm)>=0 || Array.IndexOf(edge,arm)>=0;
    }
}
