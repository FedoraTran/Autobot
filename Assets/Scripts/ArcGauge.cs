using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ArcGauge : MaskableGraphic
    {
        private ArcGauge() { useLegacyMeshGeneration=false; }
        private float fraction=1;
        public float StartAngle = 90;
        public float Thickness = 8;

        public float Fill
        {
            set
            {
                value=Mathf.Clamp01(value);
                if(Mathf.Abs(value-fraction)<.0005f) return;
                fraction=value;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            int steps=Mathf.CeilToInt(96*fraction);
            float radius=.5f*rectTransform.rect.width;
            if(steps==0)return;
            for(int i=0;i<=steps;i++)
            {
                float theta=(StartAngle-360f*fraction*i/steps)*Mathf.Deg2Rad;
                Vector2 radial=new Vector2(Mathf.Cos(theta),Mathf.Sin(theta));
                vertices.AddVert(radial*radius,color,Vector2.zero);
                vertices.AddVert(radial*(radius-Thickness),color,Vector2.zero);
                if(i==0)continue;
                int end=i*2;
                vertices.AddTriangle(end-2,end-1,end);
                vertices.AddTriangle(end-1,end+1,end);
            }
        }
    }
}
