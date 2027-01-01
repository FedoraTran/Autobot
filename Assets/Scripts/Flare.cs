using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // A light of the client's interface with its own particle systems and clips. They run out of sight, and every frame the
    // canvas draws the shapes they have baked. One metre there is 384 units of the interface.
    internal sealed class Flare : MonoBehaviour
    {
        private const float Metre=384;
        private const ParticleSystemBakeMeshOptions World=ParticleSystemBakeMeshOptions.BakePosition|ParticleSystemBakeMeshOptions.BakeRotationAndScale;
        private static readonly int Tint=Shader.PropertyToID("_TintColor");
        private sealed class Part
        {
            internal CanvasRenderer view;
            internal Renderer source;
            internal ParticleSystem system;
            internal Mesh stock,shape;
            internal Material paint;
            internal Fade fade;
            internal Color tone;
        }
        private static Transform stage;
        private static Camera lens;
        private static readonly CombineInstance[] single=new CombineInstance[1];
        private readonly List<Part> parts=new();
        private GameObject model;

        // The place counts from the middle of the parent.
        internal static Flare Put(Transform parent,string name,float x=0,float y=0)
        {
            var place=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            place.SetParent(parent,false);
            place.anchoredPosition=new Vector2(x,y);
            // Depth means nothing on the canvas.
            place.localScale=new Vector3(Metre,Metre,.01f);
            var flare=place.gameObject.AddComponent<Flare>();
            flare.Build(Resources.Load<GameObject>("Combat760/Fx/Interface/"+name));
            return flare;
        }
        private static void Set()
        {
            if(stage)return;
            stage=new GameObject("Lights of the interface").transform;
            // The camera of the interface. It draws nothing itself, the sprites only turn toward it.
            lens=new GameObject("Lens").AddComponent<Camera>();
            lens.transform.SetParent(stage,false);
            lens.transform.localPosition=new Vector3(0,0,-10);
            lens.enabled=false;
            lens.orthographic=true;
            lens.orthographicSize=1;
            lens.farClipPlane=20;
            lens.cullingMask=0;
        }
        private void Build(GameObject prefab)
        {
            Set();
            model=Instantiate(prefab,stage);
            model.name=prefab.name;
            foreach(var source in model.GetComponentsInChildren<Renderer>(true))
            {
                if(!source.enabled || !source.sharedMaterial)continue;
                source.enabled=false;
                var part=new Part{source=source,system=source.GetComponent<ParticleSystem>(),shape=new Mesh{name=source.name},paint=new Material(source.sharedMaterial)};
                // The canvas has no depth to test against.
                part.paint.SetFloat("_ZTest",(float)UnityEngine.Rendering.CompareFunction.Always);
                part.shape.MarkDynamic();
                if(part.system)
                {
                    var main=part.system.main;
                    main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
                }
                else part.stock=source.GetComponent<MeshFilter>().sharedMesh;
                if(source.TryGetComponent(out part.fade))part.tone=part.paint.GetColor(Tint);
                parts.Add(part);
            }
            parts.Sort((a,b)=>a.paint.renderQueue.CompareTo(b.paint.renderQueue));
            foreach(var part in parts)
            {
                part.view=new GameObject(part.source.name,typeof(RectTransform),typeof(CanvasRenderer)).GetComponent<CanvasRenderer>();
                part.view.transform.SetParent(transform,false);
            }
            model.SetActive(isActiveAndEnabled);
        }
        private void OnEnable(){if(model)model.SetActive(true);}
        private void OnDisable(){if(model)model.SetActive(false);}
        private void OnDestroy()
        {
            if(model)Destroy(model);
            foreach(var part in parts){Destroy(part.shape);Destroy(part.paint);}
        }
        // From the start once more.
        internal void Restart()
        {
            gameObject.SetActive(false);
            gameObject.SetActive(true);
        }
        internal void Advance(float dt)
        {
            foreach(var part in parts)if(part.system)part.system.Simulate(dt,false,false,false);
            foreach(var player in model.GetComponentsInChildren<Animation>())
            {
                foreach(AnimationState state in player)state.time+=dt;
                player.Sample();
            }
            LateUpdate();
        }
        private void LateUpdate()
        {
            foreach(var part in parts)
            {
                part.shape.Clear();
                if(part.source.gameObject.activeInHierarchy)
                {
                    if(part.stock)
                    {
                        single[0]=new CombineInstance{mesh=part.stock,transform=part.source.localToWorldMatrix};
                        part.shape.CombineMeshes(single,true,true);
                    }
                    else if(part.system.particleCount>0)((ParticleSystemRenderer)part.source).BakeMesh(part.shape,lens,World);
                }
                if(part.fade)
                {
                    part.tone.a=part.fade.alpha;
                    part.paint.SetColor(Tint,part.tone);
                }
                part.view.SetMesh(part.shape);
                part.view.materialCount=1;
                part.view.SetMaterial(part.paint,part.paint.mainTexture);
            }
        }
    }
}
