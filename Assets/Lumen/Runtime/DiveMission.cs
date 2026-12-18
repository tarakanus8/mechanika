using System;

namespace Lumen
{
    public enum DiveState { Ready, Running, Recovered, PowerLost }
    public enum DiveEvent { None, SampleStored, Recovered, PowerLost }

    public sealed class DiveMission
    {
        public const int SampleCount = 3;
        public const float CollectionDuration = 1.65f;
        public const float SonarDuration = 18f;
        public const float SonarCooldown = 5f;
        public const float SonarCost = 2.5f;
        int activeTarget = -1;
        int samples;
        float held;

        public DiveState State { get; private set; }
        public float Energy { get; private set; } = 100f;
        public float EchoLeft { get; private set; }
        public float Cooldown { get; private set; }
        public float Collection => Math.Min(1f, held / CollectionDuration);
        public int Stored { get; private set; }
        public bool CanDock => Stored == SampleCount;
        public bool HasSample(int sample) => sample >= 0 && sample < SampleCount && (samples & (1 << sample)) != 0;

        public void Launch()
        {
            State = DiveState.Running;
            Energy = 100f;
            EchoLeft = Cooldown = held = 0f;
            activeTarget = -1;
            samples = Stored = 0;
        }

        public bool Pulse()
        {
            if (State != DiveState.Running || Cooldown > 0f || Energy <= SonarCost) return false;
            Energy -= SonarCost;
            EchoLeft = SonarDuration;
            Cooldown = SonarCooldown;
            return true;
        }

        public DiveEvent Step(float seconds, float thrust, float ballast, int target, bool holding, bool nearDock)
        {
            if (State != DiveState.Running || seconds <= 0f) return DiveEvent.None;
            float usage = 0.125f + 0.24f * Math.Min(1f, Math.Abs(thrust)) + 0.15f * Math.Min(1f, Math.Abs(ballast));
            Energy = Math.Max(0f, Energy - usage * seconds);
            EchoLeft = Math.Max(0f, EchoLeft - seconds);
            Cooldown = Math.Max(0f, Cooldown - seconds);
            if (Energy == 0f)
            {
                State = DiveState.PowerLost;
                return DiveEvent.PowerLost;
            }

            if (CanDock && nearDock && holding)
            {
                State = DiveState.Recovered;
                return DiveEvent.Recovered;
            }

            bool collecting = holding && target >= 0 && target < SampleCount && !HasSample(target);
            if (!collecting || activeTarget != target) held = 0f;
            activeTarget = collecting ? target : -1;
            if (!collecting) return DiveEvent.None;

            held += seconds;
            if (held < CollectionDuration) return DiveEvent.None;
            samples |= 1 << target;
            Stored++;
            activeTarget = -1;
            held = 0f;
            return DiveEvent.SampleStored;
        }
    }
}
