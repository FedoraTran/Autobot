using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    // The crosshair of the gun: branches that open with the cone of the rounds, and the heat bar above them.
    internal sealed partial class BattleHud
    {
        private readonly List<(RectTransform part,Vector2 rest,Vector2 away)> branches=new();
        private float warmth,veil,opened=-1;
        private static readonly Color Cold=new(.902f,.902f,.902f),Mild=new(1,.863f,.392f),Hot=new(.902f,.502f,0),Burning=Color.red;

        private void BuildSight()
        {
            branches.Clear();
            opened=-1;
            warmth=veil=0;
            foreach(var pair in elements)
            {
                if(!pair.Key.StartsWith("Aim/Dynamic/",StringComparison.Ordinal))continue;
                var part=pair.Value.rectTransform;
                Vector2 rest=part.anchoredPosition,away=rest;
                // The parent node of some crosshairs sits up to two pixels off the middle.
                if(Mathf.Abs(away.x)<=2)away.x=0;
                if(Mathf.Abs(away.y)<=2)away.y=0;
                branches.Add((part,rest,away.normalized));
            }
        }

        // White up to a fifth of the heat, then yellow at one half, orange at seven tenths and red from nine tenths.
        private static Color Glow(float heat)=>heat>.9f?Burning:heat>.7f?Color.Lerp(Hot,Burning,(heat-.7f)*5):
            heat>.5f?Color.Lerp(Mild,Hot,(heat-.5f)*5):heat>.2f?Color.Lerp(Cold,Mild,(heat-.2f)/.3f):Cold;

        private void RefreshSight(Mech pilot,float dt)
        {
            float open=pilot.Open;
            if(Mathf.Abs(open-opened)>.01f)
            {
                opened=open;
                foreach(var (part,rest,away) in branches)part.anchoredPosition=rest+away*open;
            }
            warmth+=(pilot.Heat-warmth)*Mathf.Clamp01(1.1f-Mathf.Abs(warmth-pilot.Heat));
            veil=Mathf.MoveTowards(veil,warmth>=pilot.CoolShare?1:0,dt/(warmth>=pilot.CoolShare?.4f:.5f));
            bool shown=veil>0 && !pilot.BladeEquipped && pilot.Profile.Spec.hotPerAtk>0;
            Show("Aim/OverHeat/Background",shown);
            Show("Aim/OverHeat/Foreground",shown);
            Show("Aim/OverHeat/Label",shown && pilot.Heat>=1 && Mathf.Repeat(Time.time,.3f)<.15f);
            if(!shown)return;
            Fill("Aim/OverHeat/Foreground",warmth);
            var tone=Glow(warmth);
            tone.a=veil;
            Tone("Aim/OverHeat/Foreground",tone);
            Tone("Aim/OverHeat/Background",new Color(1,1,1,veil));
        }
    }
}
