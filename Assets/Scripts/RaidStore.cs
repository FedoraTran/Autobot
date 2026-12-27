using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // The shop of the landing area, which sells the other suits of the mission, and the first-aid kits.
    internal sealed partial class DragonRaid
    {
        private static StoreRow[] goods;
        // The client sells the kits in the shop of the flight in. Without that part of the mission they stand below the suits.
        internal static StoreRow[] Goods
        {
            get
            {
                if(goods!=null)return goods;
                var rows=new List<StoreRow>(Archive49.Data.store);
                rows.AddRange(Archive49.Data.kit.offers);
                return goods=rows.ToArray();
            }
        }
        private readonly Dictionary<int,int> bought=new();
        internal int Left(StoreRow row)=>Mathf.Max(0,row.limit-(bought.TryGetValue(row.id,out int count)?count:0));
        internal RaidPay Purse=>spec.purse;

        // Every step of the story between the landing and the end of the dragon names the three stores. The button shows as long
        // as the mech, a metre and a half around its middle, touches the sphere of one.
        internal bool AtStore
        {
            get
            {
                if(!hasLanded || Cinematic || transition>=FadeAt || !game.Pilot.Alive || game.Dragon.Defeated)return false;
                var here=game.Pilot.transform.position;
                foreach(var store in DragonScript.Data.stores)
                    if(new Vector2(store.at.x-here.x,store.at.z-here.z).magnitude<store.radius+1.5f*game.Pilot.Unit)return true;
                return false;
            }
        }

        internal void Errands()
        {
            bool key=Input.GetKeyDown(KeyCode.B);
            if(game.Shopping)
            {
                if(!key && AtStore)return;
                game.Tap("ui_close");
                game.SetShop(false);
                return;
            }
            if(key && AtStore)
            {
                game.Tap("ui_equip");
                game.SetShop(true);
            }
            else if(Input.GetKeyDown(KeyCode.H))UseKit();
        }

        internal void Buy(StoreRow row)
        {
            var purse=game.Profile;
            string refusal=Left(row)==0 || row.suit!=0 && order!=0?"Not available now":
                purse.gems<row.gems?"Insufficient Diamonds.":purse.gold<row.gold?"Insufficient Gold.":null;
            if(refusal!=null){game.Post(refusal);return;}
            purse.gems-=row.gems;
            purse.gold-=row.gold;
            bought[row.id]=row.limit-Left(row)+1;
            if(row.suit==0)purse.Stow(Archive49.Data.kit.item,row.count);
            purse.Save();
            game.Post("Purchase Successful!");
            game.SetShop(false);
            order=row.suit;
            orderLeft=Delivery;
        }
        // In the recorded purchase of an Odyssey the old mech fights on for three quarters of a second.
        private const float Delivery=.75f;
        private int order;
        private float orderLeft;
        private void Deliver(float dt)
        {
            if(order==0 || !game.Pilot.Alive || (orderLeft-=dt)>0)return;
            game.Pilot.Board(art,Chassis.Loan(order));
            order=0;
            Rearm();
            game.Reboard();
            bootAt=elapsed;
        }

        private float kitLeft;
        internal int Kits=>game.Profile.Count(Archive49.Data.kit.item);
        internal float KitShade=>kitLeft/Archive49.Data.kit.wait;
        // "Instantly heal all wounds". A sound mech keeps its kit.
        internal void UseKit()
        {
            game.Tap("ui_3");
            if(kitLeft>0 || Kits==0 || !game.Pilot.Needs(SupplyType.Health))return;
            game.Profile.Spend(Archive49.Data.kit.item,1);
            game.Profile.Save();
            kitLeft=Archive49.Data.kit.wait;
            game.Pilot.Restore(SupplyType.Health,100);
            game.Mended();
        }

        // The table ComboKill hands out the prop 48, "Rage", at these lengths of a run. In the recording it lasts from the
        // 25th kill for its fifteen seconds, and every round of the gun does 4082 instead of 3140. Rockets keep their power.
        private static readonly int[] RageAt={25,55,95};
        private const float RageTime=15,RagePower=1.3f;
        private float rage;
        internal bool Raging=>rage>0;
        internal float RageSpent=>1-rage/RageTime;

        private void Tally()
        {
            Combo++;
            if(System.Array.IndexOf(RageAt,Combo)>=0)
            {
                if(!Raging)game.Sound("carzy");
                rage=RageTime;
            }
            BestCombo=Mathf.Max(BestCombo,Combo);
            chainDelay=Chain;
        }
    }
}
