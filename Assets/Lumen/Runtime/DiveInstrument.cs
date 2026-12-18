using UnityEngine;

namespace Lumen
{
    public sealed class DiveInstrument : MonoBehaviour
    {
        enum Instrument { Sampler, Dock }
        [SerializeField] Instrument instrument = Instrument.Sampler;
        Transform core, lockRing;
        MeshRenderer coreRenderer;
        Material available, dormant;

        internal void Assemble(DiveArt art, Material color)
        {
            available = color;
            dormant = art.metal;
            if (instrument == Instrument.Dock) AssembleDock(art);
            else AssembleSampler(art);
        }

        void AssembleSampler(DiveArt art)
        {
            lockRing = DiveArt.Group(transform, "Магнитный каркас", Vector3.zero);
            DiveArt.Ring(lockRing, "Защитная рамка", Vector3.zero, new Vector2(0.82f, 0.82f), 0.12f, art.yellow, 6);
            DiveArt.Ring(lockRing, "Индикатор образца", Vector3.zero, new Vector2(0.65f, 0.65f), 0.045f, available, 6);
            core = DiveArt.Shape(transform, "Минеральная капсула", PrimitiveType.Sphere, Vector3.zero,
                new Vector3(0.65f, 0.92f, 0.65f), available).transform;
            coreRenderer = core.GetComponent<MeshRenderer>();
            DiveArt.Box(transform, "Оповещатель образца", new Vector3(0, -0.57f, 0), new Vector3(0.65f, 0.18f, 0.56f), art.dark);
        }

        void AssembleDock(DiveArt art)
        {
            DiveArt.Ring(transform, "Стыковочное кольцо", new Vector3(0f, 0f, -3.1f), new Vector2(3.05f, 2.92f), 0.28f, art.metal, 10);
            DiveArt.Ring(transform, "Маяк дока", new Vector3(0f, 0f, -3.02f), new Vector2(2.85f, 2.72f), 0.11f, art.cyan, 10);
            for (int i = -1; i <= 1; i += 2)
            {
                var foot = new Vector3(i * 3.34f, -13f, -3.08f);
                var top = new Vector3(i * 2.76f, 1.8f, -3.08f);
                DiveArt.Beam(transform, "Ноги модуля", foot, top, 0.66f, art.metal);
                DiveArt.Box(transform, "Табло модуля", top, new Vector3(0.55f, 0.40f, 0.5f), art.cyan);
                DiveArt.Beam(transform, "Раскос", top + Vector3.down * 4f, foot + new Vector3(0f, 0f, 4f), 0.32f, art.rust);
            }
        }

        internal void Show(bool stored, bool echo, float now, Vector3 eye)
        {
            if (core == null) return;
            core.gameObject.SetActive(!stored);
            lockRing.gameObject.SetActive(!stored);
            if (stored) return;
            coreRenderer.sharedMaterial = available;
            core.localPosition = Vector3.up * (0.13f * Mathf.Sin(now * 2.2f));
            Vector3 direction = transform.position - eye;
            if (direction.sqrMagnitude > 0.01f)
                lockRing.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0, 0, now * 19f);
            lockRing.localScale = Vector3.one * (echo ? 1.22f + 0.19f * Mathf.Sin(now * 4.5f) : 1f);
            if (!echo && direction.sqrMagnitude > 1800f) coreRenderer.sharedMaterial = dormant;
        }
    }
}
