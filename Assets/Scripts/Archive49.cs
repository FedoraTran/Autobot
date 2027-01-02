using System;
using UnityEngine;

namespace MechFront
{
    // The fields follow the importer's archive schema. No serialized Android code is executed.
#pragma warning disable 0649
    [Serializable] internal sealed class SuitSpec
    {
        public int weaponLevel,skillLevel,unlockMelee,shellType,firePerShoot;
        public bool store;
        public string portrait,meleeName,trail,skillTrail;
        public float minDistributionStand,minDistributionRun,maxDistributionStand,maxDistributionRun;
        public float distributionRecovery,distributionPlusPerBulletStand,distributionPlusPerBulletRun;
        public float shootInterval,drawSpeed,recoil,recoilRecover,cameraJumpY,boostY,rocketDistribution,skillMin;
        public float bladeTime,bladeReach,bladeDamage,bladeReady,bladeGap;
        public int skillTier,skillGen,skillQuality,skillPrice,mineNum;
        public float mineDistribution;
        public string skillInfo;
        internal SuitSpec WithSkill(SuitSpec source)
        {
            var copy=(SuitSpec)MemberwiseClone();
            copy.unlockSkill=source.unlockSkill;
            copy.skillType=source.skillType;
            copy.skillLevel=source.skillLevel;
            copy.skillName=source.skillName;
            copy.skillArt=source.skillArt;
            copy.skillTier=source.skillTier;
            copy.skillGen=source.skillGen;
            copy.skillQuality=source.skillQuality;
            copy.skillInfo=source.skillInfo;
            copy.skillPrice=source.skillPrice;
            copy.activeEn=source.activeEn;
            copy.lossEnPerSec=source.lossEnPerSec;
            copy.CTF_Drop=source.CTF_Drop;
            copy.rocketNum=source.rocketNum;
            copy.rocketFreq=source.rocketFreq;
            copy.rocketReload=source.rocketReload;
            copy.rocketVelocity=source.rocketVelocity;
            copy.rocketDistribution=source.rocketDistribution;
            copy.skillPower=source.skillPower;
            copy.skillRadius=source.skillRadius;
            copy.skillMin=source.skillMin;
            copy.skillTrail=source.skillTrail;
            copy.shieldDmgAbsorb=source.shieldDmgAbsorb;
            copy.shieldReduceVelocity=source.shieldReduceVelocity;
            copy.maintain=source.maintain;
            copy.radar=source.radar;
            copy.maxNum=source.maxNum;
            copy.mineNum=source.mineNum;
            copy.mineDistribution=source.mineDistribution;
            copy.developeTime=source.developeTime;
            copy.turretRange=source.turretRange;
            copy.turretDamage=source.turretDamage;
            copy.turretDelay=source.turretDelay;
            return copy;
        }
        // Set on the guns and swords of the reward chest only.
        public int armsTier,armsGen,armsQuality,edgeQuality,meleeLevel;
        public string meleeArt;
        internal SuitSpec WithGun(SuitSpec source)
        {
            var copy=(SuitSpec)MemberwiseClone();
            copy.unlockWeapon=source.unlockWeapon;
            copy.weaponName=source.weaponName;
            copy.weaponArt=source.weaponArt;
            copy.weaponLevel=source.weaponLevel;
            copy.model=source.model;
            copy.shot=source.shot;
            copy.crosshair=source.crosshair;
            copy.store=false;
            copy.armsQuality=source.armsQuality;
            copy.basicDamage=source.basicDamage;
            copy.shootSpeed=source.shootSpeed;
            copy.bulletPerShoot=source.bulletPerShoot;
            copy.effectiveRange=source.effectiveRange;
            copy.maximumRange=source.maximumRange;
            copy.minDistributionStand=source.minDistributionStand;
            copy.minDistributionRun=source.minDistributionRun;
            copy.maxDistributionStand=source.maxDistributionStand;
            copy.maxDistributionRun=source.maxDistributionRun;
            copy.distributionRecovery=source.distributionRecovery;
            copy.distributionPlusPerBulletStand=source.distributionPlusPerBulletStand;
            copy.distributionPlusPerBulletRun=source.distributionPlusPerBulletRun;
            copy.firePerShoot=source.firePerShoot;
            copy.shootInterval=source.shootInterval;
            copy.drawSpeed=source.drawSpeed;
            copy.recoil=source.recoil;
            copy.recoilRecover=source.recoilRecover;
            copy.cameraJumpY=source.cameraJumpY;
            copy.hot=source.hot;
            copy.hotPerAtk=source.hotPerAtk;
            copy.hotRecoverWait=source.hotRecoverWait;
            copy.hotRecover=source.hotRecover;
            copy.shellSpeed=source.shellSpeed;
            copy.shellType=source.shellType;
            copy.boostY=source.boostY;
            copy.trail=source.trail;
            copy.maxDamage=source.maxDamage;
            copy.minDamage=source.minDamage;
            copy.blastRange=source.blastRange;
            return copy;
        }
        internal SuitSpec WithBlade(SuitSpec source)
        {
            var copy=(SuitSpec)MemberwiseClone();
            copy.unlockMelee=source.unlockMelee;
            copy.meleeName=source.meleeName;
            copy.meleeArt=source.meleeArt;
            copy.meleeLevel=source.meleeLevel;
            copy.edgeQuality=source.armsQuality;
            copy.bladeTime=source.bladeTime;
            copy.bladeReach=source.bladeReach;
            copy.bladeDamage=source.bladeDamage;
            copy.bladeReady=source.bladeReady;
            copy.bladeGap=source.bladeGap;
            return copy;
        }
        internal string MeleeArt=>string.IsNullOrEmpty(meleeArt)?"icon_wp_mechk_1":meleeArt;
        public SuitSpec WithParts(LevelSpec stats)
        {
            var copy=(SuitSpec)MemberwiseClone();
            copy.hp=stats.hp; copy.armor=stats.armor; copy.velocity_base=stats.velocity_base;
            copy.maxEn=stats.maxEn; copy.enRecover=stats.enRecover; copy.legProtect=stats.legProtect;
            copy.weaponProtect=stats.weaponProtect; copy.repairSpeed=stats.repairSpeed;
            copy.Fit(stats.parts);
            return copy;
        }

        // Resistances are the share of damage that gets through, in percent. The body, the engine
        // and the armour plate each carry their own pair.
        [NonSerialized] internal float defence,cabinProtect,skillProtect;
        [NonSerialized] internal float bodyLive=100,bodyBlast=100,legLive=100,legBlast=100,armorLive=100,armorBlast=100;
        internal float Thickness=>defence+extraDefence;
        internal MechRules.Weapon Arms=>MechRules.Arms(unlockWeapon);
        internal MechRules.Skill Ability=>MechRules.Ability(unlockSkill);
        internal int BladeThrough=>MechRules.Pierce(unlockMelee);
        // The client shows the accuracy, recoil and fire rate of a part as bars only. Its guns keep the raw table values.
        private void Fit(int[] kit)
        {
            static float Share(int percent)=>percent>0?percent*.01f:1;
            defence=cabinProtect=skillProtect=0;
            foreach(int id in kit)
            {
                var part=UpgradeGear.Part(id);
                if(part==null)continue;
                defence+=part.defence;
                cabinProtect+=part.cabinProtect;
                skillProtect+=part.skillProtect;
                float live=part.ATKResistance>0?part.ATKResistance:100,blast=part.BombResistance>0?part.BombResistance:100;
                switch(part.slot)
                {
                    case 0:bodyLive=live;bodyBlast=blast;break;
                    case 1:legLive=live;legBlast=blast;break;
                    case 5:
                        hotRecover*=Share(part.percentCooldown);
                        bladeDamage*=Share(part.percentMeleeDmg);
                        break;
                    case 8:armorLive=live;armorBlast=blast;break;
                }
            }
        }
        // Damage holds up to the effective range and falls evenly to the table minimum at maximum range.
        internal float Fade(float metres)
        {
            if(metres<=effectiveRange || maximumRange<=effectiveRange || basicDamage<=0)return 1;
            return Mathf.Lerp(1,Arms.minDamage/basicDamage,Mathf.InverseLerp(effectiveRange,maximumRange,metres));
        }
        public int[] unlockPartsId;
        public int id,tier,level,unlockWeapon,unlockSkill,skillType,bulletPerShoot,rocketNum,maxNum,CTF_Drop,jetCount;
        public string name,body,model,weaponName,skillName,engine,warning,step,shot,crosshair,cabin,weaponArt,skillArt;
        public float hp,armor,velocity_base,maxEn,enRecover,legProtect,weaponProtect,repairSpeed,stepSeconds,danger;
        // Gun.mf_fp and mf_tp: one flash for every family of guns, 22 for the rockets.
        internal int Flash=>(unlockWeapon/100%10000) switch
        {
            8812 or 8815=>20,
            8811 or 8814 or 8821 or 8824 or 8831 or 8834=>21,
            8820 or 8826 or 8830 or 8836=>23,
            _=>19
        };
        // Cannon.type and Grenade.trailFx tell the families apart: automatic guns of 23 and 37 millimetres, field guns of
        // 90 and 120, howitzers. Item.resource names the shell, Grenade.blastEffect the explosion.
        internal string Shell=>string.IsNullOrEmpty(trail)?"PaoDan_LiuDan":shellType==2?"paodan_jianong":"paodan_jipao";
        internal string Blast=>trail switch
        {
            "P_JipaoDandao"=>"P_JipaoBomb01",
            "P_JipaoDandao01"=>"P_JipaoBomb",
            "P_JianongDandao"=>"P_RpgBombHigh",
            _=>"P_ElectricBallBOMB"
        };
        internal string SkillBlast=>skillType switch{2=>"P_HuojiandanBomb",6=>"P_XuanfuBomb",_=>"P_Dileibomb"};
        // Rockets burn out after two seconds. Other rounds stop at the weapon's maximum range.
        internal float FlightRange(float unit,bool rocket=false)=>(rocket?rocketVelocity*2:maximumRange)*unit;
        public float extraDefence;
        public float jetSpeed,jetDuration,jetDelay,basicDamage,shootSpeed,effectiveRange,maximumRange;
        public float activeEn,lossEnPerSec,hot,hotPerAtk,hotRecoverWait,hotRecover;
        public float shellSpeed,maxDamage,minDamage,blastRange,rocketFreq,rocketReload,rocketVelocity,skillPower,skillRadius;
        public float shieldDmgAbsorb,shieldReduceVelocity,maintain,radar,developeTime,turretRange,turretDamage,turretDelay;
    }

