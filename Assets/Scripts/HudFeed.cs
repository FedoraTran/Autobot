using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    // The kill list in the upper right corner, the badge of the mech kill counter, the yellow calls and the
    // banners of rounds and matches. Places come from MsgBoard and BattlePanel, times from recorded matches.
    internal sealed partial class BattleHud
    {
        private const float FeedTime=5,CallTime=2.6f;
        private readonly List<(RectTransform row,float until)> feed=new();
        private readonly List<(RectTransform row,float born)> calls=new();
        private RectTransform badge,flag;
        private float badgeAt=-9,badgeTime,flagAt=-9,flagTime;
        private static readonly Color Allied=new(.184f,.494f,1),Hostile=new(1,0,.271f),Shout=Kit.Seen(1,.83f,.13f);

        private static Texture2D Badge(string key)=>Resources.Load<Texture2D>("Combat760/UI/Kills/"+key);
        internal void Kill(Mech killer,Mech victim,Means by,bool assisted)
        {
            if(!root || game.Raid!=null)return;
            var spec=killer.Profile.Spec;
            int tool=by switch{Means.Blade=>spec.unlockMelee,Means.Skill=>spec.unlockSkill,_=>spec.unlockWeapon};
            var row=new GameObject("Kill",typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(play,false);
            var line=new Sheet(row);
            line.Write(killer.Nick,-76,0,220,24,killer.Team==Team.Blue?Allied:Hostile,TextAnchor.MiddleRight);
            line.Write(victim.Nick,93,0,200,24,victim.Team==Team.Blue?Allied:Hostile,TextAnchor.MiddleLeft);
            line.Art(Arsenal.Sketch(tool),0,0,148,67);
            foreach(var text in row.GetComponentsInChildren<Text>())text.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(2,-2);
            feed.Add((row,Time.time+FeedTime));
            if(feed.Count>4){Object.Destroy(feed[0].row.gameObject);feed.RemoveAt(0);}
            if(game.BlueKills+game.AmberKills==1)Call(killer.Nick+"  First Blood!");
            if(killer.Streak>=2)
                Call(killer.Nick+"  "+killer.Streak switch{2=>"Double Kill!",3=>"Triple Kill, well done!",var n=>n+" Kills in a row!"});
            if(killer.Pilot)ShowBadge(killer.Streak);
            else if(assisted)ShowBadge(0);
        }
        private Sheet NewBadge(float seconds)
        {
            if(badge)Object.Destroy(badge.gameObject);
            badge=new GameObject("Kill badge",typeof(RectTransform)).GetComponent<RectTransform>();
            badge.SetParent(play,false);
            badge.anchoredPosition=new Vector2(0,-159);
            badgeAt=Time.time;
            badgeTime=seconds;
            return new Sheet(badge);
        }
        // In the mission the notice board only opens for the boss (MyKillNoticeBoard.OnNoticePrivate, type 12). It takes .3 s to
        // grow and stays for 1.7 s more.
        internal void KillBoss()
        {
            if(!root)return;
            var sheet=NewBadge(2);
            sheet.Art(Resources.Load<Texture2D>("Raid/KillPlate"),0,0,230,233);
            sheet.Art(Resources.Load<Texture2D>("Raid/KillBoss"),0,10,292,252);
        }
        private void ShowBadge(int count)
        {
            var sheet=NewBadge(1.7f);
            if(count==0)sheet.Art(Badge("icon_assist"),0,-4,148,148);
            else
            {
                sheet.Art(Badge(count<4?"bg_m_1":count<7?"bg_m_2":"bg_m_3"),0,0,213,135);
                // The eighth kill has a frame of its own.
                if(count<8)sheet.Art(Badge("k_m_"+count),0,-4,88,102);
                else sheet.Art(Badge("k_m_8"),0,-4,148,148);
            }
        }
        private void Call(string text)
        {
            var row=new GameObject("Call",typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(play,false);
            var label=new Sheet(row).Write(text,0,0,900,20,Shout);
            label.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(2,-2);
            calls.Add((row,Time.time+.05f*calls.Count));
        }
        // Round banners are drawn at one and a half times their size, the final ones at their own.
        internal void Banner(string sprite,float seconds)
        {
            if(!root)return;
            if(flag)Object.Destroy(flag.gameObject);
            flag=new GameObject("Banner",typeof(RectTransform)).GetComponent<RectTransform>();
            flag.SetParent(play,false);
            bool round=sprite.StartsWith("Round");
            flag.anchoredPosition=new Vector2(0,round?33:50);
            var size=round?new Vector2(609,118):sprite=="GameDraw"?new Vector2(583,205):new Vector2(566,242);
            if(game.Raid!=null)
            {
                // The mission has its own plates (P_Win, P_Lose), as wide as nine tenths of a 4:3 screen.
                bool won=sprite=="GameWin";
                flag.anchoredPosition=new Vector2(0,-12);
                new Sheet(flag).Art(Resources.Load<Texture2D>(won?"Raid/Victory":"Raid/Defeat"),0,0,won?890:867,won?238:241);
            }
            else new Sheet(flag).Put(sprite,0,0,size.x,size.y);
            flagAt=Time.time;
            flagTime=seconds;
        }
        // The bounce of the interface library, from nothing to full size.
        private static float Bounce(float t)
        {
            if(t<.363636f)return 7.5685f*t*t;
            if(t<.727272f)return 7.5625f*(t-=.545454f)*t+.75f;
            if(t<.90909f)return 7.5625f*(t-=.818181f)*t+.9375f;
            return 7.5625f*(t-=.9545454f)*t+.984375f;
        }
        private static float Slam(float age)=>age<.18f?Mathf.Lerp(.4f,1.5f,age/.18f):Mathf.Lerp(1.5f,1,Mathf.Clamp01((age-.18f)/.22f));
        // The two switches of the options window.
        private void RefreshSwitches()
        {
            float map=Options.Map?1:0;
            foreach(var pair in elements)if(pair.Key.StartsWith("Radar/"))pair.Value.canvasRenderer.SetAlpha(map);
            foreach(var dot in dots)dot.canvasRenderer.SetAlpha(map);
            if(!Options.Hints && notices[0])notices[0].text="";
        }
        private void RefreshFeed()
        {
            RefreshSwitches();
            for(int i=feed.Count-1;i>=0;i--)
                if(Time.time>feed[i].until || !feed[i].row)
                {
                    if(feed[i].row)Object.Destroy(feed[i].row.gameObject);
                    feed.RemoveAt(i);
                }
            float top=root.rect.height*.5f-384;
            for(int i=0;i<feed.Count;i++)feed[i].row.anchoredPosition=new Vector2(383+side,269+top-65*i);
            for(int i=calls.Count-1;i>=0;i--)
            {
                float age=Time.time-calls[i].born;
                if(age>CallTime || !calls[i].row)
                {
                    if(calls[i].row)Object.Destroy(calls[i].row.gameObject);
                    calls.RemoveAt(i);
                    continue;
                }
                calls[i].row.anchoredPosition=new Vector2(0,Mathf.Lerp(134,279,Mathf.Max(0,age)/CallTime)-26*i);
            }
            if(badge)
            {
                float age=Time.time-badgeAt;
                if(age>badgeTime)Object.Destroy(badge.gameObject);
                else badge.localScale=Vector3.one*Bounce(Mathf.Clamp01(age/.3f));
            }
            if(flag)
            {
                float age=Time.time-flagAt;
                if(age>flagTime)Object.Destroy(flag.gameObject);
                else flag.localScale=Vector3.one*Slam(age);
            }
        }
    }
}
