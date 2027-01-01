using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    // The original lights of the battle interface, each on the widget that carries it in the client.
    internal sealed partial class BattleHud
    {
        private readonly Dictionary<string,Flare> lights=new();
        private Image crystal,crystalShade;
        private Text crystalKey;
        // Judger.FadeAnimation keeps the sign of a scored crystal for three seconds.
        private const float TrophySpan=3;
        private float trophyAt=-9;
        private bool trophyOurs;

        private void Light(string name,Vector2 at,string key=null)=>lights[key??name]=Flare.Put(host?host:root,name,at.x,at.y);
        // With an x the light rides on the end of its bar.
        private void Lit(string key,bool on,float? x=null)
        {
            if(!lights.TryGetValue(key,out var light))return;
            if(light.gameObject.activeSelf!=on)light.gameObject.SetActive(on);
            if(on && x is {} at)((RectTransform)light.transform).anchoredPosition=new Vector2(at,((RectTransform)light.transform).anchoredPosition.y);
        }
        private void BuildLights()
        {
            float top=root.rect.height*.5f-layout.top;
            if(game.ActiveMode==Mode.Control)
            {
                Light("P_JijiaJiemian11",new Vector2(0,top-59));
                Light("P_JijiaJiemian12",new Vector2(0,top-59));
                Light("P_Overtime",new Vector2(0,top-116));
            }
            else if(game.ActiveMode==Mode.Elimination)
            {
                Light("P_JijiaJiemian14",new Vector2(0,top-38),"Alliance");
                Light("P_JijiaJiemian14",new Vector2(0,top-38),"Rebels");
            }
            else if(game.ActiveMode==Mode.Crystal)
            {
                Light("P_Caijizhong",new Vector2(0,195));
                Light("P_Jingti_Lv",new Vector2(-162.3f,77.4f));
                Light("P_Jingti_Hong",new Vector2(-162.3f,77.4f));
            }
            RefreshLights(false,0);
        }
        // The button for the rival crystal: a frame of light, the crystal and a shade that runs off while the button is held.
        private void BuildCrystal()
        {
            crystal=crystalShade=null;
            if(game.ActiveMode!=Mode.Crystal)return;
            Light("P_JingtiKuang",CrystalAnchor);
            crystalShade=Picture("Opers/PickUp/CDShade",CrystalAnchor,new Vector2(120,120),"BG_SkillShade");
            crystalShade.color=new Color(1,1,1,.302f);
            crystalShade.type=Image.Type.Filled;
            crystalShade.fillMethod=Image.FillMethod.Radial360;
            crystalShade.fillClockwise=false;
            crystal=Picture("Opers/PickUp/Background",CrystalAnchor,new Vector2(96,117),layout.crystal);
            // Only the key is new here.
            crystalKey=Label("Opers/PickUp/Key",CrystalAnchor+Vector2.down*88,20,false,Mid);
            crystalKey.gameObject.AddComponent<Outline>().effectDistance=new Vector2(2,-2);
        }
        internal void Trophy(bool ours)
        {
            trophyAt=Time.time;
            trophyOurs=ours;
        }
        // MechaOccupyScoreBoard lights the end of the side whose share is growing. AItemPicker offers the crystal as long as the
        // pilot touches it, and the same button stays while he carries it.
        private void RefreshLights(bool offered,float collect)
        {
            var ctrl=game.Control;
            switch(game.ActiveMode)
            {
                case Mode.Control:
                    Lit("P_JijiaJiemian11",ctrl.Owner==Team.Blue && !ctrl.Overtime);
                    Lit("P_JijiaJiemian12",ctrl.Owner==Team.Amber && !ctrl.Overtime);
                    Lit("P_Overtime",ctrl.Overtime,-100+196*Mathf.Clamp01(ctrl.FuseShare));
                    break;
                case Mode.Elimination:
                    Lit("Alliance",true,-88-186*game.Bases.Blue.Taken);
                    Lit("Rebels",true,89.3f+186*game.Bases.Amber.Taken);
                    break;
                case Mode.Crystal:
                    bool won=Time.time-trophyAt<TrophySpan,held=game.Carrying(game.Pilot);
                    Lit("P_Jingti_Lv",won && trophyOurs);
                    Lit("P_Jingti_Hong",won && !trophyOurs);
                    Lit("P_Caijizhong",offered,-190+368*collect);
                    if(!crystal)break;
                    Lit("P_JingtiKuang",offered || held);
                    crystal.enabled=crystalKey.enabled=offered || held;
                    crystalKey.text=held?"E":"HOLD E";
                    crystalShade.enabled=offered;
                    crystalShade.fillAmount=1-collect;
                    break;
            }
        }
    }
}
