using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    internal sealed partial class BattleHud
    {
        // Use the 1366 by 768 gameplay canvas. The radar has an eight-unit left margin.
        // Follow the nearest screen edge when the player uses a wider or taller window.
        private Vector2 RadarAnchor=>new(108-root.rect.width*.5f,root.rect.height*.5f-213);
        private Vector2 CrystalAnchor=>new(281-root.rect.width*.5f,-9);
        private Vector2 MeleeAnchor=>new(root.rect.width*.5f-109,-96);
        private Vector2 JetAnchor=>new(root.rect.width*.5f-306,87-root.rect.height*.5f);
        private Vector2 SkillAnchor=>new(root.rect.width*.5f-142,122-root.rect.height*.5f);
        private RectTransform bearing;
        private Image crystal,crystalRing;
        private static readonly string[] BossBars={
            "Bar_PVEBossRed","Bar_PVEBossO","Bar_PVEBossY","Bar_PVEBossB","Bar_PVEBossG"
        };

        private string SkillIcon(SuitSpec suit)
        {
            foreach(var record in layout.skills)
                if(record.id==suit.unlockSkill)return record.name;
            return suit.skillArt;
        }

        // The crystals move, so their signs belong to the interface. The capture point carries its own.
        private RawImage homeSign,enemySign;

        private void BuildObjectives()
        {
            homeSign=enemySign=null;
            RawImage Sign(string name,string art)
            {
                var mark=Rect(name,Vector2.zero,Vector2.one,Mid).gameObject.AddComponent<RawImage>();
                mark.texture=Resources.Load<Texture2D>("Combat760/Scene/"+art);
                mark.raycastTarget=mark.enabled=false;
                return mark;
            }
            if(game.ActiveMode==Mode.Crystal)
            {
                homeSign=Sign("Friendly crystal","T_Shuijing003_cx");
                enemySign=Sign("Rival crystal","T_Shuijing004_cx");
            }
        }

        private void RefreshObjectives()
        {
            void Track(RawImage sign,Vector3 position,float size,bool visible)
            {
                var p=game.View.WorldToViewportPoint(position);
                sign.enabled=visible && !game.Picking && p.z>1 && p.x>.025f && p.x<.975f && p.y>.04f && p.y<.95f;
                if(!sign.enabled)return;
                var rect=sign.rectTransform;
                rect.anchoredPosition=Vector2.Scale(new Vector2(p.x-.5f,p.y-.5f),root.rect.size);
                rect.sizeDelta=Vector2.one*size*Mathf.Clamp(24/p.z,.72f,1.16f);
            }
            if(homeSign)
            {
                void Follow(BaseObjective.Base side,RawImage sign)
                {
                    // The mark on a rival carrier comes up six seconds after the theft.
                    bool shown=game.Bases.Refresh<=0 && side.Carrier!=game.Pilot && side.Marked;
                    Track(sign,side.Crystal.position+Vector3.up*2.5f,107,shown);
                }
                Follow(game.Bases.Blue,homeSign);
                Follow(game.Bases.Amber,enemySign);
            }
        }

        private void BuildCrystal()
        {
            crystal=crystalRing=null;
            if(game.ActiveMode!=Mode.Crystal)return;
            var surround=Picture("Opers/PickUp/Backing",CrystalAnchor,new Vector2(118,118),"BG_SkillShade");
            surround.color=new Color(0,0,0,.43f);
            crystal=Picture("Opers/PickUp/Background",CrystalAnchor,new Vector2(96,117),layout.crystal);
            crystal.preserveAspect=true;
            crystalRing=Picture("Opers/PickUp/Ring",CrystalAnchor,new Vector2(118,118),"Slider_Jump");
            crystalRing.type=Image.Type.Filled;
            crystalRing.fillMethod=Image.FillMethod.Radial360;
            crystalRing.fillOrigin=(int)Image.Origin360.Top;
            RefreshCrystal(0);
        }

        private void RefreshCrystal(float progress)
        {
            if(game.ActiveMode!=Mode.Crystal)return;
            bool active=game.Pilot.Alive;
            bool carrying=active && game.Carrying(game.Pilot);
            crystal.color=active?Color.white:Kit.Seen(.86f,.88f,.92f,.77f);
            crystalRing.color=carrying?Kit.Seen(.48f,.98f,.67f):active?new Color(1,.94f,.78f):Kit.Seen(.8f,.8f,.8f,.72f);
            crystalRing.fillAmount=progress>0?Mathf.Clamp01(progress):1;
        }

        private void RefreshDragon(DragonRaid raid,string timer)
        {
            Icon("FireAuto/BG",raid.AutoFire?"BTN_AutoFireOn":"BTN_AutoFireOFF");
            // The last section of the easy mission has its own wording. Nothing is left to do after it.
            Value("Title",game.Dragon.Defeated?"":!raid.BossActive?"Defend the target area!":
                game.Profile.difficulty==0?"Defeat Yogda·Soto!":"Kill Yogda·Soto!");
            Value("Time",timer);
            RefreshBoss(raid.BarAge,!game.Dragon.Defeated);
        }

        // BloodBar of the client: five pipes with a fifth of the health each. The bar stands empty for a second, then every
        // pipe runs full within four tenths. A share that is lost stays red behind the bar and shrinks to the new level.
        private const float PipeTime=.4f;
        private Image bossGhost;
        private float bossTrace;
        private void RefreshBoss(float age,bool alive)
        {
            const string bar="Boss/HP/Slider/";
            bool shown=alive && age>=0;
            foreach(var part in new[]{"Boss/Name","Boss/Head",bar+"Background",bar+"Foreground1"})Show(part,shown);
            if(!bossGhost)
            {
                var top=elements[bar+"Foreground1"];
                bossGhost=Object.Instantiate((Image)top,top.transform.parent);
                bossGhost.name="Boss trace";
                bossGhost.sprite=sprites[BossBars[0]];
                bossGhost.color=new Color(1,1,1,.565f);
                bossGhost.transform.SetSiblingIndex(top.transform.GetSiblingIndex());
            }
            float level=0;
            int tier=0;
            bool filling=age-1<PipeTime*BossBars.Length;
            if(filling)
            {
                float run=Mathf.Max(0,age-1)/PipeTime;
                tier=Mathf.Min(BossBars.Length-1,(int)run);
                level=run-tier;
            }
            else
            {
                float left=Mathf.Clamp01(game.Dragon.Health/game.Dragon.MaxHealth)*BossBars.Length;
                tier=Mathf.Clamp(Mathf.CeilToInt(left)-1,0,BossBars.Length-1);
                level=Mathf.Clamp01(left-tier);
            }
            Icon(bar+"Foreground1",BossBars[tier]);
            if(tier>0)Icon(bar+"Foreground2",BossBars[tier-1]);
            Show(bar+"Foreground2",shown && tier>0);
            // A new pipe starts with a full trace.
            if(filling)bossTrace=level;
            else bossTrace=Mathf.MoveTowards(bossTrace<level?1:bossTrace,level,Time.deltaTime);
            bossGhost.enabled=shown && bossTrace>level;
            float width=elements[bar+"Background"].rectTransform.rect.width;
            elements[bar+"Foreground1"].rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width*level);
            bossGhost.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width*bossTrace);
        }
    }
}
