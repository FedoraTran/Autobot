using UnityEngine;

namespace MechFront
{
    // Stands in for the script AlphaController of the client. The original clips animate its value, which is the
    // opacity of the tint.
    public sealed class Fade : MonoBehaviour
    {
        public float alpha=1;
        private static readonly int Tint=Shader.PropertyToID("_TintColor");
        private Renderer surface;
        private MaterialPropertyBlock paint;
        private Color tone;
        private void Awake()
        {
            surface=GetComponent<Renderer>();
            paint=new MaterialPropertyBlock();
            tone=surface.sharedMaterial.GetColor(Tint);
        }
        private void LateUpdate()
        {
            tone.a=alpha;
            paint.SetColor(Tint,tone);
            surface.SetPropertyBlock(paint);
        }
    }
}
