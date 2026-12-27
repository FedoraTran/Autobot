using System;
using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // The choice window of the upgrade page. Guns, swords, skills and parts share it: stock items on top, owned
    // special items on the left, offers of the store on the right.
    internal sealed partial class HangarView
    {
        private sealed class Choice
        {
            internal int id,level,quality;
            internal string title,art;
            internal bool owned;
            internal Offer offer;
            internal SuitSpec suit;
            internal GearPart part;
        }
        private int choiceId,confirmGear,hotPage;
        private string gearNotice="";
        private readonly List<Choice> stock=new(),special=new(),hot=new();

        private static int Slot(int panel)=>panel-4;
        private int Worn(SuitSpec equipped)=>inspectPanel switch
        {
            0=>equipped.unlockWeapon,1=>equipped.unlockMelee,2=>equipped.unlockSkill,_=>Data.Stats(viewId).parts[Slot(inspectPanel)]
        };
        private void Collect()
        {
            stock.Clear();
            special.Clear();
            hot.Clear();
            switch(inspectPanel)
            {
                case 0:
                    foreach(var s in Data.Options(viewId,true,false))
                    {
                        var offer=s.store?Array.Find(Arsenal.All.offers,o=>o.id==s.unlockWeapon):null;
                        var entry=new Choice{id=s.unlockWeapon,level=s.weaponLevel,quality=Arsenal.Item(s.unlockWeapon)?.quality??1,
                            title=s.weaponName,art=s.weaponArt,suit=s,offer=offer,owned=s.armsQuality==0 && !s.store || Data.Quantity(s.unlockWeapon)>0};
                        (s.store && !entry.owned?hot:s.store || s.armsQuality>0?special:stock).Add(entry);
                    }
                    break;
                case 1:
                    foreach(var s in Data.Blades(viewId))
                        (s.edgeQuality>0?special:stock).Add(new Choice{id=s.unlockMelee,level=s.meleeLevel,quality=Mathf.Max(1,s.edgeQuality),
                            title=s.meleeName,art=s.MeleeArt,suit=s,owned=true});
                    break;
                case 2:
                    foreach(var s in Data.Options(viewId,false,true))
                    {
                        bool owned=s.skillTier==0 || Data.Quantity(s.unlockSkill)>0;
                        var offer=s.skillPrice>0?new Offer{id=s.unlockSkill,gems=s.skillPrice,count=1}:null;
                        (s.skillTier==0?stock:owned?special:hot).Add(new Choice{id=s.unlockSkill,level=s.skillLevel,quality=Mathf.Max(1,s.skillQuality),
                            title=s.skillName,art=s.skillArt,suit=s,offer=offer,owned=owned});
                    }
                    break;
                default:
                    foreach(var p in Data.PartOptions(viewId,Slot(inspectPanel)))
                    {
                        bool owned=!p.advanced || Data.Quantity(p.id)>0;
                        if(owned)(p.advanced?special:stock).Add(new Choice{id=p.id,level=Data.PartLevel(viewId,p),quality=p.quality,title=p.title,art=p.art,part=p,owned=true});
                    }
                    break;
            }
            special.Sort((a,b)=>a.quality!=b.quality?b.quality.CompareTo(a.quality):a.id.CompareTo(b.id));
        }
        private static string AbilityStats(SuitSpec s,SuitSpec equipped)
        {
            var move=UpgradeGear.Movement(s.unlockSkill);
            string ability=s.skillType switch
            {
                1=>$"Push speed:{move?.velocityBar}          Floating height:{move?.riseBar}",
                2=>$"Rockets:{s.rocketNum}          DMG:{s.skillPower}          Damage range:{s.skillRadius}",
                3=>$"Energy per damage:{s.Ability.absorb*s.Ability.shieldAtk*.6f:0.###}          Speed cost:{s.shieldReduceVelocity*5:0}          Spread:+{s.Ability.shieldSpread:0}",
                4=>$"Invisible speed:{move?.velocityBar}          Melee bonus:{move?.meleebuff}%",
                6 or 7=>$"Devices:{Math.Max(1,s.mineNum)}          DMG:{s.skillPower}          Lifetime:{s.maintain}s",
                _=>$"Turret DMG:{s.turretDamage}          Range:{s.Ability.turret?.range??s.turretRange}          Lifetime:{s.maintain}s"
            };
            string Delta(float change)=>change==0?"":change>0?$"  <color=#FF9344>+{change:0.#}</color>":$"  <color=#C4E863>{change:0.#}</color>";
            return $"Launch Energy:{s.activeEn}{Delta(s.activeEn-equipped.activeEn)}          Energy Cost:{s.lossEnPerSec}/s{Delta(s.lossEnPerSec-equipped.lossEnPerSec)}\n{ability}";
        }
        // The seven figures of the attribute page, in its order.
        private static string ArmStats(int id,bool blade)
        {
            var d=Arsenal.Reading(id);
            if(d==null)return "";
            return blade?$"DMG:{d.damage}          Range:{d.range}          Speed:{d.aim}\nAP:{d.pierce}":
                $"DMG:{d.damage}          Blast:{d.blast}          Fire Rate:{d.rate}\nAccuracy:{d.aim}          Stability:{d.steady}          AP:{d.pierce}\nRange:{d.range}";
        }

        private void GearPanel(RectTransform popup,SuitSpec equipped)
        {
            Collect();
            int current=Worn(equipped);
            Choice Find(int id)=>stock.Find(c=>c.id==id)??special.Find(c=>c.id==id)??hot.Find(c=>c.id==id);
            var selected=Find(choiceId)??Find(current)??stock[0];
            void Header(string text,int x,int y,int w,bool blue=false)
            {
                Tile(popup,"BG_ChipTitle",x,y,w,33);
                Tile(popup,"BG_Levelbar2",x,y,Mathf.Min(w,162),33);
                if(blue)Tile(popup,"Section",x,y,w,33,null,Kit.Seen(.345f,.51f,.722f,.957f));
                Caption(popup,text,x+12,y,w-21,33,21,null,TextAnchor.MiddleLeft,true);
            }
            void Entries(List<Choice> rows,int x,int y,int cols,int lines,int which)
            {
                int count=cols*lines,pages=Mathf.Max(1,(rows.Count+count-1)/count);
                int index=which==0?0:Mathf.Min(which==1?armPage:hotPage,pages-1);
                if(which>0 && pages>1)
                {
                    int bx=x+cols*182-93;
                    Tile(popup,"BTN_Fold",bx,y-37,86,30,()=>{
                        if(which==1)armPage=(index+1)%pages;else hotPage=(index+1)%pages;
                        Show(page);
                    });
                    Caption(popup,$"{index+1}/{pages}  >",bx,y-37,86,30,15,Icy,TextAnchor.MiddleCenter);
                }
                for(int n=0;n<count && index*count+n<rows.Count;n++)
                {
                    var c=rows[index*count+n];
                    int left=x+n%cols*182,top=y+n/cols*96;
                    var row=Tile(popup,"bg_Weapon",left,top,178,91,()=>{choiceId=c.id;gearNotice="";confirmGear=0;Show(page);}).rectTransform;
                    Icon(row,c.art,8,17,164,70);
                    if(c.id==current)Caption(row,"equipping",9,64,156,26,15,Tangerine);
                    else if(!c.owned && c.offer==null || Data.Level(viewId)<c.level)
                    {
                        Tile(row,"bg_locked",0,0,178,91);
                        Caption(row,"locked",0,20,178,55,20,new Color(.67f,.66f,.67f),TextAnchor.MiddleCenter);
                    }
                    Caption(row,c.title,6,1,168,23,15);
                    Tile(row,Kit.Frame(c.quality),-3,-3,184,98);
                    if(c==selected)Tile(row,"Highlight_ThreeD",-4,-4,186,100);
                }
            }
            Header("PRIMARY",20,56,905);
            Header("ADVANCED",20,193,537);
            Tile(popup,"Offers",566,193,358,230,null,Kit.Seen(.33f,.35f,.45f,.3f));
            Header("HOT",566,193,358,true);
            Entries(stock,21,94,5,1,0);
            Entries(special,21,231,3,2,1);
            Entries(hot,567,231,2,2,2);
            Tile(popup,"BG_ChipTitle",20,425,537,32);
            Caption(popup,"Attribute",32,425,500,32,18);
            Tile(popup,"BG_ChipTitle",566,425,358,32);
            bool buy=!selected.owned && selected.offer!=null,ready=Data.Level(viewId)>=selected.level,active=selected.id==current;
            Caption(popup,"required:",600,425,120,32,17,Citrus);
            Caption(popup,active?"Equipped":"Lv."+selected.level,574,425,334,32,17,Citrus,TextAnchor.MiddleRight);
            string figures=inspectPanel==0?ArmStats(selected.id,false):inspectPanel==1?ArmStats(selected.id,true):
                inspectPanel==2?AbilityStats(selected.suit,equipped):selected.part.Summary;
            Caption(popup,figures,36,461,600,74,16,Icy);
            string currency=buy && selected.offer.gems==0?"gold":"diamonds";
            int price=buy?selected.offer.gems>0?selected.offer.gems:selected.offer.gold:0;
            if(buy)
            {
                Tile(popup,currency=="gold"?"Icon_gold":"Icon_Bluegem",612,480,34,currency=="gold"?28:34);
                Caption(popup,price.ToString("N0"),652,476,84,42,19,Icy,TextAnchor.MiddleLeft,true);
            }
            Caption(popup,gearNotice,566,527,360,24,14,Citrus,TextAnchor.MiddleCenter);
            Tile(popup,"BTN_VSnormal",737,464,187,62,()=>{
                if(active)return;
                if(!ready)gearNotice="Requires Lv."+selected.level;
                else if(buy)
                {
                    if((currency=="gold"?Data.gold:Data.gems)<price)gearNotice="Not enough "+currency;
                    else if(confirmGear!=selected.id)
                    {
                        confirmGear=selected.id;
                        gearNotice="Spend "+price.ToString("N0")+" "+currency+"? Click again";
                    }
                    else
                    {
                        confirmGear=0;
                        bool paid=inspectPanel==2?Data.BuyAbility(viewId,selected.id):Data.Buy(selected.offer).StartsWith("Received");
                        gearNotice=paid?"Purchased":"Not available";
                    }
                }
                else if(selected.part!=null?Data.FitPart(viewId,Slot(inspectPanel),selected.id):Data.Equip(viewId,selected.suit))
                {
                    game.Sound("pick_item");
                    game.PreviewChassis(viewId);
                    gearNotice="";
                }
                Show(page);
            },active || !ready || !selected.owned && !buy?new Color(.72f,.72f,.72f):Color.white);
            Caption(popup,buy?confirmGear==selected.id?"CONFIRM":"BUY":"EQUIP",757,465,160,60,24,Panel,TextAnchor.MiddleCenter,true);
        }
    }
}
