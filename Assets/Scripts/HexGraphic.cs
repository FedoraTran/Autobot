using UnityEngine;
using UnityEngine.UI;

namespace MechFront
{
    public sealed class HexGraphic : RawImage
    {
        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            var rect=GetPixelAdjustedRect();
            for(int i=0;i<6;i++)
            {
                float theta=Mathf.PI*i/3;
                Vector2 uv=new(.5f+.5f*Mathf.Cos(theta),.5f+Mathf.Sin(theta)/Mathf.Sqrt(3));
                vertices.AddVert(rect.position+rect.size*uv,color,uv);
            }
            for(int i=1;i<=4;i++) vertices.AddTriangle(0,i,i+1);
        }
        public override bool Raycast(Vector2 screen,Camera camera)
        {
            if(!base.Raycast(screen,camera) || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,screen,camera,out var point)) return false;
            Rect rect=rectTransform.rect;
            return Mathf.Abs(point.x/rect.width)+Mathf.Abs(point.y/rect.height)*.5f<=.5f;
        }
    }
}
