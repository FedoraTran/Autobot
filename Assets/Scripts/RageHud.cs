using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    // The mesh S_Screen of P_AttackScreen: four sides that run from the rim of the screen towards its middle.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ScreenEdge : MaskableGraphic
    {
        private static readonly float[] Corners={
            .497f,-.497f,.82f,.035f, .307f,-.271f,.758f,.972f, .307f,.271f,.976f,.972f, .497f,.498f,.976f,.035f,
            .497f,.498f,.019f,.035f, .307f,.271f,.019f,.972f, -.307f,.271f,.209f,.972f, -.497f,.497f,.253f,.035f,
            -.497f,.497f,.253f,.035f, -.307f,.271f,.209f,.972f, -.307f,-.271f,.514f,.972f, -.497f,-.498f,.5f,.035f,
            -.497f,-.498f,.5f,.035f, -.307f,-.271f,.514f,.972f, .307f,-.271f,.758f,.972f, .497f,-.497f,.82f,.035f};
        internal Texture mask;
        public override Texture mainTexture=>mask;
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var size=rectTransform.rect.size;
            for(int i=0;i<Corners.Length;i+=4)
                mesh.AddVert(new Vector3(Corners[i]*size.x,Corners[i+1]*size.y),color,new Vector4(Corners[i+2],Corners[i+3]));
            for(int i=0;i<16;i+=4)
            {
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i,i+2,i+3);
            }
        }
    }

    // What a pilot sees of his rage: fire and sparks around the screen, and the sign with a shade that runs around it like
    // the hand of a clock (ItemModePanel, SkillSlider).
    internal sealed partial class BattleHud
    {
        private readonly ScreenEdge[] rims=new ScreenEdge[2];
        private RawImage rageSign;
        private Image rageShade;
        private Text rageWord;
        private void BuildRage()
        {
            var layers=new[]{("RageSpark",new Vector4(3,.3f,0,-1)),("RageFire",new Vector4(3,.3f,-2,-.2f))};
            for(int i=0;i<layers.Length;i++)
            {
                var rim=rims[i]=Rect("Rage/Rim"+i,Vector2.zero,Vector2.zero,Mid).gameObject.AddComponent<ScreenEdge>();
                Fill(rim.rectTransform);
                rim.rectTransform.SetAsFirstSibling();
                rim.raycastTarget=false;
                rim.mask=Resources.Load<Texture2D>("Raid/RageMask");
                var look=new Material(Resources.Load<Shader>("ScrollEdge"));
                look.SetTexture("_DetailTex",Resources.Load<Texture2D>("Raid/"+layers[i].Item1));
                look.SetVector("_Scroll",layers[i].Item2);
                rim.material=look;
            }
            rageSign=Rect("Rage/Sign",new Vector2(0,-150),new Vector2(80,80),Mid).gameObject.AddComponent<RawImage>();
            rageSign.texture=Kit.Picture("pve_burst");
            rageSign.raycastTarget=false;
            rageShade=Rect("Rage/Shade",new Vector2(0,-150),new Vector2(80,80),Mid).gameObject.AddComponent<Image>();
            rageShade.sprite=Kit.Sprites["BG_dimmer"];
            rageShade.raycastTarget=false;
            rageShade.type=Image.Type.Filled;
            rageShade.fillMethod=Image.FillMethod.Radial360;
            rageShade.fillOrigin=(int)Image.Origin360.Top;
            rageWord=Label("Rage/Word",new Vector2(0,-207),18,false,Mid);
            rageWord.text="Rage";
        }
        private void RefreshRage(DragonRaid raid)
        {
            bool mad=raid.Raging && game.Pilot.Alive;
            foreach(var rim in rims)rim.enabled=mad;
            rageSign.enabled=rageShade.enabled=rageWord.enabled=mad;
            if(mad)rageShade.fillAmount=raid.RageSpent;
        }
    }
}
