using System;
using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
#pragma warning disable 0649
    [Serializable] internal sealed class GearPart
    {
        public int id,tier,gen,level,slot,quality;
        public bool advanced;
        public string title,art;
        public int hp,armor,velocity_base,maxEn,enRecover,legProtect,weaponProtect,repairSpeed;
        public int defence,cabinProtect,skillProtect,ATKResistance,BombResistance;
        public int moveDistribution,shootDistribution,standDistribution,shootRecoil;
        public int percentShootSpeed,percentCooldown,percentMeleeDmg;
        public int floatDistribution,shieldDistribution,turnDistribution;
        internal string Summary=>slot switch
        {
            0=>$"Body HP   {hp}       Cockpit durability   {cabinProtect}",
            1=>$"Speed   {velocity_base/20f:0.#}       Leg durability   {legProtect}",
            2=>$"Move accuracy   {moveDistribution}       Shooting accuracy   {turnDistribution}",
            3=>$"Accuracy   {standDistribution}       Diffusion reduced   {shootDistribution}       Recoil reduced   {shootRecoil}",
            4=>$"Weapon durability   {weaponProtect}       Shooting rate up   {100-percentShootSpeed}",
            5=>$"Weapon cooling   {percentCooldown-100}       DMG up   {percentMeleeDmg-100}",
            6=>$"Energy   {maxEn}       Recovery   {enRecover}/s       Skill durability   {skillProtect}",
            7=>$"Parts repair   {repairSpeed}/s",
            _=>$"Armor   {armor}       Thickness   {defence}       Live fire   {ATKResistance}%       Blast   {BombResistance}%"
        };
    }

    [Serializable] internal sealed class SkillMovement
    {
        public int id;
        public float boostVelocity_base,boostRise,hotRatio,velocityBar,riseBar,boostActiveTime,meleebuff,fade,appear;
    }
    [Serializable] internal sealed class HitShape
    {
        public string bone;
        public Vector3 center,size;
        public float radius,height;
        public int direction;
    }
    [Serializable] internal sealed class HitLayout
    {
        public string body;
        public HitShape[] shapes;
    }
    [Serializable] internal sealed class UpgradeGear
    {
        public CoreChip[] cores;
        public GearPart[] parts;
        public SuitSpec[] skills;
        public HitLayout[] hits;
        public SkillMovement[] mobility;
        internal static SkillMovement Movement(int id)=>Array.Find(data.mobility,x=>x.id==id);
        private static readonly UpgradeGear data=JsonUtility.FromJson<UpgradeGear>(Resources.Load<TextAsset>("Combat760/Extra").text);
        private static readonly Dictionary<int,GearPart> byId=new();
        static UpgradeGear()
        {
            foreach(var p in data.parts)byId.Add(p.id,p);
        }
        internal static UpgradeGear All=>data;
        internal static GearPart Part(int id)=>byId.TryGetValue(id,out var p)?p:null;
        internal static SuitSpec Skill(int id)=>Array.Find(data.skills,s=>s.unlockSkill==id);
    }
