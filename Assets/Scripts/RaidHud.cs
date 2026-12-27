using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    // The parts of the battle interface that only the dragon mission uses. Places, texts and times come from a
    // recording of the whole mission.
    internal sealed partial class BattleHud
    {
        // The table ComboKill: the count runs from the first colour at its head to the second at its foot, over the third.
        private static readonly (Color32 head,Color32 foot,Color32 shade)[] Tiers={
            (new Color32(250,250,250,255),new Color32(210,210,210,255),new Color32(120,120,120,255)),
            (new Color32(250,255,245,255),new Color32(200,230,130,255),new Color32(100,120,40,255)),
            (new Color32(230,245,255,255),new Color32(160,220,255,255),new Color32(80,100,120,255)),
            (new Color32(250,230,255,255),new Color32(240,160,255,255),new Color32(120,80,120,255)),
            (new Color32(255,240,230,255),new Color32(255,180,80,255),new Color32(120,90,70,255))};
        private Text speech,targetName,skip;
        private RawImage streakWord,streakShare,warning;
        private Ramp streakTone;
        private readonly RawImage[] stripes=new RawImage[2];
        private Image targetBar,targetBack,dark;
        private readonly Text[] numbers=new Text[40];
        private readonly float[] numberAge=new float[40],numberDrift=new float[40];
        private readonly Vector3[] numberAt=new Vector3[40];
        private readonly Ramp[] numberTone=new Ramp[40];
        private int nextNumber;

        private Image Cover(string name,Color color)
        {
            var image=Rect(name,Vector2.zero,Vector2.zero,Mid).gameObject.AddComponent<Image>();
            Fill(image.rectTransform);
            image.color=color;
            image.raycastTarget=false;
            return image;
        }
        private static void Fill(RectTransform rect)
        {
            rect.anchorMin=Vector2.zero;
            rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
        }
        private RawImage Print(string name,Vector2 at,Vector2 size,string picture)
        {
            var image=Rect(name,at,size,Mid).gameObject.AddComponent<RawImage>();
            image.texture=Resources.Load<Texture2D>("Raid/"+picture);
            image.raycastTarget=false;
            return image;
        }
        private Text Line(string name,Vector2 at,int height,bool number,Vector2 pivot)
        {
            var text=Label("Mission/"+name,at,height,number,pivot);
            text.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(2,-2);
            return text;
        }

        // TeammateIndicator and TeammateUnit: four places by score, here with a single pilot. A name of seven letters or more
        // is cut after the sixth.
        private RectTransform teamHealth,teamArmor,teamRelief;
        private Text teamScore,reliefTime,reliefPrice;
        private Image reliefCoin;
        private readonly RawImage[] reliefEdge=new RawImage[4];
        private void BuildTeam(float left)
        {
            var back=Picture("Mission/Team",new Vector2(left-2.6f,92),new Vector2(270,308),"BG_Teammate");
            back.rectTransform.pivot=new Vector2(0,.5f);
            back.type=Image.Type.Sliced;
            Picture("Mission/TeamFold",new Vector2(left+280,84),new Vector2(34,98),"Arrow_Teammate");
            var places=new[]{new Vector2(25.9f,170.1f),new Vector2(25.9f,104),new Vector2(27.9f,38),new Vector2(28.9f,-28)};
            for(int i=0;i<places.Length;i++)
            {
                var place=Label("Mission/Place"+i,new Vector2(left+places[i].x,places[i].y),30,false,Mid);
                place.font=heading;
                place.text=(i+1).ToString();
                if(i==0)Grade(place,new Color(1,.96f,.74f),new Color(1,.85f,.57f));
            }
            RectTransform Bar(string name,float y,float height,Color tone)
            {
                var bar=Picture("Mission/Team"+name,new Vector2(left+41.9f,y),new Vector2(130,height),"BG_white");
                bar.color=tone;
                bar.rectTransform.pivot=new Vector2(0,.5f);
                return bar.rectTransform;
            }
            Bar("HealthBack",167.2f,10,Color.black);
            teamHealth=Bar("Health",167.2f,9,new Color(1,.94f,.78f));
            Bar("ArmorBack",154.1f,5.5f,Color.black);
            teamArmor=Bar("Armor",154.1f,5,new Color(.43f,.69f,1));
            // Colors.Hero of the client.
            var hero=new Color(1,.863f,0);
            string nick=game.Pilot.Nick;
            var name=Label("Mission/TeamName",new Vector2(left+41.9f,181.6f),17,false,new Vector2(0,.5f));
            name.text=nick.Length<7?nick:nick[..6]+"..";
            name.color=hero;
            teamScore=Label("Mission/TeamScore",new Vector2(left+257.9f,180.6f),20,false,new Vector2(1,.5f));
            teamScore.color=hero;
            // TeammateRelive covers the row of a pilot who is down: the seconds until he stands again and the price of help.
            var before=host;
            host=teamRelief=Rect("Mission/Relief",new Vector2(left+134.9f,173),Vector2.zero,Mid);
            Picture("Relief/Back",new Vector2(-3,0),new Vector2(254,60),"BG_white").color=new Color(.16f,.16f,.16f);
            Picture("Relief/Box",new Vector2(-106,0),new Vector2(44,54),"BG_white").color=new Color(.37f,.36f,.37f);
            reliefTime=Label("Relief/Time",new Vector2(-109,-2),28,false,Mid);
            reliefCoin=Picture("Relief/Coin",new Vector2(-50.5f,0),new Vector2(40,40),"Icon_Bluegem");
            reliefPrice=Label("Relief/Price",new Vector2(-30,-3),24,false,new Vector2(0,.5f));
            reliefPrice.color=new Color(.42f,.68f,1);
            Rect("Relief/Word",new Vector2(60,-.5f),new Vector2(125,35),Mid).gameObject.AddComponent<Image>().sprite=Kit.Sprites["BTN_Reborn"];
            // The running light of P_ResurrectionPlayer, here as a steady line around the row.
            for(int i=0;i<4;i++)
            {
                bool flat=i<2;
                float way=i%2==0?1:-1;
                var line=reliefEdge[i]=Print("Relief/Edge"+i,flat?new Vector2(-3,way*30):new Vector2(-3+way*127,0),new Vector2(flat?262:68,16),"RowFrame");
                line.rectTransform.localEulerAngles=new Vector3(0,0,flat?0:90);
                line.material=emission;
            }
            host=before;
        }
        // Formatter.ToThousand
        internal static string Thousands(long value)=>value<=0?"":value<10000?value.ToString():value/1000+"K";
        private void RefreshTeam(DragonRaid raid)
        {
            var pilot=game.Pilot;
            teamHealth.localScale=new Vector3(pilot.Alive?Mathf.Clamp01(pilot.Hp/pilot.MaxHp):0,1,1);
            teamArmor.localScale=new Vector3(pilot.Alive && pilot.Profile.Armor>0?Mathf.Clamp01(pilot.Armor/pilot.Profile.Armor):0,1,1);
            string score=Thousands(raid.Score);
            if(teamScore.text!=score)teamScore.text=score;
            teamScore.enabled=!raid.Down;
            if(teamRelief.gameObject.activeSelf!=raid.Down)teamRelief.gameObject.SetActive(raid.Down);
            if(!raid.Down)return;
            reliefTime.text=Mathf.FloorToInt(raid.Waits?raid.Comeback:raid.Respawn).ToString();
            reliefPrice.text=raid.RevivePrice.ToString();
            reliefCoin.sprite=Kit.Sprites[raid.PaysCoins?"Icon_RebirthCoin":"Icon_Bluegem"];
            foreach(var line in reliefEdge)line.color=new Color(.29f,1,.85f,.5f+.16f*Mathf.Sin(Time.time*4));
        }

        private void BuildMission()
        {
            float right=root.rect.width*.5f,top=root.rect.height*.5f;
            host=play;
            BuildTeam(-right);
            streakWord=Print("Mission/Word",new Vector2(right-163,237),new Vector2(100,38),"Kills1");
            streakShare=Print("Mission/Score",new Vector2(right-208,190),new Vector2(151.2f,36),"Score");
            tallyFlash=Print("Mission/Flash",new Vector2(right-69.2f,301.1f),Vector2.zero,"ButtonFrame");
            tallyFlash.material=emission;
            var count=(Text)elements["Tally/Numbers"];
            streakTone=count.gameObject.AddComponent<Ramp>();
            // The shade has to come after the colours, because it copies the letters.
            Object.DestroyImmediate(count.GetComponent<Shadow>());
            count.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(2,-2);
            speech=Line("Speech",new Vector2(0,top-267),24,false,Mid);
            // PvEDeathPanel has two pages. DeathAll: the sign of a wiped team, the seconds until the mission is lost and the
            // word below them. Death, from the panels: the plate with the seconds until the pilot stands again.
            Value("Revive/Death/FailLabel","Revive Again");
            Value("Revive/Death/Tip","Revive now and defeat the monsters");
            Value("Revive/Reborn/Label","REVIVE NOW");
            Grade((Text)elements["Revive/Death/Time"],new Color(.99f,1,1),Kit.Deep(new Color(.41f,.5f,.56f)));
            host=revival;
            wipeSign=Print("Revive/Sign",new Vector2(0,21),new Vector2(152,112),"TeamKill");
            wipeTime=Label("Revive/WipeTime",new Vector2(2,-62),48,true,Mid);
            wipeWord=Label("Revive/WipeWord",new Vector2(3,-104),30,false,Mid);
            wipeWord.font=heading;
            wipeWord.text="GAME OVER";
            Grade(wipeTime,Color.white,new Color(1,.47f,.47f));
            Grade(wipeWord,Color.white,Kit.Deep(new Color(.85f,.21f,.21f)));
            foreach(var word in new[]{wipeTime,wipeWord})
            {
                var shade=word.gameObject.AddComponent<Shadow>();
                shade.effectColor=new Color(.24f,.08f,.08f);
                shade.effectDistance=Kit.Reach(word,0,2);
            }
            for(int i=0;i<=pulses.Length;i++)
            {
                bool round=i==pulses.Length;
                var light=embers[i]=Rect("Revive/Light"+i,new Vector2(0,-176),new Vector2(384,384),Mid).gameObject.AddComponent<RawImage>();
                light.texture=Resources.Load<Texture2D>(round?"Raid/ButtonGlow":"Raid/ButtonFrame");
                light.material=emission;
                light.raycastTarget=false;
                light.rectTransform.SetSiblingIndex(round?0:revival.childCount-1);
            }
            host=play;
            targetName=Line("Target",new Vector2(0,-38),14,false,Mid);
            // Colors.Red of the client, for the name and the bar.
            targetName.color=new Color(.929f,.137f,.133f);
            targetBack=Picture("Mission/TargetBack",new Vector2(0,-50),new Vector2(118,7),"BG_white");
            targetBack.color=new Color(0,0,0,.6f);
            targetBar=Picture("Mission/TargetBar",new Vector2(-58,-50),new Vector2(116,5),"BG_white");
            targetBar.rectTransform.pivot=new Vector2(0,.5f);
            targetBar.color=new Color(.929f,.137f,.133f);
            for(int i=0;i<numbers.Length;i++)
            {
                var label=numbers[i]=Label("Mission/Number"+i,Vector2.zero,(int)NumberFont,false,Mid);
                label.font=heading;
                numberTone[i]=label.gameObject.AddComponent<Ramp>();
                var rim=label.gameObject.AddComponent<Outline>();
                rim.effectColor=new Color(.078f,.157f,.235f);
                rim.effectDistance=new Vector2(4.5f,-4.5f);
                label.enabled=false;
                numberAge[i]=2;
            }
            // Two bands of stripes at the edges and the word between them, 1366 by 720 around the centre.
            for(int i=0;i<2;i++)
            {
                stripes[i]=Print("Mission/Stripes"+i,new Vector2(0,i==0?339:-295),new Vector2(root.rect.width+4,86),"WarningStripe");
                stripes[i].texture.wrapMode=TextureWrapMode.Repeat;
            }
            warning=Print("Mission/Warning",Vector2.zero,new Vector2(root.rect.width+4,720),"WarningText");
            BuildErrands();
            BuildRage();
            dark=Cover("Mission/Dark",Color.clear);
            skip=Line("Skip",new Vector2(right-110,-top+36),20,true,Mid);
            skip.text="SPACE     SKIP";
        }

        // PVEShop of the battle panel, which only shows near a store, and PVEConsumeAid, the first-aid kits, in the place of
        // the sword. A tip tells why something did not work.
        private readonly RawImage[] shop=new RawImage[2],remedy=new RawImage[2];
        private Text shopKey,kitKey,kitCount,tip;
        private Image kitShade;
        private void BuildErrands()
        {
            RawImage Part(string name,float x,float y,float w,float h)
            {
                var part=Rect(name,new Vector2(x,y),new Vector2(w,h),Mid).gameObject.AddComponent<RawImage>();
                part.texture=Kit.Picture(name);
                part.raycastTarget=false;
                return part;
            }
            Text Note(string name,float x,float y,int size,string value)
            {
                var note=Label("Mission/"+name,new Vector2(x,y),size,false,Mid);
                var rim=note.gameObject.AddComponent<Outline>();
                rim.effectDistance=new Vector2(2,-2);
                note.text=value;
                return note;
            }
            shop[0]=Part("btn_pveshopbg",-362,199,104,104);
            shop[1]=Part("btn_pveshopfg",-362,199,97.6f,75.2f);
            shopKey=Note("ShopKey",-362,139,20,"B");
            float x=632.4f+side,y=-72;
            remedy[0]=Part("btn_consumeitem",x,y,92,92);
            remedy[1]=Part("icon_pve_bondage",x,y,260,110);
            kitShade=Rect("Mission/KitShade",new Vector2(x,y),new Vector2(90,90),Mid).gameObject.AddComponent<Image>();
            kitShade.sprite=Kit.Sprites["BG_SkillShade"];
            kitShade.color=new Color(0,0,0,.48f);
            kitShade.raycastTarget=false;
            kitShade.type=Image.Type.Filled;
            kitShade.fillMethod=Image.FillMethod.Radial360;
            kitShade.fillOrigin=(int)Image.Origin360.Top;
            kitCount=Note("Kits",x+24,y-36,28,"");
            kitKey=Note("KitKey",x-34,y+32,20,"H");
            tip=Line("Tip",new Vector2(0,-150),24,false,Mid);
            tip.color=Kit.Seen(1,.86f,.45f);
        }
        private void RefreshErrands(DragonRaid raid)
        {
            bool open=raid.AtStore;
            foreach(var part in shop)part.enabled=open;
            shopKey.enabled=open;
            int kits=raid.Kits;
            string left=kits.ToString();
            if(kitCount.text!=left)kitCount.text=left;
            var tone=kits>0?Color.white:new Color(.5f,.5f,.5f);
            foreach(var part in remedy)part.color=tone;
            kitShade.fillAmount=raid.KitShade;
            tip.text=game.Notice;
            // Below the button of the revival while the pilot is down.
            tip.rectTransform.anchoredPosition=new Vector2(0,game.Pilot.Alive?-150:-256);
        }

        // A label of the client has mFootColor at the head of its letters and mColor at the foot. The shade has to come after the
        // colours, because it copies the letters.
        private static void Grade(Text label,Color head,Color foot)
        {
            Color rim=default;
            Vector2 gap=default;
            foreach(var old in label.GetComponents<Shadow>())
            {
                rim=old.effectColor;
                gap=old.effectDistance;
                Object.DestroyImmediate(old);
            }
            label.gameObject.AddComponent<Ramp>().Paint(head,foot);
            if(rim.a<=0)return;
            var shade=label.gameObject.AddComponent<Shadow>();
            shade.effectColor=rim;
            shade.effectDistance=gap;
        }
        private RawImage wipeSign;
        private Text wipeTime,wipeWord;
        // The message with the pause of the pilot comes in seven tenths of a second after the one about the team, and turns the
        // page. The sign of the wiped team stands from the first fifth on.
        private const float PageTurn=.7f,SignAt=.2f;
        private void RefreshLoss(DragonRaid raid)
        {
            bool turned=raid.Waits && raid.DownFor>=PageTurn;
            foreach(string part in new[]{"BG","BG2","Time","FailLabel","Tip"})Show("Revive/Death/"+part,turned);
            wipeTime.enabled=wipeWord.enabled=!turned;
            wipeSign.enabled=!turned && raid.DownFor>=SignAt;
            if(turned)Value("Revive/Death/Time",Mathf.FloorToInt(raid.Comeback)+" SEC(S)");
            else wipeTime.text=Mathf.FloorToInt(raid.Respawn)+" sec(s)";
            Value("Revive/Reborn/Number",raid.RevivePrice.ToString());
            ((Image)elements["Revive/Reborn/Icon"]).sprite=Kit.Sprites[raid.PaysCoins?"Icon_RebirthCoin":"Icon_Bluegem"];
            LightButton();
        }

        // The light of P_ResurrectionButton. Frames close in on the button and fade, one after the other, in a loop of
        // 1.67 seconds: time, strength and size of every key.
        private static readonly (Color tone,float[] beat,float[] force,float[] turn,float[] wide,float[] tall)[] pulses={
            (new Color(1,.43f,0),new[]{0,.62f,.67f,1.67f},new[]{0,.2f,.7f,0},new[]{0,1.67f},new[]{.545f,.545f},new[]{.246f,.246f}),
            (new Color(1,.43f,0),new[]{0,.62f,.67f,1.67f},new[]{0,.2f,.7f,0},new[]{0,1.67f},new[]{.536f,.536f},new[]{.233f,.233f}),
            (new Color(1,.27f,0),new[]{0,.25f,.33f,1.67f},new[]{0,.2f,.7f,0},new[]{0,.42f,1.67f},new[]{.78f,.57f,.53f},new[]{.42f,.25f,.25f}),
            (new Color(1,.27f,0),new[]{0,.17f,.42f,.5f,1.67f},new[]{0,0,.2f,.5f,0},new[]{0,.17f,.58f,1.67f},new[]{.87f,.89f,.56f,.53f},new[]{.47f,.47f,.26f,.24f}),
            (new Color(1,.27f,0),new[]{0,.33f,.58f,.67f,1.67f},new[]{0,0,.2f,.5f,0},new[]{0,.33f,.75f,1.67f},new[]{.89f,.92f,.55f,.56f},new[]{.46f,.49f,.25f,.24f})};
        private readonly RawImage[] embers=new RawImage[pulses.Length+1];
        private static float Key(float[] times,float[] values,float at)
        {
            int i=1;
            while(i<times.Length-1 && times[i]<at)i++;
            return Mathf.Lerp(values[i-1],values[i],Mathf.InverseLerp(times[i-1],times[i],at));
        }
        private void LightButton()
        {
            float at=Mathf.Repeat(Time.time,1.67f);
            for(int i=0;i<pulses.Length;i++)
            {
                var p=pulses[i];
                embers[i].color=new Color(p.tone.r,p.tone.g,p.tone.b,Key(p.beat,p.force,at));
                embers[i].rectTransform.sizeDelta=new Vector2(Key(p.turn,p.wide,at),Key(p.turn,p.tall,at))*384;
            }
            // Two soft discs a second that swell and fade.
            float age=Mathf.Repeat(Time.time*2,1);
            embers[^1].color=new Color(1,.39f,0,.35f*Mathf.Sin(age*Mathf.PI)+.25f);
        }

        // Every tenth kill sends a red streak over the count, P_PVEKillALL.
        private RawImage tallyFlash;
        private float flashAt=-9;
        private int tallied;
        private void FlashTally()
        {
            if(tallied!=game.Kills)
            {
                tallied=game.Kills;
                if(tallied>0 && tallied%10==0 && Time.time-flashAt>=1.5f)flashAt=Time.time;
            }
            float age=Time.time-flashAt;
            tallyFlash.enabled=age<1;
            if(age>=1)return;
            float size=115.2f*(age<.088f?Mathf.Lerp(.164f,.551f,age/.088f):Mathf.Lerp(.551f,.43f,(age-.088f)/.912f));
            tallyFlash.rectTransform.sizeDelta=new Vector2(4.563f,.906f)*size;
            tallyFlash.color=new Color(1,0,0,Mathf.Min(1,1.39f*(age<.062f?age/.062f:(1-age)/.938f)));
        }

        // The class AText3D: text that stands in the world for one second. It grows with the distance, runs to a random side
        // and rises 1.6 metres in an arc.
        private static readonly float[] NumberSizes={.2f,.6f,1,2.8f},NumberRanges={6,13,30,100};
        private const float NumberFont=24;
        private int numberTurn;
        private static float NumberSize(float metres)
        {
            if(metres<=NumberRanges[0])return NumberSizes[0];
            for(int i=1;i<NumberRanges.Length;i++)
                if(metres<NumberRanges[i])return Mathf.Lerp(NumberSizes[i-1],NumberSizes[i],Mathf.InverseLerp(NumberRanges[i-1],NumberRanges[i],metres));
            return NumberSizes[^1];
        }
        internal void DamageNumber(int amount,bool critical,Vector3 at)
        {
            float unit=game.Pilot.Unit,metres=Vector3.Distance(game.View.transform.position,at)/unit;
            // Nothing is written closer than four metres.
            if(metres<=4)return;
            int i=nextNumber;
            nextNumber=(i+1)%numbers.Length;
            numberTurn=(numberTurn+1)%3;
            numberAt[i]=at+game.View.transform.right*(NumberSize(metres)*(numberTurn-1)*unit);
            numberAge[i]=0;
            numberDrift[i]=Random.Range(-1.25f,1.25f);
            numbers[i].text=amount.ToString();
            // The head of the figures stays white, only their foot takes the colour of a critical hit.
            numberTone[i].Paint(Color.white,critical?new Color(1,.314f,.157f):Color.white);
        }
        private void MoveNumbers()
        {
            var lens=game.View;
            float unit=game.Pilot.Unit,reach=2*Mathf.Tan(lens.fieldOfView*.5f*Mathf.Deg2Rad);
            for(int i=0;i<numbers.Length;i++)
            {
                var label=numbers[i];
                float t=numberAge[i];
                bool shown=t<=1;
                if(shown)
                {
                    numberAge[i]+=Time.deltaTime;
                    float size=NumberSize(Vector3.Distance(lens.transform.position,numberAt[i])/unit);
                    Vector3 place=numberAt[i]+lens.transform.right*(numberDrift[i]*size/.2f*t*unit)+Vector3.up*((1-(1.5f*t-1)*(1.5f*t-1))*1.6f*unit);
                    var view=lens.WorldToViewportPoint(place);
                    shown=view.z>0 && view.x>-.1f && view.x<1.1f && view.y>-.1f && view.y<1.1f;
                    if(shown)
                    {
                        label.rectTransform.anchoredPosition=Vector2.Scale(new Vector2(view.x-.5f,view.y-.5f),root.rect.size);
                        label.rectTransform.localScale=Vector3.one*(.5f/NumberFont*size*unit/(view.z*reach)*root.rect.height);
                    }
                }
                if(label.enabled!=shown)label.enabled=shown;
            }
        }

        private void RefreshMission(DragonRaid raid)
        {
            bool film=raid.Cinematic,over=game.Dragon.Defeated,down=!film && raid.Down;
            if(revival.gameObject.activeSelf!=down)revival.gameObject.SetActive(down);
            if(down)RefreshLoss(raid);
            foreach(Transform item in play)
                if(item!=dark.transform && item!=skip.transform && item!=revival)item.gameObject.SetActive(!film && (item!=cockpit || game.Pilot.Alive));
            dark.color=new Color(0,0,0,raid.Darkness);
            skip.enabled=film;
            if(film){for(int i=0;i<numbers.Length;i++)numberAge[i]=2;return;}
            RefreshTeam(raid);
            RefreshErrands(raid);
            RefreshRage(raid);
            Value("Tally/KillAll","Kill:"+game.Kills);
            FlashTally();
            bool running=raid.Combo>0;
            Show("Tally/Numbers",running);
            Show("Tally/ExtraScore",running);
            streakWord.enabled=streakShare.enabled=running;
            if(running)
            {
                int tier=raid.Bonus/5;
                Value("Tally/Numbers",raid.Combo.ToString());
                Value("Tally/ExtraScore",raid.Bonus+"%");
                streakTone.Paint(Tiers[tier].head,Kit.Deep(Tiers[tier].foot));
                streakTone.GetComponent<Shadow>().effectColor=Tiers[tier].shade;
                streakWord.texture=Resources.Load<Texture2D>("Raid/Kills"+(tier+1));
            }
            speech.text=raid.Message;
            string aimed=over || !game.Pilot.Alive?"":raid.TargetName;
            targetName.text=aimed;
            targetBack.enabled=targetBar.enabled=aimed.Length>0;
            targetBar.rectTransform.sizeDelta=new Vector2(116*Mathf.Clamp01(raid.TargetHealth),5);
            // The word swings between full and a third of its strength.
            float alarm=raid.Alarm;
            warning.enabled=stripes[0].enabled=stripes[1].enabled=alarm>=0;
            if(alarm>=0)
            {
                warning.color=new Color(1,1,1,.67f+.33f*Mathf.Cos(alarm*2*Mathf.PI/.87f));
                foreach(var band in stripes)band.uvRect=new Rect(Mathf.Repeat(alarm*5,1),0,8*root.rect.width/1366,1);
            }
            MoveNumbers();
        }
    }
}
