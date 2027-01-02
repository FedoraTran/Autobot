using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    // Mouse speed, volumes and the three switches of the match menu.
    internal static class Options
    {
        [Serializable] private sealed class Store { public int x=50,y=50,music=100,effects=100; public bool map=true,hints=true,lens,trail; }
        private const string Key="MechFront.Options";
        private static Store data;
        private static Store Now
        {
            get
            {
                if(data!=null)return data;
                data=new Store();
                string saved=PlayerPrefs.GetString(Key,"");
                if(saved.Length>0)JsonUtility.FromJsonOverwrite(saved,data);
                return data;
            }
        }
        // 50 of 100 is the speed of earlier versions.
        internal static Vector2 Turn=>new(Now.x*.02f,Now.y*.02f);
        internal static float Music=>Now.music*.01f;
        internal static float Effects=>Now.effects*.01f;
        internal static bool Map=>Now.map;
        internal static bool Hints=>Now.hints;
        internal static bool Lens=>Now.lens;
        // GameOptions.bullet_Trail. Off by default, like in the client: the rounds of others then leave no line and no mark.
        internal static bool Trail=>Now.trail;
        internal static int Read(int row)=>row switch{0=>Now.x,1=>Now.y,2=>Now.music,_=>Now.effects};
        internal static void Set(int row,int value)
        {
            value=Mathf.Clamp(value,row<2?1:0,100);
            switch(row){case 0:Now.x=value;break;case 1:Now.y=value;break;case 2:Now.music=value;break;default:Now.effects=value;break;}
            Save();
        }
        internal static void Flip(int row)
        {
            switch(row){case 0:Now.map=!Now.map;break;case 1:Now.hints=!Now.hints;break;case 3:Now.trail=!Now.trail;break;default:Now.lens=!Now.lens;break;}
            Save();
        }
        internal static void Restore()
        {
            data=new Store();
            Save();
        }
        private static void Save()
        {
            PlayerPrefs.SetString(Key,JsonUtility.ToJson(Now));
            PlayerPrefs.Save();
        }
    }

    // The options window of a running match (Options/ScorePanel and Options/Settings) and the result window that
    // opens in the lobby afterwards (MechReward, MechGetEquip).
    internal sealed partial class FieldHud
    {
        private static readonly Color Pale=new(.78f,.9f,1),Mist=new(.72f,.82f,.87f),Lime=new(.7f,.83f,.4f),Blue=new(.45f,.64f,.8f),
            Cocoa=new(.26f,.16f,.09f),Navy=new(.16f,.17f,.22f),Bronze=new(.44f,.25f,.14f),Ash=new(.67f,.67f,.67f),Heading=new(.784f,.863f,.941f);
        private enum Panel { None, Record, Setting, Result, Mechs, Peek, Store, Cards, Mission, Medal }
        private Panel panel;
        private RectTransform sheetRoot;
        private bool quitting;
        private Spoils spoils;
        private Verdict verdict;
        private readonly Queue<(int id,int count)> gifts=new();
        private int giftMech=-1;
        private string giftNote="";

        // UIDimmer lays 78 percent of black over the battle.
        private const float Dimmer=.78f;
        private Sheet OpenSheet(Panel next,float dim)
        {
            panel=next;
            overlay.gameObject.SetActive(true);
            overlay.GetComponent<Image>().color=new Color(0,0,0,dim);
            if(sheetRoot)
            {
                sheetRoot.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(sheetRoot.gameObject);
            }
            sheetRoot=new GameObject("Window",typeof(RectTransform)).GetComponent<RectTransform>();
            sheetRoot.SetParent(overlay,false);
            sheetRoot.sizeDelta=new Vector2(Sheet.Wide,Sheet.High);
            FitSheet();
            eventSystem.SetSelectedGameObject(null);
            return new Sheet(sheetRoot);
        }
        private void FitSheet()
        {
            if(!sheetRoot)return;
            float scale=Mathf.Min(canvas.rect.width/Sheet.Wide,canvas.rect.height/Sheet.High);
            sheetRoot.localScale=Vector3.one*scale;
            if(panel==Panel.Cards)prizes?.Fit(canvas.rect.size/scale);
        }
        private void CloseSheet()
        {
            panel=Panel.None;
            overlay.gameObject.SetActive(false);
        }

        internal void ShowPause()
        {
            quitting=false;
            Draw(Panel.Record);
        }
        // The score sheet while a key is held. The match goes on behind it.
        internal void Peek(bool open)
        {
            if(open!=(panel==Panel.Peek))
            {
                if(open)Draw(Panel.Peek);else CloseSheet();
            }
            if(open)Roll(Input.mouseScrollDelta.y);
        }
        // The pointer stays locked while the key is held, so the wheel moves the list by itself: two rows a notch.
        internal void Roll(float notches)
        {
            if(notches==0 || !sheetRoot)return;
            var list=sheetRoot.GetComponentInChildren<ScrollRect>();
            if(!list)return;
            float most=Mathf.Max(0,list.content.rect.height-list.viewport.rect.height);
            list.content.anchoredPosition=new Vector2(list.content.anchoredPosition.x,Mathf.Clamp(list.content.anchoredPosition.y-notches*120,0,most));
        }
        internal void WindowInput()
        {
            FitSheet();
            toast.Advance(Time.unscaledDeltaTime);
            if(panel==Panel.Cards)prizes?.Advance(Time.unscaledDeltaTime);
            if(panel is Panel.Record or Panel.Setting)
            {
                if(Input.GetKeyDown(KeyCode.Escape)){CloseSheet();game.Resume();}
                return;
            }
            if(!Input.GetKeyDown(KeyCode.Escape) && !Input.GetKeyDown(KeyCode.Return))return;
            if(panel==Panel.Cards)prizes?.Key();
            else if(panel==Panel.Medal)NextMedal();
            else if(gifts.Count>0)NextGift();
            else Leave();
        }
        private void Leave()
        {
            CloseSheet();
            game.Hangar();
            menu.Hall();
        }

        private void Draw(Panel next)
        {
            switch(next)
            {
                case Panel.Record or Panel.Setting or Panel.Peek:Match(OpenSheet(next,next==Panel.Peek?.15f:.45f),next);break;
                case Panel.Store:Store(OpenSheet(next,Dimmer));break;
                case Panel.Cards:Cards(OpenSheet(next,1));break;
                case Panel.Medal:MedalPage(OpenSheet(next,1));break;
                // FormDimmer.
                case Panel.Mission:Mission(OpenSheet(next,Dimmer));break;
                default:Reward(OpenSheet(next,Dimmer),next);break;
            }
        }
        private static string ModeTitle(Mode mode)=>mode switch
        {
            Mode.Control=>"Occupy",Mode.Elimination=>"Hunt(Mecha)",Mode.Crystal=>"Energy Taken",Mode.TeamBattle=>"Mech Team",_=>"Dragon Strike OPS"
        };
        private List<Mech> Ranking(bool byTeam)
        {
            var rows=new List<Mech>(game.Units);
            rows.Sort((a,b)=>byTeam && a.Team!=b.Team?a.Team==Team.Blue?-1:1:Mech.ByMerit(a,b));
            return rows;
        }
        private void Match(Sheet s,Panel page)
        {
            s.Put("BG_SmallNoName",-1,0,1183,568).raycastTarget=true;
            bool record=page!=Panel.Setting;
            if(page!=Panel.Peek)
            {
                void Tab(string text,float x,bool on,Panel target)
                {
                    s.Put(on?"BTN_ShopTab2":"BTN_tab",x,302,172,on?62:56,()=>Draw(target));
                    s.Write(text,x,303,160,24,on?new Color(.302f,.255f,.212f):new Color(.651f,.635f,.616f),TextAnchor.MiddleCenter,true);
                }
                Tab("Record",-470,record,Panel.Record);
                Tab("setting",-294,!record,Panel.Setting);
                s.Put("BTN_YellowStripe",331,-230,144,50,()=>{
                    if(quitting){CloseSheet();game.Hangar();return;}
                    quitting=true;
                    Draw(page);
                });
                s.Write(quitting?"Confirm":"Quit game",333,-230,136,24,Bronze);
                s.Put("BTN_BlueStripe",487,-230,144,50,()=>{CloseSheet();game.Resume();});
                s.Write("Return game",489,-230,136,20);
                if(quitting)s.Write("Quit in midway will lose all rewards",410,-190,420,17,Kit.Seen(1,.45f,.4f));
            }
            if(!record){SettingPage(s);return;}
            if(game.Raid==null)TeamRecord(s);else RaidRecord(s);
            if(page==Panel.Peek)return;
            void Switch(string text,float x,float gap,float y,bool on,int row)
            {
                s.Write(text,x,y,130,20);
                s.Put(on?"ON":"OFF",x+gap,y,106,29,()=>{Options.Flip(row);Draw(page);});
            }
            Switch("Lens Shift",-485,119,-197,Options.Lens,2);
            Switch("Bullet Trail",-485,119,-241,Options.Trail,3);
            Switch("Mini Map:",-245,115,-197,Options.Map,0);
            Switch("Details:",-245,115,-241,Options.Hints,1);
            // Both need the server and other people. The answer is the one of the client to a vote that is not allowed.
            void Refused(string text,float x)
            {
                s.Put("BTN_YellowStripe",x,-230,144,50,()=>game.Post("You don't have permission."));
                s.Write(text,x+2,-229,136,24,Bronze);
            }
            Refused("report",15);
            if(game.Raid==null)Refused("Vote",173);
        }
        // MechInfoBar and MechaPLItem. The words of the head line stand a little further to the right than their columns.
        private void TeamRecord(Sheet s)
        {
            s.Put("BG_Alliance",-326,215,414,90);
            s.Put("BG_Rebels",326,215,414,90);
            s.Write(ModeTitle(game.ActiveMode),0,217,300,35,Heading,TextAnchor.MiddleCenter,true,"Hero mode");
            (string,float)[] titles={("Ranking",-470),("Nickname",-348),("Mech",-241),("Model",-124),("Mech lv.",3),("Kill",108),("Death",186),("Assist",258),("Score",356)};
            foreach(var (text,x) in titles)s.Write(text,x,167.5f,130,18,Blue);
            var rows=Ranking(true);
            var list=s.Scroll(0,-15,1100,320,rows.Count*60+6,Vector2.zero);
            for(int i=0;i<rows.Count;i++)
            {
                var mech=rows[i];
                bool ours=mech.Team==Team.Blue;
                var row=list.At(0,113-60*i);
                row.Put(ours?"BG_ScoreList_Blue":"BG_ScoreList_Red",-10,0,1080,58);
                row.Fill(ours?new Color(.157f,.435f,1):new Color(1,.133f,.133f),-500,2,6,50);
                row.Art(mech.Portrait,-472,2,50,50);
                row.Art(mech.Face,-265,2,50,50);
                Color? ink=mech.Pilot?new Color(.459f,.659f,.816f):null;
                int level=mech.Pilot && !mech.Profile.OnLoan?game.Profile.Level(game.DeployedChassis):mech.Profile.Spec.level;
                (object,float,float)[] cells={(mech.Nick,-371,150),(mech.Profile.Spec.name,-150,176),(level,-27,76),(mech.Kills,88,75),(mech.Deaths,162,75),
                    (mech.Assists,233,75),(mech.Score,334,75)};
                foreach(var (value,x,width) in cells)row.Write(value.ToString(),x,4.4f,width,18,ink,TextAnchor.MiddleCenter,false,null,Color.black);
            }
        }
        // PersonalMode and PvETable: no banners of teams, five places, a badge for the best four.
        private void RaidRecord(Sheet s)
        {
            s.Write(ModeTitle(game.ActiveMode),0,216,460,34,Heading,TextAnchor.MiddleCenter,true,"Personal Match");
            s.Write("Ranking",-419,167.5f,130,18,Blue);
            (string,float)[] titles={("VIP",-274),("Nickname",-103),("Kill",77),("Score",197),("revival",360)};
            foreach(var (text,x) in titles)s.Write(text,x,167.5f,130,18,Blue,TextAnchor.MiddleLeft);
            float[] badges={22,35,31,33};
            for(int i=0;i<5;i++)
            {
                float y=93-54*i;
                s.Put("BG_ScoreList_Death",0,y,996,52);
                if(i<badges.Length)s.Put("Icon_"+(i+1),-420,y,badges[i],32);
            }
            var pilot=game.Pilot;
            var hero=new Color(1,.863f,0);
            s.Art(pilot.Portrait,-360,93,46,46);
            s.Write(pilot.Nick,-103,94.5f,160,18,hero,TextAnchor.MiddleLeft);
            s.Write(game.Kills.ToString(),77,95,100,22,hero,TextAnchor.MiddleLeft);
            s.Write(game.Raid.Score.ToString(),197,95,150,22,hero,TextAnchor.MiddleLeft);
            // A loss counts from the way back on.
            s.Write(Mathf.Max(0,pilot.Alive?pilot.Deaths:pilot.Deaths-1).ToString(),360,94.5f,90,18,hero,TextAnchor.MiddleLeft);
        }
        private void SettingPage(Sheet s)
        {
            string[] names={"X-axis Sensitivity","Y-axis Sensitivity","Music Volume","SFX Volume"};
            for(int i=0;i<4;i++)
            {
                int row=i,value=Options.Read(i);
                float y=209-62*i;
                void Set(int next)
                {
                    Options.Set(row,next);
                    game.ApplyVolume();
                    Draw(Panel.Setting);
                }
                s.Write(names[i],-345,y,200,20,null,TextAnchor.MiddleRight);
                s.Put("Bar_damage_background",-167,y,250,12);
                s.Put("Bar_damage2",-289+243*value*.005f,y,243*value*.01f,10);
                s.Put("BTN_Thumb",-289+243*value*.01f,y,26,26);
                s.Put("BTN_Minus",-324,y,26,26,()=>Set(value-(value>5?5:1)));
                s.Put("BTN_Plus",-12,y,26,26,()=>Set(value+5));
                s.Write(value.ToString(),15,y,70,24,null,TextAnchor.MiddleLeft);
            }
            s.Put("BTN_Friend2",-167,-60,190,65,()=>{Options.Restore();game.ApplyVolume();Draw(Panel.Setting);});
            s.Write("Restore Default",-167,-60,170,24,Bronze);
            // The client lists its touch buttons here. The keys of the PC version take their place.
            (string,string)[] keys={("W A S D","Move"),("Mouse","Aim"),("Left button","Fire"),("Right button / Q","Skill"),("F","Melee"),
                ("Shift","Jet"),("Hold E","Take the crystal, press to drop"),("R","Repick, revive in Dragon Strike"),("Tab","Record"),("T","Auto fire (Dragon Strike)"),
                ("B","Shop (Dragon Strike)"),("H","Aid kit (Dragon Strike)")};
            for(int i=0;i<keys.Length;i++)
            {
                float y=212-32*i;
                s.Write(keys[i].Item1,150,y,190,19,Lime,TextAnchor.MiddleLeft);
                s.Write(keys[i].Item2,345,y,240,19,null,TextAnchor.MiddleLeft);
            }
        }

        private void Reward(Sheet page,Panel tab)
        {
            var s=page.At(0,-26);
            s.Put("BG_ChallengeCard",0,-3,1184,666).raycastTarget=true;
            void Tab(string text,float x,Panel target)
            {
                bool on=tab==target;
                s.Put(on?"BTN_Tab2_Selected":"BTN_Tab2",x,357,218,48,()=>Draw(target));
                s.Write(text,x,358,204,24,on?new Color(.188f,.255f,.373f):new Color(.769f,.863f,.882f),TextAnchor.MiddleCenter,true,null,on?new Color(1,1,1,.49f):new Color(0,0,0,.49f));
            }
            Tab("details",-477,Panel.Result);
            Tab("Mech Details",-255,Panel.Mechs);
            s.Put("BTN_close",551,293,71,67,Leave);
            s.Put("BG_RewardTitle",0,248,366,74);
            if(verdict==Verdict.Draw)s.Write("Draw",0,262,240,60,new Color(1,.85f,.4f),TextAnchor.MiddleCenter,true);
            else s.Put(verdict==Verdict.Victory?"Icon_Victory":"Icon_Defeat",0,272,187,94);
            s.Art("bg_mechhall",-164,184,801,150);
            s.Art(Account.Data.portrait,-511,206,86,86);
            s.Art(game.Profile.Grade.icon,-428,206,86,86);
            s.Put("BG_Gradient4",-252,225,265,40);
            s.Write(HangarProfile.Nick,-373,226,250,28,Mist,TextAnchor.MiddleLeft);
            s.Write("Reward:",-346,184,90,22,Pale);
            s.Put("Icon_gold",-286,184,42,33);
            s.Write(spoils.gold+"+0",-260,184,110,22,new Color(.71f,.81f,.9f),TextAnchor.MiddleLeft);
            s.Put("Icon_exp",-126,184,46,40);
            s.Write(spoils.xp+"+0",-98,184,110,22,new Color(.71f,.81f,.9f),TextAnchor.MiddleLeft);
            s.Put("Icon_whitegem",37.2f,184.8f,45,45);
            s.Write(spoils.supply+"+0",62,184,110,22,new Color(.71f,.81f,.9f),TextAnchor.MiddleLeft);
            s.Write("daily rewards: "+spoils.left,-562,133,400,24,Ash,TextAnchor.MiddleLeft);
            void Slot(float x,(int id,int count) gift,string tip,string label)
            {
                s.Put("BG_UGCListItem",x,198,130,100);
                if(gift.count>0)
                {
                    var item=Arsenal.Item(gift.id);
                    bool gear=item.Kind is Ware.Weapon or Ware.Skill or Ware.Part;
                    var frame=s.Clip(x,198,128,98);
                    frame.Art(HangarView.Icon(item),x,198,gear?130:234,gear?55:99);
                    s.Write("x"+gift.count,x+62,164,70,24,null,TextAnchor.MiddleRight);
                    s.Put(Kit.Frame(item.quality),x,198,140,110);
                }
                else s.Write(tip,x,196,122,17,new Color(.43f,.43f,.43f));
                s.Write(label,x,130,138,19,new Color(1,.8f,.42f),TextAnchor.MiddleCenter,true);
            }
            Slot(216,spoils.fighter,"destroy\nmech","rewards");
            Slot(357,spoils.winner,"Team member\nwins","rewards");
            Slot(497,default,"M.card user\nwins","M.card bonus");
            if(tab==Panel.Result)Players(s);else Mechs(s);
            if(gifts.Count>0)Gift(page);
        }
        private void Players(Sheet s)
        {
            (string,float)[] titles={("Player Info",-377),("Battle Mech",-79),("score",124),("Kill",239),("Death",316),("Assist",386)};
            foreach(var (text,x) in titles)s.Write(text,x,88,160,20,Pale);
            Line ace=null;
            foreach(var line in lines)if(ace==null || line.kills>ace.kills)ace=line;
            var mvp=lines.Find(m=>m.ours==(verdict!=Verdict.Defeat));
            var list=s.Scroll(0,-126,1140,384,lines.Count*67+6,Vector2.zero);
            for(int i=0;i<lines.Count;i++)
            {
                var mech=lines[i];
                bool ours=mech.ours;
                var row=list.At(0,30-67*i);
                row.Put(ours?"BG_ScoreList_Blue":"BG_ScoreList_Red",0,0,1128,64);
                if(mech.pilot)row.Put(ours?"Bar_MechaSelf_Blue":"Bar_MechaSelf_Red",-558,0,18,68);
                row.Art(mech.portrait,-525,1,60,60);
                row.Art(mech.rank,-466,1,60,60);
                var shade=new Color(0,0,0,.502f);
                void Cell(object value,float x,float w,float y=0)=>row.Write(value.ToString(),x,y,w,20,null,TextAnchor.MiddleLeft,false,null,shade);
                Cell(mech.nick,-422,210,mech==mvp || mech==ace?-8:0);
                if(mech==mvp)row.Put("Icon_Mvp",-396,18,51,19);
                if(mech==ace)row.Put("Icon_ACE",mech==mvp?-343:-396,18,51,19);
                Cell(mech.mech,-128,170);
                row.Put(Kit.ClassIcon(mech.tier),56,0,25,28,null,Ash);
                Cell(mech.score,105,90);
                Cell(mech.kills,221,70);
                Cell(mech.deaths,298,70);
                Cell(mech.assists,370,70);
                // The client does nothing on the own row, and nobody else is there to answer.
                Action refuse=mech.pilot?()=>{}:()=>game.Post("You don't have permission.");
                row.Put("BTN_AddFriends",462,2,52,52,refuse);
                row.Put("BTN_Report",530,2,52,52,refuse);
            }
        }
        // MechRewardForm.RefreshMechs: every mech of the lineup with the experience of this match and its durability.
        private void Mechs(Sheet s)
        {
            (string,float)[] titles={("avatar",-508.5f),("name",-323.5f),("type",-145.5f),("G.",26.5f),("EXP",222.5f),("durability",475.5f)};
            foreach(var (text,x) in titles)s.Write(text,x,91,160,22,Pale,TextAnchor.MiddleCenter,false,null,Color.black);
            var mechs=new List<int>(game.Profile.squad);
            foreach(int id in spoils.learned.Keys)if(!mechs.Contains(id))mechs.Add(id);
            var list=s.Scroll(0,-126,1140,384,mechs.Count*95+20,Vector2.zero);
            for(int i=0;i<mechs.Count;i++)
            {
                int id=mechs[i];
                var suit=Archive49.Data.roster[game.Profile.Record(id)];
                var levels=Archive49.Data.plans[game.Profile.Record(id)].levels;
                int level=game.Profile.Level(id);
                var row=list.At(0,19-95*i);
                row.Put("BG_ScoreList_Blue",0,-1,1128,94);
                row.Art(Kit.Face(suit.portrait,game.Profile.Advanced(id)),-513,1,82,82);
                row.Write(suit.name,-370,4,188,20,null,TextAnchor.MiddleLeft,false,null,Color.black);
                row.Put(Kit.ClassIcon(suit.tier),-156,2,25,28,null,new Color(.784f,.784f,.784f));
                row.Write(game.Profile.Advanced(id)?"G.II":"G.I",-17,4,100,20,null,TextAnchor.MiddleLeft,false,null,Color.black);
                spoils.learned.TryGetValue(id,out int earned);
                row.Write("+"+earned,178,13.5f,160,24,Lime,TextAnchor.MiddleLeft,true);
                row.Fill(new Color(0,0,0,.3f),283,-6.6f,212,12);
                float share=level==levels.Length?0:Mathf.Clamp01((float)(game.Profile.xp[id]-levels[level-1].xp)/Mathf.Max(1,levels[level].xp-levels[level-1].xp));
                row.Fill(new Color(.69f,.82f,.388f),178+104*share,-6.6f,208*share,8);
                var tone=game.Profile.Tone(id);
                row.Write(game.Profile.Condition(id),440,13,130,24,tone,TextAnchor.MiddleLeft,true);
                var bar=row.Put("Bar_MechDura1",472,-7,62,6,null,tone);
                bar.type=Image.Type.Filled;
                bar.fillMethod=Image.FillMethod.Horizontal;
                bar.fillAmount=game.Profile.Percent(id)*.01f;
            }
        }

        private void NextGift()
        {
            if(gifts.Count>0)gifts.Dequeue();
            giftMech=-1;
            giftNote="";
            Draw(panel);
        }
        // GetItemDialog, for everything that no mech wears.
        private void Received(Sheet s,Listing item,int count)
        {
            s.Put("BG_SmallwName",0,0,481,440).raycastTarget=true;
            s.Write("Receive Items",0,193.8f,330,28,Mist,TextAnchor.MiddleCenter,true);
            s.Put("BTN_close",196,181,72,68,NextGift);
            s.Art(HangarView.Icon(item),0,70.4f,260,110);
            Flare.Put(s.Box("Light",0,70.4f,0,0),"EFF_WuQiGuang");
            if(count>1)s.Write("x"+count,205,138.9f,120,24,null,TextAnchor.MiddleRight);
            // UILabel puts its lines one letter height apart, closer than Text does.
            s.Write("Congrats on",0,3.4f,220,18,Heading);
            s.Write("getting",0,-14.6f,220,18,Heading);
            s.Write(item.title,0,-28.9f,400,22,new Color(.941f,.824f,.471f),TextAnchor.MiddleCenter,false,null,new Color(.157f,.157f,.157f));
            s.Put("Bar_line3",0,-64.3f,160,4);
            s.Put("Bar_line3",0,-114.3f,160,4);
            s.Put("BTN_Friend2",0,-164,204,70,NextGift);
            Kit.Rim(s.Write("Close",0,-158.7f,160,30,new Color(.435f,.251f,.137f)),false,new Color(1,.941f,.725f));
        }
        // One window per item. Gear asks for a mech to put it on, like MechGetEquip.
        private void Gift(Sheet s)
        {
            s.Fill(new Color(0,0,0,.55f),0,0,4000,3000).raycastTarget=true;
            var (id,count)=gifts.Peek();
            var item=Arsenal.Item(id);
            if(item.Kind is not (Ware.Weapon or Ware.Skill or Ware.Part))
            {
                Received(s,item,count);
                return;
            }
            const float w=644,h=640,top=162;
            s.Put("BG_ChallengeCard",0,4,w,h);
            s.Write("Get Equip",0,h*.5f-30,w*.6f,32,Mist,TextAnchor.MiddleCenter,true);
            s.Put("BTN_close",w*.5f-44,h*.5f-33,72,66,NextGift);
            s.Put("BG_MechaTitle",0,top,290,180);
            s.Put("bg_Weapon",0,top-20,289,129);
            s.Art(HangarView.Icon(item),0,top-22,260,110);
            s.Write(item.title,item.tiers.Length>0?-94:-130,top+61,262,22,null,TextAnchor.MiddleLeft);
            if(item.tiers.Length>0)s.Put(Kit.ClassIcon(item.tiers[0]),-118,top+62,25,28);
            if(count>1)s.Write("x"+count,134,top-64,90,26,null,TextAnchor.MiddleRight);
            s.Put(Kit.Frame(item.quality),0,top,300,184);
            s.Put("BG_ChipTitle",-7,41,528,42);
            s.Write("Select Mech you want to equip",-255,41,500,22,Mist,TextAnchor.MiddleLeft);
            s.Put("BG_Alpha80",0,-67,556,162);
            var fits=game.Profile.Carriers(id);
            if(giftMech<0 && fits.Count>0)giftMech=fits.Contains(game.DeployedChassis)?game.DeployedChassis:fits[0];
            var list=s.Scroll(0,-67,550,156,(fits.Count+1)/2*78+4,Vector2.zero);
            for(int i=0;i<fits.Count;i++)
            {
                int mech=fits[i];
                var cell=list.At(-137+274*(i%2),-28-78*(i/2));
                cell.Put("BG_Normal",0,0,266,72,()=>{giftMech=mech;giftNote="";Draw(panel);});
                cell.Art(Kit.Face(Archive49.Data.roster[game.Profile.Record(mech)].portrait,game.Profile.Advanced(mech)),-98,0,62,62);
                cell.Write(game.Profile.ModelName(mech),-56,14,180,18,null,TextAnchor.MiddleLeft);
                cell.Write("LV."+game.Profile.Level(mech)+(game.Profile.Advanced(mech)?"   G.II":"   G.I"),-56,-15,180,17,Lime,TextAnchor.MiddleLeft,true);
                if(mech==giftMech)cell.Put("Highlight_ThreeD",0,0,272,78);
            }
            if(fits.Count==0)s.Write("No mech can carry it yet",0,-67,500,22,Ash);
            s.Write(giftNote,0,-184,580,18,Kit.Seen(1,.6f,.4f));
            s.Put("BTN_VSSelected",-152,-256,266,86,NextGift);
            s.Write("Cancel",-142,-254,180,32,Navy,TextAnchor.MiddleCenter,true);
            s.Put("BTN_VSnormal",152,-256,266,86,()=>{
                string note=giftMech<0?"":game.Profile.Mount(giftMech,id);
                if(note.Length>0){giftNote=note;Draw(panel);return;}
                game.Sound("pick_item");
                NextGift();
            });
            s.Write("Confirm",162,-254,180,32,Cocoa,TextAnchor.MiddleCenter,true);
        }
    }
}
