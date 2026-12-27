using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    internal sealed partial class HangarView
    {
        private const string HangarAssets="Combat760/UI/Hangar/";
#pragma warning disable 0649
        [Serializable] private sealed class ItemArt
        {
            public int id,defence,cabinProtect,skillProtect,ATKResistance,BombResistance;
            public string title,image;
        }
        [Serializable] private sealed class Reward
        {
            public int mech,level,item;
        }
        [Serializable] private sealed class HangarData
        {
            public ItemArt[] items;
            public Reward[] unlocks;
        }
#pragma warning restore 0649
        private readonly Dictionary<int,ItemArt> parts=new();
        private HangarData chartData;
        private Vector2 chartOffset;
        private ScrollRect chartScroll;
        private int chartFilter,viewId,inspectPanel=-1,armPage;
        private bool showAttributes;
        // 0 body, 1 weapons, 2 skill.
        private int attributeTab;
        // Labels of MechUpgradeWindow, MechArmour and MechaListItem.
        private static readonly Color Panel=new(.301f,.168f,.078f),TextColor=Color.white,Citrus=new(.7f,.83f,.4f),Tangerine=new(1,.59f,.26f),Icy=new(.78f,.9f,1);

        private void LoadChart()
        {
            if(chartData!=null)return;
            chartData=JsonUtility.FromJson<HangarData>(Resources.Load<TextAsset>(HangarAssets+"Hangar").text);
            foreach(var item in chartData.items)parts.Add(item.id,item);
            foreach(var p in UpgradeGear.All.parts)
                if(!parts.ContainsKey(p.id))parts.Add(p.id,new ItemArt{id=p.id,title=p.title,image=p.art,
                    defence=p.defence,cabinProtect=p.cabinProtect,skillProtect=p.skillProtect,
                    ATKResistance=p.ATKResistance,BombResistance=p.BombResistance});
        }
        private static RectTransform Widget(Transform parent,string key,float x,float y,float w,float h)
        {
            var rect=new GameObject(key,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.pivot=rect.anchorMin=rect.anchorMax=new Vector2(0,1);
            rect.anchoredPosition=new Vector2(x,-y);
            rect.sizeDelta=new Vector2(w,h);
            return rect;
        }
        private Image Tile(Transform parent,string key,float x,float y,float w,float h,Action action=null,Color? color=null)
        {
            var image=Widget(parent,key,x,y,w,h).gameObject.AddComponent<Image>();
            if(Kit.Sprites.TryGetValue(key,out var sprite))
            {
                image.sprite=sprite;
                if(sprite.border.sqrMagnitude>0)
                {
                    image.type=Image.Type.Sliced;
                    image.pixelsPerUnitMultiplier=1.265f;
                }
            }
            image.color=color??(key=="bg_Title (2)"?Kit.Seen(.208f,.212f,.255f,.89f):Color.white);
            return Click(image,action);
        }
        private T Click<T>(T image,Action action) where T:Graphic=>Sheet.Press(image,action==null?null:()=>{message="";action();});
        private RawImage Icon(Transform parent,string key,float x,float y,float w,float h,Action action=null)
        {
            var image=Widget(parent,key,x,y,w,h).gameObject.AddComponent<RawImage>();
            image.texture=Kit.Picture(key);
            image.enabled=image.texture;
            return Click(image,action);
        }
        private Text Caption(Transform parent,string value,float x,float y,float w,float h,int size,
            Color? tint=null,TextAnchor alignment=TextAnchor.MiddleLeft,bool bold=false,string like=null)
        {
            // Render the small NGUI text at a high internal resolution on scaled PC canvases.
            const int density=3;
            var t=Widget(parent,"Label",x,y,w*density,h*density).gameObject.AddComponent<Text>();
            t.rectTransform.localScale=Vector3.one/density;
            size*=density;
            t.raycastTarget=false;
            t.text=value;
            t.font=bold?Kit.Title:Kit.Plain;
            t.fontSize=size;
            t.color=tint??Color.white;
            t.alignment=alignment;
            t.horizontalOverflow=HorizontalWrapMode.Overflow;
            t.verticalOverflow=VerticalWrapMode.Overflow;
            if(bold)t.lineSpacing=1.42f;
            var look=Kit.Find(like??value,t.color);
            Kit.Shade(t,look);
            Sheet.Space(t,size,w*density,bold);
            Kit.Rim(t,look);
            return t;
        }
        private void ChartFrame(string lead,string title)
        {
            Pin(Tile(root,"bg_MechTitle",0,0,615,55),-1,1);
            Pin(Tile(root,"MechTitle",7,4,43,40),-1,1);
            bool wide=lead.Length>4;
            Pin(Caption(root,lead,52,-5,wide?211:134,52,46,null,TextAnchor.MiddleLeft,true),-1,1);
            Pin(Caption(root,title,wide?268:188,-1,262,43,30,null,TextAnchor.MiddleLeft,true),-1,1);
            Pin(Icon(root,"Back",1021,1,55,54,Back),1,1);
            Pin(Icon(root,"Chat",0,547,63,52,()=>Show(Page.Guide)),-1,-1);
            // Mirrored around its middle: the client shows it pointing into the screen.
            var expand=Tile(root,"Icon_Arrow4",-2,501,35,35,()=>Choose(Page.Home)).rectTransform;
            expand.pivot=new Vector2(.5f,1);
            expand.anchoredPosition+=Vector2.right*17.5f;
            expand.localScale=new Vector3(-1,1,1);
            Pin(expand,-1,-1);
        }
        private void Hangar()
        {
            ChartFrame("ENHANCE","MECH HANGAR");
            Pin(Tile(root,"BTN_MechShop2",72,544,64,55,()=>Show(Page.Market)),-1,-1);
            Page[] pages={Page.Hangar,Page.Appearance,Page.Fight,Page.Depot,Page.Repair};
            for(int i=0;i<5;i++)
            {
                int id=i;
                Icon(root,(chartFilter==id?"FilterOn":"Filter")+id,64,81+i*66.5f,113,61,()=>{
                    chartFilter=id;
                    chartOffset=Vector2.zero;
                    Show(Page.Hangar);
                });
                Pin(Icon(root,(i==0?"TabOn":"Tab")+id,285+i*157.2f,545,166,58,()=>Show(pages[id])),1,-1);
            }
            Tile(root,"BG_Alpha60",182,78,828,423);
            Tile(root,"BG_MechaTitle",184,81,823,61);
            var header=Widget(root,"Generation titles",190,81,816,61);
            header.gameObject.AddComponent<RectMask2D>();
            var track=Widget(header,"Headers",0,0,995,61);
            for(int i=0;i<3;i++)
            {
                var tint=i==0?Color.white:Citrus;
                Tile(track,"Arrow_Name",22+344*i,21,24.5f,19,null,tint);
                Caption(track,new[]{"G.I","G.II","G.III"}[i],58+344*i,14.5f,140,46,26,tint,TextAnchor.MiddleLeft,true);
            }
            var list=Tile(root,"Generations",190,142,817,354,null,Color.clear);
            list.raycastTarget=true;
            list.gameObject.AddComponent<RectMask2D>();
            var entries=new List<int>();
            for(int i=0;i<Chassis.Standard.Length;i++)
                if(chartFilter==0 || Catalog.roster[2*i].tier==chartFilter)entries.Add(i);
            var content=Widget(list.transform,"Mech chart",0,0,995,Mathf.Max(354,entries.Count*103+7));
            var scroll=chartScroll=list.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=list.rectTransform;
            scroll.content=content;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=54;
            scroll.decelerationRate=.09f;
            void Align()
            {
                track.anchoredPosition=new Vector2(content.anchoredPosition.x,0);
                chartOffset=content.anchoredPosition;
            }
            scroll.onValueChanged.AddListener(_=>Align());
            content.anchoredPosition=chartOffset;
            Align();
            if(entries.Count==0)
                Caption(content,"No time-limited mechs",0,135,810,40,20,Icy,TextAnchor.MiddleCenter);
            for(int n=0;n<entries.Count;n++)
            {
                int id=entries[n];
                float y=7+103*n;
                ChartCard(content,id,false,7,y);
                ChartCard(content,id,true,351,y);
                Tile(content,"BG_ChipTitle",695,y,292,98.5f);
                Caption(content,"NOT OPEN YET",698,y+4.5f,292,98.5f,22,new Color(.588f,.588f,.588f),TextAnchor.MiddleCenter,true);
            }
        }
        private static string ClassIcon(int tier)=>Kit.ClassIcon(tier);
        // MechaListItem. UpdateState dims the card of a mech that is not built yet.
        private void ChartCard(RectTransform parent,int id,bool second,float x,float y)
        {
            bool built=!second || Data.Advanced(id);
            var dim=built?Color.white:new Color(.706f,.706f,.706f);
            var suit=Catalog.roster[2*id+(second?1:0)];
            var plan=Data.Recipe(id);
            var card=Tile(parent,"BG_Normal",x,y,292,98.5f,()=>{
                if(built)Inspect(id);
                else {factoryChassis=id;Show(Page.Factory);}
            },new Color(1,1,1,built?1:.784f)).rectTransform;
            card.gameObject.AddComponent<RectMask2D>();
            // The picture of the mech covers the lock and the beginning of these words.
            bool locked=!built && Data.Level(id)<plan.needLevel;
            if(locked)Tile(card,"Icon_Locked",136,58.5f,19.5f,23);
            if(built && Data.squad.Contains(id) && Data.Advanced(id)==second)
                Caption(card,"IN BATTLE",108,56.5f,140,35,17,Tangerine,TextAnchor.MiddleCenter,true);
            Icon(card,suit.portrait,-26,10,205,87).color=built?Color.white:new Color(.667f,.667f,.667f,.706f);
            if(id!=2)Icon(card,built?"icon_mechelite":"icon_mechelite1",0,33.5f,114,62);
            Caption(card,suit.name,80,4,179,32,16,dim,TextAnchor.MiddleRight);
            Tile(card,ClassIcon(suit.tier),265,11.5f,19.5f,22,null,dim);
            if(built)Caption(card,"LV."+Data.Level(id),231,54.5f,60,34,17,Citrus,TextAnchor.MiddleLeft,true);
            else
            {
                if(!locked)
                {
                    Tile(card,"BTN_Checkall1",192,51,98,44);
                    Caption(card,"MANUFACTURE",194,55,94,37,12,null,TextAnchor.MiddleCenter,true);
                }
                else
                {
                    // Three words of the client that run into each other in English.
                    var faint=new Color(1,1,1,.5f);
                    Caption(card,"G.I",142,58.5f,60,34,16,faint,TextAnchor.MiddleCenter,true,"unlock");
                    Caption(card,"LV."+plan.needLevel,164,59,80,34,16,faint,TextAnchor.MiddleCenter,true,"unlock");
                    Caption(card,"UNLOCK",169,58.5f,120,34,16,faint,TextAnchor.MiddleRight,true);
                }
            }
            for(int i=0;i<2;i++)
            {
                float dx=x+301+i*12;
                if(built && !second)Tile(parent,"Arrow_Right",dx,y+34,29,31);
                else Tile(parent,"Arrow_Grey",dx+6,y+42,16,16);
            }
        }
        private void TickChart()
        {
            if(page==Page.Hangar)
            {
                float dx=(Input.GetKey(KeyCode.LeftArrow)?1:0)-(Input.GetKey(KeyCode.RightArrow)?1:0);
                if(dx!=0)
                {
                    var content=chartScroll.content;
                    var pos=content.anchoredPosition;
                    pos.x=Mathf.Clamp(pos.x+dx*Time.unscaledDeltaTime*430,-178,0);
                    content.anchoredPosition=pos;
                }
                return;
            }
            if(inspectPanel>=0 || showAttributes)return;
            if(Input.GetMouseButtonDown(0))dragging=Input.mousePosition.x<Screen.width*.33f && !events.IsPointerOverGameObject();
            if(Input.GetMouseButtonUp(0))dragging=false;
            if(dragging)game.PreviewYaw-=Input.GetAxisRaw("Mouse X")*4.5f;
            if(Input.GetKeyDown(KeyCode.LeftArrow))Inspect((viewId+7)%8);
            if(Input.GetKeyDown(KeyCode.RightArrow))Inspect((viewId+1)%8);
        }
        private void Inspect(int id)
        {
            if(page!=Page.Inspect)inspectReturn=page is Page.Fight or Page.Depot or Page.Hall?page:Page.Hangar;
            viewId=id;
            inspectPanel=-1;
            showAttributes=false;
            game.PreviewChassis(id);
            Show(Page.Inspect);
        }

        private void Upgrade()
        {
            ChartFrame("MECH","UPGRADE");
            var spec=Data.Equipped(viewId);
            var level=Data.Stats(viewId);
            var levels=Catalog.plans[Data.Record(viewId)].levels;
            // MechUpgradeWindow shows the mech over the full height in the left third of the screen.
            var preview=Widget(root,"Mech preview",189-304,0,608,608).gameObject.AddComponent<RawImage>();
            preview.texture=game.Preview;
            preview.raycastTarget=false;
            preview.enabled=!showAttributes;
            Tile(root,"bg_Title (2)",63,60,161,52);
            Tile(root,"bg_LevelBar1",63,60,162,33);
            Tile(root,ClassIcon(spec.tier),72,76,19,21);
            Caption(root,spec.name,94,65,130,39,15);
            Tile(root,"BTN_Fold",226,60,118,53,()=>{showAttributes=!showAttributes;Show(page);});
            Caption(root,"MECH\nATTRIBUTE",222,64,114,53,20,TextColor,TextAnchor.MiddleCenter,true);
            var arrow=Tile(root,"Icon_Arrow3",339,74,23,20);
            arrow.rectTransform.localRotation=Quaternion.Euler(0,0,-90);
            if(showAttributes)
            {
                arrow.rectTransform.anchoredPosition+=new Vector2(-20,-23);
                arrow.rectTransform.localRotation=Quaternion.Euler(0,0,90);
                Attributes(spec,level);
            }
            Tile(root,"BG_Alpha60",349,57,656,397);
            Tile(root,"bg_Title (2)",352,60,650,38);
            Tile(root,"bg_LevelBar1",352,60,162,33);
            Caption(root,"Equip slot",306,54.7f,200,37,18,null,TextAnchor.MiddleCenter);
            var names=new[]{spec.weaponName,spec.meleeName,spec.skillName};
            var categories=new[]{"<Ranged Weapon>","<Melee Weapon>","<Skill Set>"};
            var pictures=new[]{spec.weaponArt,spec.MeleeArt,spec.skillArt};
            var grades=new[]{Arsenal.Item(spec.unlockWeapon)?.quality??1,spec.edgeQuality,spec.skillQuality};
            for(int slot=0;slot<3;slot++)
            {
                int tab=slot;
                float y=103+slot*100;
                var cell=Tile(root,"BG_Normal",353,y,341,97,()=>OpenPanel(tab)).rectTransform;
                Tile(cell,"bg_Weapon",2,3,178,90);
                Icon(cell,pictures[slot],6,9,171,78);
                Caption(cell,names[slot],185,5,154,36,16,TextColor);
                Caption(cell,categories[slot],182,50,157,38,16,new Color(.678f,.686f,.678f));
                Tile(cell,Kit.Frame(grades[slot]),-3,-2,347,102);
            }
            for(int j=0;j<level.parts.Length;j++)
            {
                int panel=4+j;
                int code=level.parts[j];
                var part=parts[code];
                int x=697+103*(j%3),y=103+100*(j/3);
                var box=Tile(root,"bg_Part",x,y,100,97,()=>OpenPanel(panel)).rectTransform;
                box.gameObject.AddComponent<RectMask2D>();
                Icon(box,part.image,-53,16,206,80);
                Caption(box,part.title,2,3,96,22,13,Icy,TextAnchor.MiddleCenter);
                Tile(box,"bg_mechWeapon"+UpgradeGear.Part(code).quality,-2,-1,105,100);
            }
            int lv=level.level;
            bool max=lv==levels.Length;
            int goal=max?level.xp:levels[lv].xp;
            int progress=Data.xp[viewId]-level.xp;
            int needed=Mathf.Max(1,goal-level.xp);
            Tile(root,"bg_Title (2)",353,403,650,45);
            Tile(root,"bg_LevelBar",353,403,162,33);
            Caption(root,"LV."+lv,363,401,96,48,30,Citrus,TextAnchor.MiddleLeft,true);
            Tile(root,"BG_Alpha60",459,434,538,9);
            Tile(root,"bar_green",459,432,538*(max?1:Mathf.Clamp01((float)progress/needed)),14);
            Caption(root,max?"MAX":Data.xp[viewId]+"/"+goal,500,400,498,34,17,Citrus,TextAnchor.MiddleRight);
            Reward next=Array.Find(chartData.unlocks,r=>r.mech==spec.id && r.level>lv);
            if(next!=null)
            {
                var award=parts[next.item];
                string when=next.level==lv+1?"Unlocked Next Lv":"Unlocked Lv."+next.level;
                Caption(root,when+":",335,454,200,38,20,Icy,TextAnchor.MiddleCenter);
                Caption(root,award.title,531,454,415,38,20,new Color(.95f,.88f,.6f));
                Icon(root,award.image,512,498,169,77);
            }
            Tile(root,"BTN_VSnormal",814,494,195,63,()=>OpenPanel(3));
            Caption(root,"EXP\nMAGCARD",841,493,148,61,21,new Color(.318f,.192f,.11f),TextAnchor.MiddleCenter,true,"Use MagCard");
            if(inspectPanel>=0)PanelContents(spec);
        }
        // The displayed defence sums 3000 over the damage share of the body, engine and armour plate.
        internal static int Proof(GearPart[] kit,Func<GearPart,int> share)
        {
            int sum=0;
            foreach(var part in kit)
                if(part!=null && part.slot is 0 or 1 or 8 && share(part)>0)sum+=3000/share(part);
            return sum;
        }
        private void Attributes(SuitSpec spec,LevelSpec stats)
        {
            string[] modes={"BTN_MechBody","BTN_MechWeapon","BTN_MechSkill"};
            for(int i=0;i<3;i++)
            {
                int tab=i;
                if(i==attributeTab)Tile(root,"Spotlight_Blue",107+70*i,547,56,56,null,Tangerine);
                Tile(root,modes[i],116+70*i,556,38,38,()=>{attributeTab=tab;Show(page);},i==attributeTab?Color.white:new Color(.7f,.7f,.7f));
            }
            void Title(string text,float y)
            {
                Tile(root,"BG_Alpha60",63,y,282,44);
                Caption(root,text,77,y,250,44,19,Citrus);
            }
            void Line(string label,float value,float y,float h=33.5f,int size=17)
            {
                Tile(root,"BG_Alpha60",63,y,282,h-.7f);
                Caption(root,label,77,y,190,h-.7f,size,Icy);
                Caption(root,value.ToString("0.#"),240,y,64,h-.7f,size,Citrus,TextAnchor.MiddleRight);
            }
            if(attributeTab==1)
            {
                var gun=Arsenal.Reading(spec.unlockWeapon);
                var blade=Arsenal.Reading(spec.unlockMelee);
                Title("Ranged Weapon Attribute",112);
                (string,float)[] ranged={("DMG",gun.damage),("Blast",gun.blast),("Fire Rate",gun.rate),("Accuracy",gun.aim),("Stability",gun.steady),("AP",gun.pierce),("Range",gun.range)};
                for(int n=0;n<ranged.Length;n++)Line(ranged[n].Item1,ranged[n].Item2,157+33.5f*n);
                Title("Equip Slot",157+33.5f*7);
                (string,float)[] close={("Melee DMG",blade.damage),("Attack Range",blade.range),("Attack Speed",blade.aim),("Armor Piercing",blade.pierce)};
                for(int n=0;n<4;n++)Line(close[n].Item1,close[n].Item2,436.5f+27*n,27,16);
                return;
            }
            if(attributeTab==2)
            {
                Title("Skill Attribute",112);
                var move=UpgradeGear.Movement(spec.unlockSkill);
                var rows=new List<(string,float)>{("Launch Energy",spec.activeEn)};
                if(spec.skillType!=2)rows.Add(("Energy Cost",spec.lossEnPerSec));
                switch(spec.skillType)
                {
                    case 1:rows.Add(("Floating Speed",move?.velocityBar??0));rows.Add(("Floating Height",move?.riseBar??0));break;
                    case 2:rows.Add(("Launch Num",spec.rocketNum));rows.Add(("Damage Range",spec.skillRadius*10));rows.Add(("Rocket DMG",spec.skillPower));break;
                    case 3:rows.Add(("Shield Spread",spec.Ability.shieldSpread));break;
                    case 4:rows.Add(("Invisible Speed",move?.velocityBar??0));rows.Add(("Melee Bonus",move?.meleebuff??0));break;
                    case 6 or 7:rows.Add(("Devices",Mathf.Max(1,spec.mineNum)));rows.Add(("DMG",spec.skillPower));break;
                    default:rows.Add(("Turret DMG",spec.turretDamage));rows.Add(("Lifetime",spec.maintain));break;
                }
                for(int n=0;n<rows.Count;n++)Line(rows[n].Item1,rows[n].Item2,157+33.5f*n);
                return;
            }
            Title("Attribute",112);
            // The same 23 rows, order and rounding as the original attribute page.
            var kit=Array.ConvertAll(stats.parts,UpgradeGear.Part);
            int Total(Func<GearPart,int> stat){int sum=0;foreach(var p in kit)if(p!=null)sum+=stat(p);return sum;}
            string[] labels={"Body HP","Body Armor","Armor Thickness","Move Speed","Max Energy","Energy Regain",
                "Live fire Defence","Blast Proof","Cockpit Durability","Weapon Durability","Legs Durability","SkillSet Durability",
                "DMG Up","Weapon Cooling","Shooting Rate Up","Shooting Accuracy","Move Accuracy","Floating Stability",
                "Shielding Stability","Accuracy Up","Diffusion Reduced","Recoil Reduced","Parts Repair"};
            float[] values={spec.hp,spec.armor,spec.Thickness,spec.velocity_base/20,spec.maxEn,spec.enRecover,
                Proof(kit,x=>x.ATKResistance),Proof(kit,x=>x.BombResistance),spec.cabinProtect,spec.weaponProtect,spec.legProtect,spec.skillProtect,
                Total(x=>x.percentMeleeDmg)-100,Total(x=>x.percentCooldown)-100,100-Total(x=>x.percentShootSpeed),Total(x=>x.turnDistribution),
                Total(x=>x.moveDistribution),Total(x=>x.floatDistribution),Total(x=>x.shieldDistribution),Total(x=>x.standDistribution),
                Total(x=>x.shootDistribution),Total(x=>x.shootRecoil),spec.repairSpeed};
            for(int n=0;n<labels.Length;n++)Line(labels[n],values[n],157+17.1f*n,17.1f,13);
        }
        private void OpenPanel(int tab)
        {
            inspectPanel=tab;
            choiceId=confirmGear=armPage=hotPage=0;
            gearNotice="";
            Show(Page.Inspect);
        }
        private void PanelContents(SuitSpec spec)
        {
            Tile(root,"Dim",0,0,1080,608,Back,new Color(0,0,0,.71f));
            bool equipment=inspectPanel!=3;
            string heading=inspectPanel switch{0=>spec.weaponName,1=>spec.meleeName,2=>spec.skillName,3=>"EXP MAGCARD",_=>parts[Data.Stats(viewId).parts[inspectPanel-4]].title};
            var popup=Tile(root,"BG_ChallengeCard",67,equipment?27:139,946,equipment?554:330).rectTransform;
            popup.GetComponent<Image>().raycastTarget=true;
            Caption(popup,heading.ToUpperInvariant(),145,1,658,47,27,null,TextAnchor.MiddleCenter,true);
            Tile(popup,"BTN_close",890,6,51,46,Back);
            if(equipment){GearPanel(popup,spec);return;}
            if(inspectPanel==3)
            {
                int index=0;
                foreach(var g in Catalog.goods)
                {
                    if(g.xp<=0)continue;
                    int x=39+294*index++;
                    Tile(popup,"BG_Normal",x,68,275,142);
                    Icon(popup,g.art,x+40,73,195,88);
                    Caption(popup,g.name+"   ×"+Data.Quantity(g.id),x+5,156,265,45,20,Icy,TextAnchor.MiddleCenter);
                    bool use=Data.Quantity(g.id)>0;
                    Tile(popup,"BTN_VSnormal",x+20,220,235,56,()=>{
                        if(!use){shopPage=0;Show(Page.Market);return;}
                        message=Data.Consume(viewId,g.id,1);
                        Show(page);
                    });
                    Caption(popup,use?"USE   +"+g.xp+" EXP":"SHOP",x+23,220,229,56,19,Panel,TextAnchor.MiddleCenter,true);
                }
                Caption(popup,message,100,277,746,42,19,Citrus,TextAnchor.MiddleCenter);
            }

        }
    }
}
