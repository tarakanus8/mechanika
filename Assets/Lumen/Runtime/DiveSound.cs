using System;
using UnityEngine;

namespace Lumen
{
    sealed class DiveSound : IDisposable
    {
        const int Rate = 24000;
        readonly AudioClip pulse, sample, dock, impact, failure, rumble, water;
        readonly AudioClip thrust, rise, sink, manipulator, lowCharge;
        readonly AudioSource bed, ambient, speaker;

        public DiveSound(Transform listener)
        {
            speaker = listener.gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            pulse = Build("Активный сонар", 0.58f, (t, p) => (Mathf.Sin(t * (980f - p * 420f) * 2f * Mathf.PI) + Mathf.Sin(t * 340f * 2f * Mathf.PI) * 0.27f) * Mathf.Exp(-p * 5.3f));
            sample = Notes("Фиксатор образца", 380f, 570f, 760f);
            dock = Notes("Стыковка", 380f, 480f, 640f, 960f);
            failure = Notes("Разряд", 440f, 335f);
            impact = Build("Касание обшивки", 0.29f, (t, p) => (Mathf.Sin(t * 87f * 2f * Mathf.PI) * 0.8f + Mathf.Sin(t * 163f * 2f * Mathf.PI) * 0.18f) * (1f - p) * (1f - p));
            rumble = Build("Двигатель и насосы", 4f, (t, _) => Mathf.Sin(t * 63f * 2f * Mathf.PI) * 0.42f + Mathf.Sin(t * 89.5f * 2f * Mathf.PI) * 0.24f + Mathf.Sin(t * 35f * 2f * Mathf.PI) * 0.20f, false);
            water = Build("Подводный фон", 8f, (t, _) =>
            {
                float swell = 0.5f + Tone(t, 0.25f) * 0.20f + Tone(t, 0.625f) * 0.14f;
                float wash = Tone(t, 83.125f) * Tone(t, 127.75f) + Tone(t, 34.375f) * 0.70f + Tone(t, 59.875f) * 0.34f;
                return wash * swell * 0.31f;
            }, false);
            thrust = Build("Раскрутка винта", 0.56f, (t, p) =>
                (Chirp(t, p, 43f, 138f) * 0.63f + Chirp(t, p, 86f, 276f) * 0.21f) * Mathf.Sin(Mathf.PI * p));
            rise = Build("Продувка балласта", 0.59f, (t, p) =>
                (Chirp(t, p, 275f, 780f) * 0.45f + Tone(t, 643f) * Tone(t, 1117f) * 0.23f) * (0.63f + Tone(t, 14f) * 0.35f) * (1f - p));
            sink = Build("Приём воды в балласт", 0.67f, (t, p) =>
                (Chirp(t, p, 222f, 82f) * 0.57f + Tone(t, 367f) * Tone(t, 917f) * 0.21f) * (0.65f + Tone(t, 7.3f) * 0.31f) * (1f - p));
            manipulator = Build("Мотор манипулятора", 0.38f, (t, p) =>
                (Chirp(t, p, 290f, 390f) * 0.35f + Tone(t, 147f) * 0.32f) * (0.66f + Tone(t, 19.5f) * 0.27f) * (1f - p));
            lowCharge = Notes("Резерв батареи", 660f, 490f, 490f);
            bed = Loop(listener, rumble, 0.037f);
            ambient = Loop(listener, water, 0.17f);
        }

        public void Motor(float input, float vertical, float dt)
        {
            float blend = 1f - Mathf.Exp(-dt * 5f);
            bed.volume = Mathf.Lerp(bed.volume, 0.032f + Mathf.Abs(input) * 0.09f + Mathf.Abs(vertical) * 0.025f, blend);
            bed.pitch = Mathf.Lerp(bed.pitch, 1f + Mathf.Abs(input) * 0.38f, blend);
            ambient.volume = Mathf.Lerp(ambient.volume, 0.17f + Mathf.Abs(vertical) * 0.095f, blend);
        }

        public void StartThrust() => speaker.PlayOneShot(thrust, 0.30f);
        public void Ballast(bool ascending) => speaker.PlayOneShot(ascending ? rise : sink, 0.31f);
        public void Grab() => speaker.PlayOneShot(manipulator, 0.29f);
        public void LowCharge() => speaker.PlayOneShot(lowCharge, 0.31f);
        public void Ping() => speaker.PlayOneShot(pulse, 0.35f);
        public void Lock() => speaker.PlayOneShot(sample, 0.31f);
        public void Arrival(bool arrived) => speaker.PlayOneShot(arrived ? dock : failure, 0.34f);
        public void Contact(float force) => speaker.PlayOneShot(impact, force * 0.36f);

        static AudioSource Loop(Transform listener, AudioClip clip, float volume)
        {
            var source = listener.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.clip = clip;
            source.volume = volume;
            source.Play();
            return source;
        }

        static float Tone(float t, float hz) => Mathf.Sin(2f * Mathf.PI * t * hz);
        static float Chirp(float t, float progress, float start, float end) => Tone(t, start + (end - start) * progress * 0.5f);

        static AudioClip Notes(string title, params float[] notes) => Build(title, notes.Length * 0.17f, (time, _) =>
        {
            int segment = Mathf.Min(notes.Length - 1, Mathf.FloorToInt(time / 0.17f));
            float local = time - segment * 0.17f;
            float envelope = Mathf.Clamp01(local / 0.012f) * Mathf.Clamp01((0.155f - local) / 0.048f);
            return Mathf.Sin(local * notes[segment] * 2f * Mathf.PI) * envelope;
        });

        static AudioClip Build(string title, float seconds, Func<float, float, float> value, bool soften = true)
        {
            var buffer = new float[Mathf.RoundToInt(seconds * Rate)];
            for (int i = 0; i < buffer.Length; i++)
            {
                float time = (float)i / Rate;
                float envelope = soften ? Mathf.Clamp01(time / 0.013f) * Mathf.Clamp01((seconds - time) / 0.036f) : 1f;
                buffer[i] = value(time, time / seconds) * envelope * 0.72f;
            }
            var clip = AudioClip.Create(title, buffer.Length, 1, Rate, false);
            clip.SetData(buffer, 0);
            return clip;
        }

        public void Dispose()
        {
            bed.Stop();
            ambient.Stop();
            speaker.Stop();
            foreach (var clip in new[] { pulse, sample, dock, impact, failure, rumble, water, thrust, rise, sink, manipulator, lowCharge })
                UnityEngine.Object.Destroy(clip);
        }
    }
}
