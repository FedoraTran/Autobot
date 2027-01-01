using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace MechFront
{
    // NGUI uses a centered, fixed-height design space with the scoreboard anchored at the top.
    internal sealed partial class BattleHud
    {
#pragma warning disable 0649
        [Serializable] private class Region { public string atlas,name; public float u,v,w,h; public bool live; public float[] border; }
        [Serializable] private class TrackKey { public float time,x,y,inX,inY,outX,outY; }
        [Serializable] private class Widget
        {
            public string path,kind,sprite,text;
            public float x,y,width,height,angle;
            public int pivot,depth,effect,direction;
            public bool digits,fat,tally,filled,invert,sliced;
            public float offsetX,offsetY;
            public float[] color,effectColor;
            public TrackKey[] keys;
        }
        [Serializable] private class Artwork { public int id; public string name; }
        [Serializable] private class Layout
        {
            public Region[] sprites;
            public Widget[] widgets;
            public Artwork[] skills;
            public string crystal;
            public float height,top;
        }
#pragma warning restore 0649
        private const string Folder="Archive49/Hud/";
        private const string Live="Combat760/UI/";
        private readonly Layout layout=JsonUtility.FromJson<Layout>(Resources.Load<TextAsset>(Live+"Panels").text);
        private readonly Font digits=Resources.Load<Font>(Folder+"FatChar_EN"),regular=Resources.Load<Font>(Folder+"MYH"),
            heading=Resources.Load<Font>(Live+"FatChar"),tally=Resources.Load<Font>(Live+"PVEKILLNumber");
        private readonly FieldGame game;
        private readonly RectTransform parent,canvas;
        private readonly Dictionary<string,Graphic> elements=new();
        private readonly Dictionary<string,Sprite> sprites=new();
        private readonly Dictionary<string,float> spans=new();
        private readonly List<(string path,Graphic item)> visibility=new();
        private Image[] dots;
        private readonly Image[] allies=new Image[5];
        private readonly Text[] notices=new Text[2];
        private RectTransform root;
        private string board,sight;
        private static readonly Vector2 Mid=new(.5f,.5f);
        private static readonly string[] classes={"Icon_LightAnni","Icon_MiddleAnni","Icon_HeavyAnni"};
        private Vector2 radar;
        private float side;

        public BattleHud(FieldGame game,RectTransform parent,RectTransform canvas)
        {
            this.game=game;
            this.parent=parent;
            this.canvas=canvas;
            var sheets=new Dictionary<string,Texture2D>();
            foreach(var region in layout.sprites)
            {
                if(!sheets.TryGetValue(region.atlas,out var sheet))
                    sheets[region.atlas]=sheet=Resources.Load<Texture2D>((region.live?Live:Folder)+region.atlas);
                if(!sheet)throw new InvalidOperationException("Missing HUD sheet "+region.atlas);
                var uv=new Rect(region.u*sheet.width,region.v*sheet.height,region.w*sheet.width,region.h*sheet.height);
                var b=region.border;
                var border=b==null || b.Length<4?Vector4.zero:new Vector4(b[0],b[1],b[2],b[3]);
                var sprite=Sprite.Create(sheet,uv,Mid,100,0,SpriteMeshType.FullRect,border);
                sprite.name=region.name;
                sprites[region.name]=sprite;
            }
            // Some advanced abilities have a verified item image but no separate battle icon.
            foreach(var skill in UpgradeGear.All.skills)
            {
                string key=SkillIcon(skill);
                if(sprites.ContainsKey(key))continue;
                var texture=Resources.Load<Texture2D>(Folder+skill.skillArt);
                if(!texture)throw new InvalidOperationException("Missing skill image "+key);
                var icon=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),Mid,100,0,SpriteMeshType.FullRect);
                icon.name=key;
                sprites.Add(key,icon);
            }
        }

        private RectTransform Rect(string name,Vector2 at,Vector2 size,Vector2 pivot)
        {
            var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            t.SetParent(host?host:root,false);
            t.anchorMin=t.anchorMax=Mid;
            t.pivot=pivot;
            t.anchoredPosition=at;
            t.sizeDelta=size;
            return t;
        }
        private Image Picture(string name,Vector2 at,Vector2 size,string source)
        {
            var image=Rect(name,at,size,Mid).gameObject.AddComponent<Image>();
            image.sprite=sprites[source];
            image.raycastTarget=false;
            elements[name]=image;
            return image;
        }
        private RawImage Photo(string name,Vector2 at,Vector2 size,string picture)
        {
            var photo=Rect(name,at,size,Mid).gameObject.AddComponent<RawImage>();
            photo.texture=Kit.Picture(picture);
            photo.raycastTarget=false;
            return photo;
        }
        private Text Label(string name,Vector2 at,int height,bool number,Vector2 pivot)
        {
            var t=Rect(name,at,new Vector2(720,height*1.55f),pivot);
            var label=t.gameObject.AddComponent<Text>();
            label.font=number?digits:regular;
            label.fontSize=height*2;
            t.sizeDelta*=2;
            t.localScale=Vector3.one*.5f;
            label.horizontalOverflow=HorizontalWrapMode.Overflow;
            label.verticalOverflow=VerticalWrapMode.Overflow;
            label.alignment=pivot.x==0?TextAnchor.MiddleLeft:pivot.x==1?TextAnchor.MiddleRight:TextAnchor.MiddleCenter;
            label.raycastTarget=false;
            return label;
        }
        private void Size()
        {
            float scale=Mathf.Min(canvas.rect.height/layout.height,canvas.rect.width/1366f);
            root.sizeDelta=canvas.rect.size/Mathf.Max(.001f,scale);
            root.localScale=Vector3.one*scale;
            side=root.rect.width*.5f-683;
        }
        public void Bind()
        {
            ClosePicker();
            if(root){root.gameObject.SetActive(false);Object.Destroy(root.gameObject);}
            elements.Clear();
            spans.Clear();
            lights.Clear();
            visibility.Clear();
            feed.Clear();
            calls.Clear();
            root=new GameObject("GameUI",typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(parent,false);
            Size();
            bool raid=game.Raid!=null;
            host=null;
            host=play=Sheet("Play");
            cockpit=Sheet("Cockpit");
            loss=Sheet("Loss");
            revival=Sheet("Revival");
            revival.gameObject.SetActive(false);
            BuildObjectives();
            if(!raid)for(int i=0;i<allies.Length;i++)
            {
                allies[i]=Picture("Friend "+i,Vector2.zero,new Vector2(32,32),"FriendMark");
                allies[i].enabled=false;
            }
            board=game.ActiveMode switch
            {
                // Recordings of the team battle show the board of the hunt with the kill target below the clock.
                Mode.Dragon=>"PVEDragonBoard",Mode.Control=>"CapturedScoreBoard",
                Mode.Crystal=>"MechFlagScoreBoard",_=>"AnnihalationScoreBoard"
            };
            sight=game.Pilot.Profile.Spec.crosshair;
            // The client's battle scene also holds a summary panel for rounds. No recorded match shows it.
            foreach(var w in layout.widgets) if(!w.path.StartsWith("DeathWindow/")) Build(w);
            // Judger.FillScoreColorInMech, and the coloured plate of the own side.
            foreach(string part in new[]{"","ProgressBoard/"})
            {
                Score(part+"Alliance/CurScore",new Color(.619608f,.858824f,.996078f),new Color(.007843f,.219608f,.419608f));
                Score(part+"Rebels/CurScore",new Color(.784314f,.784314f,.784314f),Color.black);
            }
            // Both recorded versions (youtube XgaoshNaoHE at 1:00, Zp4gmePZYag at 1:12) show the score of the crystals eleven
            // units closer to the clock than the prefab has it, clear of the first mech.
            if(game.ActiveMode==Mode.Crystal)
            {
                Slide("Alliance/CurScore",-157.5f);
                Slide("Rebels/CurScore",156.4f);
            }
            Icon("ProgressBoard/Alliance/bg","BG_AllianceCaptured");
            Icon("ProgressBoard/Rebels/bg","BG_RebelBlank");
            host=cockpit;
            Show("Sword/Dot",false);
            var gauge=elements["Opers/Skill/Energy/Foreground"].rectTransform;
            gauge.SetAsLastSibling();
            Light("P_JijiaSkill",SkillAnchor);
            elements["Opers/Skill/Val"].rectTransform.SetAsLastSibling();
            BuildStatus();
            BuildSight();
            host=play;
            BuildTargets();
            if(!raid)elements["Prewar/Reselect/Label"].rectTransform.SetAsLastSibling();
            Picture("Settings",new Vector2(-639-side,root.rect.height*.5f-36),new Vector2(80,64),"SettingNew");
            host=cockpit;
            BuildCrystal();
            host=play;
            BuildLights();
            host=cockpit;
            dots=new Image[raid?0:10];
            for(int i=0;i<dots.Length;i++)
            {
                dots[i]=Picture("Blip "+i,radar,new Vector2(12,12),raid?"Icon_Radarpot_Enemy":"Icon_Radarpot_Alliance");
                dots[i].enabled=false;
            }
            host=play;
            if(raid)
            {
                elements["Background"].rectTransform.SetAsFirstSibling();
                Value("Boss/Name",DragonBoss.Name);
                BuildMission();
                host=null;
                return;
            }
            for(int i=0;i<2;i++)
            {
                var label=notices[i]=Label("Notice",new Vector2(0,i==0?root.rect.height*.5f-162:-178),i==0?20:18,false,Mid);
                label.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(2,-2);
            }
            BuildLoss();
            host=null;
            BuildPicker();
        }

        private void Build(Widget w)
        {
            int split=w.path.IndexOf('/');
            if(split<0)return;
            string group=w.path.Substring(0,split),key=w.path.Substring(split+1);
            Vector2 pos=new(w.x,w.y);
            string source=w.sprite,photo=null;
            // The scoreboard, the plates of other mechs and the countdown stay on after a loss.
            host=group==board || group is "MechPlayer" or "PVEDragon" or "PVEDragonBoard" or "KillCounter" || key.StartsWith("Prewar/")?play:
                group=="DeathWindow"?loss:group=="ReviveWindow"?revival:cockpit;
            if(group is "ReviveWindow" or "KillCounter" && game.Raid==null)return;
            if(group=="DeathWindow")
            {
                // Switched off in the client: the badges of an online career, the clan, the rank and the portrait.
                if(key.Contains("MedalGroup") || key.EndsWith("/ClanName") || key.EndsWith("/Rank") || key.EndsWith("/Logo") ||
                    key.EndsWith("/ItemTexture") || key.EndsWith("/WeaponSketch"))return;
                pos.y-=root.rect.height*.5f-384;
                key="Loss/"+key;
            }
            else if(group=="ReviveWindow")key="Revive/"+key;
            else if(group=="KillCounter")
            {
                if(w.kind!="UILabel")return;
                pos.x+=root.rect.width*.5f;
                key="Tally/"+key;
            }
            else if(group=="PVEDragon" && game.Raid!=null)
            {
                if(key=="HP/HPVal" || key.EndsWith("Foreground3"))return;
                if(key=="Head")source="icon_dragon";
                pos+=new Vector2(67,root.rect.height*.5f);
                key="Boss/"+key;
            }
            else if(group=="PVEDragonBoard" && game.Raid!=null)
            {
                if(key!="Background" && key!="Time" && key!="Title")return;
                if(key=="Background")source="bg_pvetitle";
                pos.y+=root.rect.height*.5f-layout.top;
            }
            else if(group==board)
            {
                pos.y+=root.rect.height*.5f-layout.top;
                if(key=="ProgressBoard/BG")source="bg_capturedprogress";
                if(key=="ProgressBoard/OverTime/Icon")source="icon_overtime";
                if(key=="ProgressBoard/OverTime/Label")return;
                // MechaOccupyScoreBoard switches the dots of the won rounds off and writes a number instead.
                if(key.Contains("CurrentScore/"))return;
                // The plate of the own side is coloured, the other one grey.
                if(key=="Alliance/BG")source="bg_allianceanni";
                if(key=="Rebels/BG")source="bg_rebelnormal";
                if(key.Contains("/OccupyProgress/") && game.ActiveMode!=Mode.Elimination)return;
            }
            else if(group=="CombatCrosshair")key="Sword/"+key;
            else if(group==sight)key="Aim/"+key;
            else if(group=="Mecha")key="Hit/"+key;
            else if(group=="MechPlayer")
            {
                // The numeric label lies under the bars and is never visible in footage.
                if(game.Raid!=null || key.EndsWith("/HP/HP"))return;
                key="Target/"+key;
            }
            else if(group=="MechaSettings")
            {
                if(key.StartsWith("Bottom/RoleInfo/"))
                {
                    key=key.Substring("Bottom/RoleInfo/".Length);
                    // HudStatus.cs lays out the four broken-part warnings on these anchors.
                    if(key.Contains("BrokenIcons"))return;
                    if(key.StartsWith("Role/"))pos.x-=side;
                    if(key=="Role/Camp")source="Icon_Alliance_Big";
                    pos.y-=root.rect.height*.5f-384;
                }
                else if(key.StartsWith("Radar/"))
                {
                    pos+=RadarAnchor-new Vector2(-537,195);
                    if(key=="Radar/BG"){source="icon_radar";radar=pos;}
                    if(!key.Contains("/Me/") && key!="Radar/BG" && game.ActiveMode!=Mode.Crystal)return;
                    // Recordings of the mission show no radar.
                    if(game.Raid!=null)return;
                }
                else if(key.StartsWith("Prewar/"))
                {
                    // The dark band behind the countdown is switched off in the scene.
                    if(game.Raid!=null || key.Contains("/Blank/") || key=="Prewar/BG")return;
                    if(key.Contains("/Person") && (key.EndsWith("/Icon") || key.EndsWith("/Myself")))
                    {
                        int slot=key[key.LastIndexOf('/')-1]-'1';
                        if(key.EndsWith("/Icon"))photo=game.Units[slot].Face;
                        else if(!game.Units[slot].Pilot)return;
                    }
                }
                else if(key.StartsWith("Opers/"))
                {
                    if(key.StartsWith("Opers/Melee/") && !game.Pilot.HasBlade)return;
                    if(key.StartsWith("Opers/Jet/"))pos+=JetAnchor-new Vector2(377,-306);
                    else if(key.StartsWith("Opers/Skill/"))pos+=SkillAnchor-new Vector2(574,-280);
                    else if(key.StartsWith("Opers/Melee/"))pos+=MeleeAnchor-new Vector2(605,-83);
                    switch(key)
                    {
                        case "Opers/Jet/Background":source="btn_jumpbg";break;
                        case "Opers/Skill/Icon":source=SkillIcon(game.Pilot.Profile.Spec);break;
                        case "Opers/Melee/BG":source="normalattack";break;
                        case "Opers/Skill/Val":case "Opers/Skill/Energy/Foreground":case "Opers/Skill/Damaged":
                        case "Opers/Skill/Shade":case "Opers/Jet/CDShade":
                        case "Opers/Jet/Foreground":case "Opers/Melee/CDShade":break;
                        default:return;
                    }
                }
                else if(key.StartsWith("Bottom/SkillInfo/Barbette/"))
                {
                    key=key.Substring("Bottom/SkillInfo/".Length);
                    pos.y-=root.rect.height*.5f-384;
                }
                else if(key=="FireAuto/BG" && game.Raid!=null)pos=new Vector2(-root.rect.width*.5f+103,-74);
                else if(key.StartsWith("CrystalCollecting/") && game.ActiveMode==Mode.Crystal){}
                else if(key.StartsWith("CrystalHolderInfo/") && game.ActiveMode==Mode.Crystal)
                {
                    // Both carrier names are inactive in the source panel. They overlap the opposing bar.
                    if(key.EndsWith("/Name"))return;
                    pos.y+=root.rect.height*.5f-384;
                }
                else return;
            }
            else return;
            Vector2 pivot=new(w.pivot%3*.5f,1-(w.pivot/3)*.5f);
            Graphic g;
            if(w.kind=="UILabel")
            {
                var label=Label(key,pos,Mathf.RoundToInt(w.height),w.digits,pivot);
                if(w.fat || w.tally)label.font=w.fat?heading:tally;
                label.text=w.text;
                if(w.effect!=0)
                {
                    Shadow effect=w.effect==2?label.gameObject.AddComponent<Outline>():label.gameObject.AddComponent<Shadow>();
                    var c=w.effectColor;
                    effect.effectColor=new Color(c[0],c[1],c[2],c[3]);
                    effect.effectDistance=Kit.Reach(label,w.offsetX,w.offsetY);
                }
                g=label;
            }
            else if(photo!=null)g=Photo(key,pos,new Vector2(w.width,w.height),photo);
            else
            {
                if(string.IsNullOrEmpty(source))return;
                var image=Picture(key,pos,new Vector2(Mathf.Abs(w.width),Mathf.Abs(w.height)),source);
                image.rectTransform.pivot=pivot;
                if(w.width<0)image.rectTransform.localScale=new Vector3(-1,1,1);
                if(key=="Opers/Skill/Icon" && !source.StartsWith("skill_"))
                {
                    var backing=Picture("Opers/Skill/Backing",pos,new Vector2(166,166),"BG_SkillShade");
                    backing.color=Kit.Seen(.14f,.18f,.23f,.72f);
                    image.rectTransform.SetAsLastSibling();
                    image.preserveAspect=true;
                    image.rectTransform.sizeDelta*=.82f;
                }
                if(w.sliced && image.sprite.border!=Vector4.zero)image.type=Image.Type.Sliced;
                // UISlider stretches a bar and only turns a dial.
                if(!w.filled && key.EndsWith("/Foreground"))spans[key]=Mathf.Abs(w.width);
                else if(w.filled || key.EndsWith("CDShade"))
                {
                    image.type=Image.Type.Filled;
                    image.fillMethod=(Image.FillMethod)w.direction;
                    image.fillOrigin=w.direction<=1 && w.invert?1:0;
                    image.fillClockwise=!w.invert;
                }
                if(key=="Opers/Skill/Energy/Foreground")
                {
                    // Slider_Skill has a 90-degree cutout. The widget's -90 turn puts local right at six o'clock.
                    image.fillOrigin=(int)Image.Origin360.Right;
                    image.fillClockwise=true;
                }
                if(key=="Opers/Jet/CDShade")
                {
                    image.fillMethod=Image.FillMethod.Vertical;
                    image.fillOrigin=(int)Image.OriginVertical.Bottom;
                }
                if(key=="ProgressBoard/BG" || key=="Opers/Jet/Background")image.rectTransform.SetAsFirstSibling();
                g=image;
            }
            g.rectTransform.localRotation=Quaternion.Euler(0,0,w.angle);
            if(key=="Hit/Strike/Strike" || key=="Hit/General/General")
            {
                host=play;
                if(!bearing || bearing.parent!=play)bearing=Rect("Incoming bearing",Vector2.zero,Vector2.zero,Mid);
                g.rectTransform.SetParent(bearing,false);
                // The panel was saved with the holder of this mark turned aside. At rest the mark points ahead.
                g.rectTransform.anchoredPosition=Quaternion.Euler(0,0,-w.angle)*pos;
                g.rectTransform.localRotation=Quaternion.identity;
            }
            var tone=new Color(w.color[0],w.color[1],w.color[2],w.color[3]);
            g.color=w.kind=="UILabel" && w.effect==1?Kit.Deep(tone):tone;
            elements[key]=g;
            if(key.StartsWith("Prewar/") || key.StartsWith("Hit/") || key.Contains("OverTime/") ||
                key.Contains("Person/Dot") || key.StartsWith("CrystalCollecting/") ||
                key.StartsWith("CrystalHolderInfo/"))
                visibility.Add((key,g));
        }
        private void Value(string id,string text)
        {
            if(elements.TryGetValue(id,out var g) && g is Text label && label.text!=text)label.text=text;
        }
        private void Score(string id,Color tone,Color edge)
        {
            if(!elements.TryGetValue(id,out var g))return;
            g.color=tone;
            if(g.TryGetComponent<Shadow>(out var rim))rim.effectColor=edge;
        }
        private void Fill(string id,float level)
        {
            if(!elements.TryGetValue(id,out var g) || g is not Image image)return;
            level=Mathf.Clamp01(level);
            if(spans.TryGetValue(id,out float full))image.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,full*level);
            else image.fillAmount=level;
        }
        private void Icon(string id,string name)
        {
            if(elements.TryGetValue(id,out var g) && g is Image image && image.sprite!=sprites[name])image.sprite=sprites[name];
        }
        private void Show(string id,bool active)
        {
            if(elements.TryGetValue(id,out var g))g.enabled=active;
        }
        private void Carrier(string prefix,Mech holder)
        {
            if(!holder)return;
            Icon(prefix+"/Type",classes[(int)holder.Profile.Tier]);
            Fill(prefix+"/HP/Foreground",holder.Hp/holder.MaxHp);
        }
        // The radar reaches 120 metres. Bases and crystals further away stay on its rim.
        private const float RadarReach=120,RadarScale=1/1.2f;
        private Vector2 Relative(Vector3 position)
        {
            Vector3 local=game.Pilot.transform.InverseTransformDirection(position-game.Pilot.transform.position)/game.Pilot.Unit;
            return radar+Vector2.ClampMagnitude(new Vector2(local.x,local.z),RadarReach)*RadarScale;
        }
        // Enemies show up only ahead of the pilot. Every two seconds the radar checks which of them stand behind a wall.
        private readonly HashSet<Mech> screened=new();
        private float nextSweep;
        private bool Detected(Mech mech,bool sweep)
        {
            Vector3 delta=mech.transform.position-game.Pilot.transform.position;
            delta.y=0;
            float far=delta.magnitude;
            if(far>=RadarReach*mech.Unit)return false;
            if(mech.Team==Team.Blue)return true;
            if(screened.Contains(mech))return false;
            var eye=game.View.transform;
            if(Vector3.Dot(eye.forward,delta/Mathf.Max(.0001f,far))<.7f)return false;
            if(!sweep || !Physics.Linecast(eye.position,mech.Eye,1<<10,QueryTriggerInteraction.Ignore))return true;
            screened.Add(mech);
            return false;
        }
        private void Slide(string id,float x)
        {
            if(!elements.TryGetValue(id,out var g))return;
            var at=g.rectTransform.anchoredPosition;
            g.rectTransform.anchoredPosition=new Vector2(x,at.y);
        }
        private void Move(string id,Vector2 at)
        {
            if(elements.TryGetValue(id,out var g))g.rectTransform.anchoredPosition=at;
        }
        private void SetTeams()
        {
            int blue=0,red=0;
            bool sweep=Time.time>nextSweep;
            if(sweep){nextSweep=Time.time+2;screened.Clear();}
            foreach(var mech in game.Units)
            {
                bool ally=mech.Team==Team.Blue;
                int i=ally?blue++:red++;
                var mark=dots[i+(ally?0:5)];
                bool lit=mark.enabled;
                mark.enabled=mech!=game.Pilot && mech.Alive && Detected(mech,sweep);
                if(ally)
                {
                    var badge=allies[i];
                    var p=game.View.WorldToViewportPoint(mech.transform.position+Vector3.up*3.94f);
                    badge.enabled=mech!=game.Pilot && mech.Alive && p.z>0 && p.x>0 && p.x<1 && p.y>0 && p.y<1;
                    if(badge.enabled)
                    {
                        badge.rectTransform.anchoredPosition=Vector2.Scale(new Vector2(p.x-.5f,p.y-.5f),root.rect.size);
                        float size=.45f*root.rect.height/(2*p.z*Mathf.Tan(game.View.fieldOfView*Mathf.Deg2Rad*.5f));
                        badge.rectTransform.sizeDelta=Vector2.one*Mathf.Clamp(size,18,52);
                    }
                }
                if(mark.enabled)
                {
                    Vector2 at=Relative(mech.transform.position);
                    mark.rectTransform.anchoredPosition=lit?Vector2.Lerp(mark.rectTransform.anchoredPosition,at,Time.deltaTime*10):at;
                    mark.sprite=sprites[ally?"Icon_Radarpot_Alliance":"Icon_Radarpot_Enemy"];
                }
                string slot=(ally?"Alliance":"Rebels")+"/TeamIcon/Icon"+(i+1);
                if(!elements.TryGetValue(slot,out var sign))continue;
                // MechaFieldScoreBoard.FreshIcons: the other side stays hidden until the round has begun.
                bool known=ally || game.ReadyTime<=0;
                Icon(slot,known?classes[(int)mech.Profile.Tier]:"Icon_NoneAnni");
                float shade=mech.Alive || !known?1:.5f;
                sign.color=new Color(shade,shade,shade);
            }
        }
        public void Refresh(float hit,bool critical,float incoming)
        {
            if(!root)return;
            if((canvas.rect.size-root.rect.size*root.localScale.x).sqrMagnitude>1)Bind();
            var pilot=game.Pilot;
            var spec=pilot.Profile.Spec;
            var raid=game.Raid;
            if(bearing)bearing.localRotation=Quaternion.Euler(0,0,game.IncomingAngle);
            Value("HP/Val",Mathf.CeilToInt(pilot.Hp).ToString());
            Value("Armor/Val",Mathf.CeilToInt(pilot.Armor).ToString());
            RefreshStatus(pilot);
            Fill("Armor/Slider/Foreground",pilot.Armor/pilot.MaxArmor);
            float charge=raid!=null?raid.Charge:pilot.Energy*spec.maxEn;
            Fill("Opers/Skill/Energy/Foreground",.75f*Mathf.Clamp01(charge/Mathf.Max(1,spec.maxEn)));
            // The button lights up as soon as the energy covers one use.
            bool ready=charge>=spec.activeEn;
            Lit("P_JijiaSkill",pilot.Alive && ready && !pilot.Broken(Module.Skill));
            Tone("Opers/Skill/Icon",ready?Color.white:new Color(.5f,.5f,.5f));
            Fill("Opers/Melee/CDShade",pilot.BladeDelay/Mathf.Max(.1f,pilot.BladeInterval));
            bool ring=pilot.SecondGeneration;
            Show("Opers/Jet/Foreground",ring);
            Fill("Opers/Jet/Foreground",ring?pilot.JetCharge:0);
            // An empty jet goes dark on both generations and is uncovered from the top as it refills.
            bool dark=ring?pilot.Jets==0:pilot.JetCooldown>0;
            Show("Opers/Jet/CDShade",dark);
            Fill("Opers/Jet/CDShade",dark?pilot.JetCooldown:0);
            if(elements.TryGetValue("Sword/Dot",out var dot) && dot.enabled!=pilot.BladeEquipped)
            {
                dot.enabled=pilot.BladeEquipped;
                foreach(var pair in elements)
                    if(pair.Key.StartsWith("Aim/",StringComparison.Ordinal))pair.Value.enabled=!dot.enabled;
            }
            RefreshSight(pilot,Time.deltaTime);
            Show("Opers/Skill/Damaged",pilot.Broken(Module.Skill));
            Value("Opers/Skill/Val",Mathf.FloorToInt(charge).ToString());
            Show("Opers/Skill/Shade",raid!=null && raid.Classic && !ready);
            var ctrl=game.Control;
            string timer=FieldHud.Clock(game.Clock);
            // DataPool.WinRoundCount stands below the clock, not the round that is played.
            int needed=game.Rule.round/2+1;
            var blue=game.Bases?.Blue;
            var red=game.Bases?.Amber;
            if(raid!=null)RefreshDragon(raid,timer);else SetTeams();
            int allies=0,enemies=0;
            string line=game.Notice;
            float collect=0;
            bool offered=false;
            if(game.ActiveMode==Mode.Control)
            {
                Value("TimeCounter/Counter",timer);
                Value("TimeCounter/GameRound",needed.ToString());
                Value("ProgressBoard/Alliance/Val",$"{(int)ctrl.BlueScore}%");
                Value("ProgressBoard/Rebels/Val",$"{(int)ctrl.AmberScore}%");
                Value("ProgressBoard/Alliance/CurScore",game.Elimination.BlueRounds.ToString());
                Value("ProgressBoard/Rebels/CurScore",game.Elimination.AmberRounds.ToString());
                Fill("ProgressBoard/OverTime/Foreground",ctrl.FuseShare);
                Show("ProgressBoard/CapturedProgress/AllianceDot",ctrl.Owner==Team.Blue && !ctrl.Overtime);
                Show("ProgressBoard/CapturedProgress/RebelDot",ctrl.Owner==Team.Amber && !ctrl.Overtime);
                Move("ProgressBoard/CapturedProgress/Vernier",new Vector2(-ctrl.Capture*140,root.rect.height*.5f-layout.top-59));
                if(ctrl.Locked is >.5f and <=5 && string.IsNullOrEmpty(line))line="Target Point will be activated in "+Mathf.CeilToInt(ctrl.Locked-.5f)+" seconds.";
                else if(string.IsNullOrEmpty(line) && pilot.Alive && game.InZone(pilot) && ctrl.Owner!=pilot.Team && ctrl.Taking(pilot.Team))line="Occupying Target";
                foreach(var m in game.Units)
                    if(m.Alive && game.InZone(m)){if(m.Team==Team.Blue)allies++;else enemies++;}
            }
            else if(game.ActiveMode==Mode.TeamBattle)
            {
                Value("Center/GameTime",timer);
                Value("Center/GameRound",game.Rule.winKillCount.ToString());
                Value("Center/Mode","Mech Team");
                Value("Alliance/CurScore",game.BlueKills.ToString());
                Value("Rebels/CurScore",game.AmberKills.ToString());
            }
            else if(raid==null)
            {
                bool hunt=game.ActiveMode==Mode.Elimination;
                Value("Center/GameTime",timer);
                Value("Center/GameRound",needed.ToString());
                Value("Alliance/CurScore",hunt?game.Elimination.BlueRounds.ToString():$"<color=#63C7FE>{blue.Score}</color><color=#A0A0A0>/{game.Rule.CTF_Goal}</color>");
                Value("Rebels/CurScore",hunt?game.Elimination.AmberRounds.ToString():$"<color=#A0A0A0>{red.Score}/{game.Rule.CTF_Goal}</color>");
                if(hunt)
                {
                    Fill("Alliance/OccupyProgress/Foreground",blue.Taken);
                    Fill("Rebels/OccupyProgress/Foreground",red.Taken);
                    Value("Alliance/OccupyProgress/Status",blue.Draining?"<color=#FF6450>Ally base is being occupied!</color>":"");
                    Value("Rebels/OccupyProgress/Status",red.Draining?"<color=#F2E098>Enemy base is being occupied!</color>":"");
                    // Below each base stand those who attack it.
                    allies=blue.Visitors;
                    enemies=red.Visitors;
                }
                else
                {
                    Carrier("CrystalHolderInfo/Alliance",red.Carrier);
                    Carrier("CrystalHolderInfo/Rebels",blue.Carrier);
                    Move("Radar/SelfHome",Relative(blue.Home));Move("Radar/EnemyHome",Relative(red.Home));
                    Move("Radar/SelfCube",Relative(blue.Crystal.position));Move("Radar/EnemyCube",Relative(red.Crystal.position));
                    float y=root.rect.height*.5f-layout.top-58;
                    Move("CrystalDistance/BlueIcon",new Vector2(Mathf.Lerp(-137,137,game.Bases.Way(blue)),y));
                    Move("CrystalDistance/RedIcon",new Vector2(Mathf.Lerp(137,-137,game.Bases.Way(red)),y));
                    offered=game.Bases.Offered(pilot);
                    if(red.Picker==pilot)collect=red.Progress/game.Rule.CTF_PickTime;
                    Fill("CrystalCollecting/ProgressBar/Foreground",collect);
                    Value("CrystalCollecting/ProgressBar/Val",$"Collecting: {collect*100:0}%");
                    bool present=game.Bases.Refresh<=0;
                    foreach(string icon in new[]{"CrystalDistance/BlueIcon","CrystalDistance/RedIcon","Radar/EnemyCube"})Show(icon,present);
                    Show("Radar/SelfCube",present && blue.Marked);
                    if(string.IsNullOrEmpty(line))line=game.Bases.Instructions(pilot);
                }
            }
            RefreshObjectives();
            RefreshLoss();
            RefreshLights(offered,collect);
            RefreshTargets(pilot);
            if(raid!=null){RefreshMission(raid);RefreshFeed();}
            float mark=game.LastHit?1:incoming;
            foreach(var pair in visibility)
            {
                var k=pair.path;
                bool ally=k.Contains("/Alliance/") || k.StartsWith("Alliance/");
                if(k.StartsWith("Hit/Strike/") || k.StartsWith("Hit/General/"))pair.item.color=new Color(1,1,1,mark);
                pair.item.enabled=k.StartsWith("Prewar/")?game.ReadyTime>0 && !game.Picking:
                    k.StartsWith("Hit/HitCrit/")?hit>0 && critical:
                    k.StartsWith("Hit/HitHint/")?hit>0 && !critical:
                    k.StartsWith("Hit/Strike/")?game.HardBlow && (incoming>0 || game.LastHit):
                    k.StartsWith("Hit/General/")?!game.HardBlow && (incoming>0 || game.LastHit):
                    k.Contains("OverTime/")?ctrl.Overtime:
                    k.StartsWith("CrystalHolderInfo/")?(ally?red.Carrier:blue.Carrier)!=null:
                    // The point counts heads only while both sides stand on it.
                    k.Contains("Person/Dot")?k[^1]-'0'<=(ally?allies:enemies) && (game.ActiveMode!=Mode.Control || allies>0 && enemies>0):
                    offered;
            }
            if(raid!=null)return;
            if(game.ReadyTime>0)
            {
                Value("Prewar/Countdown",Mathf.CeilToInt(game.ReadyTime).ToString());
                Value("Prewar/Reselect/Label","Repick   R");
                line="";
            }
            notices[0].text=pilot.Alive?line:"";
            notices[1].text=!game.Picking && game.ReadyTime>0?"SPACE   SKIP":"";
            if(game.Picking)notices[0].text="";
            RefreshPicker();
            RefreshFeed();
        }
    }
}
