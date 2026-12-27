using System;
using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // The order follows hitPartId 1 to 7 in the DamageCoefficient table. The last entry is the
    // force shield: recorded matches charge it 0.6 of a round's damage before its own resistances.
    internal enum HitPart { Head, Chest, Belly, Leg, Arm, Body, Shield }
    // One durability pool for each of the four broken-part icons in the original combat panel.
    internal enum Module { Weapon, Legs, Skill, Cockpit }
    internal enum SupplyType { Health, Armor, Energy }

    // A single hit before the target's resistances.
    internal enum Means { Gun, Blade, Skill }
    internal struct Hit
    {
        public float Live,Blast,Drain;
        public int Through;
        public HitPart Part;
        public Vector3 From;
        // The tool shown in the kill list.
        public Means By;
        public static HitPart Locate(string bone)
        {
            if(string.IsNullOrEmpty(bone))return HitPart.Body;
            if(bone.Contains("Head"))return HitPart.Head;
            if(bone.Contains("UpperArm") || bone.Contains("Forearm"))return HitPart.Arm;
            if(bone.Contains("Thigh") || bone.Contains("Calf") || bone.Contains("HorseLink"))return HitPart.Leg;
            return bone.EndsWith("Spine1",StringComparison.Ordinal)?HitPart.Chest:
                bone.EndsWith("Spine",StringComparison.Ordinal)?HitPart.Belly:HitPart.Body;
        }
    }

