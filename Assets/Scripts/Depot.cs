using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    // MechGarageWindow, MechRepairWindow, MechRepairMyself and the mech pages of the store.
    internal sealed partial class HangarView
    {
        private int depotTab;
        private bool selling;
        private readonly Dictionary<int,int> cart=new();
        private int paintFilter;

        private void DepotPage(Sheet s)
        {
            Frame(s,"Mech","Depot",-535,-384);
            string[] tabs={"Body","Weapon\nskill","Equip","Custom","Material","Mech\ncore"};
            var bar=s.Clip(-521,30,220,525);
            for(int i=0;i<tabs.Length;i++)
            {
                int at=i;
                bool on=i==depotTab;
                var cell=bar.At(-515,247-85*i);
                cell.Put(on?"BTN_Unfold":"BTN_Fold",0,0,174,80,()=>{
                    depotTab=at;
                    listStart=Vector2.zero;
                    selling=false;
                    cart.Clear();
                    Go("");
                });
                cell.Write(tabs[i],0,2,160,30,null,TextAnchor.MiddleCenter,true,null,on?new Color(.769f,.498f,.118f):new Color(.353f,.424f,.639f));
            }
            s.Put("BG_Alpha60",87,12,1006,556);
            s.Put("Cutline1",-403,90,26,355);
            var goods=new List<Listing>();
            foreach(var stack in Data.inventory)
            {
                var item=stack.quantity>0?Arsenal.Item(stack.id):null;
                if(item==null)continue;
                bool fits=depotTab switch
                {
                    1=>item.Kind is Ware.Weapon or Ware.Skill,
                    2=>item.Kind==Ware.Part,
                    4=>item.Kind is Ware.Material or Ware.Experience,
                    _=>false
                };
                if(fits)goods.Add(item);
            }
            goods.Sort((a,b)=>a.quality!=b.quality?b.quality.CompareTo(a.quality):a.id.CompareTo(b.id));
            switch(depotTab)
            {
                case 0:
                {
                    var list=List(s,86,22,995,525,3*175+10);
                    for(int i=0;i<8;i++)
                    {
                        int id=i;
                        SuitCard(list.At(-244+330*(i%3),197-175*(i/3)),id,()=>Inspect(id));
                    }
                    break;
                }
                case 1 or 4:
                {
                    var list=List(s,86,57,990,455,(goods.Count+3)/4*235+10);
                    for(int i=0;i<goods.Count;i++)Good(list.At(-282+246*(i%4),159-235*(i/4)),goods[i]);
                    Trade(s,goods);
                    break;
                }
                case 2:
                {
                    var list=List(s,86,57,990,455,(goods.Count+3)/4*180+10);
                    for(int i=0;i<goods.Count;i++)Piece(list.At(-282+243*(i%4),188-180*(i/4)),goods[i]);
                    if(!selling)s.Write("Depot Space:\n"+goods.Count,-75,-218,220,20,Pale,TextAnchor.MiddleLeft);
                    Trade(s,goods);
                    break;
                }
                case 3:CustomTab(s);break;
                case 5:CoreTab(s);break;
            }
            s.Write(message,-100,-250,560,18,Honey);
            Footer(s,3);
        }

        private void Pick(Listing item)
        {
            if(!selling)
            {
                if(item.Kind==Ware.Experience)Inspect(Current);
                return;
            }
            if(item.ep<=0){Go(item.title+" cannot be sold");return;}
            if(!cart.Remove(item.id))cart.Add(item.id,1);
            Go("");
        }
        private void Ticked(Sheet c,Listing item,float x,float y,float size)
        {
            if(!selling)return;
            c.Put("BTN_FriendOnly",x,y,size,size);
            if(cart.ContainsKey(item.id))c.Put("BTN_FriendOnly2",x,y,size,size);
        }
        // GarageItemItem.
        private void Good(Sheet c,Listing item)
        {
            int count=Data.Quantity(item.id);
            c.Put("BG_Normal",0,3,232,211,()=>Pick(item));
            c.Put("bg_Weapon",0,6,226,116);
            c.Art(Icon(item),0,4,208,88);
            c.Write(item.title,-111,88.5f,selling?180:212,20,Silver,TextAnchor.MiddleLeft);
            c.Put("BG_Alpha60",0,-79,226,51);
            Classes(c,item,-97,-36);
            if(selling && cart.TryGetValue(item.id,out int lot))
            {
                void Change(int step)
                {
                    cart[item.id]=Mathf.Clamp(lot+step,1,count);
                    Go("");
                }
                c.Put("BTN_Minus",-77,-80,38,39,()=>Change(lot>10?-10:-1));
                c.Put("BTN_Plus",78,-80,38,39,()=>Change(lot>=10?10:1));
                c.Write(lot+"/"+count,5,-75,110,20,Silver);
            }
            else c.Write(Data.Mounted(item.id)?"Equipped":"Saleable: "+(item.ep>0?count:0)+"/"+count,-100,-75.5f,205,20,null,TextAnchor.MiddleLeft);
            c.Put(Kit.Frame(item.quality),0,2,240,230);
            Ticked(c,item,96,86,40);
        }
        // GarageEquipItem.
        private void Piece(Sheet c,Listing item)
        {
            c.Put("BG_Normal",0,0,232,160,()=>Pick(item));
            c.Put("bg_Weapon",0,-23,226,116);
            c.Art(Icon(item),0,-25,260,110);
            c.Write(item.title,-101,60,selling?160:205,20,Silver,TextAnchor.MiddleLeft);
            Classes(c,item,-97,-64);
            if(Data.Fitted(item.id))c.Write("Equipped",110,-66,130,16,Pale,TextAnchor.MiddleRight);
            c.Put(Kit.Frame(item.quality),0,0,240,180);
            Ticked(c,item,90,56,44);
        }
        private void Trade(Sheet s,List<Listing> goods)
        {
            if(!selling)
            {
                Gold(s,"Sell",464,-221,237,74,()=>{
                    if(goods.Count==0){Go("Nothing to sell");return;}
                    selling=true;
                    cart.Clear();
                    Go("Choose the items to turn into Enh Pts");
                },32,0,-4.5f,Umber);
                return;
            }
            long sum=0;
            foreach(var lot in cart)sum+=(long)(Arsenal.Item(lot.Key)?.ep??0)*lot.Value;
            s.Put("Icon_ResearchPoints",-380,-222,45,45);
            s.Write("+"+sum.ToString("N0"),-350,-222,300,26,Lime,TextAnchor.MiddleLeft);
            Blue(s,"Cancel",245,-221,237,74,()=>{selling=false;cart.Clear();Go("");},32);
            Gold(s,"Confirm",463,-221,237,74,()=>{
                if(cart.Count==0){Go("Choose an item first");return;}
                int earned=Data.Sell(cart);
                cart.Clear();
                selling=false;
                Go("+"+earned.ToString("N0")+" Enh Pts");
            },32,0,-4.5f,Umber);
        }
        // MechGaragePaintsItem.
        private void CustomTab(Sheet s)
        {
            var rows=new List<Armory.Coat>();
            void Collect(IReadOnlyList<Armory.Coat> from,bool emblem)
            {
                for(int i=1;i<from.Count;i++)if(Data.Keeps(emblem,i) || Data.Quantity(from[i].id)>0)rows.Add(from[i]);
            }
            if(paintFilter!=2)Collect(Armory.Patterns,false);
            if(paintFilter!=1)Collect(Armory.Emblems,true);
            var list=List(s,86,57,990,455,(rows.Count+3)/4*233+10);
            for(int i=0;i<rows.Count;i++)
            {
                var row=rows[i];
                var c=list.At(-282+246*(i%4),161-233*(i/4));
                c.Put("BG_Normal",0,3,232,221,()=>Show(Page.Appearance));
                c.Put("bg_Weapon",0,6,226,116);
                c.Art(PaintPicture(row),0,6,96,96);
                c.Write(row.name,-111,88.5f,212,20,Silver,TextAnchor.MiddleLeft);
                c.Put("BG_Alpha60",0,-79,226,51);
                int count=Data.Quantity(row.id);
                if(count>0)c.Write("x"+count,107,-79,120,22,null,TextAnchor.MiddleRight);
                c.Put(Kit.Frame(Arsenal.Item(row.id)?.quality??1),0,2,240,230);
            }
            s.Write("Owned: "+rows.Count,-403,-189,260,24,null,TextAnchor.MiddleLeft);
            string[] names={"All","Coating","Badge"};
            float[] spots={-380,-270,-156},words={-334,-243,-127};
            for(int i=0;i<3;i++)
            {
                int kind=i;
                s.Put("BTN_McCheck",spots[i],-232,52,52,()=>{paintFilter=kind;listStart=Vector2.zero;Go("");});
                if(i==paintFilter)s.Put("BTN_McCheck1",spots[i],-232,52,52);
                s.Write(names[i],words[i],-231,84,18,null,TextAnchor.MiddleLeft);
            }
            Gold(s,"Coating",464,-221,237,74,()=>Show(Page.Appearance),32,0,-4.5f,Umber);
        }
        private void CoreTab(Sheet s)
        {
            var owned=Array.FindAll(UpgradeGear.All.cores,Data.CoreReady);
            var list=List(s,86,61,995,448,(owned.Length+1)/2*106+10);
            for(int i=0;i<owned.Length;i++)
            {
                var chip=owned[i];
                var c=list.At(-163+495*(i%2),231-106*(i/2));
                c.Put("BG_ChipTitle",0,0,490,104,()=>{coreView=chip.id;Show(Page.Cores);});
                c.Art(CoreArt(chip),-171,0,136,86);
                c.Write(chip.name,-92,31,320,26,Pale,TextAnchor.MiddleLeft);
                c.Write(chip.Effect,-94.5f,-15,327,20,null,TextAnchor.MiddleLeft);
            }
            if(owned.Length==0)s.Write("Get Mech Core by Update Mech Level~",86,60,800,32,new Color(1,1,1,.4f),TextAnchor.MiddleCenter,true);
            s.Write("Owned:"+owned.Length,-399,-208,260,24,null,TextAnchor.MiddleLeft);
            Gold(s,"Deploy",464,-220,237,74,()=>Show(Page.Cores),32,0,-4.5f,Umber);
        }

        // MechRepairWindow.
        private int mending;
        private void RepairCard(Sheet s,int id)
        {
            var card=s.Put("BG_Normal",0,0,361,138,()=>{mending=id;Show(Page.Mend);});
            card.gameObject.AddComponent<RectMask2D>();
            var c=Sheet.Inside(card);
            var suit=Catalog.roster[Data.Record(id)];
            c.Art(Portrait(id),-92,-22,260,110);
            Generation(c,-138,23,Data.Advanced(id));
            c.Put(Kit.ClassIcon(suit.tier),156,39,25,28);
            c.Write(suit.name,135,38,230,26,Silver,TextAnchor.MiddleRight,true);
            c.Write("durability",40,-23,130,20,Ash,TextAnchor.MiddleCenter,true);
            c.Write(Data.Condition(id),173,-23,110,24,Data.Tone(id),TextAnchor.MiddleRight,true);
            Durability(c,"Bar_MechDura2",id,103,-43,134,8);
        }
        private static string Clock(TimeSpan time)=>$"{(int)time.TotalHours:00}:{time.Minutes:00}:{time.Seconds:00}";
        private void RepairPage(Sheet s)
        {
            Data.AdvanceBays();
            Frame(s,"Mech","repair",-531,-376,361);
            s.Put("BTN_Highlight",-462,276,230,62);
            s.Write("Repair Depot",-462,277,216,26,new Color(.314f,.255f,.224f),TextAnchor.MiddleCenter,true,null,new Color(1,1,1,.502f));
            s.Put("BTN_Dark",-234,276,230,62,()=>Go("Team repair needs other players"));
            s.Write("Team repair",-234,277,216,26,new Color(.765f,.765f,.765f),TextAnchor.MiddleCenter,true,null,Faint);
            s.Put("BG_Expansion",395,273,180,60,()=>Go("Team repair needs other players"));
            s.Write("Team",395,278,160,28,null,TextAnchor.MiddleCenter,true,null,Faint);
            s.Put("BTN_Help",542,274,70,58,()=>Show(Page.Guide));
            s.Put("BG_Alpha60",1,-13,1167,515);
            s.Put("BG_ChipTitle",-390,210,362,53);
            s.Put("bg_LevelBar1",-469,216,205,41);
            s.Write("Repair slot",-467,217.8f,200,28,Ash,TextAnchor.MiddleCenter,true);
            s.Write(Data.bays.Count+"/"+Data.bayCount,-230,209,100,28,Ash,TextAnchor.MiddleRight,true);
            s.Put("BG_ChipTitle",201,210,748,53);
            s.Put("BG_Levelbar2",-69,216,205,41);
            s.Write("Mech Repair Depot",-11,217.8f,360,28,Ash,TextAnchor.MiddleCenter,true);
            s.Put("Cutline1",-173,5,26,355);
            var prices=HangarProfile.BayPrices;
            var fields=s.Scroll(-390,-41,376,440,prices.Length*145+10,Vector2.zero);
            for(int i=0;i<prices.Length;i++)
            {
                int at=i;
                var cell=fields.At(-390,104-145*i);
                if(i<Data.bays.Count){RepairCard(cell,Data.bays[i]);continue;}
                if(i<Data.bayCount)
                {
                    cell.Put("BG_ChipContent",0,2,362,138,()=>Go("Choose a damaged mech on the right"));
                    cell.Put("BTN_Blank",0,0,104,80);
                    continue;
                }
                cell.Put("BG_ChipContent",0,1,362,138,()=>{
                    int next=Data.bayCount;
                    if(at!=next){Go("Unlock slot "+(next+1)+" first");return;}
                    if(Confirmed(-20-at,"Unlock slot "+(at+1)+" for "+prices[at]+" diamonds? Click again to confirm"))Go(Data.UnlockBay());
                });
                cell.Put("Icon_Locked",-80,2,50,58);
                cell.Write("waiting\nfor\nunlock",32,-2,180,32,Ash,TextAnchor.MiddleCenter,true);
            }
            var damaged=new List<int>();
            for(int i=0;i<8;i++)if(Data.Missing(i,false)>0 && !Data.bays.Contains(i))damaged.Add(i);
            var rest=s.Scroll(193,-41,742,440,(damaged.Count+1)/2*146+10,Vector2.zero);
            for(int i=0;i<damaged.Count;i++)RepairCard(rest.At(11+367*(i%2),104-146*(i/2)),damaged[i]);
            s.Write(message,1,-284,1000,18,Honey);
            Footer(s,4);
        }
        // MechRepairMyself. The third button starts or stops a repair slot, the window has its own close button.
        private void MendWindow(Sheet s)
        {
            int id=mending;
            Dialog(s.At(0,-3),"Repair Details",812,420,0,26);
            var suit=Catalog.roster[Data.Record(id)];
            bool busy=Data.bays.Contains(id);
            s.Put("BG_ChipTitle",1,105,752,48);
            s.Put(Kit.ClassIcon(suit.tier),-347,105,25,28,null,Silver);
            s.Write((Data.Advanced(id)?"II  ":"I  ")+suit.name,-318,106,500,30,Silver,TextAnchor.MiddleLeft,true);
            s.Art(Portrait(id),-271,9,260,110);
            s.Write("durability",-151,24.6f,130,20,Ash,TextAnchor.MiddleCenter,true);
            s.Write(Data.Condition(id),-21,26,110,24,Data.Tone(id),TextAnchor.MiddleRight,true);
            Durability(s,"Bar_MechDura2",id,-90,5,134,8);
            s.Write("Fully Repair Time",260,28.7f,300,22,Ash,TextAnchor.MiddleCenter,true);
            s.Write(Clock(Data.BayTime(id)),291,1.8f,260,26,new Color(.95f,.88f,.6f),TextAnchor.MiddleCenter,true);
            int gold=Data.Missing(id,false),stones=Data.Missing(id,true);
            void Pay(bool gem)
            {
                string note=Data.FastRepair(id,gem);
                page=Page.Repair;
                Go(note);
            }
            s.Put("Icon_gold",-297,-93,50,42);
            s.Write(gold.ToString("N0"),-265,-94.3f,160,22,Ash,TextAnchor.MiddleLeft,true);
            Gold(s,"gold",-249,-148,237,74,()=>Pay(false),26,4,4);
            s.Put("Icon_Bluegem",-33,-93,50,50);
            s.Write(stones.ToString("N0"),-3,-94.3f,160,22,Ash,TextAnchor.MiddleLeft,true);
            Gold(s,"Diamond",1,-148,237,74,()=>Pay(true),26,16,3);
            Blue(s,busy?"Stop":"Repair\nslot",251,-148,237,74,()=>{
                string note=Data.ToggleBay(id);
                page=Page.Repair;
                Go(note);
            },26,4,2);
        }

        // The mech pages of the store, rows and prices of the Shop table.
        private int shopPage;
        private static string Ribbon(int quality)=>quality<=1?"StoreWhiteTop":quality==2?"StoreGreenTop":quality==3?"StoreBlueTop":quality<=5?"StorePurpleTop":"StoreOrangeTop";
        private void MarketPage(Sheet s)
        {
            Header(s);
            s.Put("BG_shop",87.5f,9,984,590);
            s.Art("btn_mech2",-494,261,170,75);
            string[] tabs={"Material","Weapon","Skills","Coating"};
            for(int i=0;i<tabs.Length;i++)
            {
                int at=i;
                bool on=i==shopPage;
                s.Put(on?"BTN_Highlight":"BTN_Dark",-311.5f+146*i,270.5f,152,61,()=>{shopPage=at;listStart=Vector2.zero;Go("");});
                s.Write(tabs[i],-311.5f+146*i,266.5f,137,20,null,TextAnchor.MiddleCenter,true,null,Color.black);
            }
            var offers=Array.FindAll(Arsenal.All.offers,o=>o.page==shopPage);
            var list=List(s,87.5f,-19,960,518,(offers.Length+2)/3*174+6);
            for(int i=0;i<offers.Length;i++)Offered(list.At(-232.5f+320*(i%3),154-174*(i/3)),offers[i]);
            if(message.Length>0)
            {
                s.Put("BG_Alpha60",87.5f,-300,984,40);
                s.Write(message,87.5f,-300,960,20,Honey);
            }
            Corner(s,false);
        }
        // StoreItemListItem.
        private void Offered(Sheet c,Offer offer)
        {
            var item=Arsenal.Item(offer.id);
            bool single=item.Kind is Ware.Weapon or Ware.Skill,owned=single && Data.Owned(offer.id);
            void Sign(string text,float x,float y,float w,int size,TextAnchor side)=>c.Write(text,x,y,w,size,new Color(.337f,.306f,.275f),side,true,"Buy");
            void Buy()
            {
                if(single && owned)
                {
                    depotTab=1;
                    Show(Page.Depot);
                    return;
                }
                string price=offer.gems>0?offer.gems+" diamonds":offer.gold.ToString("N0")+" gold";
                if(!Confirmed(offer.shop,"Buy "+item.title+(offer.count>1?" x"+offer.count:"")+" for "+price+"? Click again to confirm"))return;
                string note=Data.Buy(offer);
                Go(note);
            }
            c.Put("Bg_NewShopDB",0,0,312,168,Buy);
            c.Put(Ribbon(item.quality),0,66,312,38);
            c.Write(item.title,-136,71,276,18,new Color(.98f,.98f,.98f),TextAnchor.MiddleLeft);
            if(item.Kind==Ware.Paint)
            {
                Armory.Coat row=null;
                foreach(var coat in Armory.Patterns)if(coat.id==offer.id)row=coat;
                foreach(var coat in Armory.Emblems)if(coat.id==offer.id)row=coat;
                if(row!=null)c.Art(PaintPicture(row),-36,-4,92,92);
            }
            else c.Art(Icon(item),-34,-2,234,99);
            if(owned)c.Put("Icon_owned",101,31,98,28);
            if(item.id is >=100000 and <200000)
            {
                c.Put("BG_Occupy",-117,-70,67,22);
                c.Write("Pack",-117,-71,73,15,new Color(.29f,.286f,.259f),TextAnchor.MiddleCenter,true);
            }
            c.Put("Btn_NewShopBugSmall",98,-55,111,46,Buy);
            if(single && owned){Sign("View",98.7f,-58.7f,104,24,TextAnchor.MiddleCenter);return;}
            c.Put(offer.gems>0?"Icon_Bluegem":"Icon_gold",60,-44,24,offer.gems>0?24:20);
            Sign((offer.gems>0?offer.gems:offer.gold).ToString(),79.5f,-43.5f,76,16,TextAnchor.MiddleLeft);
            Sign(armed==offer.shop?"Confirm":"Buy",98.7f,-67.8f,104,18,TextAnchor.MiddleCenter);
        }
    }
}
