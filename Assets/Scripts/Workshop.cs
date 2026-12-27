using System;
using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    internal sealed partial class HangarProfile
    {
        [Serializable] public sealed class Stack { public int id,quantity; }
        public List<Stack> inventory=new();
        public int[] primary=new int[16],ability=new int[16];
        public int enhancement;
        public bool migrated;
        private static Archive49 DB=>Archive49.Data;
        internal int Record(int i)=>2*i+(Advanced(i)?1:0);
        internal Plan Recipe(int i)=>DB.plans[2*i+1];
        internal LevelSpec Standard(int i)=>DB.plans[Record(i)].levels[Level(i)-1];
        public int Level(int i)
        {
            var levels=DB.plans[Record(i)].levels;
            int n=1;
            while(n<levels.Length && xp[i]>=levels[n].xp)n++;
            return n;
        }
        public int Quantity(int id)=>inventory.Find(item=>item.id==id)?.quantity??0;
        private void Add(int id,int count)
        {
            var entry=inventory.Find(item=>item.id==id);
            if(entry==null){entry=new Stack{id=id};inventory.Add(entry);}
            entry.quantity+=count;
        }
        internal void Prepare()
        {
            inventory??=new List<Stack>();
            if(primary==null || primary.Length!=16)Array.Resize(ref primary,16);
            if(ability==null || ability.Length!=16)Array.Resize(ref ability,16);
            if(chosenParts==null || chosenParts.Length!=144)Array.Resize(ref chosenParts,144);
            if(coreSockets==null || coreSockets.Length!=3)Array.Resize(ref coreSockets,3);
            PrepareArsenal();
            if(migrated)return;
            int[] prior={3001,3010,2004,2007,2001,2005,2006,2008};
            for(int i=0;i<prior.Length && i<stock.Length;i++)Add(prior[i],stock[i]);
            for(int i=0;i<8;i++)
            {
                int old=Mathf.Min(30,1+xp[i]/100);
                xp[i]=Math.Max(xp[i],DB.plans[Record(i)].levels[old-1].xp);
            }
            migrated=true;
        }
        internal SuitSpec Equipped(int i)
        {
            int slot=Record(i);
            var original=DB.roster[slot];
            int w=primary[slot]==0?original.unlockWeapon:primary[slot];
            int s=ability[slot]==0?original.unlockSkill:ability[slot];
            int e=edge[slot]==0?original.unlockMelee:edge[slot];
            // A sold or locked piece falls back to the stock one without touching the others.
            bool Ready(int gun,int skill,int blade)=>Available(i,Resolve(i,gun,skill,blade));
            if(!Ready(w,original.unlockSkill,original.unlockMelee))w=original.unlockWeapon;
            if(!Ready(original.unlockWeapon,s,original.unlockMelee))s=original.unlockSkill;
            if(!Ready(original.unlockWeapon,original.unlockSkill,e))e=original.unlockMelee;
            var spec=Resolve(i,w,s,e).WithParts(Stats(i));
            ApplyCores(spec);
            ApplyFinish(spec,i);
            if(Worn(i))
            {
                spec.hp=Mathf.Round(spec.hp*WornShare);
                spec.armor=Mathf.Round(spec.armor*WornShare);
            }
            return spec;
        }
        internal bool Available(int index,SuitSpec s)
        {
            if(s==null || s.id!=DB.roster[Record(index)].id)return false;
            var valid=Resolve(index,s.unlockWeapon,s.unlockSkill,s.unlockMelee);
            int lv=Level(index);
            return valid!=null && lv>=valid.weaponLevel && lv>=valid.skillLevel && lv>=valid.meleeLevel &&
                (!valid.store && valid.armsQuality==0 || Quantity(valid.unlockWeapon)>0) &&
                (valid.edgeQuality==0 || Quantity(valid.unlockMelee)>0) &&
                (valid.skillTier==0 || Quantity(valid.unlockSkill)>0);
        }
        internal bool Equip(int index,SuitSpec s)
        {
            if(!Available(index,s))return false;
            primary[Record(index)]=s.unlockWeapon;
            ability[Record(index)]=s.unlockSkill;
            edge[Record(index)]=s.unlockMelee;
            Save();
            return true;
        }
        internal string Purchase(int id,int quantity)
        {
            var g=DB.Item(id);
            if(g==null || quantity<1 || quantity>99)return "Invalid order";
            if(g.category==3 && (quantity!=1 || Quantity(id)>0))return "Already owned";
            if(g.shop==0 && g.ep<=0)return "Unavailable";
            int ep=g.shop==0?g.ep*quantity:0;
            if(gold<g.gold*quantity)return "Insufficient gold";
            if(gems<g.gems*quantity)return "Insufficient gems";
            if(enhancement<ep)return "Exchange materials in the depot for EP";
            gold-=g.gold*quantity;
            gems-=g.gems*quantity;
            enhancement-=ep;
            int count=quantity*g.count;
            if(g.category==2)
            {
                for(int n=0;n<g.contents.Length;n++)Add(g.contents[n],g.amounts[n]*count);
            }
            else Add(id,count);
            Save();
            return (g.category==2?"Pack opened   /   ":"Received   /   ")+g.name+"   x"+count;
        }
        internal string Consume(int index,int id,int count)
        {
            var g=DB.Item(id);
            if(g==null || count<1 || count>99 || Quantity(id)<count)return "Insufficient stock";
            if(g.xp>0)
            {
                if(Level(index)>=30)return "Maximum level";
                int cap=DB.plans[Record(index)].levels[29].xp;
                count=Math.Min(count,(cap-xp[index]+g.xp-1)/g.xp);
                xp[index]=Math.Min(cap,xp[index]+count*g.xp);
            }
            else if(g.category==0 && g.ep>0)enhancement+=g.ep*count;
            else return "Unavailable";
            Add(id,-count);
            Save();
            return g.xp>0?ModelName(index)+"   LV."+Level(index):"+"+(count*g.ep).ToString("N0")+" EP";
        }
        internal string Missing(int index)
        {
            var p=Recipe(index);
            if(Advanced(index))return "Generation II complete";
            if(Level(index)<p.needLevel)return "Requires LV."+p.needLevel;
            for(int j=0;j<p.needItem.Length;j++)
                if(Quantity(p.needItem[j])<p.needItemNum[j])return "Missing "+DB.Item(p.needItem[j]).name;
            if(enhancement<p.needEp)return "Exchange extra materials for EP in the depot";
            if(gems<p.needGem)return "Insufficient gems";
            return "";
        }
        public bool Manufacture(int index)
        {
            if(Missing(index)!="")return false;
            var p=Recipe(index);
            for(int j=0;j<p.needItem.Length;j++)Add(p.needItem[j],-p.needItemNum[j]);
            enhancement-=p.needEp;
            gems-=p.needGem;
            upgraded|=1<<index;
            xp[index]=0;
            Save();
            return true;
        }
    }
}
