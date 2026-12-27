using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    // Callboard and HUDMessage: a line on a blue board above the middle of the screen. It swells to its size within half a
    // second, climbs forty units in three and fades away after the first. A new line waits a second for the one before it.
    internal sealed class Toast
    {
        private const float Life=3,Swell=.495f,Full=1.047f,Climb=40,Rest=80,Pause=1;
        private sealed class Note { internal RectTransform root; internal CanvasGroup veil; internal float age; }
        private readonly RectTransform parent;
        private readonly Note[] notes=new Note[4];
        private int next;
        private float last=-Pause;

        internal Toast(RectTransform parent)=>this.parent=parent;

        internal void Post(string message)
        {
            Clear(next);
            var root=new GameObject("Message",typeof(RectTransform),typeof(CanvasGroup)).GetComponent<RectTransform>();
            root.SetParent(parent,false);
            var veil=root.GetComponent<CanvasGroup>();
            veil.blocksRaycasts=false;
            veil.alpha=0;
            var board=root.gameObject.AddComponent<Image>();
            board.sprite=Kit.Sprites["BTN_ClanList2"];
            board.type=Image.Type.Sliced;
            var label=new GameObject("Text",typeof(RectTransform)).AddComponent<Text>();
            label.transform.SetParent(root,false);
            label.transform.localScale=Vector3.one*.5f;
            label.rectTransform.anchoredPosition=Vector2.down*3;
            label.font=Kit.Plain;
            label.fontSize=56;
            label.text=message;
            label.alignment=TextAnchor.MiddleCenter;
            label.horizontalOverflow=HorizontalWrapMode.Overflow;
            label.verticalOverflow=VerticalWrapMode.Overflow;
            label.gameObject.AddComponent<Tracking>().gap=2.9f;
            root.sizeDelta=new Vector2(label.preferredWidth*.5f+message.Length*1.45f+23,47);
            float now=Time.unscaledTime,start=Mathf.Max(now,last+Pause);
            last=start;
            notes[next]=new Note{root=root,veil=veil,age=now-start};
            next=(next+1)%notes.Length;
        }

        internal void Advance(float dt)
        {
            for(int i=0;i<notes.Length;i++)
            {
                var note=notes[i];
                if(note==null)continue;
                note.age+=dt;
                if(note.age>=Life){Clear(i);continue;}
                float t=Mathf.Max(0,note.age);
                note.veil.alpha=note.age<0?0:Ease(Mathf.InverseLerp(Life,1,t));
                note.root.localScale=Vector3.one*(Full*Ease(t/Swell)*parent.rect.height/768);
                note.root.anchoredPosition=Vector2.up*((Rest+Climb*Ease(t/Life))*parent.rect.height/768);
            }
        }
        internal void Clear()
        {
            for(int i=0;i<notes.Length;i++)Clear(i);
            last=Time.unscaledTime-Pause;
        }
        private void Clear(int i)
        {
            if(notes[i]==null)return;
            Object.Destroy(notes[i].root.gameObject);
            notes[i]=null;
        }
        // The curves of the client have flat ends.
        private static float Ease(float t)=>Mathf.SmoothStep(0,1,t);
    }
}
