using System;
using System.IO.MemoryMappedFiles;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Lumen
{
    public struct MotionAngles
    {
        public const float MaxAngle = 9f;
        public const float Slew = 24f;
        public float Pitch { get; private set; }
        public float Roll { get; private set; }

        public void Step(float dt, bool active, float forwardAcceleration, float verticalSpeed, float yawRate, float currentJitter, float collisionPitch, float collisionRoll)
        {
            float pitch = active ? -forwardAcceleration * 1.8f - verticalSpeed * 1.15f + currentJitter * 0.6f + collisionPitch : 0f;
            float roll = active ? -yawRate * 0.19f + currentJitter * 0.85f + collisionRoll : 0f;
            float step = Mathf.Max(0f, dt) * Slew;
            Pitch = Mathf.MoveTowards(Pitch, Mathf.Clamp(pitch, -MaxAngle, MaxAngle), step);
            Roll = Mathf.MoveTowards(Roll, Mathf.Clamp(roll, -MaxAngle, MaxAngle), step);
        }
    }

    sealed class PlatformChannel : IDisposable
    {
        const string MapName = "2DOFMemoryDataGrabber";
        readonly double[] packet = new double[6];
        MemoryMappedFile map;
        MemoryMappedViewAccessor view;
        bool inaccessible;

        public bool Enabled { get; private set; }
        public static bool Available => Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer;
        public string Status => !Available ? "требуется Windows" : inaccessible ? "канал недоступен" : view != null ? "канал открыт" : Enabled ? "запуск" : "выкл";

        public void Toggle()
        {
            if (Enabled) { Dispose(); return; }
            if (!Available) return;
            Enabled = true;
            inaccessible = false;
        }

        public static void FillPacket(double[] frame, MotionAngles angles, Vector3 velocity)
        {
            frame[0] = angles.Pitch;
            frame[1] = 0d;
            frame[2] = angles.Roll;
            frame[3] = velocity.x;
            frame[4] = velocity.y;
            frame[5] = velocity.z;
        }

        public void Send(MotionAngles angles, Vector3 velocity)
        {
            if (!Enabled || inaccessible) return;
            try
            {
                if (view == null)
                {
                    map = MemoryMappedFile.CreateOrOpen(MapName, sizeof(double) * packet.Length);
                    view = map.CreateViewAccessor();
                }
                FillPacket(packet, angles, velocity);
                view.WriteArray(0, packet, 0, packet.Length);
            }
            catch (Exception error)
            {
                Release();
                inaccessible = true;
                Debug.LogWarning("Lumen 2-DOF: " + error.Message);
            }
        }

        public void Dispose()
        {
            Enabled = false;
            inaccessible = false;
            Release();
        }

        void Release()
        {
            if (view != null)
            {
                try
                {
                    Array.Clear(packet, 0, packet.Length);
                    view.WriteArray(0, packet, 0, packet.Length);
                }
                catch (Exception) { }
                view.Dispose();
                view = null;
            }
            map?.Dispose();
            map = null;
        }
    }

    struct DriveActivation
    {
        int thrust, ballast;

        public (bool Thrust, int Vertical) Step(float drive, float depth)
        {
            int oldThrust = thrust, oldBallast = ballast;
            thrust = Direction(drive, thrust);
            ballast = Direction(depth, ballast);
            return (thrust != 0 && thrust != oldThrust, ballast != oldBallast ? ballast : 0);
        }

        static int Direction(float input, int previous) => input >= 0.32f ? 1 : input <= -0.32f ? -1 : Mathf.Abs(input) <= 0.16f ? 0 : previous;
    }

    sealed class VestChannel : IDisposable
    {
        public enum Pattern { Silence, Echo, Sample, Bump, Dock, Thrust, Rise, Sink }
        struct Effect
        {
            public float Elapsed, Strength;
            public int Side;
        }

        const string Endpoint = "ws://127.0.0.1:15881/v2/feedbacks?app_id=com.lumen.bathyscaphe&app_name=Lumen";
        readonly StringBuilder json = new StringBuilder(800);
        readonly Effect[] effects = new Effect[(int)Pattern.Sink + 1];
        readonly int[] front = new int[8], back = new int[8], motors = new int[8];
        CancellationTokenSource source;
        Task worker;
        string next;
        volatile bool connected;
        float nextFrame;
        bool frontOn, backOn;

        public bool Enabled => source != null;
        public bool Connected => connected;
        public string Status => !Enabled ? "выкл" : Connected ? "Player на связи" : "поиск Player";

        public void Toggle()
        {
            if (Enabled) { Dispose(); return; }
            if (worker != null && !worker.IsCompleted) return;
            source = new CancellationTokenSource();
            CancellationToken token = source.Token;
            worker = Task.Run(() => Transmit(token));
        }

        public void Play(Pattern effect, int position = 0, float intensity = 1f)
        {
            if (!Enabled || !Connected || effect == Pattern.Silence) return;
            if (effect == Pattern.Dock) Array.Clear(effects, 0, effects.Length);
            if (effect == Pattern.Rise) effects[(int)Pattern.Sink] = default;
            if (effect == Pattern.Sink) effects[(int)Pattern.Rise] = default;
            effects[(int)effect] = new Effect { Side = position, Strength = Mathf.Clamp01(intensity) };
            nextFrame = 0f;
        }

        public void Quiet()
        {
            Array.Clear(effects, 0, effects.Length);
            Interlocked.Exchange(ref next, null);
            if (!Connected) return;
            Array.Clear(front, 0, front.Length);
            Array.Clear(back, 0, back.Length);
            QueueFrame();
        }

        public void Tick(float dt)
        {
            if (!Enabled) return;
            nextFrame -= dt;
            bool emit = nextFrame <= 0f;
            if (emit)
            {
                nextFrame = 0.045f;
                Array.Clear(front, 0, front.Length);
                Array.Clear(back, 0, back.Length);
            }
            for (int i = 1; i < effects.Length; i++)
            {
                ref var effect = ref effects[i];
                if (effect.Strength == 0f) continue;
                float elapsed = effect.Elapsed;
                effect.Elapsed += dt;
                if (!emit) continue;
                var pattern = (Pattern)i;
                if (!BuildMotors(pattern, elapsed, effect.Side, effect.Strength, motors))
                {
                    effect = default;
                    continue;
                }
                int[] output = pattern == Pattern.Sample || pattern == Pattern.Dock || pattern == Pattern.Thrust ? back : front;
                for (int motor = 0; motor < output.Length; motor++)
                    output[motor] = Math.Max(output[motor], motors[motor]);
            }
            if (emit && Connected) QueueFrame();
        }

        public static bool BuildMotors(Pattern pattern, float t, int side, float strength, int[] frame)
        {
            Array.Clear(frame, 0, frame.Length);
            float length = pattern switch
            {
                Pattern.Echo => 0.39f, Pattern.Sample => 0.56f, Pattern.Bump => 0.20f,
                Pattern.Dock => 0.82f, Pattern.Thrust => 0.52f, Pattern.Rise => 0.44f,
                Pattern.Sink => 0.70f, _ => 0f
            };
            if (t < 0f || t >= length) return false;
            for (int i = 0; i < frame.Length; i++)
            {
                int row = i / 2;
                bool nearSide = side == 0 || (side < 0 ? i % 2 == 0 : i % 2 == 1);
                float intensity = pattern switch
                {
                    Pattern.Echo when nearSide && (t < 0.085f || t >= 0.24f && t < 0.33f) => 32f,
                    Pattern.Sample when row == 3 - Mathf.Min(3, (int)(t / 0.14f)) => 47f,
                    Pattern.Bump when nearSide => 63f * (1f - t / length),
                    Pattern.Dock when t % 0.28f < 0.11f => 38f + (int)(t / 0.28f) * 9f,
                    Pattern.Thrust when row >= 2 => 42f * Mathf.Min(1f, 0.20f + t * 5f) * (1f - t / length),
                    Pattern.Rise when t < 0.12f && row >= 2 => 32f,
                    Pattern.Rise when t >= 0.24f && t < 0.40f && row < 2 => 49f,
                    Pattern.Sink when t % 0.23f < 0.12f && (int)(t / 0.23f) == Math.Max(0, row - 1) => 45f - (int)(t / 0.23f) * 5f,
                    _ => 0f
                };
                frame[i] = Mathf.RoundToInt(intensity * Mathf.Clamp01(strength));
            }
            return true;
        }

        void QueueFrame()
        {
            json.Clear();
            json.Append("{\"Submit\":[");
            bool sent = AppendPosition("VestFront", front, ref frontOn, false);
            sent |= AppendPosition("VestBack", back, ref backOn, sent);
            if (!sent) return;
            json.Append("]}");
            Interlocked.Exchange(ref next, json.ToString());
        }

        bool AppendPosition(string position, int[] output, ref bool wasOn, bool comma)
        {
            bool on = Array.Exists(output, intensity => intensity > 0);
            if (!on && !wasOn) return false;
            wasOn = on;
            if (comma) json.Append(',');
            if (!on)
            {
                json.Append("{\"Type\":\"turnOff\",\"Key\":\"lumen_").Append(position).Append("\"}");
                return true;
            }
            json.Append("{\"Type\":\"frame\",\"Key\":\"lumen_").Append(position)
                .Append("\",\"Frame\":{\"Position\":\"").Append(position).Append("\",\"PathPoints\":[],\"DotPoints\":[");
            bool first = true;
            for (int i = 0; i < output.Length; i++)
            {
                if (output[i] == 0) continue;
                if (!first) json.Append(',');
                first = false;
                json.Append("{\"Index\":").Append(i).Append(",\"Intensity\":").Append(output[i]).Append('}');
            }
            json.Append("],\"DurationMillis\":100}}");
            return true;
        }

        async Task Transmit(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    using (var socket = new ClientWebSocket())
                    using (var attempt = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        attempt.CancelAfter(2000);
                        await socket.ConnectAsync(new Uri(Endpoint), attempt.Token);
                        connected = true;
                        var incoming = ReadStatus(socket, token);
                        while (!incoming.IsCompleted && socket.State == WebSocketState.Open && !token.IsCancellationRequested)
                        {
                            string message = Interlocked.Exchange(ref next, null);
                            if (message == null) { await Task.Delay(14, token); continue; }
                            await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(message)), WebSocketMessageType.Text, true, token);
                        }
                    }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
                catch (OperationCanceledException) { }
                catch (WebSocketException) { }
                finally
                {
                    connected = false;
                    Interlocked.Exchange(ref next, null);
                }
                try { await Task.Delay(2800, token); }
                catch (OperationCanceledException) { break; }
            }
        }

        static async Task ReadStatus(ClientWebSocket socket, CancellationToken token)
        {
            var bytes = new ArraySegment<byte>(new byte[4096]);
            try
            {
                while (!token.IsCancellationRequested && socket.State == WebSocketState.Open)
                {
                    var message = await socket.ReceiveAsync(bytes, token);
                    if (message.MessageType == WebSocketMessageType.Close) return;
                }
            }
            catch (OperationCanceledException) { }
            catch (WebSocketException) { }
            catch (ObjectDisposedException) { }
        }

        public void Dispose()
        {
            Quiet();
            if (source == null) return;
            source.Cancel();
            source.Dispose();
            source = null;
        }
    }
}
