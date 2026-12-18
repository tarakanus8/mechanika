using UnityEngine;

namespace Lumen
{
    public sealed class LumenGame : MonoBehaviour
    {
        const float CastRadius = 0.53f;
        readonly DiveMission mission = new DiveMission();
        readonly PlatformChannel platform = new PlatformChannel();
        readonly VestChannel vest = new VestChannel();
        MotionAngles cues;
        DriveActivation driveActivation;
        DiveArt art;
        DiveWorld world;
        DiveDisplay display;
        DiveSound audioBed;
        DiveControls controls;
        DiveBindingMenu bindingMenu;
        DiveHeadset headset;
        Transform vessel;
        Vector3 velocity;
        float heading, yawRate, foreAccel, jitter, pitchKick, rollKick;
        float lastHit = -2f, nextDisplay, noticeEnds;
        string notice;
        int menuRow, inReach = -1;
        bool paused, focused, diagnostics, nearDock, lowChargeHeard;
        bool CanPilot => mission.State == DiveState.Running && !paused && focused;

        void Awake()
        {
            controls = new DiveControls();
            bindingMenu = new DiveBindingMenu(controls);
            art = new DiveArt();
            world = new DiveWorld(transform, art);
            vessel = DiveArt.Group(transform, "Пилотируемый батискаф Л-17", DiveWorld.DockPoint);
            art.BuildCockpit(vessel);
            var eyes = DiveArt.Group(vessel, "Посадка пилота", Vector3.zero);
            eyes.gameObject.tag = "MainCamera";
            var camera = eyes.gameObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RenderSettings.fogColor;
            camera.nearClipPlane = 0.055f;
            camera.farClipPlane = 160f;
            camera.fieldOfView = 63f;
            camera.allowHDR = false;
            eyes.gameObject.AddComponent<AudioListener>();
            headset = eyes.gameObject.AddComponent<DiveHeadset>();
            audioBed = new DiveSound(eyes);
            display = new DiveDisplay(vessel);
            Physics.SyncTransforms();
            focused = Application.isFocused;
            RefreshMenu();
        }

        void Update()
        {
            if (controls == null) return;
            float dt = Time.unscaledDeltaTime;
            controls.Tick(dt);
            if (focused && !bindingMenu.Visible && controls.Recenter) headset.Recenter();
            if (focused && !bindingMenu.Visible && controls.Telemetry) diagnostics = !diagnostics;
            if (CanPilot)
            {
                if (controls.Pause) Pause();
                else if (controls.Scan && mission.Pulse())
                {
                    audioBed.Ping();
                    world.Pulse(vessel.position, Time.time);
                    Vector3 echo = mission.CanDock ? DiveWorld.DockPoint : DiveWorld.Sites[ClosestSample()];
                    float angle = RelativeBearing(echo);
                    vest.Play(VestChannel.Pattern.Echo, Mathf.Abs(angle) < 10f ? 0 : (int)Mathf.Sign(angle));
                }
            }
            else if (focused && bindingMenu.Visible) bindingMenu.Tick(dt);
            else if (focused) ReadMenu();

            float thrust = CanPilot ? controls.Thrust : 0f;
            float ballast = CanPilot ? controls.Ballast : 0f;
            if (CanPilot) DriveFeedback(thrust, ballast);
            cues.Step(dt, CanPilot, foreAccel, velocity.y, yawRate, jitter, pitchKick, rollKick);
            Vector3 platformVelocity = CanPilot ? velocity * 0.48f : Vector3.zero;
            if (focused) platform.Send(cues, platformVelocity);
            vest.Tick(dt);
            audioBed.Motor(thrust, ballast, dt);
            float now = Time.unscaledTime;
            if (now < nextDisplay) return;
            nextDisplay = now + 0.075f;
            if (CanPilot) RefreshInstruments();
            else RefreshMenu();
        }

        void DriveFeedback(float thrust, float ballast)
        {
            var activation = driveActivation.Step(thrust, ballast);
            if (activation.Thrust)
            {
                audioBed.StartThrust();
                vest.Play(VestChannel.Pattern.Thrust);
            }
            if (activation.Vertical != 0)
            {
                bool ascend = activation.Vertical > 0;
                audioBed.Ballast(ascend);
                vest.Play(ascend ? VestChannel.Pattern.Rise : VestChannel.Pattern.Sink);
            }
        }

