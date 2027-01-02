using UnityEngine;

namespace MechFront
{
    internal sealed partial class DragonRaid
    {
        private int burstLeft;
        private float burstDelay;
        private Intruder deviceLock;
        private float LevelMultiplier=>Archive49.Data.pveLevels[raidLevel].mechDmgRatio*.01f;

        // The raid table only describes its loaner suit. Convert the garage power scale
        // once using the two stock Gatling-3 entries, preserving differences between builds.
        private static readonly SuitSpec Baseline=Chassis.Standard[2].Spec;
        private static readonly float PrimaryScale=Chassis.Raid.Spec.basicDamage*Baseline.shootSpeed/
            (Baseline.basicDamage*Chassis.Raid.Spec.shootSpeed);
        private static readonly float SkillScale=Chassis.Raid.Spec.skillPower/Baseline.skillPower;

        private float PrimaryPower()
        {
            // Resolve all pellets from one trigger pull as a single raid damage number.
            float fireControl=game.Pilot.Profile.ShotDamage/Mathf.Max(1,Suit.basicDamage);
            return (Suit.basicDamage+Suit.maxDamage)*fireControl*Mathf.Max(1,Suit.bulletPerShoot)*PrimaryScale;
        }

        internal void UseSkill(Vector3 from,Vector3 aim)
        {
            var pilot=game.Pilot;
            if(!pilot.Alive || pilot.UsingBlade || barrage>0)return;
            if(Suit.skillType==2){StartBarrage();return;}
            if(!pilot.Special())return;
            burstLeft=0;
            game.Deploy(pilot,from,aim);
        }

        private void AdvancePrimary(float dt,Vector3 from,Vector3 aim,bool trigger)
        {
            var pilot=game.Pilot;
            if(pilot.BladeEquipped || pilot.UsingSkill || pilot.Broken(Module.Weapon))
            {
                burstLeft=0;
                return;
            }
            if(burstLeft>0)
            {
                burstDelay-=dt;
                if(burstDelay>0)return;
                Fire(from,aim,false);
                burstDelay+=Suit.shootInterval;
                burstLeft--;
                return;
            }
            if(!trigger || !pilot.Primary())return;
            Fire(from,aim,false);
            burstLeft=Mathf.Max(0,Suit.firePerShoot-1);
            burstDelay=Suit.shootInterval;
            if(pilot.Overheated)game.Sound(Suit.shot.Replace("_fire","_overheat"),.3f);
        }

        private void HitDragon(int damage,bool weakSpot,Vector3 point)
        {
            if(game.Dragon.Defeated)return;
            DamageScore+=Mathf.RoundToInt(Mathf.Min(damage,game.Dragon.Health));
            game.Dragon.Hit(damage,false);
            game.RaidImpact(damage,weakSpot,point);
            if(!game.Dragon.Defeated)return;
            TimeScore=300*Mathf.FloorToInt(566+game.Clock);
            game.Sound("dragon_death");
            game.RaidKill();
            Tally();
            ClearOrbs();
            Extinguish();
        }

        // Deployables in the raid track the wave actors and the boss, which are
        // animated separately from the PvP player list.
        internal Vector3? DeviceTarget(Vector3 at,float range)
        {
            deviceLock=null;
            float limit=range*range;
            foreach(var enemy in enemies)
            {
                float distance=(enemy.Center-at).sqrMagnitude;
                if(distance>=limit || Physics.Linecast(at,enemy.Center,1<<10,QueryTriggerInteraction.Ignore))continue;
                deviceLock=enemy;
                limit=distance;
            }
            if(deviceLock!=null || !DragonBorn || game.Dragon.Defeated)return deviceLock?.Center;
            var center=game.Dragon.Root.position;
            return (center-at).sqrMagnitude<range*range?center:null;
        }

        internal void TriggerMine(Vector3 at,SuitSpec device)
        {
            int damage=Mathf.RoundToInt(device.skillPower*SkillScale*LevelMultiplier);
            float range=Mathf.Max(device.radar,device.skillRadius)*game.Pilot.Unit*1.6f;
            game.Burst(at,device.SkillBlast);
            if(DragonBorn && (game.Dragon.Root.position-at).sqrMagnitude<=range*range)
                HitDragon(damage,false,game.Dragon.Root.position);
            for(int i=enemies.Count-1;i>=0;i--)
            {
                var enemy=enemies[i];
                if((enemy.Center-at).sqrMagnitude>range*range)continue;
                game.RaidImpact(damage,false,enemy.Center);
                Strike(enemy,damage);
            }
        }

        internal void TurretHit(Vector3 at,SuitSpec device)
        {
            int damage=Mathf.RoundToInt(device.turretDamage*(Chassis.Loan(device.id)!=null?1:SkillScale)*LevelMultiplier);
            if(deviceLock!=null && enemies.Contains(deviceLock))
            {
                game.RaidImpact(damage,false,at);
                Strike(deviceLock,damage);
            }
            else if(DragonBorn)HitDragon(damage,false,at);
            deviceLock=null;
        }
    }
}