    [Serializable] internal sealed class LevelSpec
    {
        public int level,xp;
        public int[] parts;
        public float hp,armor,velocity_base,maxEn,enRecover,legProtect,weaponProtect,repairSpeed;
    }
    [Serializable] internal sealed class Plan
    {
        public int id,generation,needLevel,needEp,needGem,materialsPackID;
        public int[] needItem,needItemNum;
        public LevelSpec[] levels;
        public float height,radius;
    }
    [Serializable] internal sealed class Goods
    {
        public int id,shop,category,count,xp,ep,gold,gems,tier,gen,required;
        public string name,art;
        public int[] contents,amounts;
    }
    [Serializable] internal sealed class MatchSpec
    {
        public int id,mapId,gameMode,bulletTrack,maxTeamer,round,winKillCount,Occ_max_mech,CTF_Goal;
        public float ReadyTime,roundTime,rebornTime,rebornInvincibleTime,Locktime,Base_r,Occ_speed,Occ_inc,Total_time;
        public float CTF_Reload_Wait,CTF_Reload,CTF_ShowDelay,CTF_SaveTime,CTF_PickTime;
        // A hit interrupts capture work, unattended work keeps for Savetime, and the overtime fuse
        // starts at Plus_max and loses a second every Plus_dec seconds down to Plus_min.
        public float Hit_pause,Savetime,Plus_max,Plus_min,Plus_dec;
        public string title,mapName,scene;
        public int Stage => mapId switch {150=>0,151=>1,152=>2,153=>3,155=>4,158=>6,_=>5};
    }