        void FixedUpdate()
        {
            if (!CanPilot) return;
            float dt = Time.fixedDeltaTime;
            Integrate(dt);
            inReach = ReachableSample();
            nearDock = (vessel.position - DiveWorld.DockPoint).sqrMagnitude <= 15.21f && velocity.magnitude <= 1.35f;
            float previousCollection = mission.Collection;
            switch (mission.Step(dt, controls.Thrust, controls.Ballast, inReach, controls.Collect, nearDock))
            {
                case DiveEvent.SampleStored:
                    audioBed.Lock();
                    vest.Play(VestChannel.Pattern.Sample);
                    notice = mission.CanDock ? "Трюм заполнен · курс на док" : "Образец в трюме";
                    noticeEnds = Time.unscaledTime + 2.1f;
                    break;
                case DiveEvent.Recovered:
                case DiveEvent.PowerLost:
                    bool arrived = mission.State == DiveState.Recovered;
                    audioBed.Arrival(arrived);
                    if (arrived) vest.Play(VestChannel.Pattern.Dock);
                    else vest.Quiet();
                    velocity = Vector3.zero;
                    menuRow = 0;
                    nextDisplay = 0f;
                    break;
            }
            if (previousCollection <= 0f && mission.Collection > 0f) audioBed.Grab();
            if (!lowChargeHeard && mission.State == DiveState.Running && mission.Energy <= 18f)
            {
                lowChargeHeard = true;
                audioBed.LowCharge();
            }
        }

        void Integrate(float dt)
        {
            Vector3 position = vessel.position;
            yawRate = Mathf.MoveTowards(yawRate, controls.Helm * 43f, dt * 75f);
            heading = Mathf.Repeat(heading + yawRate * dt, 360f);
            Quaternion level = Quaternion.Euler(0, heading, 0);
            Vector3 forward = level * Vector3.forward;
            Vector3 lateral = level * Vector3.right;
            float lastSpeed = Vector3.Dot(velocity, forward);
            float current = Pressure(position);
            jitter = Mathf.Sin(Time.time * 17f + position.z * 0.23f) * current;
            var drift = new Vector3(Mathf.Sin(Time.time * 0.69f + position.z * 0.04f), 0.19f * jitter, Mathf.Cos(Time.time * 0.58f));
            float thrust = controls.Thrust;
            Vector3 wish = forward * thrust * (thrust < 0f ? 4.65f : 8.3f)
                + Vector3.up * (controls.Ballast * 3.65f) + drift * (0.15f + current * 0.63f);
            velocity = Vector3.MoveTowards(velocity, wish, dt * (thrust != 0f ? 5.3f : 7.15f));
            foreAccel = Mathf.Lerp(foreAccel, (Vector3.Dot(velocity, forward) - lastSpeed) / dt, dt * 6f);
            pitchKick = Mathf.MoveTowards(pitchKick, 0, dt * 17f);
            rollKick = Mathf.MoveTowards(rollKick, 0, dt * 17f);

            Vector3 shift = velocity * dt;
            if (shift.sqrMagnitude > 0.000001f && Physics.SphereCast(position, CastRadius, shift.normalized,
                    out var hit, shift.magnitude + 0.06f, 1 << DiveWorld.CollisionLayer, QueryTriggerInteraction.Ignore))
            {
                float contact = Mathf.Max(0f, -Vector3.Dot(velocity, hit.normal));
                Impact(hit.normal, contact, forward, lateral);
                Vector3 toContact = shift.normalized * Mathf.Min(shift.magnitude, Mathf.Max(0f, hit.distance - 0.045f));
                Vector3 slide = Vector3.ProjectOnPlane(shift - toContact, hit.normal);
                position += toContact + slide;
                velocity = Vector3.ProjectOnPlane(velocity, hit.normal) * 0.64f + hit.normal * (contact * 0.14f);
            }
            else position += shift;
            Vector3 bounded = new Vector3(Mathf.Clamp(position.x, -55f, 55f), Mathf.Clamp(position.y, 3.4f, 35f), Mathf.Clamp(position.z, -22f, 101f));
            Vector3 correction = bounded - position;
            if (correction.sqrMagnitude > 0.000001f)
            {
                Vector3 normal = correction.normalized;
                Impact(normal, Mathf.Max(0f, -Vector3.Dot(velocity, normal)), forward, lateral);
                velocity = Vector3.ProjectOnPlane(velocity, normal) * 0.72f;
            }
            float visualPitch = -velocity.y * 1.16f - foreAccel * 0.18f;
            float visualRoll = -yawRate * 0.098f + jitter * 0.32f;
            vessel.SetPositionAndRotation(bounded, Quaternion.Euler(visualPitch, heading, visualRoll));
        }

