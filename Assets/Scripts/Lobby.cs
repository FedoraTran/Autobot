using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    // MechSuiteWindow, MechSelect, MechPVPReward, MechChipWindow, MechMatchHallWindow, MechMake and MechPaintWindow.
    internal sealed partial class HangarView
    {
        // A purchase asks once. The first click arms the button, the second one pays.
        private int armed;
        private bool Confirmed(int key,string question)
        {
            if(armed==key){armed=0;return true;}
            armed=key;
            Go(question);
            return false;
        }
        private Vector2 listStart;
        private Sheet List(Sheet s,float x,float y,float w,float h,float length)=>s.Scroll(x,y,w,h,length,listStart,at=>listStart=at);
        private static string Wrap(string text,int letters)
        {
            var result=new StringBuilder();
            int used=0;
            foreach(string word in text.Split(' '))
            {
                if(used>0 && used+word.Length>=letters){result.Append('\n');used=0;}
                else if(used>0){result.Append(' ');used++;}
                result.Append(word);
                used+=word.Length;
            }
            return result.ToString();
        }

        private void Durability(Sheet s,string bar,int id,float x,float y,float w,float h)
        {
            var image=s.Put(bar,x,y,w,h,null,Data.Tone(id));
            image.type=Image.Type.Filled;
            image.fillMethod=Image.FillMethod.Horizontal;
            image.fillAmount=Data.Percent(id)*.01f;
        }
        private static void Generation(Sheet s,float x,float y,bool second)=>s.Art(second?"generation_2":"generation_1",x,y,96,96);
        private Texture2D Portrait(int id)=>Kit.Picture(Catalog.roster[Data.Record(id)].portrait);
        private void SuitCard(Sheet s,int id,Action pick,bool dialog=false,bool? ticked=null,bool repair=false)
        {
            var card=s.Put("BG_Normal",0,0,324,165,pick);
            card.gameObject.AddComponent<RectMask2D>();
            var c=Sheet.Inside(card);
            var suit=Catalog.roster[Data.Record(id)];
            c.Art(Portrait(id),-75,-26,260,110);
            Generation(c,-118,36,Data.Advanced(id));
            c.Put(Kit.ClassIcon(suit.tier),dialog?93:139,52,25,28,null,dialog?null:Silver);
            if(dialog)c.Write(suit.name,78,52,146,22,null,TextAnchor.MiddleRight);
            else c.Write(suit.name,119,51,190,24,Silver,TextAnchor.MiddleRight,true);
            c.Write("LV."+Data.Level(id),152,dialog?-16:-10,130,24,Lime,TextAnchor.MiddleRight,true);
            c.Write(Data.Condition(id),153,-46,110,22,Data.Tone(id),TextAnchor.MiddleRight,true);
            Durability(c,"Bar_MechDura1",id,119,-63,62,7);
            if(repair)c.Put("Icon_MechRepair",62,-58,28,28,()=>Show(Page.Repair));
            if(ticked==null)return;
            c.Put("BTN_FriendOnly",132,52,50,50);
            if(ticked.Value)c.Put("BTN_FriendOnly2",132,52,50,50);
        }

        // MechSuiteWindow.
        private int lineup=-1;
        private bool fightFromHall;
        private void Settings(Sheet s)
        {
            lineup=Mathf.Clamp(lineup<0?Data.setting:lineup,0,Data.settings.Count-1);
            var prices=Arsenal.All.settings;
            var bar=s.Clip(-515,26,180,548);
            for(int i=0;i<prices.Length;i++)
            {
                int at=i;
                var cell=bar.At(-515,256-85.3f*i);
                if(i>=Data.settings.Count)
                {
                    cell.Put("BTN_Lock",0,0,172,80,()=>{
                        int next=Data.settings.Count;
                        if(at!=next){Go("Unlock setting "+(next+1)+" first");return;}
                        if(Confirmed(-10-at,"Unlock setting "+(at+1)+" for "+prices[at]+" diamonds? Click again to confirm"))Go(Data.UnlockSetting());
                    });
                    cell.Put("Icon_Locked",-54,2,28,33);
                    cell.Write("unlock",20,-1,112,26,Ash,TextAnchor.MiddleCenter,true);
                    continue;
                }
                bool on=i==lineup,active=i==Data.setting;
                if(on && active && i==0){cell.Art("Loadout",0,2,168,84);continue;}
                cell.Put(on?"BTN_Unfold":"BTN_Fold",0,0,172,80,()=>{lineup=at;Show(page);});
                cell.Write("Setting "+(i+1),18,-4,160,26,null,TextAnchor.MiddleCenter,true,null,on?new Color(.851f,.518f,.071f):new Color(.349f,.467f,.78f));
                if(!active)continue;
                cell.Put("bg_Discount",25,30,114,30);
                cell.Write("In battle",25,30,108,18,null,TextAnchor.MiddleCenter,true);
            }
        }
        private void FightPage(Sheet s)
        {
            Frame(s,"Mech","Fight",-531,-388);
            Settings(s);
            var mechs=Data.Lineup(lineup);
            s.Put("BG_Alpha60",89,15,1008,560);
            s.Put("BG_ChipTitle",90,244,1004,96);
            s.Put("Cutline1",-402,90,26,355);
            s.Write("Battle rating:",-224,247,380,38,null,TextAnchor.MiddleCenter,true);
            s.Write(Data.Rating(lineup).ToString(),-12,250,100,40,Ember,TextAnchor.MiddleCenter,true);
            s.Put("BTN_PVEDrop",474,241,202,78,()=>{ratingReturn=Page.Fight;Show(Page.Rating);});
            s.Write("rating\nrewards",474,242,180,22,null,TextAnchor.MiddleCenter,true);
            for(int i=0;i<HangarProfile.SlotCount;i++)
            {
                var cell=s.At(-240+330*(i%3),98-175*(i/3));
                if(i<mechs.Count)
                {
                    int id=mechs[i];
                    SuitCard(cell,id,()=>Inspect(id),false,null,true);
                    continue;
                }
                cell.Put("BG_ChipContent",-2,1,323,166,OpenSquad);
                cell.Put("BTN_Blank",-2,0,104,80);
            }
            s.Put("BG_MechCore",-182,-216,448,96);
            s.Write("Core",-362,-216,110,30,Pale,TextAnchor.MiddleCenter,true);
            var sockets=Data.Sockets(lineup);
            for(int n=0;n<3;n++)
            {
                float x=-262+117.5f*n;
                s.Put("BG_Black2",x,-212,109,68,()=>Show(Page.Cores));
                var chip=Array.Find(UpgradeGear.All.cores,c=>c.id==sockets[n]);
                if(chip!=null)s.Art(CoreArt(chip),x,-213,109,69);
                else s.Put("Equip_Add",x,-213,32,32);
            }
            Blue(s,"Change\nSetting",204,-216,266,84,OpenSquad,26,10,4);
            Gold(s,"Select to\nBattle",461,-216,266,84,()=>{
                if(lineup==Data.setting){fightFromHall=false;Show(Page.Hall);return;}
                if(!Data.UseSetting(lineup)){Go("Put a mech into this setting first");return;}
                game.ChooseChassis(Data.squad[0]);
                Go("Setting "+(lineup+1)+" is ready for battle");
            },26,10,4);
            s.Write(message,89,-278,960,18,Honey);
            Footer(s,2);
        }

        private readonly List<int> picked=new();
        private int pickClass;
        private void OpenSquad()
        {
            picked.Clear();
            picked.AddRange(Data.Lineup(lineup));
            pickClass=0;
            Show(Page.Squad);
        }
        private void SquadWindow(Sheet s)
        {
            Dialog(s,"Select Mech",1072,662);
            string[] names={"All","LIGHT","MEDIUM","HEAVY"};
            float[] spots={-456,-325,-197,-59};
            for(int i=0;i<4;i++)
            {
                int kind=i;
                s.Put("BTN_Selected",spots[i],230,40,40,()=>{pickClass=kind;Show(page);});
                if(i==pickClass)s.Put("BTN_Selected_2",spots[i],230,40,40);
                s.Write(names[i],spots[i]+(i==0?44:24),231,110,20,Pale,TextAnchor.MiddleLeft);
            }
            var shown=new List<int>();
            for(int i=0;i<8;i++)if(pickClass==0 || Catalog.roster[2*i].tier==pickClass)shown.Add(i);
            var list=s.Scroll(-5,-1,1000,418,(shown.Count+2)/3*173+10,Vector2.zero);
            for(int i=0;i<shown.Count;i++)
            {
                int id=shown[i];
                SuitCard(list.At(-335+333*(i%3),115-173*(i/3)),id,()=>{
                    if(!picked.Remove(id))
                    {
                        if(picked.Count>=HangarProfile.SlotCount){Go("A setting holds six mechs");return;}
                        picked.Add(id);
                    }
                    Go("");
                },true,picked.Contains(id));
            }
            s.Put("Icon_notice",-471,-257,34,30);
            s.Write(message.Length>0?message:"Selected Mech:"+picked.Count+"/6",-442,-257,400,26,Pale,TextAnchor.MiddleLeft);
            Blue(s,"Reset",104,-259,266,84,()=>{picked.Clear();Go("");},36);
            Gold(s,"Confirm",365,-259,266,84,()=>{
                if(picked.Count==0){Go("Select at least one mech");return;}
                Data.SetLineup(lineup,picked);
                if(lineup==Data.setting)game.ChooseChassis(picked[0]);
                Show(Page.Fight);
            },36);
        }

        // MechPVPReward: the rows of the reward chest that the table marks for display, in its order.
        private Page ratingReturn=Page.Fight;
        private int rewardList=1;
        private static void Classes(Sheet s,Listing item,float x,float y)
        {
            if(item.tiers==null || item.Kind is Ware.Material or Ware.Experience or Ware.Paint)return;
            for(int i=0;i<item.tiers.Length;i++)s.Put(Kit.ClassIcon(item.tiers[i]),x+29*i,y,25,28,null,Silver);
        }
        internal static Texture2D Icon(Listing item)
        {
            var picture=Kit.Picture(item.image);
            if(picture || item.Kind!=Ware.Paint)return picture;
            // The pictures of four badges are not in the pack. The badge itself stands in.
            foreach(var row in Armory.Emblems)if(row.id==item.id)return PaintPicture(row);
            return null;
        }
        private static void Prize(Sheet s,Listing item)
        {
            s.Put("bg_Weapon",0,0,226,116);
            s.Art(Icon(item),0,-14,208,88);
            s.Put("BG_Gradient4",-15,40,188,23);
            s.Write(item.title,-104,42.5f,204,18,null,TextAnchor.MiddleLeft);
            Classes(s,item,-95,-36);
            s.Put(Kit.Frame(item.quality),0,1,235,124);
        }
        private void RatingWindow(Sheet s)
        {
            var bar=s.Clip(-372,18,132,524);
            for(int i=1;i<=2;i++)
            {
                int list=i;
                bool on=i==rewardList;
                bar.Put(on?"BTN_Highlight":"BTN_Dark",-372,248-58*(i-1),130,62,()=>{rewardList=list;Show(page);});
                bar.Write("Lv."+i+"\nReward",-372,249-58*(i-1),120,20,on?Chosen:null,TextAnchor.MiddleCenter,true,null,on?new Color(1,1,1,.49f):Faint);
            }
            Dialog(s.At(61,-2),"Rating",750,554,0,31,32);
            var chest=Array.Find(Arsenal.All.chests,c=>c.id==rewardList);
            var goods=s.Scroll(63,-27,698,460,(chest.shown.Length+2)/3*122+12,Vector2.zero);
            for(int i=0;i<chest.shown.Length;i++)Prize(goods.At(-168+231*(i%3),136-122*(i/3)),Arsenal.Item(chest.shown[i]));
        }

        // MechChipWindow.
        private int coreView;
        private static Texture2D CoreArt(CoreChip chip)=>Kit.Picture(string.IsNullOrEmpty(chip.art)?"core_repairspeedup":chip.art);
        private void CorePage(Sheet s)
        {
            Frame(s,"Mech","Core",-533,-395);
            Settings(s);
            var sockets=Data.Sockets(lineup);
            var all=UpgradeGear.All.cores;
            var owned=Array.FindAll(all,Data.CoreReady);
            s.Put("BG_Alpha60",88,12,1008,560);
            s.Put("BG_ChipTitle",-136,255,540,58);
            s.Write("Equipped Core: "+Array.FindAll(sockets,id=>id>0).Length+"/3",-221,255,460,32,Pale,TextAnchor.MiddleCenter,true);
            s.Put("Cutline1",-403,89,26,355);
            s.Put("BG_ChipContent",-136,-17,540,482);
            for(int i=0;i<3;i++)
            {
                var row=s.At(-140,169-102*i);
                int code=sockets[i];
                var chip=Array.Find(all,c=>c.id==code);
                row.Put("Bar_line3",-9,-51,491,2);
                if(chip==null){row.Put("BTN_Blank",-171,1,83,64);continue;}
                row.Art(CoreArt(chip),-169,0,136,86,()=>{Data.ToggleChip(code,lineup);Go("");});
                row.Write(chip.name,-92,18,340,25,Pale,TextAnchor.MiddleLeft);
                row.Write(chip.Effect,-92,-22,340,20,new Color(.55f,.55f,.55f),TextAnchor.MiddleLeft);
            }
            s.Put("BG_ChipTitle",362,256,448,57);
            s.Put("BG_ChipTitle",362,178,448,92);
            s.Put("BG_ChipTitle",362,-17,448,290);
            var chosen=Array.Find(all,c=>c.id==coreView);
            if(chosen!=null)
            {
                s.Write(chosen.name,152,256,420,30,Pale,TextAnchor.MiddleLeft);
                s.Write(Wrap(CoreInfo(chosen),44),152,180,420,18,Ash,TextAnchor.MiddleLeft);
            }
            if(owned.Length==0)s.Write("Get Mech Core by\nUpdate Mech Level~",362,-16,430,32,new Color(1,1,1,.4f),TextAnchor.MiddleCenter,true);
            for(int i=0;i<owned.Length && i<9;i++)
            {
                var chip=owned[i];
                var cell=s.At(214+148*(i%3),74-92*(i/3));
                cell.Art(CoreArt(chip),0,0,136,86,()=>{coreView=chip.id;Go("");});
                if(chip.id==coreView)cell.Put("Highlight_ChangeSkin",0,0,146,96);
                if(Array.IndexOf(sockets,chip.id)>=0)cell.Put("BTN_FriendOnly2",50,26,30,30);
            }
            Blue(s,"Quick\ninstall",244,-230,237,74,()=>{Data.QuickInstall(lineup);Go("");},26,0,3);
            Gold(s,chosen!=null && Array.IndexOf(sockets,coreView)>=0?"Remove":"install",482,-230,237,74,()=>{
                if(chosen==null){Go("Choose a core first");return;}
                Go(Data.ToggleChip(coreView,lineup)?"":"Remove a core to free a slot");
            },26,11,-1);
            s.Write(message,89,-280,960,18,Honey);
            Footer(s,2);
        }
        private static string CoreInfo(CoreChip chip)=>chip.Effect+". Unlocked by "+Catalog.roster[chip.source].name+" reached Lv."+chip.level+".";

        // MechMatchHallWindow. Nobody can be invited here, so the four seats wait as they do for a lone player of the client.
        private void Launch()
        {
            if(!game.UsingRaidKit && Data.Wrecked(Current)){Show(Page.Repair);message="Repair "+Data.ModelName(Current)+" before the battle";Show(page);return;}
            if(Data.lottery && game.ActiveMode!=Mode.Dragon)game.Deal();
            game.Begin();
        }
        private static readonly string[] ModeNames={"Mech Occupy","Mech Hunt","Energy Taken","Dragon Strike","Mech Team"};
        private void HallPage(Sheet s)
        {
            Frame(s,"Match","Combat Hall",-516,-279,364);
            s.Put("BG_Alpha80",-1,28,1192,515);
            s.Put("bg_LevelBar1",-494,262,205,41);
            bool raid=game.ActiveMode==Mode.Dragon,random=Data.lottery && !raid;
            for(int i=0;i<5;i++)
            {
                var row=s.At(-211,222-98*i);
                row.Art("bg_mechhall",0,0,738,94);
                if(i>0){row.Write("Waiting Teammate",0,-3,560,34,Silver,TextAnchor.MiddleCenter,true);continue;}
                row.Art(Account.Data.portrait,-322,1,84,84);
                row.Art(Data.Grade.icon,-238,1,84,84);
                row.Put("Icon_RoomCreator",-331,40,46,24);
                row.Write(HangarProfile.Nick,-185,24,180,22,Lime,TextAnchor.MiddleLeft);
                row.Write("LV."+Data.rank,-183,-18.5f,120,26,Lime,TextAnchor.MiddleLeft,true);
                row.Write(HangarProfile.Title,14,24,161,22,Mist,TextAnchor.MiddleLeft);
                row.Write("Mech Rating:",241,21.5f,140,18,new Color(.74f,.725f,.74f),TextAnchor.MiddleCenter,true);
                row.Write(Data.Rating(Data.setting).ToString(),312,21,40,28,Ember,TextAnchor.MiddleCenter,true);
                row.Write("Frequently-used:",212,-15,180,18,new Color(.74f,.725f,.74f));
                var used=Data.Favourites();
                for(int n=0;n<used.Count;n++)row.Put(Kit.ClassIcon(used[n]),311+28*n,-18,25,28,null,Silver);
            }
            s.Put("BG_Info",378,242,396,54);
            s.Put("bg_LevelBar",283,248,206,41);
            s.Write("Combat rating:",190,246,260,28,null,TextAnchor.MiddleLeft,true);
            s.Write(Data.Rating(Data.setting).ToString(),478,247,60,28,Ember,TextAnchor.MiddleCenter,true);
            s.Put("BG_Info",378,186,396,54);
            s.Write("CE Point:",208,183,180,28,null,TextAnchor.MiddleLeft,true);
            s.Write(Data.points.ToString(),360,183,180,28,Ember,TextAnchor.MiddleLeft,true);
            s.Put("BG_Info",378,133,396,46);
            s.Write("Rewarded round:",190,131,280,28,null,TextAnchor.MiddleLeft,true);
            s.Write(raid?Data.RaidsLeft+"/"+HangarProfile.DailyRaids:Data.RewardsLeft+"/"+HangarProfile.DailyRewards,472,132,110,28,Lime,TextAnchor.MiddleLeft,true);
            s.Put("BG_Lighter.PNG",378,-52,397,320,null,new Color(1,1,1,.67f));
            // The client offers no choice: it queues, and the server deals the mode and the map. The first field does the
            // same, the others are an addition for playing alone.
            for(int i=0;i<6;i++)
            {
                var mode=(Mode)(i-1);
                bool any=i==0,on=any?random:!random && game.ActiveMode==mode;
                var cell=s.At(280+196*(i%2),82-46*(i/2));
                cell.Put(on?"BTN_Highlight":"BTN_Dark",0,0,194,48,()=>
                {
                    Data.lottery=any;
                    Data.Save();
                    if(!any)game.Select(mode);
                    else if(game.ActiveMode==Mode.Dragon)game.Select(Mode.Control);
                    Show(page);
                });
                cell.Write(any?"Random Match":ModeNames[i-1],0,1,176,18,on?Chosen:null,TextAnchor.MiddleCenter,true,"Lv.1");
            }
            var place=s.At(378,-56);
            if(raid)
            {
                place.Put("BG_MechBack",0,0,190,52,()=>{Data.difficulty=(Data.difficulty+1)%3;Data.Save();Show(page);});
                place.Write(new[]{"Easy","Normal","Hard"}[Data.difficulty]+"  >",0,1,176,20,Honey,TextAnchor.MiddleCenter,true);
                s.Write(Archive49.Data.raids[Data.difficulty].Count+" targets    "+Archive49.Data.raids[Data.difficulty].stages[0].hpBase.ToString("N0")+" HP",378,-96,380,17,Silver);
            }
            else if(random)s.Write("Mode and map are dealt as in the original",378,-70,380,17,Silver);
            else
            {
                bool fixedStage=game.ActiveMode==Mode.Crystal;
                place.Put("BG_MechBack",0,0,190,52,fixedStage?null:()=>{game.NextStage();Show(page);});
                place.Write(game.StageName+(fixedStage?"":"  >"),0,1,178,18,Honey,TextAnchor.MiddleCenter,true);
                s.Write(game.Rule.round+(game.Rule.round==1?" round":" rounds")+"    "+FieldHud.Clock(game.Rule.roundTime),378,-96,380,17,Silver);
            }
            s.Write(raid && message.Length==0?"Revival coins: "+Data.Count(HangarProfile.RevivalCoin)+"      First-aid kits: "+Data.Count(Catalog.kit.item):message,378,-118,380,15,Honey);
            s.Put("BTN_PVEDrop",278,-175,202,78,()=>{fightFromHall=true;Show(Page.Fight);});
            s.Write("Change\nSetting",278,-173,180,22,null,TextAnchor.MiddleCenter,true);
            s.Put("BTN_PVEDrop",478,-175,202,78,()=>{ratingReturn=Page.Hall;Show(Page.Rating);});
            s.Write("rating\nrewards",478,-173,180,22,null,TextAnchor.MiddleCenter,true);
            if(raid)
            {
                // Not in the client, where the mission always lends the mech.
                s.Put("BTN_VSSelected",-450,-315,266,84,()=>{game.ToggleRaidKit();Show(page);});
                s.Write(game.UsingRaidKit?"Loan":"Own",-461,-300,160,44,Navy,TextAnchor.MiddleCenter,true,"Room");
                s.Write("Mech",-382,-331,120,26,Navy,TextAnchor.MiddleCenter,true,"Route");
            }
            s.Put("BTN_VSnormal",206,-315,266,84,()=>Choose(Page.Hall));
            s.Write("Change",186,-300,200,40,Cocoa,TextAnchor.MiddleCenter,true);
            s.Write("Mech",286,-332,100,26,Cocoa,TextAnchor.MiddleCenter,true);
            s.Put("BTN_VSnormal",461,-315,266,84,Launch);
            s.Write("Start",446,-298,180,44,Cocoa,TextAnchor.MiddleCenter,true);
            s.Write("Match",527,-332,100,26,Cocoa,TextAnchor.MiddleCenter,true);
            Corner(s,false);
        }

        // MechMake over the dimmed hangar.
        private int factoryChassis;
        private void ManufacturePage(Sheet s)
        {
            int subject=factoryChassis;
            var goal=Catalog.roster[2*subject+1];
            var recipe=Data.Recipe(subject);
            s.Fill(new Color(0,0,0,.72f),0,0,4000,3000).raycastTarget=true;
            var picture=s.Art(game.Preview,-14,0,Sheet.High,Sheet.High);
            picture.name="3D inspection";
            var band=new Color(.39f,.78f,1,.51f);
            s.Put("BG_MechGradient",-455,303,452,60,null,band);
            s.Write("Material Requirement",-465,306,430,32,null,TextAnchor.MiddleCenter,true);
            // Picture, count, name, and the pointer from the picture to the mech.
            float[,] spots={{-623,162,-565,125,-670,99,-482,195,190,-377,214},{-532,37,-475,2,-583,-26,-434,77,106,-380,105},
                {-623,-75,-564,-112,-673,-140,-455,-66,248,-331,-38},{-529,-212,-471,-249,-579,-276,-374,-190,209,-273,-162}};
            for(int i=0;i<recipe.needItem.Length && i<4;i++)
            {
                var item=Arsenal.Item(recipe.needItem[i]);
                int have=Data.Quantity(item.id),need=recipe.needItemNum[i];
                s.Put("MechLine",spots[i,6],spots[i,7],spots[i,8],50);
                s.Put("MechSpot",spots[i,9],spots[i,10],38,38);
                s.Art(Icon(item),spots[i,0],spots[i,1],260,110,()=>{shopPage=0;Show(Page.Market);});
                s.Write(have+"/"+need,spots[i,2],spots[i,3],170,32,have>=need?Lime:null,TextAnchor.MiddleLeft,true);
                s.Write(item.title,spots[i,4],spots[i,5],260,20,null,TextAnchor.MiddleLeft);
            }
            // The plates on the right are mirrored, so their solid end touches the edge of the screen.
            s.Put("BG_MechGradient",496,280,366,60,null,band).rectTransform.localScale=new Vector3(-1,1,1);
            s.Put("BG_MechGradient",496,91,366,318,null,new Color(.39f,.78f,1,.25f)).rectTransform.localScale=new Vector3(-1,1,1);
            s.Write("Mech Details:",541,281,300,32,null,TextAnchor.MiddleCenter,true);
            var stats=Catalog.plans[2*subject+1].levels[0];
            s.Put("Icon_MechMakeAP",424,203,202,30);
            s.Write(stats.armor.ToString("0"),417,203,110,22,null,TextAnchor.MiddleCenter,true);
            s.Put("Icon_MechMakeHP",425,158,202,30);
            s.Write(stats.hp.ToString("0"),417,158,110,22,null,TextAnchor.MiddleCenter,true);
            var bright=new Color(.71f,.99f,.19f);
            s.Art(Kit.Picture(goal.skillArt),330,82,104,44);
            s.Write(goal.skillName,387,109,280,20,bright,TextAnchor.MiddleLeft);
            s.Write(Wrap(Arsenal.Note(goal.unlockSkill),27),387,74,290,18,Silver,TextAnchor.MiddleLeft);
            var core=Array.Find(UpgradeGear.All.cores,c=>c.source==2*subject+1);
            if(core!=null)
            {
                s.Art(CoreArt(core),329,7,95,60);
                s.Write(core.name,386,28,280,20,bright,TextAnchor.MiddleLeft);
                s.Write(Wrap(core.Effect+". Unlocked at Lv."+core.level,27),386,-8,290,18,Silver,TextAnchor.MiddleLeft);
            }
            string lack=Data.Missing(subject);
            s.Put("Icon_ResearchPoints",274,-208,45,45);
            s.Write(Data.enhancement+"/"+recipe.needEp,300,-208,300,22,Data.enhancement>=recipe.needEp?Lime:null,TextAnchor.MiddleLeft);
            s.Put("Icon_notice",276,-248,34,30);
            s.Write(message.Length>0?message:lack.Length>0?lack:"Every requirement is met",300,-248,360,18,Silver,TextAnchor.MiddleLeft);
            Blue(s,"Manufacture",428,-312,252,91,()=>{
                if(lack.Length>0){Go(lack);return;}
                if(!Confirmed(-100-subject,"The materials will be used up. Click again"))return;
                if(!Data.Manufacture(subject))return;
                game.Sound("mechmake");
                Inspect(subject);
            },24,6,4.5f);
            s.Put(Kit.ClassIcon(goal.tier),-101,-339,28,32);
            s.Write(goal.name,-76,-339,320,26,null,TextAnchor.MiddleLeft);
            Pin(s.Put("BTN_Close2",643,347,72,68,Back),0,0);
        }

        // MechPaintWindow.
        private bool badges,tinting;
        private int trial=-1,tint,strip;
        private static Texture2D PaintPicture(Armory.Coat row)=>
            Kit.Picture(row.texture.Length==0?"SprayIcon_0":row.kind==2?row.texture.Replace("Spray",""):row.icon);
        private void CoatingPage(Sheet s)
        {
            var rows=badges?Armory.Emblems:Armory.Patterns;
            int worn=badges?Data.badge[Current]:Data.coat[Current];
            if(trial<0 || trial>=rows.Count){trial=worn;tint=Data.tone[Current];}
            strip=Mathf.Clamp(strip,0,Mathf.Max(0,rows.Count-6));
            var row=rows[trial];
            bool wearing=Data.Wears(Current,badges,trial,tint);
            var recipe=Data.Recipe(row,tint);
            var (diamonds,points)=Data.Shortage(badges,trial,tint);
            Preview(s,-362);
            if(badges)game.TryFinish(Data.coat[Current],Data.tone[Current],trial);
            else game.TryFinish(trial,tint,Data.badge[Current]);
            Frame(s,"Mech","Coating",-533,-366);
            s.Put("BTN_PaintSwitch",-182,263,84,52,()=>NextMech(1));
            s.Put("BTN_Help",507,248,70,58,()=>Show(Page.Guide));
            void Tab(string text,string small,float x,bool second)
            {
                bool lit=badges==second;
                s.Put(lit?"BTN_Highlight":"BTN_Dark",x,248,208,62,()=>{badges=second;trial=-1;strip=0;tinting=false;Show(page);});
                Color? ink=lit?Chosen:null;
                var rim=lit?new Color(1,1,1,.502f):Faint;
                s.Write(text,second?195.5f:5.3f,256.6f,180,28,ink,TextAnchor.MiddleCenter,true,null,rim);
                s.Write(small,second?296.5f:96.3f,second?235:233,120,12,ink,TextAnchor.MiddleCenter,true,null,rim);
            }
            Tab("Coating","PAINTING",34,false);
            Tab("Badge","BADGE",238,true);
            s.Put("BG_Paint",237,97,622,239);
            if(trial>0)s.Art(PaintPicture(row),-32,175,60,60);
            s.Write(row.name,13,187,380,18,null,TextAnchor.MiddleLeft);
            if(!string.IsNullOrEmpty(row.note))s.Write(row.note,12,158,420,18,new Color(.949f,.878f,.596f),TextAnchor.MiddleLeft);
            if(tinting)
            {
                // The colours cover the row of materials for as long as they are open.
                for(int i=0;i<row.colors.Length;i++)
                {
                    int pick=i;
                    ColorUtility.TryParseHtmlString(row.colors[i],out var color);
                    float x=237+(i-(row.colors.Length-1)*.5f)*90;
                    if(i==tint)s.Fill(Honey,x,90,62,62);
                    s.Fill(color,x,90,54,54,()=>{tint=pick;tinting=false;armed=0;Go("");});
                }
                s.Put("BTN_YellowStripe",476,9,144,50,()=>{tinting=false;Show(page);});
                s.Write("Cancel",476,4,120,24,Cocoa,TextAnchor.MiddleCenter,true);
            }
            else
            {
                // PaintItemList: the needed items share 622 units evenly.
                bool free=Data.Keeps(badges,trial);
                for(int i=0;!free && !row.stock && i<recipe.Count;i++)
                {
                    float x=246+(i+1)*622f/(recipe.Count+1)-311;
                    var item=Arsenal.Item(recipe[i].id);
                    int have=Data.Quantity(recipe[i].id);
                    s.Art(Icon(item),x,63,208,88);
                    s.Write(have+" / "+recipe[i].count,x,11,120,22,have>=recipe[i].count?null:new Color(1,.588f,.259f));
                    s.Write(item.title,x,117,600f/(recipe.Count+1),recipe.Count>3?15:recipe.Count>2?18:22);
                }
                if(row.colors.Length>1)
                {
                    ColorUtility.TryParseHtmlString(row.colors[tint],out var color);
                    s.Put("BTN_PVEDrop",465,188,121,47,()=>{tinting=true;Show(page);});
                    s.Fill(color,426,188.6f,18,18);
                    s.Write("Select Color",471.6f,189,64,14);
                }
            }
            Gold(s,badges?"Confirm\nbadge":"Confirm\ncoating",440,-82,237,74,()=>{
                if(wearing)return;
                // Without a server the missing items are bought on the spot.
                if(diamonds>0 && !Confirmed(-5000-trial,"Spend "+diamonds+" diamonds? Click again"))return;
                if(points>0 && !Confirmed(-6000-trial,"Missing items cost "+points.ToString("N0")+" EP. Click again"))return;
                string refusal=Data.Finish(Current,badges,trial,tint);
                game.RefreshPreview();
                Go(refusal.Length>0?refusal:trial==0?"":"Coating Successful! Appearance Changed!");
            },26,20,3.3f);
            Pin(s.Put("BG_Alpha40",0,-205,4000,120),0,0);
            for(int i=0;i<6 && strip+i<rows.Count;i++)
            {
                int index=strip+i;
                float x=-420+i*170;
                if(index==trial)s.Put("BG_minimapHighlight",x,-205,173,135);
                s.Art(PaintPicture(rows[index]),x,-205,100,100,()=>{trial=index;tint=0;tinting=false;Go("");});
                // Finishes that are items show how many are left.
                if(rows[index].stock && !Data.Keeps(badges,index))
                {
                    s.Put("BG_Paints",x+29,-242,42,22);
                    s.Write(Data.Quantity(rows[index].id).ToString(),x+29,-240,44,18,new Color(.07f,.07f,.07f));
                }
                if(index==worn)s.Put("Icon_Using",x,-205,100,26);
            }
            if(strip>0)s.Put("Icon_Arrow2",-569,-205,46,68,()=>{strip--;Show(page);}).rectTransform.localScale=new Vector3(-1,1,1);
            if(strip+6<rows.Count)s.Put("Icon_Arrow2",571,-205,46,68,()=>{strip++;Show(page);});
            s.Write(message,440,-131,460,18,Honey);
            Footer(s,1);
        }
    }
}
