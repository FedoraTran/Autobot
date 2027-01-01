using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // What the pages after a match show. The match itself is gone by then.
    internal sealed class Line
    {
        internal readonly string nick,portrait,rank,mech;
        internal readonly int tier,score,kills,deaths,assists;
        internal readonly bool ours,pilot;
        internal Line(Mech m)
        {
            nick=m.Nick;
            portrait=m.Portrait;
            rank=Account.Rank(m.Rank).icon;
            mech=m.Profile.Spec.name;
            tier=m.Profile.Spec.tier;
            score=m.Score;
            kills=m.Kills;
            deaths=m.Deaths;
            assists=m.Assists;
            ours=m.Team==Team.Blue;
            pilot=m.Pilot;
        }
    }

    // GetMedalDialog: one page for every medal, before the reward window. The counts already hold the whole match.
    internal sealed partial class FieldHud
    {
        private readonly List<Line> lines=new();
        private readonly Queue<int> honours=new();
        private DragonRaid mission;
        private int felled;

        internal void Report(Verdict result,FieldGame field,Spoils earned)
        {
            verdict=result;
            spoils=earned;
            mission=field.Raid;
            felled=field.Kills;
            lines.Clear();
            foreach(var mech in Ranking(false))lines.Add(new Line(mech));
            gifts.Clear();
            giftMech=-1;
            prizes=null;
            if(earned.fighter.count>0)gifts.Enqueue(earned.fighter);
            if(earned.winner.count>0)gifts.Enqueue(earned.winner);
            honours.Clear();
            foreach(int id in earned.medals)honours.Enqueue(id);
        }
        internal void ShowResult()
        {
            menu.Hall();
            Draw(mission!=null?Panel.Cards:honours.Count>0?Panel.Medal:Panel.Result);
        }
        private void NextMedal()
        {
            honours.Dequeue();
            Draw(honours.Count>0?Panel.Medal:Panel.Result);
        }
        private void MedalPage(Sheet s)
        {
            var row=Account.Medal(honours.Peek());
            Color straw=new(.949f,.878f,.596f);
            s.Fill(Color.black,0,0,4000,3000).raycastTarget=true;
            s.Art("bg_loading",0,0,1670,900);
            s.Put("Icon_RankEnd_Logo",-543,316,210,42);
            s.Write(row.name,-319,134.2f,560,40,straw,TextAnchor.MiddleCenter,true);
            s.Art("medal_"+row.id,-317.9f,5.4f,190,166);
            s.Write("Performance",-319.3f,-122.3f,460,40,null,TextAnchor.MiddleCenter,true);
            s.Write("Killed: "+felled,-319.3f,-161,300,26,straw);
            s.Write(Wrap(row.info,31),337,22.4f,380,22,null,TextAnchor.MiddleCenter,false,null,Color.black);
            string[] metals={"Icon_MechGold","Icon_MechSilver","Icon_MechBrozen"};
            float[] places={174,337,489};
            for(int i=0;i<3;i++)
            {
                s.Put(metals[i],places[i],-95,120,120);
                s.Write(game.Profile.medals[i].ToString(),places[i],-160.8f,120,28,null,TextAnchor.MiddleCenter,false,null,Color.black);
            }
            s.Put("Btn_OpenBox2",431,-266,224,60,NextMedal);
            Kit.Rim(s.Write("Next",431,-264.6f,180,26,new Color(.325f,.184f,.059f)),false,new Color(.875f,.667f,.416f));
            game.Shout("get_medal_1");
        }
        private static string Wrap(string text,int letters)
        {
            var result=new System.Text.StringBuilder();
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
    }
}
