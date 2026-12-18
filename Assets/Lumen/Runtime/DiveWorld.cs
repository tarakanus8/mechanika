using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Lumen
{
    sealed class DiveWorld
    {
        public const int CollisionLayer = 8;
        public const float SurfaceY = 58f;
        public static readonly Vector3 DockPoint = new Vector3(0f, 13f, -8f);
        public static readonly Vector3[] Sites =
        {
            new Vector3(-29f, 8.6f, 26f),
            new Vector3(27f, 16f, 48f),
            new Vector3(-12f, 24.9f, 74f),
        };
        public static readonly string[] Names = { "Термальный осадок", "Капсула планктона", "Керн разлома" };
        readonly DiveInstrument[] samples = new DiveInstrument[DiveMission.SampleCount];
        readonly DiveArt art;
        readonly Transform root;
        readonly Random random = new Random(75013);
        readonly List<Transform> bubbles = new List<Transform>();
        readonly List<Vector3> vents = new List<Vector3>();
        readonly Transform[] shoals = new Transform[3];
        readonly Vector3[] shoalCenters = { new Vector3(-25, 16, 20), new Vector3(19, 22, 38), new Vector3(-8, 29, 66) };
        readonly Transform sweep;
        float pingTime = -20f;

        public DiveWorld(Transform parent, DiveArt art)
        {
            this.art = art;
            root = DiveArt.Group(parent, "Котловина · экспедиция Л-17", Vector3.zero);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.033f, 0.20f, 0.28f);
            RenderSettings.fogDensity = 0.024f;
            BuildSediment();
            BuildWalls();
            BuildVents();
            BuildLaboratory();
            BuildRidge();
            BuildMarineLife();
            var pods = Resources.Load<GameObject>("Lumen/SamplingPod");
            var dock = Resources.Load<GameObject>("Lumen/RecoveryDock");
            var colors = new[] { art.Make("Thermal amber", new Color(1f, 0.53f, 0.23f), 0.75f), art.cyan,
                art.Make("Violet mineral deposit", new Color(0.69f, 0.60f, 1f), 0.58f) };
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] = UnityEngine.Object.Instantiate(pods, Sites[i], Quaternion.identity, root).GetComponent<DiveInstrument>();
                samples[i].name = Names[i];
                samples[i].Assemble(art, colors[i]);
            }
            var baseInstance = UnityEngine.Object.Instantiate(dock, DockPoint, Quaternion.identity, root).GetComponent<DiveInstrument>();
            baseInstance.name = "Возвратный док Л-17";
            baseInstance.Assemble(art, art.cyan);
            sweep = DiveArt.Ring(root, "Кольцо зондирования", Vector3.zero, Vector2.one, 0.018f,
                art.Make("Sonar sweep", new Color(0.14f, 0.61f, 0.68f), 0.45f), 96).transform;
            sweep.localRotation = Quaternion.Euler(90f, 0, 0);
            sweep.gameObject.SetActive(false);
        }

        float Float(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        static float SandHeight(float x, float z)
        {
            float dunes = Mathf.PerlinNoise(x * 0.038f + 20f, z * 0.043f + 22f);
            float ripple = Mathf.Sin(0.19f * x + 0.13f * z) * 0.48f;
            float berm = Mathf.SmoothStep(0f, 9.5f, Mathf.InverseLerp(43f, 76f, Mathf.Abs(x)));
            return 0.48f + dunes * 3.35f + ripple + berm;
        }

        void BuildSediment()
        {
            const int columns = 49, rows = 49;
            var points = new Vector3[columns * rows];
            var triangles = new int[(columns - 1) * (rows - 1) * 6];
            for (int z = 0; z < rows; z++)
                for (int x = 0; x < columns; x++)
                {
                    float wx = -76f + x * 3.25f, wz = -44f + z * 3.45f;
                    points[x + z * columns] = new Vector3(wx, SandHeight(wx, wz), wz);
                }
            int cursor = 0;
            for (int z = 0; z < rows - 1; z++)
                for (int x = 0; x < columns - 1; x++)
                {
                    int v = z * columns + x;
                    triangles[cursor++] = v;
                    triangles[cursor++] = v + columns;
                    triangles[cursor++] = v + columns + 1;
                    triangles[cursor++] = v;
                    triangles[cursor++] = v + columns + 1;
                    triangles[cursor++] = v + 1;
                }
            DiveArt.Mesh(root, "Дно и кальдеры", points, triangles, art.sand, solid: true);
        }

        void BuildWalls()
        {
            for (int i = 0; i < 21; i++)
            {
                float z = -31f + i * 6.6f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * Float(57f, 72f);
                    Rock(root, new Vector3(x, Float(3f, 8f), z), new Vector3(Float(9f, 18f), Float(8f, 33f), Float(4f, 10f)),
                        i % 2 == 0 ? art.basalt : art.rock, false);
                }
            }
            for (int j = 0; j < 17; j++)
                Rock(root, new Vector3(-65f + j * 8f, Float(1f, 6f), Float(102f, 118f)), new Vector3(8f, Float(10f, 28f), 10f), art.basalt, false);
            for (int i = 0; i < 36; i++)
            {
                float x = Float(-54f, 54f), z = Float(-20f, 100f);
                if (Mathf.Abs(x) < 6f && z < 5f) continue;
                Rock(root, new Vector3(x, SandHeight(x, z) - 0.65f, z), new Vector3(Float(0.7f, 3.6f), Float(0.75f, 3.5f), Float(0.8f, 3.9f)),
                    i % 4 == 0 ? art.rust : art.rock, false);
            }
        }

        void Rock(Transform parent, Vector3 at, Vector3 size, Material material, bool solid)
        {
            var rock = DiveArt.Group(parent, "Гранёная порода", at);
            rock.localRotation = Quaternion.Euler(Float(-16f, 16f), Float(0, 360f), Float(-15f, 15f));
            var points = new Vector3[15];
            for (int layer = 0; layer < 3; layer++)
                for (int i = 0; i < 5; i++)
                {
                    float angle = i * 2f * Mathf.PI / 5 + layer * 0.41f;
                    float radius = (layer == 1 ? 1f : layer == 0 ? 0.78f : 0.66f) * Float(0.81f, 1.11f);
                    points[layer * 5 + i] = new Vector3(Mathf.Cos(angle) * size.x * radius, (layer - 1) * size.y * Float(0.72f, 1.05f),
                        Mathf.Sin(angle) * size.z * radius);
                }
            var tris = new List<int>(78);
            for (int l = 0; l < 2; l++)
                for (int i = 0; i < 5; i++)
                {
                    int j = (i + 1) % 5;
                    tris.AddRange(new[] { l * 5 + i, (l + 1) * 5 + i, (l + 1) * 5 + j,
                        l * 5 + i, (l + 1) * 5 + j, l * 5 + j });
                }
            for (int i = 1; i < 4; i++) tris.AddRange(new[] { 10, 11 + i, 10 + i, 0, i, i + 1 });
            DiveArt.Mesh(rock, "Рельеф", points, tris.ToArray(), material);
            if (!solid) return;
            rock.gameObject.layer = CollisionLayer;
            var collider = rock.gameObject.AddComponent<BoxCollider>();
            collider.size = size * 1.4f;
        }

        void BuildVents()
        {
            var region = DiveArt.Group(root, "Термальный сад", Vector3.zero);
            for (int i = 0; i < 9; i++)
            {
                float x = -36f + Float(-7.5f, 3f), z = 29f + Float(-9f, 9f);
                float height = Float(2.4f, 8.2f);
                Vector3 foot = new Vector3(x, SandHeight(x, z), z);
                Rock(region, foot + Vector3.up * height * 0.48f, new Vector3(Float(0.7f, 1.7f), height * 0.53f, Float(0.9f, 1.75f)), art.rust, true);
                if (i < 5)
                {
                    vents.Add(foot + Vector3.up * height);
                    for (int b = 0; b < 9; b++)
                    {
                        float size = Float(0.14f, 0.39f);
                        bubbles.Add(DiveArt.Shape(region, "Пузырьки термального источника", PrimitiveType.Sphere, foot, Vector3.one * size, art.white).transform);
                    }
                }
            }
        }

        void BuildLaboratory()
        {
            var lab = DiveArt.Group(root, "Затопленный модуль Пелагея", new Vector3(33, 11, 52));
            DiveArt.Box(lab, "Двухместный обитаемый блок", new Vector3(0, 0, 0), new Vector3(8.7f, 4.7f, 11.6f), art.metal, solid: true);
            DiveArt.Box(lab, "Магистраль насоса", new Vector3(4.2f, -3.7f, 3.6f), new Vector3(11.9f, 2f, 3.45f), art.rust);
            DiveArt.Box(lab, "Радиатор", new Vector3(0, 2.73f, -1.6f), new Vector3(7.5f, 0.62f, 6.1f), art.dark);
            for (int i = 0; i < 7; i++)
            {
                float z = -4.8f + i * 1.59f;
                DiveArt.Box(lab, "Полосы герметизации", new Vector3(0, 0f, z), new Vector3(9f, 4.9f, 0.14f), art.dark);
                DiveArt.Box(lab, "Аварийные иллюминаторы", new Vector3(-4.52f, 0.87f, z), new Vector3(0.09f, 0.48f, 0.71f), art.cyan);
            }
            DiveArt.Ring(lab, "Спасательный люк", new Vector3(0, -0.25f, -5.89f), new Vector2(1.45f, 1.45f), 0.14f, art.yellow, 12);
            for (int side = -1; side <= 1; side += 2)
                DiveArt.Beam(lab, "Опора лаборатории", new Vector3(side * 3.6f, -2f, 3.8f), new Vector3(side * 4.9f, -9.5f, 4.8f), 0.72f, art.metal);
            DiveArt.Beam(lab, "Сорванная антенна", new Vector3(2f, 2.65f, 1.8f), new Vector3(4.7f, 7.5f, 0.4f), 0.22f, art.metal);
        }

        void BuildRidge()
        {
            var ridge = DiveArt.Group(root, "Фиолетовый разлом", Vector3.zero);
            Rock(ridge, new Vector3(-21f, 11f, 79f), new Vector3(7.8f, 17.1f, 6.5f), art.basalt, true);
            Rock(ridge, new Vector3(-1f, 13f, 82f), new Vector3(6f, 18f, 5f), art.rock, true);
            Rock(ridge, new Vector3(-9f, 31f, 87f), new Vector3(14f, 5f, 5f), art.basalt, true);
            var crystals = art.Make("Кристаллы разлома", new Color(0.54f, 0.49f, 0.98f), 0.62f);
            for (int i = 0; i < 19; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float y = Float(12f, 29f);
                var from = new Vector3(-12f + side * Float(7f, 9f), y, Float(74f, 78f));
                var to = from + new Vector3(-side * Float(0.3f, 1.5f), Float(1.1f, 3.4f), Float(-2.2f, 0));
                DiveArt.Beam(ridge, "Кристаллические жилы", from, to, Float(0.10f, 0.48f), crystals);
            }
        }

        void BuildMarineLife()
        {
            var reeds = DiveArt.Group(root, "Заросли ламинарии", Vector3.zero);
            for (int bed = 0; bed < 16; bed++)
            {
                float bx = Float(-48f, 47f), bz = Float(1f, 101f);
                var points = new List<Vector3>();
                var ids = new List<int>();
                for (int stem = 0; stem < 10; stem++)
                {
                    float x = bx + Float(-2.1f, 2.1f), z = bz + Float(-3.9f, 3.9f);
                    float height = Float(1.3f, 6.5f), y = SandHeight(x, z) - 0.06f;
                    float phase = Float(0, 6.28f), width = Float(0.09f, 0.26f);
                    int first = points.Count;
                    for (int row = 0; row <= 7; row++)
                    {
                        float t = row / 7f;
                        var tip = new Vector3(x + Mathf.Sin(t * 3.6f + phase) * t * 1.1f, y + height * t, z + t * t * 0.72f);
                        float spread = (0.12f + Mathf.Sin(t * Mathf.PI) * 0.9f) * width;
                        Vector3 normal = new Vector3(Mathf.Cos(phase + t), 0, Mathf.Sin(phase + t)) * spread;
                        points.Add(tip - normal);
                        points.Add(tip + normal);
                        if (row < 7)
                        {
                            int edge = first + row * 2;
                            ids.AddRange(new[] { edge, edge+2, edge+1, edge+1, edge+2, edge+3 });
                        }
                    }
                }
                DiveArt.Mesh(reeds, "Водоросли", points.ToArray(), ids.ToArray(), bed % 3 == 0 ? art.algae : art.weed);
            }
            for (int school = 0; school < shoals.Length; school++)
            {
                var group = shoals[school] = DiveArt.Group(root, "Стая светящихся рыб", shoalCenters[school]);
                Material fish = school == 2 ? art.white : art.algae;
                for (int j = 0; j < 11; j++)
                {
                    Vector3 origin = new Vector3(Float(-5.4f, 5.4f), Float(-1.3f, 1.3f), Float(-3.6f, 3f));
                    DiveArt.Shape(group, "Рыба", PrimitiveType.Sphere, origin, new Vector3(0.14f, 0.21f, 0.57f), fish);
                    DiveArt.Box(group, "Хвост", origin - Vector3.forward * 0.29f, new Vector3(0.055f, 0.19f, 0.16f), fish, Quaternion.Euler(27, 0, 0));
                }
            }
        }

        public void Pulse(Vector3 point, float now)
        {
            pingTime = now;
            sweep.position = point;
            sweep.gameObject.SetActive(true);
        }

        public void Animate(DiveMission mission, Vector3 eye, float now)
        {
            for (int i = 0; i < samples.Length; i++) samples[i].Show(mission.HasSample(i), mission.EchoLeft > 0, now, eye);
            for (int i = 0; i < bubbles.Count; i++)
            {
                float lift = Mathf.Repeat(now * (0.63f + i % 4 * 0.14f) + i * 0.46f, 12f);
                bubbles[i].position = vents[i / 9] + new Vector3(Mathf.Sin(i * 4.6f + lift) * 0.58f, lift, Mathf.Cos(i * 3.21f + lift) * 0.65f);
            }
            for (int i = 0; i < shoals.Length; i++)
            {
                float angle = now * 0.17f + i * 1.9f;
                shoals[i].position = shoalCenters[i] + new Vector3(Mathf.Sin(angle) * 12f, Mathf.Sin(angle * 2f) * 2.5f, Mathf.Cos(angle) * 9f);
                shoals[i].rotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(angle) * 12f, 0, -Mathf.Sin(angle) * 9f));
            }
            float seconds = now - pingTime;
            if (seconds < 1.7f) sweep.localScale = Vector3.one * Mathf.Max(0.08f, seconds * 25f);
            else if (sweep.gameObject.activeSelf) sweep.gameObject.SetActive(false);
        }
    }
}
