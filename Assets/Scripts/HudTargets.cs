using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    // The plate under the crosshair that names the aimed mech or turret, and the gauges of the pilot's own turret.
    internal sealed partial class BattleHud
    {
        private static readonly string[] sizes={"Light","Middle","Heavy"};
        // Colors.Red and Colors.Green of the client, for the name and the health of anything but a mech.
        private static readonly Color Foe=new(.929f,.137f,.133f),Friend=new(0,.745f,.314f);
        private Component aimed;
        private float aimedAt=-9;
        private bool plateShown;

        private void BuildTargets()
        {
            // Turrets use the plain plate of the panel, with the name and the health bar.
            Image Bar(string name,float x,float y,float wide,float high,string sprite,Color color)
            {
                var image=Picture("Target/Device/"+name,new Vector2(x,y),new Vector2(wide,high),sprite);
                image.color=color;
                return image;
            }
            Bar("HP/Background",0,-64,140,12,"BG_ScoreList_Death",new Color(0,0,0,.5f));
            var level=Bar("HP/Foreground",0,-64,138,10,"BG_white",Friend);
            level.type=Image.Type.Filled;
            level.fillMethod=Image.FillMethod.Horizontal;
            var title=Label("Target/Device/Name",new Vector2(0,-49),15,false,Mid);
            title.gameObject.AddComponent<Outline>().effectColor=Color.black;
            title.text="Auto Turret";
            elements["Target/Device/Name"]=title;
            aimed=null;
            aimedAt=-9;
            plateShown=true;
            Plate(null);
            foreach(string part in new[]{"HP/Background","HP/Foreground","TimeRemain"})Show("Barbette/"+part,false);
        }

        // One of the two serialized plates is lit. The other one stays dark.
        private void Plate(string side)
        {
            if(side==null && !plateShown)return;
            plateShown=side!=null;
            foreach(var pair in elements)
                if(pair.Key.StartsWith("Target/",System.StringComparison.Ordinal))
                    pair.Value.enabled=side!=null && pair.Key.StartsWith(side,System.StringComparison.Ordinal);
        }

        private void RefreshTargets(Mech pilot)
        {
            // After a loss the plate names the mech that fired last.
            var spotted=game.Raid==null?game.Avenge?game.Avenge:game.Aimed():null;
            if(spotted){aimed=spotted;aimedAt=Time.time;}
            // The recorded plate outlives a brief slip of the crosshair.
            bool shown=aimed && Time.time-aimedAt<.45f;
            if(shown && aimed is Mech lost && (!lost.Alive || lost.Cloaked))shown=false;
            if(!shown){Plate(null);aimed=null;}
            else
            {
                if(aimed is Mech mech)
                {
                    bool ally=mech.Team==pilot.Team;
                    string side=ally?"Target/Teammate/":"Target/Enemy/";
                    Plate(side);
                    Icon(side+"Type","Icon_"+sizes[(int)mech.Profile.Tier]+(ally?"Green":"Red"));
                    Value(side+"Generation",mech.SecondGeneration?"II":"I");
                    Value(side+"Name",mech.Profile.Name);
                    Fill(side+"HP/AC/Foreground",mech.Armor/Mathf.Max(1,mech.MaxArmor));
                    Fill(side+"HP/Slider/Foreground",mech.Hp/Mathf.Max(1,mech.MaxHp));
                }
                else if(aimed is Turret turret)
                {
                    bool ally=turret.Team==pilot.Team;
                    Plate("Target/Device/");
                    Tone("Target/Device/Name",ally?Friend:Foe);
                    Tone("Target/Device/HP/Foreground",ally?Friend:Foe);
                    Fill("Target/Device/HP/Foreground",turret.Hp/turret.Stats.hp);
                }
            }

            var own=game.Barbette;
            bool posted=own && own.Standing && pilot.Alive;
            foreach(string part in new[]{"HP/Background","HP/Foreground","TimeRemain"})Show("Barbette/"+part,posted);
            if(posted)
            {
                Fill("Barbette/HP/Foreground",own.Hp/own.Stats.hp);
                Value("Barbette/TimeRemain",FieldHud.Clock(own.Left));
            }
        }
    }
}
