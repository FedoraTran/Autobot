using System;
using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    internal sealed partial class BattleHud
    {
        private RectTransform picker;
        private Image[] highlights;
        private Text countdown;
        private static readonly string[] types={"Icon_Light","Icon_Middle","Icon_Heavy"};

        private Widget Template(string path)
        {
            foreach(var widget in layout.widgets)if(widget.path==path)return widget;
            throw new InvalidOperationException("Missing panel "+path);
        }
        private Image Plate(Transform owner,string path)
        {
            var w=Template(path);
            var img=Picture(path,new Vector2(w.x,w.y),new Vector2(Mathf.Abs(w.width),w.height),w.sprite);
            img.rectTransform.SetParent(owner,false);
            if(w.sliced && img.sprite.border!=Vector4.zero)img.type=Image.Type.Sliced;
            img.color=new Color(w.color[0],w.color[1],w.color[2],w.color[3]);
            return img;
        }
        private Text Caption(Transform owner,string value,float x,float y,int size,bool numeric=false)
        {
            var label=Label("Label",new Vector2(x,y),size,numeric,Mid);
            label.rectTransform.SetParent(owner,false);
            label.text=value;
            label.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(2,-2);
            return label;
        }
        // A label of the client in its place, colour and size.
        private Text Printed(Transform owner,string path,string value,TextAnchor side=TextAnchor.MiddleCenter)
        {
            var w=Template(path);
            var pivot=new Vector2(side==TextAnchor.MiddleLeft?0:side==TextAnchor.MiddleRight?1:.5f,.5f);
            var label=Label("Label",new Vector2(w.x,w.y),Mathf.RoundToInt(w.height),false,pivot);
            label.rectTransform.SetParent(owner,false);
            label.text=value;
            var tone=new Color(w.color[0],w.color[1],w.color[2],w.color[3]);
            label.color=w.effect==1?Kit.Deep(tone):tone;
            if(w.effect!=0 && w.effectColor!=null)
            {
                var edge=w.effect==2?label.gameObject.AddComponent<Outline>():label.gameObject.AddComponent<Shadow>();
                edge.effectColor=new Color(w.effectColor[0],w.effectColor[1],w.effectColor[2],w.effectColor[3]);
                edge.effectDistance=Kit.Reach(label,w.offsetX,w.offsetY);
            }
            return label;
        }
        // The map stays in view behind the glass panels, seen by the scene camera.
        private void BuildPicker()
        {
            picker=Rect("MechSelect",Vector2.zero,root.sizeDelta,Mid);
            var shade=picker.gameObject.AddComponent<Image>();
            shade.color=Color.clear;
            shade.raycastTarget=true;
            foreach(string path in new[]{"MechSelect/Teammates/Background","MechSelect/BG/Background"})
            {
                var strip=Plate(picker,path).rectTransform;
                strip.sizeDelta=new Vector2(root.rect.width+2,strip.sizeDelta.y);
            }
            Plate(picker,"MechSelect/BG/Mech_BG");
            Plate(picker,"MechSelect/Toolbar/MechSuite/Background").sprite=sprites["BTN_MechToolbar1"];
            var lit=Printed(picker,"MechSelect/Toolbar/MechSuite/Label","Battle Mech");
            lit.color=new Color(.302f,.255f,.212f);
            foreach(var edge in lit.GetComponents<Shadow>())edge.enabled=false;
            Printed(picker,"MechSelect/Title/EN","SELECT MECH");
            Printed(picker,"MechSelect/TopRight/MapName","Map: "+game.StageName,TextAnchor.MiddleRight);
            var team=game.Units;
            for(int i=0;i<5;i++)
            {
                var ally=team[i];
                var w=Template("MechSelect/Teammates/Person"+(i+1)+"/Icon");
                Photo("Ally "+i,new Vector2(w.x,w.y),new Vector2(w.width,w.height),ally.Face).transform.SetParent(picker,false);
                var icon=Plate(picker,"MechSelect/Teammates/Person"+(i+1)+"/Type");
                icon.sprite=sprites[types[(int)ally.Profile.Tier]];
                Printed(picker,"MechSelect/Teammates/Person"+(i+1)+"/Name",ally.Nick,TextAnchor.MiddleLeft);
            }
            var close=Plate(picker,"MechSelect/Start/Background");
            close.raycastTarget=true;
            var closeButton=close.gameObject.AddComponent<Button>();
            closeButton.targetGraphic=close;
            closeButton.onClick.AddListener(()=>{game.Tap("ui_ready");game.SetPicker(false);});
            countdown=Printed(picker,"MechSelect/Start/Label","");
            countdown.rectTransform.anchoredPosition=new Vector2(451,-310);
            countdown.fontSize=56;

            int count=game.BattleSlots.Count;
            highlights=new Image[count];
            // The client shows five cards at a time. The sixth of the PC line-up stays in view as well.
            float scale=count>5?.84f:1;
            var shape=Template("MechListItem/MechImage");
            for(int i=0;i<count;i++)
            {
                int slot=i;
                int id=game.BattleSlots[i];
                var spec=game.Profile.Equipped(id);
                var card=Rect("MechListItem "+(i+1),new Vector2((i-(count-1)*.5f)*225*scale,51),new Vector2(shape.width,shape.height),Mid);
                card.SetParent(picker,false);
                card.localScale=Vector3.one*scale;
                var plate=card.gameObject.AddComponent<Image>();
                plate.sprite=sprites["BG_MechBlank1"];
                plate.type=Image.Type.Sliced;
                var button=card.gameObject.AddComponent<Button>();
                button.targetGraphic=plate;
                button.interactable=!game.Profile.Wrecked(id);
                button.onClick.AddListener(()=>{game.Tap("ui_1",.5f);game.ChooseSlot(slot);});
                Photo("MechImage",Vector2.zero,card.sizeDelta,"card_"+spec.portrait).transform.SetParent(card,false);
                var corner=Template("MechListItem/Generation/Icon");
                Photo("Generation",new Vector2(corner.x,corner.y),new Vector2(corner.width,corner.height),game.Profile.Advanced(id)?"generation_2":"generation_1")
                    .transform.SetParent(card,false);
                Caption(card,(i+1).ToString(),88,205,22,true);
                if(!button.interactable)Plate(card,"MechListItem/Broken");
                Plate(card,"MechListItem/Detail/bg");
                Plate(card,"MechListItem/Detail/Arrow");
                Plate(card,"MechListItem/Detail/Type").sprite=sprites[types[spec.tier-1]];
                var name=Printed(card,"MechListItem/Detail/Lv","Lv"+game.Profile.Level(id)+" "+game.Profile.ModelName(id),TextAnchor.MiddleLeft);
                name.horizontalOverflow=HorizontalWrapMode.Wrap;
                name.resizeTextForBestFit=true;
                name.resizeTextMinSize=18;
                name.resizeTextMaxSize=30;
                name.rectTransform.sizeDelta=new Vector2(336,40);
                highlights[i]=Plate(card,"MechListItem/Highlight");
            }
            picker.gameObject.SetActive(false);
        }

        internal void ClosePicker()
        {
            if(picker)picker.gameObject.SetActive(false);
        }

        private void RefreshPicker()
        {
            if(picker.gameObject.activeSelf!=game.Picking)picker.gameObject.SetActive(game.Picking);
            if(play.gameObject.activeSelf==game.Picking)play.gameObject.SetActive(!game.Picking);
            if(!game.Picking)return;
            countdown.text=FieldHud.Clock(game.PickLeft)+" Confirm";
            for(int i=0;i<highlights.Length;i++)highlights[i].enabled=game.BattleSlots[i]==game.Picked;
        }
    }
}