#pragma warning restore 0649

    internal sealed partial class HangarProfile
    {
        public int[] chosenParts=new int[144];
        private bool Compatible(int i,int tier,int generation)=>
            tier==DB.roster[Record(i)].tier && generation<=(Advanced(i)?2:1);
        internal bool FitsSkill(int i,SuitSpec s)=>s!=null && Compatible(i,s.skillTier,s.skillGen);
        internal SuitSpec Resolve(int i,int weapon,int skill,int blade=0)
        {
            var original=DB.roster[Record(i)];
            var extra=UpgradeGear.Skill(skill);
            if(extra!=null && !FitsSkill(i,extra))return null;
            var gun=Arsenal.Gun(weapon);
            if(gun!=null && !FitsGun(i,gun))return null;
            var sword=blade==0 || blade==original.unlockMelee?null:Arsenal.Blade(blade);
            if(blade!=0 && blade!=original.unlockMelee && (sword==null || !FitsGun(i,sword)))return null;
            int key=extra==null?skill:original.unlockSkill,tool=gun==null?weapon:original.unlockWeapon;
            var source=Array.Find(DB.fits,s=>s.id==original.id && s.unlockWeapon==tool && s.unlockSkill==key);
            if(source==null)return null;
            if(extra!=null)source=source.WithSkill(extra);
            if(gun!=null)source=source.WithGun(gun);
            return sword==null?source:source.WithBlade(sword);
        }
        internal List<SuitSpec> Options(int i,bool weapons,bool includeOffers)
        {
            var chosen=Equipped(i);
            var list=new List<SuitSpec>();
            var original=DB.roster[Record(i)];
            foreach(var s in DB.fits)
            {
                if(s.id!=original.id)continue;
                if(weapons && s.unlockSkill==original.unlockSkill)
                    list.Add(Resolve(i,s.unlockWeapon,chosen.unlockSkill,chosen.unlockMelee));
                if(!weapons && s.unlockWeapon==original.unlockWeapon)
                    list.Add(Resolve(i,chosen.unlockWeapon,s.unlockSkill,chosen.unlockMelee));
            }
            if(weapons)
            {
                foreach(var gun in Arsenal.All.guns)
                    if(FitsGun(i,gun) && Quantity(gun.unlockWeapon)>0)
                        list.Add(Resolve(i,gun.unlockWeapon,chosen.unlockSkill,chosen.unlockMelee));
            }
            else
            {
                foreach(var s in UpgradeGear.All.skills)
                    if(FitsSkill(i,s) && ((includeOffers && s.skillPrice>0) || Quantity(s.unlockSkill)>0))
                        list.Add(Resolve(i,chosen.unlockWeapon,s.unlockSkill,chosen.unlockMelee));
            }
            return list;
        }
        internal bool BuyAbility(int i,int code)
        {
            var s=UpgradeGear.Skill(code);
            if(!FitsSkill(i,s) || s.skillPrice<=0 || gems<s.skillPrice || Quantity(code)>0 || Level(i)<s.skillLevel)return false;
            gems-=s.skillPrice;
            Add(code,1);
            Save();
            return true;
        }
        internal int GrantGear()
        {
            int count=0;
            void Grant(int id){if(Quantity(id)==0){Add(id,1);count++;}}
            foreach(var p in UpgradeGear.All.parts)if(p.advanced)Grant(p.id);
            foreach(var s in UpgradeGear.All.skills)if(s.skillPrice==0)Grant(s.unlockSkill);
            foreach(var g in Arsenal.All.guns)Grant(g.unlockWeapon);
            foreach(var b in Arsenal.All.blades)if(b.unlockMelee%100>1 && b.unlockMelee%100!=7)Grant(b.unlockMelee);
            if(count>0)Save();
            return count;
        }
        internal int PartLevel(int i,GearPart part)
        {
            if(part.advanced)return Compatible(i,part.tier,part.gen)?part.level:int.MaxValue;
            foreach(var level in DB.plans[Record(i)].levels)
                if(level.parts[part.slot]==part.id)return level.level;
            return int.MaxValue;
        }
        internal List<GearPart> PartOptions(int i,int slot)
        {
            var list=new List<GearPart>();
            foreach(var level in DB.plans[Record(i)].levels)
            {
                var part=UpgradeGear.Part(level.parts[slot]);
                if(!list.Contains(part))list.Add(part);
            }
            foreach(var part in UpgradeGear.All.parts)
                if(part.slot==slot && part.advanced && Compatible(i,part.tier,part.gen))list.Add(part);
            return list;
        }
        private bool CanFit(int i,int slot,GearPart part)=>part!=null && part.slot==slot &&
            PartLevel(i,part)<=Level(i) && (!part.advanced || Quantity(part.id)>0);
        internal bool FitPart(int i,int slot,int id)
        {
            if(slot<0 || slot>=9 || !CanFit(i,slot,UpgradeGear.Part(id)))return false;
            chosenParts[Record(i)*9+slot]=id==Standard(i).parts[slot]?0:id;
            Save();
            return true;
        }
        internal LevelSpec Stats(int i)
        {
            var standard=Standard(i);
            int offset=Record(i)*9;
            int[] ids=null;
            for(int slot=0;slot<9;slot++)
            {
                int id=chosenParts[offset+slot];
                if(id==0 || !CanFit(i,slot,UpgradeGear.Part(id)))continue;
                ids??=(int[])standard.parts.Clone();
                ids[slot]=id;
            }
            if(ids==null)return standard;
            var result=new LevelSpec{parts=ids,level=standard.level,xp=standard.xp};
            foreach(int key in ids)
            {
                var p=UpgradeGear.Part(key);
                result.hp+=p.hp;result.armor+=p.armor;result.velocity_base+=p.velocity_base;
                result.maxEn+=p.maxEn;result.enRecover+=p.enRecover;result.legProtect+=p.legProtect;
                result.weaponProtect+=p.weaponProtect;result.repairSpeed+=p.repairSpeed;
            }
            return result;
        }
    }
}
