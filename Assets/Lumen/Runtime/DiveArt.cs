using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lumen
{
    sealed class DiveArt
    {
        public static readonly Color Ink = new Color(0.03f, 0.105f, 0.14f);
        public static readonly Color Safety = new Color(1f, 0.59f, 0.20f);
        public static readonly Color Aqua = new Color(0.25f, 0.96f, 0.84f);
        public static readonly Color Pearl = new Color(0.78f, 0.94f, 0.95f);
        readonly Shader shader;
        readonly List<Material> materials = new List<Material>();
        public readonly Material dark, gasket, yellow, metal, cyan, white, rock, basalt, sand, weed, algae, rust;

        public DiveArt()
        {
            shader = Resources.Load<Shader>("Lumen/SeaSurface");
            if (shader == null) shader = Shader.Find("Lumen/Sea Surface");
            dark = Make("Blue enamel", Ink, detail: 0f);
            gasket = Make("Gasket", new Color(0.048f, 0.064f, 0.082f), detail: 0f);
            yellow = Make("Protective enamel", Safety, detail: 0f);
            metal = Make("Anodized metal", new Color(0.23f, 0.37f, 0.43f), detail: 0f);
            cyan = Make("Phosphor", Aqua, 0.57f, 0f);
            white = Make("Ceramic", Pearl, 0.16f, 0f);
            rock = Make("Volcanic sediment", new Color(0.14f, 0.33f, 0.34f));
            basalt = Make("Basalt", new Color(0.074f, 0.20f, 0.24f));
            sand = Make("Seabed", new Color(0.22f, 0.39f, 0.40f));
            weed = Make("Ribbon kelp", new Color(0.08f, 0.40f, 0.32f));
            algae = Make("Blue coral", new Color(0.20f, 0.59f, 0.56f), 0.16f);
            rust = Make("Ochre sediment", new Color(0.65f, 0.36f, 0.22f));
        }

        public Material Make(string name, Color color, float emission = 0f, float detail = 1f)
        {
            var material = new Material(shader) { name = name };
            material.SetColor("_Color", color);
            material.SetFloat("_Glow", emission);
            material.SetFloat("_Marine", detail);
            materials.Add(material);
            return material;
        }

        public void Release()
        {
            foreach (var material in materials) Object.Destroy(material);
        }

        public static Transform Group(Transform parent, string name, Vector3 position)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localPosition = position;
            return group;
        }

        public static GameObject Shape(Transform parent, string name, PrimitiveType kind, Vector3 position, Vector3 size,
            Material material, Quaternion rotation = default, bool solid = false)
        {
            var item = GameObject.CreatePrimitive(kind);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            item.transform.localScale = size;
            item.transform.localRotation = rotation == default ? Quaternion.identity : rotation;
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (solid) item.layer = DiveWorld.CollisionLayer;
            else if (item.TryGetComponent<Collider>(out var collider)) collider.enabled = false;
            return item;
        }

        public static GameObject Box(Transform root, string name, Vector3 position, Vector3 size, Material material,
            Quaternion rotation = default, bool solid = false) => Shape(root, name, PrimitiveType.Cube, position, size, material, rotation, solid);

        public static GameObject Beam(Transform root, string name, Vector3 a, Vector3 b, float thickness, Material material)
        {
            Vector3 direction = b - a;
            return Shape(root, name, PrimitiveType.Cylinder, (a + b) / 2f, new Vector3(thickness, direction.magnitude * 0.5f, thickness),
                material, Quaternion.FromToRotation(Vector3.up, direction));
        }

        public static GameObject Mesh(Transform root, string name, Vector3[] points, int[] triangles, Material material, bool solid = false)
        {
            var item = Group(root, name, Vector3.zero).gameObject;
            var mesh = new Mesh { name = name, vertices = points, triangles = triangles };
            mesh.RecalculateNormals();
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = item.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            item.AddComponent<GeneratedMesh>().Asset = mesh;
            if (solid)
            {
                item.layer = DiveWorld.CollisionLayer;
                item.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            return item;
        }

        public static GameObject Ring(Transform root, string name, Vector3 center, Vector2 radius, float width,
            Material material, int segments = 48)
        {
            var points = new Vector3[segments * 2];
            var triangles = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = i * 2f * Mathf.PI / segments;
                points[i * 2] = center + new Vector3(Mathf.Cos(a) * radius.x, Mathf.Sin(a) * radius.y, 0f);
                points[i * 2 + 1] = center + new Vector3(Mathf.Cos(a) * (radius.x - width), Mathf.Sin(a) * (radius.y - width), 0f);
                int next = (i + 1) % segments * 2;
                int j = i * 6;
                triangles[j] = i * 2;
                triangles[j + 1] = i * 2 + 1;
                triangles[j + 2] = next;
                triangles[j + 3] = next;
                triangles[j + 4] = i * 2 + 1;
                triangles[j + 5] = next + 1;
            }
            return Mesh(root, name, points, triangles, material);
        }

        public void BuildCockpit(Transform craft)
        {
            var cockpit = Group(craft, "Капсула Л-17 · шпангоуты", Vector3.zero);
            Ring(cockpit, "Внешний алюминиевый обод", new Vector3(0, 0.04f, 1.48f), new Vector2(1.63f, 0.99f), 0.25f, dark, 12);
            Ring(cockpit, "Внутренняя окантовка", new Vector3(0, 0.04f, 1.47f), new Vector2(1.46f, 0.84f), 0.08f, yellow, 12);
            Ring(cockpit, "Уплотнитель иллюминатора", new Vector3(0, 0.04f, 1.45f), new Vector2(1.41f, 0.79f), 0.05f, gasket, 12);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6f;
                var bolt = new Vector3(Mathf.Cos(angle) * 1.51f, 0.04f + Mathf.Sin(angle) * 0.885f, 1.425f);
                Shape(cockpit, "Титановые болты", PrimitiveType.Sphere, bolt, new Vector3(0.065f, 0.065f, 0.037f), metal);
            }
            Box(cockpit, "Приборная шахта", new Vector3(0f, -0.83f, 1.15f), new Vector3(2.55f, 0.38f, 0.68f), dark, Quaternion.Euler(12, 0, 0));
            Box(cockpit, "Потолок капсулы", new Vector3(0f, 0.94f, 0.55f), new Vector3(2.8f, 0.22f, 1.9f), dark);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(cockpit, "Бортовая панель", new Vector3(side * 1.43f, 0, 0.56f), new Vector3(0.22f, 1.82f, 1.75f), dark);
                Beam(cockpit, "Поручень", new Vector3(side * 1.10f, -0.60f, 1.32f), new Vector3(side * 1.08f, 0.39f, 1.38f), 0.072f, yellow);
                Box(cockpit, "Индикатор питания", new Vector3(side * 1.22f, 0.42f, 1.36f), new Vector3(0.16f, 0.027f, 0.025f), cyan);
                for (int i = 0; i < 4; i++)
                    Box(cockpit, "Сервисные клавиши", new Vector3(side * (0.90f + 0.094f * i), -0.65f, 1.10f), new Vector3(0.057f, 0.051f, 0.1f), i % 2 == 0 ? cyan : metal);
                Beam(cockpit, "Рукоять манипулятора", new Vector3(side * 0.64f, -0.77f, 1.12f), new Vector3(side * 0.66f, -0.49f, 1.12f), 0.075f, metal);
            }
        }
    }

    sealed class GeneratedMesh : MonoBehaviour
    {
        public Mesh Asset { get; set; }
        void OnDestroy() { if (Asset != null) Destroy(Asset); }
    }
}
