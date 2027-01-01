using UnityEngine;

namespace MechFront
{
    // Dialogs/LevelUp of the client (LevelUpDialog). It waits in line until the pages of the match are closed. The lower half
    // lists what the new level unlocks. The mech battle opens at level 20 and nothing after level 25, so it stays empty here.
    internal sealed partial class HangarView
    {
        private bool greeting;

        private void Greet()
        {
            if(!greeting)game.Shout("rank_upgrade");
            greeting=true;
            PromotionWindow(Shade(Layer()));
        }
        private void Dismiss()
        {
            greeting=Data.promoted=false;
            Show(page);
        }
        private void PromotionWindow(Sheet s)
        {
            Color wood=Kit.Deep(new Color(.33f,.18f,.06f)),shine=new(.87f,.67f,.42f);
            s.Put("BG_SmallwName",0,0,443,520).raycastTarget=true;
            s.Put("BTN_close",176,221,72,68,Dismiss);
            s.Write("Lvl Up",0,235,300,36,Mist);
            s.Art(Data.Grade.icon,0,112,64,64);
            Flare.Put(s.Parent,"EFF_WuQiGuang",0,112);
            s.Write("Congrats on promoted to",-150,67.5f,330,24,new Color(.78f,.86f,.94f),TextAnchor.MiddleLeft);
            Kit.Rim(s.Write(Data.Grade.name,-153,33.5f,160,24,new Color(.94f,.82f,.47f),TextAnchor.MiddleLeft),true,new Color(.16f,.16f,.16f));
            s.Put("Bar_line3",0,4,370,4);
            // Nobody is there to share it with.
            s.Put("BTN_YellowStripe",-90,-205,144,50,null,Ash);
            Kit.Rim(s.Write("Share",-90,-203.5f,136,24,wood),false,shine*Ash);
            s.Put("BTN_YellowStripe",90,-205,144,50,Dismiss);
            Kit.Rim(s.Write("Confirm",90,-203.5f,136,24,wood),false,shine);
        }
    }
}
