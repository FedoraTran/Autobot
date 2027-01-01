using UnityEngine;

namespace MechFront
{
    // The windows after the mission: the reward cards first, then DragonPVEDlg with the pay, the records and the list of the
    // team. The client opens them for a lost mission as well.
    internal sealed partial class FieldHud
    {
        private PrizeCards prizes;

        private void Cards(Sheet s)
        {
            prizes=new PrizeCards(game,s,mission,spoils,()=>{prizes=null;Draw(Panel.Mission);});
            FitSheet();
        }
        private void Mission(Sheet s)
        {
            var raid=mission;
            Color pale=new(.71f,.81f,.9f),soft=new(.72f,.82f,.87f),bright=new(.78f,.86f,.94f),lime=new(.7f,.83f,.4f);
            s.Put("BG_ChallengeCard",0,-3,1188,666).raycastTarget=true;
            s.Put("BG_RewardTitle",0,249,371,74);
            s.Put(verdict==Verdict.Victory?"Icon_Victory":"Icon_Defeat",0,275,187.2f,93.6f);
            s.Put("BTN_close",551.5f,290.5f,71,67,Leave);
            s.Art("rewardbackground",-163.5f,186,801,150);
            s.Art(Account.Data.portrait,-512,206,86,86);
            s.Write(HangarProfile.Nick,-454,223,250,28,bright,TextAnchor.MiddleLeft);
            s.Put("Icon_gold",-530.7f,135.9f,45,35);
            s.Write(spoils.gold.ToString(),-507.7f,135.9f,99,20,pale,TextAnchor.MiddleLeft);
            s.Put("Icon_exp",-370.7f,137.9f,50,43);
            s.Write(spoils.xp.ToString(),-340.7f,135.9f,98,20,pale,TextAnchor.MiddleLeft);
            s.Put("Icon_whitegem",-210.7f,138.9f,45,45);
            s.Write(spoils.honour.ToString(),-184.7f,136.9f,69,20,pale,TextAnchor.MiddleLeft);
            s.Put("Icon_ResearchPoints",-88.7f,138.9f,45,45);
            s.Write(spoils.research.ToString(),-62.7f,136.9f,111,20,pale,TextAnchor.MiddleLeft);
            s.Write("Round Score",251,204,170,24,soft);
            s.Write(raid.Total.ToString(),339,205,170,24,new Color(.95f,.88f,.6f),TextAnchor.MiddleLeft);
            if(spoils.careerBest || spoils.weekBest)s.Art(spoils.careerBest?"historybest":"weekbest",513,208,181,43);
            s.Write("Weekly Best",240,166,170,20,soft);
            s.Write(Best(game.Profile.weekBest),342,167,170,20,lime,TextAnchor.MiddleLeft);
            s.Write("Career-best",240,128,170,20,soft);
            s.Write(Best(game.Profile.careerBest),340,129,170,20,lime,TextAnchor.MiddleLeft);
            (string,float)[] titles={("Player Info",-492),("Rating",-174),("Total Score",-15),("Most Combo Kill",200),("Social Report",482)};
            foreach(var (text,x) in titles)s.Write(text,x,83,240,22,pale);
            var row=s.At(0,18.9f);
            row.Put("grounding",0,0,1125,93);
            row.Art(Account.Data.portrait,-517,-1,84,84);
            row.Write(HangarProfile.Nick,-459,14,250,20,bright,TextAnchor.MiddleLeft);
            row.Write("LV."+game.Profile.rank,-458,-23.5f,120,21,lime,TextAnchor.MiddleLeft);
            row.Put(RaidPay.Names[spoils.grade],-172,-4,93,63);
            row.Write(raid.Total.ToString(),-15.9f,0,240,21,bright);
            row.Write(raid.BestCombo.ToString(),201.5f,0,120,24);
            row.Put("BTN_AddFriends",449,0,52,52,null,Ash);
            row.Put("BTN_Report",516.5f,0,52,52,null,Ash);
        }
        private static string Best(long score)=>score>0?score.ToString():"-";
    }
}
