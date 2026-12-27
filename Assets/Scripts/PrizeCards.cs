using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    // The window NewPvEReward after a mission: the score runs up a bar with three marks, the grade falls into place, and the
    // grade gives that many free cards of the five. Places, order and times are those of DragonRewardDialog, of
    // DragonRewardCard and of their effects.
    internal sealed class PrizeCards
    {
        private sealed class Card
        {
            internal RectTransform back,front,price;
            internal Text cost;
            internal Image outer,inner,top,bottom;
            internal readonly RawImage[] glow=new RawImage[3];
            internal float age=-1;
            internal bool Opened=>age>=0;
        }
        private static readonly Color Gold=new(1,.87f,.4f),Grey=new(.5f,.5f,.5f);
        private readonly FieldGame game;
        private readonly Sheet page;
        private readonly RaidPay pay;
        private readonly Action done;
        private readonly Material emission=Kit.Emission();
        private readonly Card[] cards=new Card[5];
        private readonly Image[] marks=new Image[3];
        private readonly Text score,source,gain,free,timer,tip;
        private readonly RectTransform clock,next,backdrop;
        private readonly RawImage[] light=new RawImage[7];
        private readonly long total;
        private readonly int grade;
        private IEnumerator<float> story;
        private Image bar;
        private RectTransform box;
        private RewardCard rare;
        private float pause,step,left=90,gradeAge=-1,rareIn=-1,tipLeft,autoIn;
        private int cursor;
        // Free cards that are left. Below nought it counts the paid ones.
        internal int Free {get;private set;}
        internal bool Ready=>story==null;
        internal bool Finished=>next.gameObject.activeSelf;
        internal bool Asking=>box;

        internal PrizeCards(FieldGame game,Sheet page,DragonRaid raid,Spoils spoils,Action done)
        {
            this.game=game;
            this.page=page;
            this.done=done;
            pay=raid.Purse;
            total=raid.Total;
            grade=spoils.grade;
            Free=spoils.cards;
            var picture=page.Art("lotterybg",0,0,Sheet.Wide,Sheet.High);
            picture.raycastTarget=true;
            backdrop=picture.rectTransform;
            var stage=Group(page,"Grade",10,294);
            for(int i=0;i<light.Length;i++)
            {
                light[i]=stage.Art(i switch{3=>"glow_00142",4=>"fireflash",5=>"flash009",6=>"flash002",_=>new[]{"t_pveb001_cx","t_pvea001_cx","t_pves001_cx","t_pvess001_cx"}[grade]},0,0,1,1);
                if(i>2)light[i].material=emission;
                light[i].enabled=false;
            }
            for(int i=0;i<cards.Length;i++)cards[i]=Lay(i,-460+230*i);
            free=page.Write("",-566,278,400,24,null,TextAnchor.MiddleLeft);
            page.Write("Rewards Round:",-564,232,200,20,null,TextAnchor.MiddleLeft);
            page.Write(spoils.left.ToString(),-382,232,90,22,new Color(.69f,.8f,.4f),TextAnchor.MiddleLeft);
            page.Put("PVEBarBack",0,-238.8f,1110,11);
            bar=page.Put("PvEBarFront",0,-238.8f,1110,11);
            bar.type=Image.Type.Filled;
            bar.fillMethod=Image.FillMethod.Horizontal;
            bar.fillAmount=0;
            for(int i=0;i<marks.Length;i++)
            {
                marks[i]=page.Put(Mark(i,false),-555+1110*pay.marks[i+1]*.01f,-230,58,58);
                marks[i].rectTransform.pivot=new Vector2(.5f,0);
            }
            score=page.Write("",2.8f,-268.7f,500,24,new Color(.58f,.6f,.62f));
            source=page.Write("",-310,-346,420,36,new Color(.72f,.82f,.87f),TextAnchor.MiddleRight,true);
            gain=page.Write("",-297,-347,360,34,new Color(1,.86f,.29f),TextAnchor.MiddleLeft,true);
            var time=Group(page,"LeftTime",405,270);
            clock=time.Parent;
            time.Write("Time Left:",-53,0,130,20,new Color(.29f,.36f,.55f));
            timer=time.Write("",25,2,90,24,new Color(.16f,.17f,.18f),TextAnchor.MiddleLeft);
            var button=Group(page,"Next",482,-328);
            next=button.Parent;
            button.Put("BTN_VSnormal",0,0,210,70,done).name="BTN_close";
            button.Write("Continue",4,-2,190,32,new Color(.3f,.17f,.03f),TextAnchor.MiddleCenter,true);
            tip=page.Write("",0,-178,900,24,Kit.Seen(1,.86f,.45f));
            tip.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(2,-2);
            clock.gameObject.SetActive(false);
            next.gameObject.SetActive(false);
            story=Tell(raid);
        }
        // The picture covers the whole screen, whatever its shape.
        internal void Fit(Vector2 screen)=>backdrop.sizeDelta=screen;
        private static Sheet Group(Sheet parent,string name,float x,float y)=>new(parent.Box(name,x,y,0,0));
        private static string Mark(int i,bool lit)=>new[]{"A","S","SS"}[i]+(lit?"Light":"Dark");

        private Card Lay(int index,float x)
        {
            var card=new Card();
            var place=Group(page,"Card "+(index+1),x,24);
            string metal=pay.cardBack==2?"Silver":pay.cardBack==3?"Gold":"Red";
            var front=Group(place,"Front",0,0);
            card.front=front.Parent;
            front.Put("CardOP",0,19,186,241);
            card.outer=front.Put("MagicCircle1",0,15.6f,166,166);
            card.inner=front.Put("MagicCircle2",0,15.6f,166,166);
            card.front.gameObject.SetActive(false);
            var back=Group(place,"Back",0,0);
            card.back=back.Parent;
            back.Put(metal+"CardTop",0,46,238,209);
            back.Put(metal+"CardBottom",0,-93,240,126);
            var price=Group(back,"Price",0,171.8f);
            card.price=price.Parent;
            price.Put("PriceBand",0,0,180,26);
            price.Put("Icon_Bluegem",-33,1,42,42);
            card.cost=price.Write("",-11.6f,-2.9f,90,24,null,TextAnchor.MiddleLeft,true);
            card.price.gameObject.SetActive(false);
            // The halves of the back once more, for the opening, and three lights.
            card.top=place.Put(metal+"CardTop",0,46.3f,238,209);
            card.bottom=place.Put(metal+"CardBottom",0,-93.8f,240,126);
            for(int i=0;i<card.glow.Length;i++)
            {
                card.glow[i]=place.Art(i==0?"t_arrow004_cx":"t_g18008_cx",0,i==0?19:22,Plane*(i==0?706:570),Plane*(i==0?979:770));
                card.glow[i].material=emission;
            }
            Shine(card);
            var pad=place.Fill(Color.clear,0,16,226,322,()=>Click(card));
            pad.name="Card";
            return card;
        }

        private IEnumerator<float> Tell(DragonRaid raid)
        {
            yield return .5f;
            long before=0,sum=0;
            foreach(var (title,part) in new[]{("TOTAL DAMAGE:",raid.DamageScore),("TOTAL KILLS:",raid.KillScore),("BATTLE TIME:",raid.TimeScore)})
            {
                if(part==0)continue;
                sum+=part;
                source.text=title;
                gain.text="+"+part;
                float life=.6f+.4f*Mathf.Clamp01(2f*part/total);
                bool risen=false;
                for(float age=0;age<life;age+=step)
                {
                    risen|=Show(before+(long)((sum-before)*(double)(age/life)));
                    yield return 0;
                }
                Show(sum);
                before=sum;
                yield return risen?1.5f:1;
            }
            Show(total);
            source.text=gain.text="";
            gradeAge=0;
            game.Tap(grade>1?"grade_high":"grade_low",.7f);
            yield return .5f;
            free.text="Free Time(s) "+Free;
            yield return .5f;
            Prices();
            clock.gameObject.SetActive(true);
        }
        // True if the score has just passed a mark, which grows and lights up.
        private bool Show(long value)
        {
            score.text=value+"/"+pay.best;
            bar.fillAmount=pay.Share(value);
            int reached=pay.Grade(value);
            if(reached<=cursor)return false;
            cursor=reached;
            for(int i=0;i<marks.Length;i++)
            {
                bool lit=i==reached-1;
                marks[i].sprite=Kit.Sprites[Mark(i,lit)];
                marks[i].rectTransform.sizeDelta=Vector2.one*(lit?90:58);
            }
            return true;
        }
        private int Cost=>pay.Price(-Free);
        private void Prices()
        {
            foreach(var card in cards)
            {
                card.price.gameObject.SetActive(Free<1);
                card.cost.text=Free<1?Cost.ToString():"";
            }
        }

        internal void Click(int index)=>Click(cards[index]);
        private void Click(Card card)
        {
            if(story!=null || box || rareIn>0 || Free>0 && left<=0)return;
            if(grade==0){Say("Reaching a higher level to select card reward.");return;}
            if(card.Opened)return;
            if(Free>0){Open(card);return;}
            if(game.Profile.gems<Cost){Say("Insufficient Diamonds.");return;}
            Ask(card);
        }
        private void Say(string text){tip.text=text;tipLeft=2.4f;}
        private void Ask(Card card)
        {
            var s=Window("Question",.52f);
            s.Put("BG_SmallwName",0,0,540,340);
            s.Write("Notice",0,139,300,26,new Color(.72f,.82f,.87f),TextAnchor.MiddleCenter,true);
            s.Write($"Sure to spend {Cost} diamonds to open the Card?",-224,16,460,24,null,TextAnchor.MiddleLeft);
            s.Put("BTN_BlueStripe",-84,-108,144,50,Close);
            s.Write("Cancel",-84,-108,130,24);
            s.Put("BTN_YellowStripe",84,-108,144,50,()=>{
                Close();
                game.Profile.gems-=Cost;
                Open(card);
            });
            s.Write("Confirm",84,-108,130,24,new Color(.33f,.18f,.06f));
        }
        private Sheet Window(string name,float shade)
        {
            var s=Group(page,name,0,0);
            box=s.Parent;
            // The sprite is dark grey and lets three tenths through.
            s.Put("BG_dimmer",0,0,4000,3000,null,new Color(1,1,1,shade)).raycastTarget=true;
            return s;
        }
        internal void Close()
        {
            if(box)UnityEngine.Object.Destroy(box.gameObject);
            box=null;
        }

        private void Open(Card card)
        {
            var prize=RewardCard.Draw(pay.cardType);
            game.Profile.Take(prize);
            Free--;
            if(Free>=0)free.text="Free Time(s) "+Free;
            Prices();
            card.age=0;
            card.back.gameObject.SetActive(false);
            card.front.gameObject.SetActive(true);
            card.front.SetAsFirstSibling();
            bool good=prize.show>0;
            card.outer.color=card.inner.color=good?Color.white:Grey;
            var s=new Sheet(card.front);
            Portray(s,prize,1);
            s.Write(prize.name,0,-127.7f,210,20,new Color(.82f,.82f,.81f));
            s.Write(Amount(prize),0,-91.2f,170,18,new Color(.21f,.18f,.11f),TextAnchor.MiddleCenter,true);
            game.Tap(good?"opencard":"opencard2");
            if(good){rare=prize;rareIn=1;}
        }
        // Weapons and other goods lie at a slant, characters stand.
        private static RawImage Portray(Sheet s,RewardCard prize,float size)
        {
            string key=prize.art.ToLowerInvariant();
            if(prize.role!=0)return s.Art("big_"+key+"_bust",0,0,223.8f*size,189.6f*size);
            var view=s.Art(Kit.Picture(key)??Kit.Picture(key.Replace("_chip_","_wp_")),0,18,260*size,110*size);
            view.rectTransform.localRotation=Quaternion.Euler(0,0,-19.6f);
            return view;
        }
        private static string Amount(RewardCard prize)=>prize.days>0?"Time-Limited":"x"+prize.count;

        // RareItem: one of the marked prizes once more, on its own.
        private void Boast()
        {
            var s=Window("Rare item",.96f);
            box.GetChild(0).gameObject.AddComponent<Button>().onClick.AddListener(Close);
            s.Write("Congrats on getting rare item!",0,192,1150,52,new Color(.99f,.85f,.36f),TextAnchor.MiddleCenter,true);
            bool person=rare.role!=0;
            var view=Portray(s,rare,1);
            view.rectTransform.localRotation=Quaternion.identity;
            view.rectTransform.sizeDelta=person?new Vector2(325,294):new Vector2(480,200);
            view.rectTransform.anchoredPosition=new Vector2(0,person?12:0);
            s.Write(rare.name,0,person?-169:-177,700,36,Gold);
            s.Write(Amount(rare),person?120:134,person?-143:-136,200,24,Gold,TextAnchor.MiddleLeft);
        }

        internal void Advance(float dt)
        {
            step=dt;
            tipLeft-=dt;
            if(tipLeft<=0 && tip.text.Length>0)tip.text="";
            if(gradeAge>=0){gradeAge+=dt;Shine();}
            foreach(var card in cards)
            {
                if(!card.Opened)continue;
                card.age+=dt;
                Shine(card);
            }
            if(story!=null)
            {
                for(pause-=dt;pause<=0;pause+=story.Current)
                {
                    if(!story.MoveNext()){story=null;break;}
                    if(story.Current<=0){pause=0;break;}
                }
                return;
            }
            if(rareIn>0 && (rareIn-=dt)<=0)Boast();
            if(Free>0)
            {
                // Ninety seconds to choose. Then the free cards open by themselves.
                left-=dt;
                if(left<=0 && (autoIn-=dt)<=0 && rareIn<=0 && !box)
                {
                    Open(Array.Find(cards,c=>!c.Opened));
                    autoIn=.35f;
                }
            }
            string seconds=Free>0?Mathf.Max(0,(int)left).ToString():"0";
            if(timer.text!=seconds)timer.text=seconds;
            if(Free<1 && !next.gameObject.activeSelf)next.gameObject.SetActive(true);
        }
        // Enter and escape: the open question first, then the way out.
        internal void Key()
        {
            if(box)Close();
            else if(Finished){game.Tap("ui_close");done();}
        }

        private static float Curve(float at,params float[] keys)
        {
            if(at<=keys[0])return keys[1];
            for(int i=2;i<keys.Length;i+=2)
                if(at<=keys[i])return Mathf.Lerp(keys[i-1],keys[i+1],(at-keys[i-2])/(keys[i]-keys[i-2]));
            return keys[^1];
        }
        // P_B_PVEHL to P_SS_PVEHL. A particle of one unit covers 436 units of the interface.
        private void Shine()
        {
            const float unit=436,letter=.7f*unit;
            void Set(int i,bool on,float size,Color tone)
            {
                light[i].enabled=on;
                if(!on)return;
                light[i].rectTransform.sizeDelta=Vector2.one*size;
                light[i].color=tone;
            }
            float t=gradeAge,burst=(t-.25f)/.5f;
            bool blown=burst is >=0 and <1;
            Set(0,t>=.3f,letter,Color.white);
            Set(1,t<.3f,letter*Mathf.Lerp(15,1.05f,t/.3f),new Color(1,1,1,t/.3f));
            Set(2,blown,letter*Mathf.Lerp(1,2.3f,burst),new Color(1,1,1,Curve(burst,.07f,1,.44f,.4f,1,0)));
            var ring=Color.Lerp(grade==1?new Color(.69f,.87f,1):new Color(1,.88f,.62f),grade==1?new Color(.02f,.56f,1):new Color(1,.02f,.02f),burst);
            ring.a=Curve(burst,.11f,1,1,0);
            Set(3,blown && grade>0,.5f*unit*Mathf.Lerp(1.4f,2.5f,burst),ring);
            var flash=Color.Lerp(new Color(.62f,1,.97f),new Color(.04f,0,1),burst);
            flash.a=Curve(burst,.12f,1,.87f,0);
            Set(4,blown,unit*Mathf.Lerp(1.4f,2.5f,burst),flash);
            float star=t-.25f;
            var glint=Color.Lerp(new Color(.62f,1,.97f),new Color(.5f,.02f,1),star);
            glint.a=Curve(star,.38f,1,.87f,0);
            Set(5,grade==3 && star is >=0 and <1,.2f*unit*Curve(star,0,7.8f,.27f,2.6f,1,0),glint);
            Set(6,grade==3 && t>.5f,2*unit,new Color(.25f,.07f,.93f,.6f));
        }
        // The lights hang on a plane that is seven tenths of a unit wide.
        private const float Plane=.7f;
        // A_PveChouka: the halves of the back fly apart, and three lights fade behind them. The circles turn once in 20 s.
        private static void Shine(Card card)
        {
            float t=card.age;
            bool open=t is >=0 and <1;
            card.top.enabled=card.bottom.enabled=open && t<.5f;
            foreach(var glow in card.glow)glow.enabled=open;
            if(t>=0)
            {
                card.outer.rectTransform.localRotation=Quaternion.Euler(0,0,18*t);
                card.inner.rectTransform.localRotation=Quaternion.Euler(0,0,-18*t);
            }
            if(!open)return;
            float away=Mathf.SmoothStep(0,1,(t-.17f)/.33f);
            card.top.rectTransform.anchoredPosition=new Vector2(0,Mathf.Lerp(46.3f,166,away));
            card.bottom.rectTransform.anchoredPosition=new Vector2(0,Mathf.Lerp(-93.8f,-145,away));
            card.top.color=card.bottom.color=new Color(1,1,1,Curve(t,.33f,1,.5f,0));
            card.glow[0].color=new Color(1,.35f,0,Curve(t,0,0,.08f,1,.67f,1,1,0));
            card.glow[1].color=new Color(.5f,.5f,.5f,Curve(t,0,0,.08f,1,.33f,1,.83f,0));
            card.glow[2].color=new Color(.96f,.6f,.32f,Curve(t,.12f,0,.25f,1,.67f,0));
            card.glow[2].rectTransform.anchoredPosition=new Vector2(0,Curve(t,0,-44,.08f,-38.8f,.17f,-37.4f,.25f,-33.5f,.4f,-16.5f,.47f,-4,.55f,28));
            card.glow[2].rectTransform.sizeDelta=Plane*new Vector2(Curve(t,.12f,339,.25f,1005,.4f,775,.47f,773,.55f,894),Curve(t,.12f,74,.25f,68,.4f,290,.47f,519,.55f,823));
        }
    }
}
