using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MechFront
{
    // The canvas with its three layers: hangar menu, battle interface and the windows over a match.
    internal sealed partial class FieldHud
    {
        private readonly FieldGame game;
        private readonly EventSystem eventSystem;
        private readonly RectTransform canvas,title,hud,overlay;
        private readonly HangarView menu;
        private readonly BattleHud battle;
        private readonly Toast toast;

        public FieldHud(Transform parent,FieldGame game)
        {
            this.game=game;
            var root=new GameObject("Field interface",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            root.transform.SetParent(parent,false);
            canvas=root.GetComponent<RectTransform>();
            root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            RawTint.Adopt(root.GetComponent<Canvas>());
            var scaler=root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1600,900);
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var input=new GameObject("Menu input",typeof(EventSystem),typeof(StandaloneInputModule));
            input.transform.SetParent(parent,false);
            eventSystem=input.GetComponent<EventSystem>();
            title=Layer("Hangar menu");
            menu=new HangarView(game,title,eventSystem);
            hud=Layer("MechaSettings");
            battle=new BattleHud(game,hud,canvas);
            overlay=Layer("Match window");
            overlay.gameObject.AddComponent<Image>().color=Color.black;
            overlay.gameObject.SetActive(false);
            toast=new Toast(Layer("Messages"));
        }
        private RectTransform Layer(string name)
        {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(canvas,false);
            rect.anchorMin=Vector2.zero;
            rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            return rect;
        }

        public void MenuInput()=>menu.Tick();
        public void OpenRepair()=>menu.Repair();

        internal void ShowHangar()
        {
            title.gameObject.SetActive(true);
            hud.gameObject.SetActive(false);
            CloseSheet();
            toast.Clear();
            menu.Home();
        }
        internal void ShowMatch()
        {
            title.gameObject.SetActive(false);
            CloseSheet();
            hud.gameObject.SetActive(true);
            battle.Bind();
            eventSystem.SetSelectedGameObject(null);
        }

        internal void Rebind()=>battle.Bind();
        internal void ClosePicker()=>battle.ClosePicker();
        internal void Launch()=>battle.Launch();
        internal void Kill(Mech killer,Mech victim,Means by,bool assisted)=>battle.Kill(killer,victim,by,assisted);
        internal void Banner(string sprite,float seconds)=>battle.Banner(sprite,seconds);
        internal void KillBoss()=>battle.KillBoss();
        internal void Trophy(bool ours)=>battle.Trophy(ours);
        internal void DamageNumber(int amount,bool critical,Vector3 at)=>battle.DamageNumber(amount,critical,at);
        internal void Post(string message)=>toast.Post(message);
        internal void Refresh(float hit,bool critical,float incoming)
        {
            battle.Refresh(hit,critical,incoming);
            toast.Advance(Time.deltaTime);
            if(panel==Panel.Store)StockStore();
        }

        internal static string Clock(float seconds)
        {
            int whole=Mathf.CeilToInt(seconds);
            return $"{whole/60:00}:{whole%60:00}";
        }
    }
}
