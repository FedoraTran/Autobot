using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    // The plate of DeathWindow/PvP: the countdown, and the state, name and weapon of the mech on view.
    internal sealed partial class BattleHud
    {
        // Everything but the selection screen, the instruments of the cockpit, and the plate after a loss.
        private RectTransform play,cockpit,loss,revival,host;
        private RawImage lossArt;
        private static readonly string[] Metals={"Golds","Silvers","Brozens"};

        private RectTransform Sheet(string name)=>Rect(name,Vector2.zero,root.sizeDelta,Mid);
        private void BuildLoss()
        {
            host=loss;
            foreach(var w in layout.widgets)if(w.path.StartsWith("DeathWindow/"))Build(w);
            host=loss;
            // The letters lie in front of the plate. Those that hang from their lower edge stand a quarter of their height above it.
            foreach(var line in loss.GetComponentsInChildren<Text>(true))line.rectTransform.SetAsLastSibling();
            foreach(string part in new[]{"Medals/Golds","Medals/Silvers","Medals/Brozens","Weapon/WeaponName"})
                elements["Loss/PlayerBoard/PlayerInfo/"+part].rectTransform.anchoredPosition+=Vector2.down*8.4f;
            var spot=Template("DeathWindow/PlayerBoard/PlayerInfo/Weapon/WeaponSketch");
            lossArt=Rect("Loss/Weapon",new Vector2(spot.x,spot.y-root.rect.height*.5f+384),new Vector2(spot.width,spot.height),Mid).gameObject.AddComponent<RawImage>();
            lossArt.raycastTarget=false;
            foreach(string part in new[]{"Label1","RebornTime"})((Text)elements["Loss/RebornTime/"+part]).fontStyle=FontStyle.Bold;
            host=play;
            loss.gameObject.SetActive(false);
        }
        private void RefreshLoss()
        {
            bool shown=game.Lost && !game.Picking;
            if(loss.gameObject.activeSelf!=shown)loss.gameObject.SetActive(shown);
            if(cockpit.gameObject.activeSelf==game.Lost)cockpit.gameObject.SetActive(!game.Lost);
            if(!shown)return;
            var mech=game.Watched;
            var spec=mech.Profile.Spec;
            bool counting=game.Rule.rebornTime>0;
            Show("Loss/RebornTime/Label1",counting);
            Show("Loss/RebornTime/RebornTime",counting);
            Value("Loss/RebornTime/RebornTime",FieldHud.Clock(game.RespawnCount));
            Value("Loss/HP/HP",Mathf.CeilToInt(mech.Hp).ToString());
            Value("Loss/AC/AC",Mathf.CeilToInt(mech.Armor).ToString());
            Fill("Loss/HP/Slider/Foreground",mech.Hp/Mathf.Max(1,mech.MaxHp));
            Fill("Loss/AC/Slider/Foreground",mech.Armor/Mathf.Max(1,mech.MaxArmor));
            Value("Loss/PlayerBoard/PlayerInfo/Name",mech.Nick);
            // TeamViewItem names the level and the title of the player, not those of the mech. The bots have no title.
            Value("Loss/PlayerBoard/PlayerInfo/Title",mech.Pilot?HangarProfile.Title:"");
            Value("Loss/PlayerBoard/PlayerInfo/LvValue","LV."+mech.Rank);
            // Gold, silver and bronze of the mech battles. A bot has no record.
            for(int i=0;i<3;i++)Value("Loss/PlayerBoard/PlayerInfo/Medals/"+Metals[i],(mech.Pilot?game.Profile.medals[i]:0).ToString());
            Value("Loss/PlayerBoard/PlayerInfo/Weapon/WeaponName",spec.weaponName);
            var art=Arsenal.Sketch(spec.unlockWeapon);
            if(lossArt.texture!=art)lossArt.texture=art;
            lossArt.enabled=art;
        }
    }
}