        static float Pressure(Vector3 position)
        {
            float vent = Vector3.Distance(position, new Vector3(-38f, 9f, 25f));
            float ridge = Vector3.Distance(position, new Vector3(-10f, 24f, 78f));
            return 1f - Mathf.InverseLerp(6f, 21f, Mathf.Min(vent, ridge));
        }

        void Impact(Vector3 normal, float magnitude, Vector3 forward, Vector3 right)
        {
            if (magnitude < 0.75f || Time.time < lastHit + 0.48f) return;
            lastHit = Time.time;
            float a = Mathf.Clamp01(magnitude / 6f);
            pitchKick = Vector3.Dot(normal, forward) * a * 4.5f;
            rollKick = Vector3.Dot(normal, right) * a * 4.5f;
            float side = -Vector3.Dot(normal, right);
            audioBed.Contact(a);
            vest.Play(VestChannel.Pattern.Bump, Mathf.Abs(side) < 0.26f ? 0 : (int)Mathf.Sign(side), Mathf.Lerp(0.48f, 1f, a));
        }

        void LateUpdate()
        {
            if (vessel == null) return;
            world.Animate(mission, vessel.position, Time.time);
            Shader.SetGlobalVector("_LumenEye", vessel.position);
            Shader.SetGlobalVector("_LumenForward", vessel.forward);
        }

        int ReachableSample()
        {
            if (velocity.magnitude > 1.55f) return -1;
            float closest = 5.5f;
            int candidate = -1;
            for (int i = 0; i < DiveWorld.Sites.Length; i++)
            {
                if (mission.HasSample(i)) continue;
                Vector3 direction = DiveWorld.Sites[i] - vessel.position;
                float distance = direction.magnitude;
                if (distance > closest || (distance > 0.7f && Vector3.Dot(vessel.forward, direction / distance) < 0.73f)) continue;
                if (distance > 0.5f && Physics.Raycast(vessel.position, direction.normalized, distance - 0.35f, 1 << DiveWorld.CollisionLayer)) continue;
                closest = distance;
                candidate = i;
            }
            return candidate;
        }

        int ClosestSample()
        {
            int nearest = 0;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < DiveWorld.Sites.Length; i++)
            {
                if (mission.HasSample(i)) continue;
                float ds = (DiveWorld.Sites[i] - vessel.position).sqrMagnitude;
                if (ds >= distance) continue;
                nearest = i;
                distance = ds;
            }
            return nearest;
        }

        float RelativeBearing(Vector3 point)
        {
            Vector3 delta = point - vessel.position;
            return Mathf.DeltaAngle(heading, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg);
        }

        void RefreshInstruments()
        {
            bool returnHome = mission.CanDock;
            int index = inReach >= 0 ? inReach : ClosestSample();
            Vector3 point = returnHome ? DiveWorld.DockPoint : DiveWorld.Sites[index];
            float distance = Vector3.Distance(point, vessel.position);
            float relativeDepth = point.y - vessel.position.y;
            string target = returnHome ? "Возвратный док" : DiveWorld.Names[index];
            string sonarKey = controls.Shortcut(DiveAction.Sonar);
            string manipulator = controls.Shortcut(DiveAction.Collect);
            string note;
            bool unseen = !returnHome && inReach < 0 && distance > 29f && mission.EchoLeft == 0f;
            if (unseen) target = "Тишина в эфире";
            if (Time.unscaledTime < noticeEnds) note = notice;
            else if (returnHome && nearDock) note = $"{manipulator} · зафиксировать стыковку";
            else if (inReach >= 0) note = mission.Collection > 0 ? $"Манипулятор · {mission.Collection:P0}" : $"Удерживай {manipulator} для захвата";
            else if (unseen) note = $"{sonarKey} · поиск по отражённому сигналу";
            else if (!returnHome && distance < 5.5f) note = "Держи образец в прицеле и сбрось ход";
            else
            {
                float angle = RelativeBearing(point);
                string turn = Mathf.Abs(angle) < 8f ? "↑ курс верный" : $"{(angle < 0 ? "←" : "→")} {Mathf.RoundToInt(Mathf.Abs(angle))}°";
                string depth = Mathf.Abs(relativeDepth) < 1f ? "уровень" : $"{(relativeDepth > 0 ? "↑" : "↓")} {Mathf.RoundToInt(Mathf.Abs(relativeDepth))} м";
                note = $"{turn}  ·  {distance:0} м  ·  {depth}";
            }
            string feed = diagnostics ? $"Тангаж {cues.Pitch:+0.0;-0.0;0.0}°   Крен {cues.Roll:+0.0;-0.0;0.0}°   Ход {velocity.magnitude:0.0} м/с   ·   {vest.Status}" : "";
            display.Navigation(mission, DiveWorld.SurfaceY - vessel.position.y, target, note, (returnHome && nearDock) || inReach >= 0, feed, sonarKey);
        }

