using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MechFront
{
    // Menu windows of the mech mode. Positions, sizes and sprites are those of the client's own windows
    // (MechHomeWindow and the others in its menu scene). Lobby.cs, MechHangar.cs and GearPanel.cs hold the pages.
    internal sealed partial class HangarView
    {
        private enum Page { Home, Guide, Exit, Roster, Hangar, Inspect, Factory, Appearance, Fight, Squad, Rating, Cores, Depot, Repair, Mend, Hall, Market }
        private readonly FieldGame game;
        private readonly RectTransform container;
        private readonly RawImage background;
        private readonly Texture2D lobby=Resources.Load<Texture2D>("Combat760/Scene/BG_MainWindow1");
        private readonly EventSystem events;
        private RectTransform root;
        private Page page;
        private string message="";
        private bool dragging,resourcesOpen;
        private HangarProfile Data=>game.Profile;
        private int Current=>game.SelectedChassis;
        private static Archive49 Catalog=>Archive49.Data;

        private static readonly Color Lime=new(.7f,.83f,.4f),Green=new(.39f,.93f,.19f),Ember=new(1,.58f,.26f),Honey=new(.84f,.66f,.35f),
            Ash=new(.67f,.67f,.67f),Silver=new(.78f,.78f,.78f),Pale=new(.78f,.9f,1),Mist=new(.72f,.82f,.87f),
            Cocoa=new(.26f,.16f,.09f),Navy=new(.16f,.17f,.22f),
            // A chosen tab.
            Chosen=new(.302f,.255f,.212f),Faint=new(0,0,0,.502f);

        public HangarView(FieldGame game,RectTransform parent,EventSystem events)
        {
            this.game=game;
            container=parent;
            this.events=events;
            LoadChart();
            var backdrop=new GameObject("Workshop",typeof(RectTransform),typeof(RawImage));
            var area=backdrop.GetComponent<RectTransform>();
            area.SetParent(parent,false);
            area.anchorMin=Vector2.zero;
            area.anchorMax=Vector2.one;
            area.offsetMin=area.offsetMax=Vector2.zero;
            background=backdrop.GetComponent<RawImage>();
            background.texture=Kit.Picture("Hangar");
            background.raycastTarget=false;
        }

        // Rows and buttons at the edge keep to the edge on wider and taller windows, like the anchors of the client.
        private readonly List<(RectTransform rect,Vector2 home,Vector2 side)> pins=new();
        private T Pin<T>(T item,int x,int y) where T:Component
        {
            var rect=(RectTransform)item.transform;
            pins.Add((rect,rect.anchoredPosition,new Vector2(x,y)));
            return item;
        }
        private Vector2 lastSize;
        private void Layout()
        {
            if(container.rect.size!=lastSize)Arrange();
        }
        private void Arrange()
        {
            var size=lastSize=container.rect.size;
            float scale=Mathf.Min(size.x/root.sizeDelta.x,size.y/root.sizeDelta.y);
            if(scale<.01f)return;
            root.localScale=Vector3.one*scale;
            var spare=(size/scale-root.sizeDelta)*.5f;
            foreach(var pin in pins)pin.rect.anchoredPosition=pin.home+spare*pin.side;
        }

        public void Home()=>Show(Page.Home);
        public void Repair()=>Show(Page.Repair);
        public void Hall()=>Show(Page.Hall);
        private Page inspectReturn=Page.Hangar;
        private void Back()
        {
            if(greeting){Dismiss();return;}
            if(resourcesOpen){resourcesOpen=false;Show(page);return;}
            switch(page)
            {
                case Page.Home:Show(Page.Exit);break;
                case Page.Inspect:
                    if(cardPick){cardPick=false;Show(page);}
                    else if(inspectPanel>=0 || showAttributes)
                    {
                        inspectPanel=-1;
                        showAttributes=false;
                        Show(Page.Inspect);
                    }
                    else Show(inspectReturn);
                    break;
                case Page.Factory:Show(Page.Hangar);break;
                case Page.Squad or Page.Cores:Show(Page.Fight);break;
                case Page.Rating:Show(ratingReturn);break;
                case Page.Mend:Show(Page.Repair);break;
                case Page.Roster:Show(rosterReturn);break;
                case Page.Fight when fightFromHall:fightFromHall=false;Show(Page.Hall);break;
                default:Home();break;
            }
        }
        private static bool Overlay(Page target)=>target is Page.Guide or Page.Exit or Page.Roster or Page.Squad or Page.Rating or Page.Mend;

        private void Show(Page target)
        {
            bool enter=page!=target || !root;
            if(enter)
            {
                if(!Overlay(target) && !Overlay(page)){trial=-1;strip=0;badges=false;listStart=Vector2.zero;selling=false;cart.Clear();}
                resourcesOpen=false;
                armed=0;
                message="";
                if(page is Page.Inspect or Page.Factory)game.RefreshPreview();
                if(target==Page.Hangar && page is not (Page.Inspect or Page.Factory))
                {
                    chartFilter=0;
                    chartOffset=Vector2.zero;
                }
            }
            page=target;
            game.FrameShowroom(page==Page.Appearance?FieldGame.Frame.Paint:page==Page.Inspect?FieldGame.Frame.Upgrade:
                page==Page.Factory?FieldGame.Frame.Make:FieldGame.Frame.Home);
            if(enter)
            {
                game.FaceShowroom();
                if(page is Page.Home or Page.Appearance)game.RefreshPreview();
                if(page==Page.Factory)game.PreviewChassis(factoryChassis);
            }
            background.texture=page==Page.Market?lobby:Kit.Picture("Hangar");
            background.color=page==Page.Market?Kit.Seen(.5f,.5f,.55f):Color.white;
            pins.Clear();
            dragging=false;
            events.SetSelectedGameObject(null);
            if(root)
            {
                root.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(root.gameObject);
            }
            root=new GameObject(target.ToString(),typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(container,false);
            if(page is Page.Hangar or Page.Inspect or Page.Factory)
            {
                root.sizeDelta=new Vector2(1080,608);
                if(page==Page.Inspect)Upgrade();else Hangar();
                if(page==Page.Factory)ManufacturePage(Layer());
            }
            else
            {
                root.sizeDelta=new Vector2(Sheet.Wide,Sheet.High);
                var s=new Sheet(root);
                switch(page)
                {
                    case Page.Home:HomePage(s);break;
                    case Page.Guide:HomePage(s);GuideWindow(Shade(s));break;
                    case Page.Exit:HomePage(s);ExitWindow(Shade(s));break;
                    case Page.Roster:if(rosterReturn==Page.Hall)HallPage(s);else HomePage(s);RosterWindow(Shade(s));break;
                    case Page.Appearance:CoatingPage(s);break;
                    case Page.Fight:FightPage(s);break;
                    case Page.Squad:FightPage(s);SquadWindow(Shade(s));break;
                    case Page.Rating:if(ratingReturn==Page.Hall)HallPage(s);else FightPage(s);RatingWindow(Shade(s));break;
                    case Page.Cores:CorePage(s);break;
                    case Page.Depot:DepotPage(s);break;
                    case Page.Repair:RepairPage(s);break;
                    case Page.Mend:RepairPage(s);MendWindow(Shade(s));break;
                    case Page.Hall:HallPage(s);break;
                    case Page.Market:MarketPage(s);break;
                }
            }
            if(resourcesOpen)ResourceWindow(Shade(Layer()));
            else if(Data.promoted)Greet();
            Arrange();
        }
        // A sheet on the 1366 grid above pages that still use their own grid.
        private Sheet Layer()
        {
            if(root.sizeDelta.x==Sheet.Wide)return new Sheet(root);
            var layer=new GameObject("Layer",typeof(RectTransform)).GetComponent<RectTransform>();
            layer.SetParent(root,false);
            layer.sizeDelta=new Vector2(Sheet.Wide,Sheet.High);
            layer.localScale=Vector3.one*(root.sizeDelta.x/Sheet.Wide);
            return new Sheet(layer);
        }
        private Sheet Shade(Sheet s)
        {
            s.Fill(new Color(0,0,0,.62f),0,0,4000,3000,Back);
            return s;
        }
        // An empty plate that keeps clicks from reaching the shade behind a window.
        private static void Block(Sheet s,float x,float y,float w,float h)=>s.Fill(Color.clear,x,y,w,h).raycastTarget=true;
        private void Go(string note)
        {
            message=note;
            Show(page);
        }

        private void NextMech(int step)
        {
            game.ChooseChassis((Current+step+8)%8);
            trial=-1;
            Show(page);
        }
        public void Tick()
        {
            Layout();
            if(Input.GetKeyDown(KeyCode.Escape)){Back();return;}
            if(greeting && Input.GetKeyDown(KeyCode.Return)){Dismiss();return;}
            if(resourcesOpen || greeting)return;
            if(page is Page.Home or Page.Appearance)
            {
                if(Input.GetMouseButtonDown(0))dragging=Input.mousePosition.x<Screen.width*.44f && !events.IsPointerOverGameObject();
                if(Input.GetMouseButtonUp(0))dragging=false;
                if(dragging)game.PreviewYaw-=Input.GetAxisRaw("Mouse X")*4.5f;
                if(Input.GetKeyDown(KeyCode.RightArrow))NextMech(1);
                if(Input.GetKeyDown(KeyCode.LeftArrow))NextMech(-1);
            }
            if(Input.GetKeyDown(KeyCode.Return) && !events.currentSelectedGameObject)
            {
                if(page==Page.Home)Show(Page.Hall);
                else if(page==Page.Hall)Launch();
            }
            if(page is Page.Hangar or Page.Inspect)TickChart();
        }

        // The home, the header and the corner buttons.
        private void Preview(Sheet s,float x)
        {
            var picture=s.Art(game.Preview,x,0,Sheet.High,Sheet.High);
            picture.name="3D inspection";
        }
        private void HomePage(Sheet s)
        {
            Preview(s,-287);
            Header(s);
            void Hex(string key,float x,float y,Action action)
            {
                var image=s.Box(key,x,y,214,186).gameObject.AddComponent<HexGraphic>();
                image.texture=Kit.Picture(key);
                Sheet.Press(image,action);
            }
            Hex("btn_pandect",124,152,()=>Show(Page.Hangar));
            Hex("btn_spraypaint",124,-39,()=>Show(Page.Appearance));
            Hex("btn_suite",292,58,()=>Show(Page.Fight));
            Hex("btn_garage",460,152,()=>Show(Page.Depot));
            Hex("btn_repair",460,-40,()=>Show(Page.Repair));
            s.Art("btn_fight",280,-227,499,120,()=>Show(Page.Hall));
            Flare.Put(s.Parent,"P_JiJiaZhandou",280,-227);
            Corner(s,false);
            Flare.Put(Pin(s.Put("BTN_MechShop",-525,-343,130,70,()=>Show(Page.Market)),-1,-1).transform,"P_JijiaJiemian07");
            Pin(s.Put("BG_MechBack",641,-343,86,70,()=>Show(Page.Guide)),1,-1);
            Pin(s.Put("Icon_Help",642,-342,35,39),1,-1);
        }
        private void Header(Sheet s)
        {
            // HeaderBar of the client: UserInfo on the left, the purse on the right.
            Pin(s.Put("Bar_TopLeft",-469.7f,347.3f,425,72),-1,1);
            Pin(s.Art(Account.Data.portrait,-651.7f,351.3f,60,60),-1,1);
            Pin(s.Art(Data.Grade.icon,-590.7f,352.3f,60,60),-1,1);
            Pin(s.Put("Icon_VIP_0",-513.7f,364.3f,84,18),-1,1);
            Pin(s.Write("LV."+Data.rank,-555.7f,339,90,23,Lime,TextAnchor.MiddleLeft,true),-1,1);
            Pin(s.Write(HangarProfile.Nick,-464.7f,365.3f,180,22,null,TextAnchor.MiddleLeft),-1,1);
            Pin(s.Put("BG_Exp",-370.2f,335.3f,189,14),-1,1);
            Pin(s.Put("BG_ExpFore",-464.7f+94*Data.ExpShare,335.3f,188*Data.ExpShare,18),-1,1);

            Color light=new(.76f,.76f,.76f);
            Pin(s.Put("Bar_TopRight",291,347.5f,784,73,OpenResources),1,1);
            void Purse(string icon,float x,bool more,int value,float at,float w)
            {
                Pin(s.Put(icon,x,352,62,62),1,1);
                if(more)Pin(s.Put("BTN_Recharge",x+30.5f,336.5f,34,34),1,1);
                Pin(s.Write(value.ToString(),at,354,w,26,light,TextAnchor.MiddleLeft),1,1);
            }
            Purse("Icon_whitegem",-52,true,Data.supply,-17,140);
            Purse("Icon_gold",157,false,Data.gold,194,160);
            Purse("Icon_Bluegem",357,true,Data.gems,397.9f,130);
            Pin(s.Put("Btn_Singal_Bg",562,353.3f,54,54),1,1);
            Pin(s.Put("Icon_Wifi_green",562,353.3f,50,37),1,1);
            Pin(s.Put("BTN_Back2",640,352.5f,44,43,Back),1,1);
        }
        private void Corner(Sheet s,bool shop=true)
        {
            Pin(s.Put("Icon_Arrow4",-665,-270,44,44,()=>Choose(Page.Home)),-1,-1).rectTransform.localScale=new Vector3(-1,1,1);
            Pin(s.Art("Chat",-643,-341,80,66,()=>Show(Page.Guide)),-1,-1);
            if(shop)Flare.Put(Pin(s.Put("BTN_MechShop2",-551,-342,81,70,()=>Show(Page.Market)),-1,-1).transform,"P_JijiaJiemian08");
        }
        private void Frame(Sheet s,string lead,string title,float leadAt,float titleAt,float y=363)
        {
            Pin(s.Put("bg_MechTitle",-294,350.5f,778,69),-1,1);
            Pin(s.Put("MechTitle",-647,354,55,50),-1,1);
            Pin(s.Write(lead,leadAt,y+3,320,55,null,TextAnchor.MiddleCenter,true),-1,1);
            Pin(s.Write(title,titleAt,y+5,340,36,null,TextAnchor.MiddleCenter,true),-1,1);
            Pin(s.Art("Back",643,349,70,68,Back),1,1);
        }
        private void Footer(Sheet s,int on)
        {
            Page[] pages={Page.Hangar,Page.Appearance,Page.Fight,Page.Depot,Page.Repair};
            string[] names={"Hangar","appearance","Fight","Depot","repair"},small={"MECH","FACADE","BATTLE","DEPOT","REPAIR"};
            for(int i=0;i<5;i++)
            {
                int at=i;
                var tab=s.At(-218+198.6f*i,-341);
                bool here=i==on;
                var ink=here?new Color(.161f,.169f,.212f):new Color(.557f,.612f,.749f);
                Pin(tab.Put(here?"BTN_Tablight":"BTN_TabDark",0,0,220,81,()=>Show(pages[at])),1,-1);
                // The client centres each name on its own spot.
                Pin(tab.Write(names[i],i==0?-16:i==1?3:-26,16,190,26,ink,TextAnchor.MiddleCenter,true),1,-1);
                Pin(tab.Write(small[i],48,-15,120,12,ink,TextAnchor.MiddleCenter,true),1,-1);
            }
            Corner(s);
        }

        private int slide;
        private void GuideWindow(Sheet s)
        {
            Block(s,0,-21,1008,646);
            s.Put("BG_SmallNoName",0,-21,1008,646);
            s.Art("Manual"+slide,0,-26,956,608);
            int section=slide<6?0:slide<11?1:2;
            (int first,int count)[] parts={(0,6),(6,5),(11,4)};
            string[] names={"Mech System","Mech Battle","Guide"};
            for(int i=0;i<3;i++)
            {
                int start=parts[i].first;
                bool on=i==section;
                s.Put(on?"BTN_Highlight":"BTN_Dark",-390+212*i,325,220,70,()=>{slide=start;Show(page);});
                s.Write(names[i],-390+212*i,324,200,22,on?Chosen:null,TextAnchor.MiddleCenter,true,null,on?new Color(1,1,1,.502f):Faint);
            }
            s.Put("BTN_close",463,320,72,68,Back);
            void Turn(int step){slide=(slide+step+15)%15;Show(page);}
            s.Put("Icon_arrow9",-168,-300,46,32,()=>Turn(-1));
            s.Put("Icon_arrow9",168,-300,46,32,()=>Turn(1)).rectTransform.localScale=new Vector3(-1,1,1);
            s.Write(slide-parts[section].first+1+"/"+parts[section].count,0,-302,160,32,null,TextAnchor.MiddleCenter,true,null,new Color(1,.471f,0,.502f));
        }
        private void Dialog(Sheet s,string title,float w,float h,float y=0,float drop=35,int size=36)
        {
            Block(s,0,y,w,h);
            s.Put("BG_ChallengeCard",0,y,w,h);
            s.Write(title,0,y+h*.5f-drop,w*.6f,size,Mist,TextAnchor.MiddleCenter,true);
            s.Put("BTN_close",w*.5f-42,y+h*.5f-37,72,68,Back);
        }
        private static readonly Color Umber=new(.325f,.184f,.059f);
        // Every window of the client has its own place for the words on these two buttons.
        private static void Gold(Sheet s,string label,float x,float y,float w,float h,Action action,int size=26,float dx=0,float dy=-4.5f,Color? ink=null)
        {
            s.Put("BTN_VSnormal",x,y,w,h,action);
            s.Write(label,x+dx,y+dy,w*.8f,size,ink??Cocoa,TextAnchor.MiddleCenter,true,ink==null?null:"Sell");
        }
        private static void Blue(Sheet s,string label,float x,float y,float w,float h,Action action,int size=26,float dx=0,float dy=-4.5f)
        {
            s.Put("BTN_VSSelected",x,y,w,h,action);
            s.Write(label,x+dx,y+dy,w*.8f,size,Navy,TextAnchor.MiddleCenter,true);
        }
        private void ExitWindow(Sheet s)
        {
            Dialog(s,"Exit",600,330);
            s.Write("Leave Mech Front?",0,20,480,28,Pale);
            Blue(s,"Cancel",-135,-95,237,74,Home);
            Gold(s,"Exit",135,-95,237,74,Application.Quit);
        }

        private Page rosterReturn;
        private void Choose(Page from)
        {
            rosterReturn=from;
            Show(Page.Roster);
        }
        private void RosterWindow(Sheet s)=>PickWindow(s,Current,id=>{
            if(Data.Wrecked(id) && rosterReturn==Page.Hall){Go("Repair this mech before the battle");return;}
            if(rosterReturn==Page.Hall && game.ActiveMode==Mode.Dragon)game.ChooseRaidChassis(id);
            else game.ChooseChassis(id);
            Show(rosterReturn);
        });
        private void PickWindow(Sheet s,int marked,Action<int> pick)
        {
            Dialog(s,"Select Mech",1072,662);
            var list=s.Scroll(-5,-28,1000,520,3*173,Vector2.zero);
            for(int i=0;i<8;i++)
            {
                int id=i;
                var cell=list.At(-335+333*(i%3),144-173*(i/3));
                SuitCard(cell,id,()=>pick(id),true,id==marked);
            }
            s.Write(message,0,-300,700,20,Honey);
        }

        private void OpenResources()
        {
            armed=0;
            resourcesOpen=true;
            Go("");
        }
        private void ResourceWindow(Sheet s)
        {
            Dialog(s,"Add resources",812,520);
            void Row(ShopCurrency kind,int balance,float y,string icon)
            {
                s.Put("BG_ChipTitle",0,y,740,74);
                s.Put(icon,-325,y,50,50);
                s.Write(kind==ShopCurrency.EP?"Enhance points":kind==ShopCurrency.Gems?"Diamond":"Gold",-285,y,220,24,Pale,TextAnchor.MiddleLeft);
                s.Write(balance.ToString("N0"),120,y,210,26,Honey,TextAnchor.MiddleRight);
                int credit=Data.CreditSize(kind);
                Gold(s,credit>0?"+"+credit.ToString("N0"):"Full",255,y,220,62,()=>{
                    Go(Data.AddResources(kind)?"Balance saved":"Balance limit reached");
                },22);
            }
            Row(ShopCurrency.Gold,Data.gold,120,"Icon_gold");
            Row(ShopCurrency.Gems,Data.gems,38,"Icon_Bluegem");
            Row(ShopCurrency.EP,Data.enhancement,-44,"Icon_ResearchPoints");
            s.Write(message.Length>0?message:"This page belongs to the offline version",0,-108,700,19,Lime);
            Blue(s,"All gear",-140,-180,237,74,()=>{
                int count=Data.GrantGear();
                Go(count==0?"Every advanced item is in the depot":count+" advanced items added to the depot");
            });
            Gold(s,"Add all",140,-180,237,74,()=>Go(Data.AddResources(ShopCurrency.All)?"Balances saved":"Balance limit reached"));
        }
    }
}
