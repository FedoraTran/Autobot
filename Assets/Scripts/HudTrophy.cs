using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    // The banner after a scored crystal, P_Jingti_Lv for the own side and P_Jingti_Hong for the other. Places, sizes, colours
    // and keys are those of the two prefabs and their clips.
    internal sealed partial class BattleHud
    {
        private sealed class Leaf
        {
            internal string art;
            internal bool light;
            internal Vector2 at,size;
            // Time and strength, one pair after the other. The last list replaces the first for the other side.
            internal float[] force,other;
            internal RawImage image;
        }
        private const float TrophySpan=2.5f,Sheet384=384,Plane=.7f;
        private readonly Leaf[] trophy={
            new(){art="_",at=new(0,0),size=new(.658f,.406f),force=new[]{0,0,.17f,1,2.33f,1,2.5f,0}},
            new(){art="crystal",at=new(0,.197f),size=new(.381f,.455f),force=new[]{0,0,.17f,0,.28f,1,2.33f,1,2.5f,0}},
            new(){art="_text",at=new(.607f,.072f),size=new(1.109f,.203f),force=new[]{0,0,.28f,0,.37f,1,2.33f,1,2.5f,0}},
            new(){art="halo",light=true,at=new(0,0),size=new(1,.466f),force=new[]{0,0,.28f,0,.37f,.5f,1.5f,0},other=new[]{0,0,.28f,0,.37f,1,1.5f,0}},
            new(){art="rays",light=true,at=new(0,.197f),size=new(.37f,-.65f),force=new[]{0,0,.28f,0,.37f,.8f,.95f,0}},
            new(){art="glow",light=true,at=new(0,.197f),size=new(.506f,.549f),force=new[]{0,0,.28f,0,.37f,.4f,1.12f,0},other=new[]{0,0,.28f,0,.37f,.5f,1.12f,0}},
            new(){art="_shine",light=true,at=new(.603f,.073f),size=new(1.19f,.291f),force=new[]{0,0,.28f,0,.37f,.5f,1.12f,0},other=new[]{0,0,.28f,0,.37f,1,1.12f,0}}};
        private static readonly Color[] TrophyTones={new(.36f,1,.2f),new(0,1,.01f),new(.29f,1,.2f),new(.38f,1,.38f)},
            LossTones={new(1,.2f,.2f),new(1,0,0),new(1,.2f,.2f),new(1,.38f,.38f)};
        private float trophyAt=-9;
        private bool trophyOurs;

        private void BuildTrophy()
        {
            foreach(var leaf in trophy)
            {
                leaf.image=Rect("Trophy/"+leaf.art,Vector2.zero,Vector2.zero,Mid).gameObject.AddComponent<RawImage>();
                leaf.image.raycastTarget=leaf.image.enabled=false;
                if(leaf.light)leaf.image.material=emission;
            }
        }
        internal void Trophy(bool ours)
        {
            trophyAt=Time.time;
            trophyOurs=ours;
            foreach(var leaf in trophy)leaf.image.texture=null;
        }
        private Texture2D Picture(Leaf leaf)=>Resources.Load<Texture2D>(Live+"Trophy/"+
            (leaf.art=="_"?trophyOurs?"ally":"enemy":leaf.art[0]=='_'?(trophyOurs?"ally":"enemy")+leaf.art:leaf.art));
        private static float Track(float[] keys,float at)
        {
            int i=2;
            while(i<keys.Length-2 && keys[i]<at)i+=2;
            return Mathf.Lerp(keys[i-1],keys[i+1],Mathf.InverseLerp(keys[i-2],keys[i],at));
        }
        private static readonly float[] DropY={0,.56f,.23f,.56f,.28f,.197f},RayY={0,.17f,.37f,.15f,.43f,.19f,.68f,.27f},
            RayWide={0,.37f,.28f,.35f,.37f,.39f,.68f,.4f},RayTall={0,.37f,.28f,.44f,.37f,.54f,.68f,1.08f};
        private void RefreshTrophy()
        {
            float at=Time.time-trophyAt;
            bool shown=at<TrophySpan;
            for(int i=0,beam=0;i<trophy.Length;i++)
            {
                var leaf=trophy[i];
                if(leaf.image.enabled!=shown)leaf.image.enabled=shown;
                if(!shown)continue;
                // The interface is built again whenever the pilot changes the mech.
                if(!leaf.image.texture)leaf.image.texture=Picture(leaf);
                float force=Track(trophyOurs || leaf.other==null?leaf.force:leaf.other,at);
                Color tone=leaf.light?(trophyOurs?TrophyTones:LossTones)[beam++]:Color.white;
                tone.a=force;
                leaf.image.color=tone;
                Vector2 place=leaf.at,size=leaf.size;
                if(leaf.art=="crystal")place.y=Track(DropY,at);
                if(leaf.art=="rays"){place.y=Track(RayY,at);size=new Vector2(Track(RayWide,at),-Track(RayTall,at));}
                var rect=leaf.image.rectTransform;
                rect.anchoredPosition=new Vector2(-162.3f,77.4f)+place*Sheet384;
                rect.sizeDelta=new Vector2(size.x,Mathf.Abs(size.y))*(Sheet384*Plane);
                rect.localScale=new Vector3(1,Mathf.Sign(size.y),1);
            }
        }
    }
}
