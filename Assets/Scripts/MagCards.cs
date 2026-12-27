using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MechFront
{
    // AddItemCoroutine of the client: a held button repeats after 0.4 seconds and quickens to twenty steps a second.
    internal sealed class Repeater : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        internal Action Step;
        private float wait,left;
        private bool held;
        public void OnPointerDown(PointerEventData eventData)
        {
            held=true;
            left=wait=.4f;
            Step();
        }
        public void OnPointerUp(PointerEventData eventData)=>held=false;
        public void OnPointerExit(PointerEventData eventData)=>held=false;
        private void Update()
        {
            if(!held || (left-=Time.unscaledDeltaTime)>0)return;
            left=wait=Mathf.Max(.05f,wait*.95f);
            Step();
        }
    }
    internal sealed class Ticker : MonoBehaviour
    {
        internal Action<float> Step;
        private void Update()=>Step?.Invoke(Time.unscaledDeltaTime);
    }

    // MechExpFillDlg: magcards turn into experience of a mech.
    internal sealed partial class HangarView
    {
        private readonly Dictionary<int,int> cards=new();
        private bool cardPick;

        // Level and the share of the next one that this experience reaches. The last level has no next one.
        private (int level,float share) Reached(int experience)
        {
            var levels=Catalog.plans[Data.Record(viewId)].levels;
            int level=1;
            while(level<levels.Length && experience>=levels[level].xp)level++;
            return (level,level==levels.Length?0:(float)(experience-levels[level-1].xp)/(levels[level].xp-levels[level-1].xp));
        }
        private void CardWindow(Sheet s)
        {
            if(cardPick)
            {
                PickWindow(s,viewId,id=>{
                    cardPick=false;
                    cards.Clear();
                    viewId=id;
                    game.PreviewChassis(id);
                    Show(page);
                });
                return;
            }
            var goods=new List<Goods>();
            foreach(var g in Catalog.goods)if(g.xp>0)goods.Add(g);
            goods.Sort((a,b)=>b.xp.CompareTo(a.xp));
            var suit=Catalog.roster[Data.Record(viewId)];
            Block(s,0,0,922,658);
            s.Put("BG_ChallengeCard",0,0,922,658);
            s.Write("Select MagCard",0,299,560,32,Mist,TextAnchor.MiddleCenter,true);
            s.Put("BTN_close",419.5f,291.5f,71,67,Back);
            void Pick(){cardPick=true;Show(page);}
            s.Put("BG_MechExpFront",-341,175,122,122,Pick);
            s.Art(Kit.Face(suit.portrait,Data.Advanced(viewId)),-340,179,100,100);
            s.Put("BTN_MechSwitch",-305,138,40,38,Pick);
            s.Write(suit.name,-271,208,229,30,Silver,TextAnchor.MiddleLeft);
            s.Put(Kit.ClassIcon(suit.tier),-27,205,25,28,null,new Color(.784f,.784f,.784f));
            var plain=new Color(.773f,.773f,.773f);
            var now=s.Write("LV.30",122,211,110,30,plain,TextAnchor.MiddleLeft);
            s.Put("Arrow_Double",255,204,40,26);
            var next=s.Write("LV.30",301,211,110,30,plain,TextAnchor.MiddleLeft);
            const float left=-272.8f,wide=660;
            s.Put("BG_GameOption",left+330.5f,146.2f,661,22);
            Image Bar(Color color)
            {
                var bar=s.Put("BG_white",left,146.2f,0,22,null,color);
                bar.rectTransform.pivot=new Vector2(0,.5f);
                return bar;
            }
            var gain=Bar(new Color(.224f,.349f,.188f));
            var full=Bar(new Color(.69f,.918f,.353f));
            void Stretch(Image bar,float from,float share)
            {
                bar.rectTransform.anchoredPosition=new Vector2(left+from*wide,146.2f);
                bar.rectTransform.sizeDelta=new Vector2(share*wide,22);
            }
            Toast toast=null;

            int Used(int id)=>cards.TryGetValue(id,out int n)?n:0;
            var fields=new Dictionary<int,(Text left,Text used)>();
            bool capped=false;
            // The bar runs to a new level within one second.
            float runFrom=0,runTo=0,run=1;
            void Preview()
            {
                int extra=0;
                foreach(var g in goods)extra+=Used(g.id)*g.xp;
                var from=Reached(Data.xp[viewId]);
                var to=Reached(Data.xp[viewId]+extra);
                capped=to.level==Catalog.plans[Data.Record(viewId)].levels.Length;
                next.text="LV."+to.level;
                next.color=to.level>from.level?new Color(.706f,.824f,.388f):plain;
                if(run<1)return;
                now.text="LV."+from.level;
                bool same=to.level==from.level;
                Stretch(full,0,same?from.share:0);
                Stretch(gain,same?from.share:0,same?to.share-from.share:to.share);
            }
            void Count()
            {
                foreach(var g in goods)
                {
                    int used=Used(g.id),owned=Data.Quantity(g.id);
                    fields[g.id].left.text=Mathf.Max(0,owned-used).ToString();
                    fields[g.id].used.text=used.ToString();
                    fields[g.id].used.color=used>owned?new Color(1,.588f,.259f):Color.white;
                }
                Preview();
            }
            for(int i=0;i<goods.Count;i++)
            {
                var g=goods[i];
                var c=s.At(-203+205*i,.4f);
                c.Put("BG_GameEquipItem",0,0,150,150);
                c.Art(g.art,0,0,260,110);
                var rest=c.Write("0",72,-60,90,20,new Color(.41f,.58f,.7f),TextAnchor.MiddleRight);
                c.Write(g.name,0,-92,200,22);
                c.Put("BG_ChipTitle",.5f,-129,51,34);
                fields[g.id]=(rest,c.Write("0",0,-126,60,20));
                void Knob(string sprite,float x,int step)
                {
                    var knob=c.Put(sprite,x,-130,38,39);
                    knob.raycastTarget=true;
                    knob.gameObject.AddComponent<Repeater>().Step=()=>{
                        Sheet.Click(sprite);
                        if(step>0 && capped){toast.Post("Max Level");return;}
                        armed=0;
                        cards[g.id]=Mathf.Clamp(Used(g.id)+step,0,99);
                        Count();
                    };
                }
                Knob("BTN_Minus",-44,-1);
                Knob("BTN_Plus",44,1);
            }
            s.Put("Icon_notice",-281,-183,34,30);
            s.Write("Get EXP MagCard from Battle or Purchase on Mall",0,-182,540,20,Ash);
            Blue(s,"Reset",-160,-248,266.4f,83.7f,()=>{cards.Clear();armed=0;Count();},36);
            Gold(s,"use",161,-248,266.4f,83.7f,()=>{
                int price=0,sum=0;
                string list="";
                foreach(var g in goods)
                {
                    int used=Used(g.id),lack=used-Data.Quantity(g.id);
                    sum+=used;
                    if(lack<=0)continue;
                    price+=lack*g.gems;
                    list+=g.name+" x"+lack+", ";
                }
                if(sum==0)return;
                if(price>0)
                {
                    if(armed!=-price)
                    {
                        armed=-price;
                        toast.Post("Additional selected "+list+"Sure to spend "+price+" diamonds to buy? Click again");
                        return;
                    }
                    armed=0;
                    if(Data.gems<price){toast.Post("Not enough diamonds, purchase failed.");return;}
                    foreach(var g in goods)
                    {
                        int lack=Used(g.id)-Data.Quantity(g.id);
                        if(lack>0)Data.Purchase(g.id,lack);
                    }
                    Count();
                    return;
                }
                var before=Reached(Data.xp[viewId]);
                foreach(var g in goods)if(Used(g.id)>0)Data.Consume(viewId,g.id,Used(g.id));
                cards.Clear();
                var after=Reached(Data.xp[viewId]);
                runFrom=before.level+before.share;
                runTo=after.level+after.share;
                run=runTo>runFrom?0:1;
                Stretch(gain,0,0);
                game.Sound("pick_item");
                Count();
            },36);
            // Above everything else, so that it comes last.
            toast=new Toast(s.Box("Callboard",0,0,Sheet.Wide,Sheet.High));
            s.Box("Clock",0,0,1,1).gameObject.AddComponent<Ticker>().Step=dt=>{
                toast.Advance(dt);
                if(run>=1)return;
                run+=dt;
                if(run>=1){run=1;Preview();return;}
                float at=Mathf.Lerp(runFrom,runTo,run);
                now.text="LV."+Mathf.FloorToInt(at);
                Stretch(full,0,at-Mathf.Floor(at));
            };
            Count();
        }
    }
}
