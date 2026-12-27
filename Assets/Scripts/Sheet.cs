using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    // Sprites, pictures and fonts shared by the menu windows and the match windows.
    internal static class Kit
    {
        private const string Hangar="Combat760/UI/Hangar/",Hud="Archive49/Hud/",Presentation="Combat760/UI/Presentation/",Raid="Combat760/UI/Raid/";
#pragma warning disable 0649
        [Serializable] private sealed class Region { public string name,atlas; public float x,y,w,h; public float[] border; }
        [Serializable] private sealed class Regions { public Region[] sprites; }
#pragma warning restore 0649
        private static readonly Dictionary<string,Sprite> sprites=new();
        private static readonly Dictionary<string,Texture2D> pictures=new();
        private static Font title,plain;
        internal static Font Title=>title?title:title=Resources.Load<Font>(Hud+"FatChar_EN");
        internal static Font Plain=>plain?plain:plain=Resources.Load<Font>(Hud+"MYH");

        internal static Dictionary<string,Sprite> Sprites
        {
            get
            {
                // Sprites die with the scene in the editor, the dictionary does not.
                if(sprites.Count>0 && sprites["BTN_close"])return sprites;
                sprites.Clear();
                foreach(string file in new[]{Hangar+"Hangar",Presentation+"Theme",Hangar+"Lobby",Raid+"Raid"})
                    foreach(var r in JsonUtility.FromJson<Regions>(Resources.Load<TextAsset>(file).text).sprites)
                    {
                        if(sprites.ContainsKey(r.name))continue;
                        var sheet=Resources.Load<Texture2D>(Hud+r.atlas);
                        if(!sheet)sheet=Resources.Load<Texture2D>(Hangar+r.atlas);
                        if(!sheet)sheet=Resources.Load<Texture2D>(Raid+r.atlas);
                        var e=r.border;
                        var sprite=Sprite.Create(sheet,new Rect(r.x,r.y,r.w,r.h),new Vector2(.5f,.5f),100,0,
                            SpriteMeshType.FullRect,new Vector4(e[0],e[1],e[2],e[3]));
                        sprite.name=r.name;
                        sprites.Add(r.name,sprite);
                    }
                return sprites;
            }
        }
        internal static Texture2D Picture(string key)
        {
            if(string.IsNullOrEmpty(key))return null;
            if(pictures.TryGetValue(key,out var found) && found)return found;
            foreach(string folder in new[]{Hangar,Hud,"Interface/","Combat760/UI/Paint/",Presentation,Raid,"Combat760/UI/Rank/","Combat760/UI/Mech/"})
            {
                found=Resources.Load<Texture2D>(folder+key);
                if(found)break;
            }
            return pictures[key]=found;
        }
        // The square picture of a mech (MechGeneration): snow behind the first generation, green behind the second.
        internal static string Face(string portrait,bool second)=>$"face_{portrait}_{(second?2:1)}";
        // A colour that was measured on a picture of the client. The numbers of its own tables need no such step.
        internal static Color Seen(float r,float g,float b,float a=1)=>new Color(r,g,b,a).linear;
        internal static Material Emission()
        {
            var light=new Material(Resources.Load<Shader>("BloomSprite"));
            light.SetFloat("_Encoded",1);
            return light;
        }

#pragma warning disable 0649
        [Serializable] internal sealed class Look { public string words; public float[] tone,head,edge,gap; public int style; }
        [Serializable] private sealed class Looks { public Look[] list; }
#pragma warning restore 0649
        private static Dictionary<string,List<Look>> looks;
        // The label of the client with the same words in the same colour.
        internal static Look Find(string words,Color tone)
        {
            if(looks==null)
            {
                looks=new();
                foreach(var row in JsonUtility.FromJson<Looks>(Resources.Load<TextAsset>("Combat760/UI/Labels").text).list)
                {
                    if(!looks.TryGetValue(row.words,out var same))looks[row.words]=same=new();
                    same.Add(row);
                }
            }
            if(!looks.TryGetValue(string.Join(" ",words.ToLowerInvariant().Split((char[])null,StringSplitOptions.RemoveEmptyEntries)),out var found))return null;
            return found.Find(l=>Mathf.Abs(l.tone[0]-tone.r)<.012f && Mathf.Abs(l.tone[1]-tone.g)<.012f && Mathf.Abs(l.tone[2]-tone.b)<.012f);
        }
        private static Color Tone(float[] c)=>new(c[0],c[1],c[2],c[3]);
        // UILabel paints the head of its letters in the second colour and the foot in the first. This has to happen before the
        // letters are moved apart, because it counts their corners.
        internal static void Shade(Text text,Look look)
        {
            if(look==null)return;
            bool shaded=look.style==1;
            if(shaded)text.color=Deep(text.color);
            if(look.head.Length>0)text.gameObject.AddComponent<Ramp>().Paint(shaded?Deep(Tone(look.head)):Tone(look.head),text.color);
        }
        // UILabel.OnFill: letters with a shade have their dark shares squared.
        internal static Color Deep(Color c)
        {
            static float Share(float v)=>v>.45f?v:v*v;
            return new Color(Share(c.r),Share(c.g),Share(c.b),c.a);
        }
        // An outline or a shade copies the letters and comes last.
        internal static void Rim(Text text,Look look)
        {
            if(look!=null && look.style!=0)Rim(text,look.style==2,Tone(look.edge),look.gap[0],look.gap[1]);
        }
        internal static void Rim(Text text,bool around,Color color,float x=1,float y=1)
        {
            var edge=around?text.gameObject.AddComponent<Outline>():text.gameObject.AddComponent<Shadow>();
            edge.effectColor=color;
            edge.effectDistance=Reach(text,x,y);
        }
        // UIFont measures the distance in dots of its own size.
        internal static Vector2 Reach(Text text,float x=1,float y=1)
        {
            float dots=text.font.name switch{"FatChar_EN"=>30,"FatChar"=>32,"PVEKILLNumber"=>70,_=>24};
            return new Vector2(x,-y)*(text.fontSize/dots);
        }
        // The highest quality grades share the last frame.
        internal static string Frame(int quality)=>"bg_mechWeapon"+Mathf.Clamp(quality,1,7);
        internal static string ClassIcon(int tier)=>tier==1?"Icon_Light":tier==2?"Icon_Middle":"Icon_Heavy";
    }

    // Every widget of the canvas uses the shader that takes its colour as it is.
    internal sealed class RawTint : Graphic
    {
        internal static void Adopt(Canvas canvas)
        {
            canvas.vertexColorAlwaysGammaSpace=true;
            s_DefaultUI=new Material(Resources.Load<Shader>("Interface"));
        }
    }

    // Letters that run from one colour at the head to another at the foot.
    internal sealed class Ramp : BaseMeshEffect
    {
        private Color32 head=Color.white,foot=Color.white;
        internal void Paint(Color32 top,Color32 bottom)
        {
            if(head.Equals(top) && foot.Equals(bottom))return;
            head=top;foot=bottom;
            if(graphic)graphic.SetVerticesDirty();
        }
        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive())return;
            UIVertex corner=default;
            for(int i=0;i<mesh.currentVertCount;i++)
            {
                mesh.PopulateUIVertex(ref corner,i);
                byte alpha=corner.color.a;
                corner.color=i%4<2?head:foot;
                corner.color.a=alpha;
                mesh.SetUIVertex(corner,i);
            }
        }
    }

    // The client spaces the letters of its labels. Unity's text has no such setting.
    internal sealed class Tracking : BaseMeshEffect
    {
        internal float gap;
        private readonly List<UIVertex> corners=new();
        public override void ModifyMesh(VertexHelper mesh)
        {
            var text=graphic as Text;
            if(!IsActive() || !text || gap==0)return;
            corners.Clear();
            mesh.GetUIVertexStream(corners);
            var lines=text.cachedTextGenerator.lines;
            int letters=corners.Count/6;
            float share=((int)text.alignment%3)*.5f;
            // Newer text generators leave out blanks. Then only the visible letters own a quad.
            bool complete=letters>=text.text.Length;
            int quad=0;
            for(int l=0;l<lines.Count;l++)
            {
                int first=lines[l].startCharIdx,end=Mathf.Min(text.text.Length,l+1<lines.Count?lines[l+1].startCharIdx:text.text.Length);
                int visible=end-first;
                if(visible>0 && text.text[end-1]=='\n')visible--;
                for(int i=first;i<end;i++)
                {
                    if(!complete && char.IsWhiteSpace(text.text[i]))continue;
                    int at=quad++;
                    if(at>=letters)break;
                    float shift=(i-first-(visible-1)*share)*gap;
                    for(int k=at*6;k<at*6+6;k++)
                    {
                        var corner=corners[k];
                        corner.position.x+=shift;
                        corners[k]=corner;
                    }
                }
            }
            mesh.Clear();
            mesh.AddUIVertexTriangleStream(corners);
        }
    }

    // The windows of the client use 1366 by 768 units with the origin in the middle of the screen. Every
    // rectangle is given by its centre. A sheet draws into one parent and keeps those coordinates.
    internal readonly struct Sheet
    {
        internal const float Wide=1366,High=768;
        internal readonly RectTransform Parent;
        private readonly float left,up;
        internal Sheet(RectTransform parent,float left=0,float up=0){Parent=parent;this.left=left;this.up=up;}
        internal Sheet At(float x,float y)=>new(Parent,left+x,up+y);

        internal RectTransform Box(string name,float x,float y,float w,float h)
        {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(Parent,false);
            rect.anchoredPosition=new Vector2(left+x,up+y);
            rect.sizeDelta=new Vector2(w,h);
            return rect;
        }
        internal static T Press<T>(T graphic,Action action) where T:Graphic
        {
            graphic.raycastTarget=action!=null;
            if(action==null)return graphic;
            var button=graphic.gameObject.AddComponent<Button>();
            button.targetGraphic=graphic;
            var colors=button.colors;
            colors.normalColor=colors.selectedColor=Color.white;
            colors.highlightedColor=new Color(.8f,.93f,1);
            colors.pressedColor=new Color(.62f,.76f,.95f);
            colors.fadeDuration=.08f;
            button.colors=colors;
            button.onClick.AddListener(()=>{Click(graphic.name);action();});
            return graphic;
        }
        // UIButtonSound. The battle interface of the client shows which clip, volume and pitch belong to which kind of
        // button. The windows of its base are not in the archive and follow the same habit here.
        internal static Action<string,float,float> Tap;
        internal static void Click(string button)
        {
            // The cards after a mission have a sound of their own.
            if(button=="Card")return;
            if(button.StartsWith("BTN_VS",StringComparison.Ordinal))Tap?.Invoke("ui_3",.2f,1);
            else if(button=="BTN_YellowStripe" || button=="BTN_BlueStripe")Tap?.Invoke("ui_3",.2f,3);
            else if(button=="BTN_close" || button=="BG_MechBack")Tap?.Invoke("ui_close",1,1);
            else if(button=="BTN_tab" || button.StartsWith("BTN_ShopTab",StringComparison.Ordinal))Tap?.Invoke("ui_2",1,1);
            else if(button=="btn_fight")Tap?.Invoke("ui_ready",1,1);
            else Tap?.Invoke("ui_1",.5f,1);
        }
        internal Image Put(string key,float x,float y,float w,float h,Action action=null,Color? tint=null)
        {
            var image=Box(key,x,y,w,h).gameObject.AddComponent<Image>();
            image.sprite=Kit.Sprites[key];
            if(image.sprite.border.sqrMagnitude>0)image.type=Image.Type.Sliced;
            image.color=tint??Color.white;
            return Press(image,action);
        }
        internal Image Fill(Color color,float x,float y,float w,float h,Action action=null)
        {
            var image=Box("Fill",x,y,w,h).gameObject.AddComponent<Image>();
            image.color=color;
            return Press(image,action);
        }
        internal RawImage Art(Texture picture,float x,float y,float w,float h,Action action=null)
        {
            var image=Box(picture?picture.name:"Picture",x,y,w,h).gameObject.AddComponent<RawImage>();
            image.texture=picture;
            image.enabled=picture;
            return Press(image,action);
        }
        internal RawImage Art(string key,float x,float y,float w,float h,Action action=null)=>Art(Kit.Picture(key),x,y,w,h,action);
        // The letters take the look of the label of the client with the same words, or with the words in like, or a given edge.
        internal Text Write(string value,float x,float y,float w,int size,Color? tint=null,TextAnchor side=TextAnchor.MiddleCenter,bool bold=false,string like=null,Color? edge=null)
        {
            // Twice the size at half the scale keeps small labels sharp on large screens.
            const float dense=2;
            float middle=side switch{TextAnchor.MiddleLeft=>x+w*.5f,TextAnchor.MiddleRight=>x-w*.5f,_=>x};
            // The display font sits high in its line.
            if(bold)y-=size*.13f;
            var rect=Box("Label",middle,y,w*dense,size*3*dense);
            rect.localScale=Vector3.one/dense;
            var text=rect.gameObject.AddComponent<Text>();
            text.raycastTarget=false;
            text.font=bold?Kit.Title:Kit.Plain;
            text.text=bold?value.ToUpperInvariant():value;
            text.color=tint??Color.white;
            text.alignment=side;
            text.lineSpacing=bold?1.42f:1;
            text.horizontalOverflow=HorizontalWrapMode.Overflow;
            text.verticalOverflow=VerticalWrapMode.Overflow;
            text.supportRichText=false;
            var look=edge==null?Kit.Find(like??value,text.color):null;
            Kit.Shade(text,look);
            Space(text,size*dense*1.04f,w*dense,bold);
            if(edge==null)Kit.Rim(text,look);else Kit.Rim(text,true,edge.Value);
            return text;
        }
        // Letter spacing of the client. Long names shrink instead of running into their neighbours.
        internal static void Space(Text text,float font,float width,bool bold)
        {
            var spacing=text.gameObject.AddComponent<Tracking>();
            spacing.gap=font*(bold?.043f:.077f);
            text.fontSize=Mathf.RoundToInt(font);
            float need=text.preferredWidth+spacing.gap*LongestLine(text.text);
            if(need<=width)return;
            float share=width/need;
            text.fontSize=Mathf.Max(8,Mathf.FloorToInt(font*share));
            spacing.gap*=share;
        }
        private static int LongestLine(string text)
        {
            int best=0,run=0;
            foreach(char c in text)
            {
                run=c=='\n'?0:run+1;
                best=Mathf.Max(best,run);
            }
            return best;
        }

        // A child window that cuts off its content. The coordinates stay those of this sheet.
        internal Sheet Clip(float x,float y,float w,float h)
        {
            var area=Box("Clip",x,y,w,h);
            area.gameObject.AddComponent<RectMask2D>();
            return new Sheet(area,-x,-y);
        }
        internal Sheet Scroll(float x,float y,float w,float h,float length,Vector2 start,Action<Vector2> moved=null)
        {
            var area=Box("Scroll",x,y,w,h);
            var back=area.gameObject.AddComponent<Image>();
            back.color=Color.clear;
            area.gameObject.AddComponent<RectMask2D>();
            length=Mathf.Max(h,length);
            var content=new GameObject("Content",typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(area,false);
            content.anchorMin=content.anchorMax=content.pivot=new Vector2(.5f,1);
            content.sizeDelta=new Vector2(w,length);
            content.anchoredPosition=start;
            var scroll=area.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=area;
            scroll.content=content;
            scroll.horizontal=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=60;
            if(moved!=null)scroll.onValueChanged.AddListener(_=>moved(content.anchoredPosition));
            return new Sheet(content,-x,-y-h*.5f+length*.5f);
        }
        // Draws inside a rectangle that was placed at (x, y), for example a card with its own mask.
        internal static Sheet Inside(Graphic plate)=>new(plate.rectTransform);
    }
}