    [Serializable] internal sealed class Hatch
    {
        public int id,maxNumber,gushNumber,totalNumber;
        public float[] pos;
        public int[] monsterIds,monsterRates;
        public float interval,delay;
    }
    [Serializable] internal sealed class ActionSpec
    {
        public int id,weight,type,damage;
        public string fireAct;
        public float power;
        // Of the ground troops, in metres and seconds: how far away it starts, the wind-up, the blow after it and the end, the
        // speed of a throw or a dash, the radius of the blow with the damage at its rim, and how far ahead a slam lands.
        public float range,ready,strike,span,speed,radius,least,ahead;
    }
    [Serializable] internal sealed class ActorSpec
    {
        public int id,actorid,killExp,killContent;
        public string name;
        public float hpBase,runSpeed,damage,atkRate,cdTime,reach,hitTime,size;
        public ActionSpec[] skills;
        public ActionSpec Pick()
        {
            int total=0;
            foreach(var action in skills) total+=action.weight;
            int roll=UnityEngine.Random.Range(0,total);
            foreach(var action in skills) if((roll-=action.weight)<0) return action;
            return skills[0];
        }
    }
    [Serializable] internal sealed class RaidLevel { public int id,exp,mechDmgRatio; }
    [Serializable] internal sealed class Summon
    {
        public int nest;
        public float[] pos;
        public float delay;
        public ActorSpec actor;
    }
    // What a score of the mission is worth, table ChallengeMode: the scores of the grades A, S and SS, the places of B to SS
    // on the bar of the reward window in percent, their pay, and the price of every card after the free ones.
    [Serializable] internal sealed class RaidPay
    {
        public int[] grades,marks,gold,xp,research,cardPrice;
        public int best,cardType,cardBack;
        internal static readonly string[] Names={"gradeB","gradeA","gradeS","gradeSS"};
        internal int Grade(long score)
        {
            int grade=grades.Length;
            while(grade>0 && score<grades[grade-1])grade--;
            return grade;
        }
        // The bar runs straight from one mark to the next and is full at the best score.
        internal float Share(long score)
        {
            if(score>=best)return 1;
            int grade=Grade(score);
            float from=grade==0?0:grades[grade-1],to=grade<grades.Length?grades[grade]:best;
            float low=marks[grade],high=grade+1<marks.Length?marks[grade+1]:100;
            return Mathf.Lerp(low,high,(score-from)/(to-from))*.01f;
        }
        // The first cards after the free ones cost the least. The last price stays.
        internal int Price(int paid)=>cardPrice[Mathf.Min(paid,cardPrice.Length-1)];
    }
    [Serializable] internal sealed class StoreRow
    {
        public int id,suit,gems,gold,limit,count;
        public string name,info;
    }
    // First-aid kits: the item, the seconds between two of them and what they cost.
    [Serializable] internal sealed class Remedy { public int item; public float wait; public StoreRow[] offers; }
    [Serializable] internal sealed class RewardCard
    {
        public int id,type,item,role,count,weight,show,days;
        public string name,art;
        internal static RewardCard Draw(int type)
        {
            int total=0;
            foreach(var card in Archive49.Data.cards)if(card.type==type)total+=card.weight;
            int roll=UnityEngine.Random.Range(0,total);
            foreach(var card in Archive49.Data.cards)
                if(card.type==type && (roll-=card.weight)<0)return card;
            throw new InvalidOperationException("Empty list of cards");
        }
    }
    [Serializable] internal sealed class RaidSpec
    {
        public int ruleId,mechId,endScore;
        public RaidPay purse;
        public Hatch[] hatches;
        public Summon[] summons;
        public ActorSpec[] actors,stages;
        public float[] thresholds;
        public int Count
        {
            get {int sum=0;foreach(var h in hatches) sum+=h.totalNumber;return sum;}
        }
    }