        void RefreshMenu()
        {
            if (bindingMenu.Visible) { bindingMenu.Draw(display); return; }
            string title = "ЛЮМЕН";
            string caption = "Котловина Пелагея · собери три образца и вернись к доку";
            string action = "Начать погружение";
            if (paused)
            {
                title = "ДРЕЙФ";
                caption = $"Пауза  ·  В трюме {mission.Stored} из 3  ·  Заряд {Mathf.CeilToInt(mission.Energy)}%";
                action = "Продолжить погружение";
            }
            else if (mission.State == DiveState.Recovered)
            {
                title = "НА БАЗЕ";
                caption = $"Все образцы доставлены  ·  Остаток заряда {Mathf.CeilToInt(mission.Energy)}%";
                action = "Новое погружение";
            }
            else if (mission.State == DiveState.PowerLost)
            {
                title = "РАЗРЯД";
                caption = $"Резерв исчерпан  ·  В трюме {mission.Stored} из 3 образцов";
                action = "Повторить погружение";
            }
            var items = paused
                ? new[] { action, "Управление · привязки", "OpenXR  ·  " + headset.Status, "2-DOF  ·  " + platform.Status, "bHaptics  ·  " + vest.Status, "Начать заново" }
                : new[] { action, "Управление · привязки", "OpenXR  ·  " + headset.Status, "2-DOF  ·  " + platform.Status, "bHaptics  ·  " + vest.Status };
            display.Menu(title, caption, items, menuRow);
        }

        void ReadMenu()
        {
            if (paused && controls.MenuBack) { paused = false; nextDisplay = 0f; return; }
            int count = paused ? 6 : 5;
            if (controls.Up) menuRow = (menuRow + count - 1) % count;
            if (controls.Down) menuRow = (menuRow + 1) % count;
            if (!controls.Confirm) return;
            switch (menuRow)
            {
                case 0:
                    if (paused) paused = false;
                    else Launch();
                    break;
                case 1: bindingMenu.Open(); break;
                case 2: headset.Toggle(); break;
                case 3: platform.Toggle(); break;
                case 4: vest.Toggle(); break;
                case 5: Launch(); break;
            }
            nextDisplay = 0f;
        }

        void Launch()
        {
            mission.Launch();
            paused = false;
            lowChargeHeard = false;
            driveActivation = default;
            vest.Quiet();
            velocity = Vector3.zero;
            heading = yawRate = foreAccel = jitter = pitchKick = rollKick = 0f;
            menuRow = 0;
            inReach = -1;
            nearDock = false;
            noticeEnds = 0f;
            vessel.SetPositionAndRotation(DiveWorld.DockPoint, Quaternion.identity);
            headset.Recenter();
        }

        void Pause()
        {
            paused = true;
            velocity = Vector3.zero;
            menuRow = 0;
            nextDisplay = 0f;
            vest.Quiet();
        }

        void OnApplicationFocus(bool state)
        {
            focused = state;
            if (state || controls == null) return;
            if (mission.State == DiveState.Running) Pause();
            else vest.Quiet();
            cues = default;
            platform.Send(default, Vector3.zero);
        }

        void OnApplicationPause(bool suspended)
        {
            if (suspended && controls != null) OnApplicationFocus(false);
            else if (!suspended) focused = Application.isFocused;
        }

        void OnDestroy()
        {
            controls?.Dispose();
            platform.Dispose();
            vest.Dispose();
            audioBed?.Dispose();
            display?.Release();
            art?.Release();
        }
    }
}