#pragma warning disable 0649
    // Rule tables of build 760 that describe MECH combat. Tools/import_mech_rules.py writes the file.
    [Serializable] internal sealed class MechRules
    {
        [Serializable] internal sealed class Weapon
        {
            public int id,through,bomb;
            // An overheated gun fires again once its heat has fallen below the share called cool.
            public float minDamage,atk,blast,gap,cool=1;
            // Degrees that a shot kicks the view, the box that holds the kick, and degrees per second on the way back.
            // An automatic gun (burst) comes back only when the trigger is released.
            public float jumpX,jumpY,boxH,boxL,settle,retract;
            public bool burst;
            // Radius of the pellets of one shell, in pixels of the crosshair.
            public float grape;
        }
        [Serializable] internal sealed class Blade { public int id,through; }
        [Serializable] internal sealed class Skill
        {
            public int id;
            public float atk,blast,absorb,shieldAtk,shieldBlast,shieldSpread,width,height,raise,emp,thrust;
            // Seconds to climb to the hovering height and to come down again.
            public float lift,land;
            // Share of the energy regeneration that is left with the skill mounted. Only turrets are below one.
            public float regen=1;
            public Barbette turret;
        }
        // A thrown turret from the Battery, Attitude and Gun rows of its skill. A zero hp marks a skill without one.
        [Serializable] internal sealed class Barbette
        {
            public int hp,armor,thickness,through,bomb,model;
            public float damage,atk,blast,interval,burst,seek,setup,fan,rise,range;
            public float life,unfold,speed,flight,heal,cost,ring;
        }
        [Serializable] internal sealed class Jet { public int mech,maker; public float recover; }
        [Serializable] internal sealed class Stage
        {
            public int stage;
            public float unit,turn,half;
            public bool square;
            public Vector3 point,blue,amber;
            public Vector3[] supplies;
        }
        [Serializable] internal sealed class Special { public Vector3 at; public float interval; public int[] kinds,rates; }
        [Serializable] internal sealed class Supply { public int rule; public float interval; public int[] kinds,rates; public Special[] specials; }
        [Serializable] internal sealed class Box { public int id,type; public float value,life,reach; }
        [Serializable] internal sealed class Upkeep { public int max,perMinute,perDeath,points,seconds; public float gold,gems; }
        // The weight is the share of the matches that the server deals out of this rule.
        [Serializable] internal sealed class Purse { public int rule,win,lose,weight; }

        public float[] parts;
        public Weapon[] weapons;
        public Blade[] blades;
        public Skill[] skills;
        public Jet[] jets;
        public Stage[] stages;
        public Supply[] supplies;
        public Box[] boxes;
        public Upkeep upkeep;
        public Purse[] rewards;

        // Metres per second squared on every MECH map.
        internal const float Gravity=10;
        // A fresh deployment starts charged. A respawn or a repick starts at this share of maximum energy.
        internal const float RespawnEnergy=.3f;
        // Fitted to frame-by-frame readings of five recorded matches, stock Titan and stock Hunter among them.
        // Every sample agrees within 1.5 percent. Logs/Mechanics-0.13.0.md lists them.
        internal const float Pierced=.75f,Deflected=.3f,WearStep=.0038f;
        internal const float Cracked=.7f,Wrecked=.1f;

        private static MechRules data;
        private static readonly Dictionary<int,Weapon> weaponById=new();
        private static readonly Dictionary<int,Skill> skillById=new();
        private static readonly Weapon Unarmed=new(){minDamage=10,atk=1,blast=1,gap=1,settle=10,boxH=1,boxL=1};
        private static readonly Skill Plain=new(){atk=1,blast=1};
        internal static MechRules Data
        {
            get
            {
                if(data!=null)return data;
                data=JsonUtility.FromJson<MechRules>(Resources.Load<TextAsset>("Combat760/Mechanics").text);
                weaponById.Clear();
                skillById.Clear();
                foreach(var w in data.weapons)weaponById.Add(w.id,w);
                foreach(var s in data.skills)skillById.Add(s.id,s);
                return data;
            }
        }
        internal float Part(HitPart part)=>parts[(int)part];
        internal static Weapon Arms(int id)=>Data!=null && weaponById.TryGetValue(id,out var w)?w:Unarmed;
        internal static Skill Ability(int id)=>Data!=null && skillById.TryGetValue(id,out var s)?s:Plain;
        internal static int Pierce(int blade)=>Array.Find(Data.blades,b=>b.id==blade)?.through??0;
        internal static float JetRecover(int mech)=>Array.Find(Data.jets,j=>j.mech==mech)?.recover??0;
        internal static Stage Field(int map)=>Array.Find(Data.stages,s=>s.stage==map);
        // Lava Base has no row of its own. Its scenery measures half a unit per metre.
        internal static float Unit(int map)=>Field(map)?.unit??.5f;
        internal static Supply Supplies(int rule)=>Array.Find(Data.supplies,s=>s.rule==rule);
        internal static Box Crate(int id)=>Array.Find(Data.boxes,b=>b.id==id);
        internal static Purse Reward(int rule)=>Array.Find(Data.rewards,r=>r.rule==rule);

        // Share of a round that still reaches the hull behind a standing plate.
        internal static float Pass(float through,float thickness)=>
            through>=thickness?Pierced:Deflected*through/thickness;
        // Armour spent by the same round. A better penetrator wears the plate faster.
        internal static float Wear(float through,float thickness)=>Mathf.Max(0,1+WearStep*(through-thickness));

        // The armour plate supplies both resistances. The pairs of the body, the engine and the equipment
        // protect only the durability of their own module.
        internal static void Resolve(in Hit hit,SuitSpec suit,float armor,out float wear,out float damage)=>
            Penetrate(hit,suit.armorLive*.01f,suit.armorBlast*.01f,suit.Thickness,armor,out wear,out damage);
        internal static void Penetrate(in Hit hit,float liveShare,float blastShare,float thickness,float armor,out float wear,out float damage)
        {
            float live=hit.Live*Data.Part(hit.Part)*liveShare;
            // Explosions ignore the armour and answer only to blast proofing.
            damage=hit.Blast*blastShare;
            wear=0;
            if(armor<=0){damage+=live;return;}
            damage+=live*Pass(hit.Through,thickness);
            wear=live*Wear(hit.Through,thickness);
        }

        // Energy spent by a raised shield to stop the same hit.
        internal static float ShieldCost(in Hit hit,Skill shield)=>
            Data.Part(HitPart.Shield)*shield.absorb*(hit.Live*shield.shieldAtk+hit.Blast*shield.shieldBlast);
    }
#pragma warning restore 0649
}