    [Serializable] internal sealed class Archive49
    {
        public SuitSpec[] roster,fits;
        public Goods[] goods;
        public Plan[] plans;
        public Goods Item(int id)=>Array.Find(goods,g=>g.id==id);
        public SuitSpec raidSuit;
        public SuitSpec[] storeSuits;
        public StoreRow[] store;
        public Remedy kit;
        public RewardCard[] cards;
        public MatchSpec[] matches;
        public RaidSpec[] raids;
        public RaidLevel[] pveLevels;
        public float critical,weakPoint;
        public static readonly Archive49 Data=JsonUtility.FromJson<Archive49>(Resources.Load<TextAsset>("Archive49/Rules").text);
        internal static MatchSpec Resolve(Mode mode,int map,int difficulty)
        {
            int code=mode switch {Mode.Control=>37,Mode.Elimination=>38,Mode.TeamBattle=>43,Mode.Crystal=>44,_=>47};
            MatchSpec fallback=null;
            foreach(var m in Data.matches)
            {
                if(m.gameMode!=code) continue;
                fallback??=m;
                if(code==47?m.id==Data.raids[difficulty].ruleId:m.Stage==map) return m;
            }
            return fallback ?? throw new InvalidOperationException("Unknown match type");
        }
    }
#pragma warning restore 0649
}
