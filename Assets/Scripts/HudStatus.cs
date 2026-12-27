using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    // Broken-part warnings, spawn protection and the trailing health bar.
    internal sealed partial class BattleHud
    {
        // The broken parts line up in this order and fill the four places of the panel one after the other.
        private static readonly (Module part,string art)[] Warnings={
            (Module.Skill,"skill"),(Module.Weapon,"weapon"),(Module.Cockpit,"cockpit"),(Module.Legs,"legs")};
        private static readonly float[] Places={-75,-210,65,210};
        private readonly RawImage[] warnings=new RawImage[4];
        private readonly Texture2D[] alarms=new Texture2D[4];
        private int brokenParts;
        private float brokenAt;
        private readonly Graphic[] burden=new Graphic[6];
        private Image banner;
        private float launchedAt=-9;
        private float shownHp,trailHp,targetHp;
        private Mech watched;
        private static readonly Color Hull=new(1,.941f,.784f),Hurt=new(.941f,.078f,0),Heal=new(.706f,1,.471f),
            Minus=new(1,.627f,0,.314f),Plus=new(.314f,.863f,0,.314f);
        // The running change of the health bar: which bar moves, from where, and for how long.
        private float slideFrom,slideAge,slideSpan;
        private bool mending;

        private void BuildStatus()
        {
            for(int i=0;i<Warnings.Length;i++)
            {
                alarms[i]=Resources.Load<Texture2D>(Live+"Broken/"+Warnings[i].art);
                var icon=Rect("Broken/"+i,new Vector2(Places[i],159),new Vector2(150,160),Mid).gameObject.AddComponent<RawImage>();
                icon.raycastTarget=icon.enabled=false;
                warnings[i]=icon;
            }
            // Shown beside the gauges while the pilot carries a crystal, with the client's own icons.
            for(int i=0;i<2;i++)
            {
                float y=-288-45*i;
                var plate=Picture("Burden/Plate"+i,new Vector2(-328,y),new Vector2(150,38),"BG_white");
                plate.color=new Color(.05f,.05f,.06f,.42f);
                var icon=Rect("Burden/Icon"+i,new Vector2(-410,y),new Vector2(38,38),Mid).gameObject.AddComponent<RawImage>();
                icon.texture=Resources.Load<Texture2D>(Live+"Carrier/"+(i==0?"overload":"guardian"));
                icon.raycastTarget=false;
                var text=Label("Burden/Label"+i,new Vector2(-383,y),16,false,new Vector2(0,.5f));
                text.text=i==0?"Overload Enhance":"Guardian Energy";
                burden[i*3]=plate;burden[i*3+1]=icon;burden[i*3+2]=text;
            }
            host=play;
            banner=Picture("Launch",new Vector2(0,32),new Vector2(566,242),"GameStart");
            banner.enabled=false;
            slideSpan=0;
        }

        internal void Launch()=>launchedAt=Time.time;
        private void RefreshBanner()
        {
            float since=Time.time-launchedAt;
            banner.enabled=since<1.15f;
            if(!banner.enabled)return;
            // The banner slams in from twice its size and fades away after a second.
            banner.rectTransform.localScale=Vector3.one*Mathf.Lerp(1.9f,.92f,Mathf.Clamp01(since/.12f));
            banner.color=new Color(1,1,1,Mathf.Min(since/.08f,Mathf.InverseLerp(1.15f,.95f,since)));
        }

        private void RefreshStatus(Mech pilot)
        {
            int broken=0,count=0;
            for(int i=0;i<Warnings.Length;i++)
                if(pilot.Alive && pilot.Broken(Warnings[i].part))
                {
                    broken|=1<<i;
                    warnings[count++].texture=alarms[i];
                }
            // On for half a second and off for another. Every change of the row starts the beat again.
            if(broken!=brokenParts){brokenParts=broken;brokenAt=Time.time;}
            bool lit=Mathf.Repeat(Time.time-brokenAt,1)<.5f;
            for(int i=0;i<warnings.Length;i++)warnings[i].enabled=lit && i<count;

            foreach(var part in burden)part.enabled=pilot.Alive && pilot.Laden;
            RefreshBanner();

            // A loss drops at once and leaves a trail that runs after it, a hundred points a second but three seconds at
            // most. Repairs fill the other way round. The bar flashes red for a twentieth of a second with every loss.
            float full=Mathf.Max(1,pilot.MaxHp),hp=pilot.Hp/full;
            if(watched!=pilot)
            {
                watched=pilot;
                shownHp=trailHp=targetHp=hp;
                slideSpan=0;
            }
            if(Mathf.Abs(hp-targetHp)*full>.01f)
            {
                float old=mending?shownHp:trailHp;
                mending=hp>targetHp;
                slideFrom=mending && slideSpan<=0?targetHp:old;
                slideAge=mending?0:-.05f;
                slideSpan=Mathf.Max(.01f,Mathf.Min(Mathf.Abs(hp-slideFrom)*full*.01f,3)+Mathf.Min(0,slideAge));
                targetHp=hp;
            }
            if(slideSpan>0)
            {
                slideAge+=Time.deltaTime;
                float at=Mathf.Lerp(slideFrom,targetHp,slideAge/slideSpan);
                shownHp=mending?at:targetHp;
                trailHp=mending?targetHp:at;
                if(slideAge>=slideSpan)slideSpan=0;
            }
            else shownHp=trailHp=targetHp;
            Fill("HP/Slider/Foreground",shownHp);
            Fill("HP/Slider/Middle/Foreground",trailHp);
            var steady=pilot.Failing?Hurt:Hull;
            Tone("HP/Slider/Foreground",slideSpan<=0?steady:mending?Heal:slideAge<0?Hurt:steady);
            Tone("HP/Slider/Middle/Foreground",mending?Plus:Minus);
        }
        private void Tone(string id,Color color)
        {
            if(elements.TryGetValue(id,out var g))g.color=color;
        }
    }
}
