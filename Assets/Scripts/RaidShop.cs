using UnityEngine;

namespace MechFront
{
    // The window of the mission's shop: the goods in two columns, the chosen one on the right. Places and sizes are those of
    // the dialog PVEShop. Nothing is chosen at first, and the shelves fill card by card, because the client fetches every
    // picture on its own. The fight goes on in the dark behind it.
    internal sealed partial class FieldHud
    {
        private int ware,stocked;
        private float storeAt;
        private Vector2 shelf;
        private const float Stocking=.12f;
        internal void ShowStore()
        {
            ware=-1;
            stocked=1;
            storeAt=Time.unscaledTime;
            shelf=Vector2.zero;
            Draw(Panel.Store);
        }
        private void StockStore()
        {
            int due=Mathf.Min(DragonRaid.Goods.Length,1+Mathf.FloorToInt((Time.unscaledTime-storeAt)/Stocking));
            if(due==stocked)return;
            stocked=due;
            Draw(Panel.Store);
        }
        internal void HideStore()
        {
            if(panel==Panel.Store)CloseSheet();
        }
        private void Store(Sheet s)
        {
            var raid=game.Raid;
            var goods=DragonRaid.Goods;
            s.Put("BG_ChallengeCard",0,0,917,665).raycastTarget=true;
            s.Art(Resources.Load<Texture2D>("Raid/ShopTitle"),7,321,406,81);
            s.Put("BTN_close",418,296.8f,72,68,()=>game.SetShop(false));
            const float high=174,window=564;
            var list=s.Scroll(-116,-23,633,window,(goods.Length+1)/2*high+8,shelf,at=>shelf=at);
            for(int i=0;i<stocked;i++)
            {
                int pick=i;
                var row=goods[i];
                bool suit=row.suit!=0;
                int left=raid.Left(row);
                var cell=list.At(i%2==0?-267:45,168-high*(i/2));
                cell.Put(suit?"BG_PVESHOP":"BG_PVESHOP1",0,0,308,167,()=>{ware=pick;Draw(Panel.Store);});
                cell.Art(suit?Chassis.Loan(row.suit).Spec.portrait:"icon_pve_bondage",9,-13,260,110);
                cell.Write(row.name,-140,57,250,20,null,TextAnchor.MiddleLeft);
                cell.Put("BG_PVEShopPrice",-85.5f,-52.9f,120,34);
                bool gems=row.gems>0;
                cell.Put(gems?"Icon_Bluegem":"Icon_gold",-127.5f,-52.9f,35,gems?35:27);
                cell.Write((gems?row.gems:row.gold).ToString(),-106.5f,-55.9f,90,28,null,TextAnchor.MiddleLeft,true);
                if(!suit)cell.Write("Left:"+left,143,-55,120,20,new Color(.82f,.82f,.82f),TextAnchor.MiddleRight);
                if(left==0)cell.Fill(new Color(0,0,0,.55f),0,0,304,163);
                if(i==ware)cell.Put("Highlight_Doodle",0,suit?2:0,317,175);
            }
            s.Put("BTN_VSnormal",323.3f,-273,236.8f,74.4f,()=>{if(ware>=0)raid.Buy(goods[ware]);if(panel==Panel.Store)Draw(Panel.Store);});
            s.Write("Buy",323.3f,-271,180,32,new Color(.25f,.14f,0),TextAnchor.MiddleCenter,true);
            if(ware<0)return;
            var chosen=goods[ware];
            var label=new Color(.41f,.58f,.7f);
            if(chosen.suit!=0)
            {
                var spec=Chassis.Loan(chosen.suit).Spec;
                var side=s.At(222,189);
                side.Write(chosen.info,0,0,222,18,null,TextAnchor.MiddleLeft);
                side.Write("Equip:",0,-61,200,20,label,TextAnchor.MiddleLeft);
                side.Art(spec.weaponArt,99.8f,-122,208,88);
                side.Write(spec.weaponName,-2,-184,220,18,null,TextAnchor.MiddleLeft);
                side.Art(spec.skillArt,100,-249,208,88);
                side.Write(spec.skillName,-2,-311,220,18,null,TextAnchor.MiddleLeft);
            }
            else
            {
                s.Write("Effect:",220.3f,188.3f,200,22,label,TextAnchor.MiddleLeft);
                s.Write(chosen.info,220.3f,140.3f,210,22,null,TextAnchor.MiddleLeft);
            }
        }
    }
}
