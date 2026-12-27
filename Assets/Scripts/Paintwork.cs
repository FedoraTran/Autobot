using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // MechPaintWindow.checkCanPaint: a finish is an item of its own that is used up, or it is mixed on the spot from
    // materials and cans of the chosen colour. Some finishes raise one attribute of the mech.
    internal sealed partial class HangarProfile
    {
        private IReadOnlyList<Armory.Coat> Finishes(bool emblem)=>emblem?Armory.Emblems:Armory.Patterns;
        // Finishes that an older version of this game sold once and for all stay free.
        internal bool Keeps(bool emblem,int row)=>row==0 || ((emblem?ownedBadges:ownedCoats)&(1<<row))!=0;
        internal bool Wears(int mech,bool emblem,int row,int color)=>
            emblem?badge[mech]==row:coat[mech]==row && (row==0 || tone[mech]==color);

        internal List<(int id,int count)> Recipe(Armory.Coat row,int color)
        {
            var list=new List<(int,int)>();
            if(row.stock)list.Add((row.id,1));
            for(int i=0;i<row.needs.Length;i++)list.Add((row.needs[i],row.counts[i]));
            if(row.cans>0)list.Add((row.jars[Mathf.Clamp(color,0,row.jars.Length-1)],row.cans));
            return list;
        }
        // What is missing, with its price: diamonds for a finish of the shop, enhance points for materials and cans.
        internal (int gems,int ep) Shortage(bool emblem,int row,int color)
        {
            if(Keeps(emblem,row))return (0,0);
            int diamonds=0,points=0;
            foreach(var (id,count) in Recipe(Finishes(emblem)[row],color))
            {
                int lack=Mathf.Max(0,count-Quantity(id));
                if(Finishes(emblem)[row].stock)diamonds+=lack*PaintPrice;
                else points+=lack*Arsenal.Item(id).ep;
            }
            return (diamonds,points);
        }
        internal const int PaintPrice=70;
        internal string Finish(int mech,bool emblem,int row,int color)
        {
            if(!Keeps(emblem,row))
            {
                var (diamonds,points)=Shortage(emblem,row,color);
                if(gems<diamonds)return "Not enough diamonds, purchase failed.";
                if(enhancement<points)return "Not enough enhance points";
                gems-=diamonds;
                enhancement-=points;
                foreach(var (id,count) in Recipe(Finishes(emblem)[row],color))
                {
                    int use=Mathf.Min(count,Quantity(id));
                    if(use>0)Add(id,-use);
                }
            }
            if(emblem)badge[mech]=row;
            else{coat[mech]=row;tone[mech]=color;}
            Save();
            return "";
        }

        private IEnumerable<Armory.Coat> Painted(int mech)
        {
            yield return Armory.Patterns[Mathf.Clamp(coat[mech],0,Armory.Patterns.Count-1)];
            yield return Armory.Emblems[Mathf.Clamp(badge[mech],0,Armory.Emblems.Count-1)];
        }
        internal int PaintCooling(int mech)
        {
            int sum=0;
            foreach(var row in Painted(mech))sum+=row.cool;
            return sum;
        }
        private void ApplyFinish(SuitSpec spec,int mech)
        {
            foreach(var row in Painted(mech))
            {
                spec.legProtect+=row.leg;
                spec.extraDefence+=row.thick;
            }
            // The cooling of a finish adds to the percentage of the cooler.
            int own=UpgradeGear.Part(Stats(mech).parts[5])?.percentCooldown??0,more=PaintCooling(mech);
            if(own<=0)own=100;
            spec.hotRecover*=(own+more)/(float)own;
        }
    }
}
