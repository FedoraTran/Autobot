using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MechFront
{
    internal sealed class FieldArt
    {
        // Mineral steel, ice-blue indicators and hot copper markings.
        internal static readonly Color Blue = new Color32(82, 229, 221, 255);
        internal static readonly Color Amber = new Color32(255, 153, 74, 255);
        internal static readonly Color Ivory = new Color32(238, 249, 245, 255);

        internal readonly Armory Armory = new();
        internal readonly ModelLibrary Models;
        // Light of the current stage for mechs, guns and the cockpit. The hangar has no probes of its own.
        internal StageLight Light;
        internal Vector4[] Still=StageLight.Lobby;
        internal Color Ambient=new(.2f,.2f,.2f);
        // One value for whole scenes, such as the landing of the raid.
        internal Vector4[] Probe
        {
            get
            {
                if(Light==null)return Still;
                var probe=new Vector4[7];
                int cell=-1;
                Light.Sample(Vector3.up*2,ref cell,probe);
                return probe;
            }
        }
        private readonly Vector4[] sampled=new Vector4[7];
        private MaterialPropertyBlock lit;
        // Gives a moving model the baked light of its place.
        internal void Shade(Renderer part,Vector3 at,ref int cell)
        {
            if(Light==null)return;
            Light.Sample(at,ref cell,sampled);
            lit??=new MaterialPropertyBlock();
            lit.SetVectorArray(Armory.Probe,sampled);
            part.SetPropertyBlock(lit);
        }
        private static readonly Mesh ArmorMesh = MakeHull(8, true);
        private static readonly Mesh CylinderMesh = MakeHull(16, false);
        private readonly Shader steelShader = Resources.Load<Shader>("Steel");
        private readonly Shader signalShader = Resources.Load<Shader>("Signal");
        private readonly List<Material> owned = new List<Material>();

        public readonly Material Dark, LightSteel, BlueArmor, AmberArmor, BlueLight, AmberLight, Navy, Pale, Band;
        public readonly Material Floor, Hot, BlueTrace, AmberTrace, WhiteTrace, DangerFill;
        public readonly Material DragonCore;
        // The bundle P_JiJiaShield is not installed. The pane carries the hexagons the cockpit shows for armour.
        public readonly Material ShieldPane;
        public readonly Material Fireball, Blast, MobileTrail, FlashSheet, RepairRing, RepairEdge;
        public Material Emission(string name)
        {
            var mat=new Material(Resources.Load<Shader>("BloomSprite"));
            if(name!=null)mat.mainTexture=Resources.Load<Texture2D>("Raid/"+name);
            owned.Add(mat);
            return mat;
        }

        public FieldArt()
        {
            Models=new ModelLibrary(Armory);
            var pack=CombatLibrary.Data;
            MobileTrail=new Material(Resources.Load<Shader>("MechTrail"))
            {
                mainTexture=Resources.Load<Texture2D>("Combat760/"+pack.trail.texture),
                name="M_JijiaTail"
            };
            MobileTrail.SetColor("_TintColor",pack.trail.tint);
            owned.Add(MobileTrail);
            Material Particle(string texture)
            {
                var mat=Emission(null);
                mat.mainTexture=Resources.Load<Texture2D>("Combat760/Scene/"+texture);
                mat.mainTexture.wrapMode=TextureWrapMode.Clamp;
                return mat;
            }
            FlashSheet=Particle("gunfire_05");
            ShieldPane=new Material(Effects.Look("Cabin_LightSpy","M_JiJiaHJsuilie")){name="Force shield"};
            ShieldPane.SetFloat("_Painted",0);
            ShieldPane.SetColor("_TintColor",new Color(.27f,.55f,1,1));
            owned.Add(ShieldPane);
            Blast=Emission("Flame");
            Fireball=Emission("Fireball");
            Dark = Surface(new Color32(31, 48, 57, 255));
            LightSteel = Surface(new Color32(104, 129, 134, 255), 0.43f);
            BlueArmor = Surface(new Color32(44, 117, 124, 255), 0.34f);
            AmberArmor = Surface(new Color32(138, 69, 35, 255), 0.34f);
            // Paint of the original turret, taken from match footage.
            Navy = Surface(new Color32(74, 84, 128, 255), 0.36f);
            Pale = Surface(new Color32(150, 157, 178, 255), 0.42f);
            Band = Surface(new Color32(214, 131, 44, 255), 0.2f);
            BlueLight = Surface(Blue, glow: Blue * 0.53f);
            AmberLight = Surface(Amber, glow: Amber * 0.63f);
            Floor = Surface(new Color32(45, 65, 75, 255), 0.12f);
            Hot = Surface(new Color32(234, 87, 28, 255), 0.1f, new Color(0.9f, 0.15f, 0.03f));
            DragonCore = Surface(new Color32(255, 189, 127, 255), 0.16f, new Color(1f, 0.47f, 0.11f));
            BlueTrace = Signal(Blue);
            AmberTrace = Signal(Amber);
            WhiteTrace = Signal(Ivory);
            DangerFill = Signal(new Color(1f, 0.28f, 0.065f, 0.21f));
            RepairRing = Signal(new Color(.03f, .58f, .17f, .4f));
            RepairEdge = Emission(null);
        }

        private Material Surface(Color color, float metal = 0.22f, Color glow = default)
        {
            Material material = new Material(steelShader);
            material.SetColor("_Tint", color);
            material.SetColor("_Glow", glow);
            material.SetFloat("_Metal", metal);
            owned.Add(material);
            return material;
        }

        public Material Signal(Color color)
        {
            Material material = new Material(signalShader);
            material.SetColor("_Tint", color);
            owned.Add(material);
            return material;
        }

        public void Dispose()
        {
            foreach (Material material in owned)
                Object.Destroy(material);
            owned.Clear();
            Models.Dispose();
            Armory.Dispose();
        }

        public Material Plate(Team team) => team == Team.Blue ? BlueArmor : AmberArmor;
        public Material Lamp(Team team) => team == Team.Blue ? BlueLight : AmberLight;
        public Material Trace(Team team) => team == Team.Blue ? BlueTrace : AmberTrace;

        public static Transform Node(Transform parent, string name, Vector3 local)
        {
            Transform node = new GameObject(name).transform;
            node.SetParent(parent, false);
            node.localPosition = local;
            return node;
        }

        public static Transform Shape(Transform parent, string name, Vector3 local, Vector3 size,
            Material material, bool collidable = false)
        {
            Transform node = Render(parent, name, local, size, material, ArmorMesh);
            if (collidable)
                node.gameObject.AddComponent<BoxCollider>();
            return node;
        }

        public static Transform Column(Transform parent, string name, Vector3 local, Vector3 size, Material material) =>
            Render(parent, name, local, size, material, CylinderMesh);

        private static Transform Render(Transform parent, string name, Vector3 local, Vector3 size,
            Material material, Mesh mesh)
        {
            Transform node = Node(parent, name, local);
            node.localScale = size;
            node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return node;
        }

        public static Transform Rod(Transform parent, string name, Vector3 a, Vector3 b, float radius,
            Material material, bool round = false)
        {
            Vector3 delta = b - a;
            var size = new Vector3(radius * 2f, delta.magnitude, radius * 2f);
            Transform part = Render(parent, name, (a + b) * 0.5f, size, material, round ? CylinderMesh : ArmorMesh);
            part.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
            return part;
        }

        public static LineRenderer Line(Transform parent, string name, Material material, float width, bool world = true)
        {
            Transform node = Node(parent, name, Vector3.zero);
            LineRenderer line = node.gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.widthMultiplier = width;
            line.useWorldSpace = world;
            line.numCapVertices = 4;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        public static void Circle(LineRenderer line, Vector3 center, float radius, int steps = 64)
        {
            line.positionCount = steps;
            line.loop = true;
            for (int i = 0; i < steps; i++)
            {
                float t = i * Mathf.PI * 2f / steps;
                line.SetPosition(i, center + new Vector3(Mathf.Sin(t) * radius, 0, Mathf.Cos(t) * radius));
            }
        }

        public static void ResetLayer(Transform node, int layer)
        {
            node.gameObject.layer = layer;
            foreach (Transform child in node)
                ResetLayer(child, layer);
        }

        private static Mesh MakeHull(int sides, bool bevel)
        {
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            float[] levels = bevel ? new[] { -.5f, -.34f, .34f, .5f } : new[] { -.5f, .5f };
            Vector2[] octagon = {
                new Vector2(.5f, -.34f), new Vector2(.5f, .34f), new Vector2(.34f, .5f), new Vector2(-.34f, .5f),
                new Vector2(-.5f, .34f), new Vector2(-.5f, -.34f), new Vector2(-.34f, -.5f), new Vector2(.34f, -.5f)
            };
            Vector3 At(int row, int index)
            {
                float angle = Mathf.PI * 2f * (index % sides) / sides;
                Vector2 p = bevel ? octagon[index % sides] : new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * .5f;
                float inset = bevel && (row == 0 || row == levels.Length - 1) ? .85f : 1f;
                return new Vector3(p.x * inset, levels[row], p.y * inset);
            }
            void Face(params Vector3[] points)
            {
                int start = vertices.Count;
                vertices.AddRange(points);
                for (int i = 1; i < points.Length - 1; i++)
                {
                    indices.Add(start);
                    indices.Add(start + i);
                    indices.Add(start + i + 1);
                }
            }
            for (int row = 0; row < levels.Length - 1; row++)
                for (int i = 0; i < sides; i++)
                    Face(At(row, i), At(row + 1, i), At(row + 1, i + 1), At(row, i + 1));
            for (int i = 1; i < sides - 1; i++)
            {
                Face(At(0, 0), At(0, i), At(0, i + 1));
                Face(At(levels.Length - 1, 0), At(levels.Length - 1, i + 1), At(levels.Length - 1, i));
            }
            var mesh = new Mesh { name = bevel ? "Faceted steel" : "Piston" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

    }
}
