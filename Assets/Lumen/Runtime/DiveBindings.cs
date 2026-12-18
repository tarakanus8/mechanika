using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Lumen
{
    enum DiveAction
    {
        Helm, HelmLeft, HelmRight, Ahead, Astern, Rise, Sink, Collect, Sonar,
        Confirm, Back, Up, Down, Left, Right, Recenter, Telemetry, Count
    }

    [Serializable]
    sealed class DiveBinding
    {
        public DiveAction action;
        public string path;
        public float rest;
        public float active = 1f;
        public bool invert;

        public float Value(float raw)
        {
            float span = active - rest;
            if (Mathf.Abs(span) < 0.001f || float.IsNaN(span) || float.IsInfinity(span) || float.IsNaN(raw) || float.IsInfinity(raw)) return 0f;
            float normalized = (raw - rest) / span;
            return action == DiveAction.Helm ? Mathf.Clamp(invert ? -normalized : normalized, -1f, 1f) : Mathf.Clamp01(normalized);
        }
    }

    sealed class DiveControls : IDisposable
    {
        [Serializable] sealed class Preset { public List<DiveBinding> bindings; }
        sealed class Bound
        {
            public DiveBinding binding;
            public List<AxisControl> controls = new List<AxisControl>();
        }

        const string PrefsKey = "Lumen.DiveBindings.v1";
        public static readonly string[] Names =
        {
            "Курс · ось руля", "Поворот влево", "Поворот вправо", "Ход вперёд", "Ход назад",
            "Всплытие", "Погружение", "Манипулятор", "Сонар", "Подтвердить", "Назад / пауза",
            "Меню вверх", "Меню вниз", "Меню влево", "Меню вправо", "Центровать VR", "Телеметрия"
        };
        readonly List<Bound> resolved = new List<Bound>();
        readonly float[] values = new float[(int)DiveAction.Count];
        readonly bool[] previous = new bool[(int)DiveAction.Count];
        readonly bool[] down = new bool[(int)DiveAction.Count];
        List<DiveBinding> bindings;
        bool dirty = true;
        float helm;

        public DiveControls()
        {
            bindings = Load();
            InputSystem.onDeviceChange += DeviceChanged;
        }

        public bool Confirm => Pressed(DiveAction.Confirm) || Keyboard.current?.enterKey.wasPressedThisFrame == true;
        public bool MenuBack => Pressed(DiveAction.Back) || Keyboard.current?.escapeKey.wasPressedThisFrame == true;
        public bool Up => Pressed(DiveAction.Up) || Keyboard.current?.upArrowKey.wasPressedThisFrame == true;
        public bool Down => Pressed(DiveAction.Down) || Keyboard.current?.downArrowKey.wasPressedThisFrame == true;
        public bool Adjust => Pressed(DiveAction.Left) || Pressed(DiveAction.Right) ||
            Keyboard.current?.leftArrowKey.wasPressedThisFrame == true || Keyboard.current?.rightArrowKey.wasPressedThisFrame == true;
        public bool Collect => down[(int)DiveAction.Collect];
        public bool Scan => Pressed(DiveAction.Sonar);
        public bool Pause => MenuBack;
        public bool Recenter => Pressed(DiveAction.Recenter);
        public bool Telemetry => Pressed(DiveAction.Telemetry);
        public float Ballast => values[(int)DiveAction.Rise] - values[(int)DiveAction.Sink];
        public float Thrust => values[(int)DiveAction.Ahead] - values[(int)DiveAction.Astern];
        public float Helm => helm;
        public bool SettingsSaved { get; private set; } = true;

        static List<DiveBinding> Factory()
        {
            var defaults = new List<DiveBinding>();
            void Add(DiveAction action, params string[] paths)
            {
                foreach (string path in paths) defaults.Add(new DiveBinding { action = action, path = path });
            }
            const string wheel = "<LumenG29>/";
            const string xrL = "<XRController>{LeftHand}/", xrR = "<XRController>{RightHand}/";
            Add(DiveAction.Helm, "<Gamepad>/leftStick/x", wheel + "steering", xrL + "primary2DAxis/x");
            Add(DiveAction.HelmLeft, "<Keyboard>/a", "<Keyboard>/leftArrow");
            Add(DiveAction.HelmRight, "<Keyboard>/d", "<Keyboard>/rightArrow");
            Add(DiveAction.Ahead, "<Keyboard>/w", "<Gamepad>/rightTrigger", xrR + "trigger");
            Add(DiveAction.Astern, "<Keyboard>/s", "<Gamepad>/leftTrigger", xrL + "trigger");
            defaults.Add(new DiveBinding { action = DiveAction.Ahead, path = wheel + "ahead", rest = 0.98f, active = 0.02f });
            defaults.Add(new DiveBinding { action = DiveAction.Astern, path = wheel + "astern", rest = 0.98f, active = 0.02f });
            Add(DiveAction.Rise, "<Keyboard>/e", "<Gamepad>/rightShoulder", wheel + "rise", xrR + "primaryButton");
            Add(DiveAction.Sink, "<Keyboard>/q", "<Gamepad>/leftShoulder", wheel + "sink", xrL + "primaryButton");
            Add(DiveAction.Collect, "<Keyboard>/space", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Gamepad>/buttonSouth", wheel + "confirm", xrR + "gripPressed");
            Add(DiveAction.Sonar, "<Keyboard>/f", "<Gamepad>/buttonWest", wheel + "sonar", xrL + "gripPressed");
            Add(DiveAction.Confirm, "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Keyboard>/space", "<Gamepad>/buttonSouth", wheel + "confirm", xrR + "gripPressed");
            Add(DiveAction.Back, "<Keyboard>/escape", "<Gamepad>/start", wheel + "cancel", wheel + "menu", xrL + "menuButton");
            Add(DiveAction.Up, "<Keyboard>/upArrow", "<Gamepad>/dpad/up", wheel + "up", xrR + "primary2DAxis/up");
            Add(DiveAction.Down, "<Keyboard>/downArrow", "<Gamepad>/dpad/down", wheel + "down", xrR + "primary2DAxis/down");
            Add(DiveAction.Left, "<Keyboard>/leftArrow", "<Gamepad>/dpad/left", wheel + "left");
            Add(DiveAction.Right, "<Keyboard>/rightArrow", "<Gamepad>/dpad/right", wheel + "right");
            Add(DiveAction.Recenter, "<Keyboard>/c", "<Gamepad>/select", wheel + "recenter");
            Add(DiveAction.Telemetry, "<Keyboard>/f3");
            return defaults;
        }

        static List<DiveBinding> Load()
        {
            try
            {
                string json = PlayerPrefs.GetString(PrefsKey, "");
                if (json.Length != 0)
                {
                    var data = JsonUtility.FromJson<Preset>(json)?.bindings;
                    if (data != null)
                    {
                        data.RemoveAll(b => b == null || b.action < 0 || b.action >= DiveAction.Count || !IsBindingPath(b.path));
                        return data;
                    }
                }
            }
            catch (Exception error) { Debug.LogWarning("Lumen controls: " + error.Message); }
            return Factory();
        }

        static bool IsBindingPath(string path)
        {
            if (string.IsNullOrEmpty(path) || path[0] != '<') return false;
            int layout = path.IndexOf('>');
            int control = path.IndexOf('/', layout + 1);
            return layout > 1 && control > layout && control < path.Length - 1;
        }

        void Save()
        {
            dirty = true;
            try
            {
                PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(new Preset { bindings = bindings }));
                PlayerPrefs.Save();
                SettingsSaved = true;
            }
            catch (Exception error)
            {
                SettingsSaved = false;
                Debug.LogWarning("Lumen controls: " + error.Message);
            }
        }

        public void Reset() { bindings = Factory(); Save(); }

        public void Reset(DiveAction action)
        {
            bindings.RemoveAll(b => b.action == action);
            bindings.AddRange(Factory().FindAll(b => b.action == action));
            Save();
        }

        public List<DiveBinding> Entries(DiveAction action) => bindings.FindAll(b => b.action == action);
        public void Remove(DiveBinding binding) { bindings.Remove(binding); Save(); }
        public void Invert(DiveBinding binding) { binding.invert = !binding.invert; Save(); }

        public void Apply(DiveBinding binding, BindingCapture.Mode mode, InputDevice device)
        {
            bindings.RemoveAll(old => old.action == binding.action &&
                (old.path == binding.path || mode == BindingCapture.Mode.Replace ||
                (mode == BindingCapture.Mode.ReplaceDevice && InputControlPath.TryFindControl<AxisControl>(device, old.path) != null)));
            bindings.Add(binding);
            Save();
        }

        public string Describe(DiveBinding binding)
        {
            Refresh();
            var entry = resolved.Find(b => b.binding == binding);
            if (entry != null && entry.controls.Count > 0)
            {
                var control = entry.controls[0];
                return $"● {control.device.displayName} · {control.displayName}";
            }
            int split = binding.path.IndexOf('>');
            return split > 0 ? $"○ {binding.path.Substring(1, split - 1)} · {binding.path.Substring(split + 1).TrimStart('/')}" : binding.path;
        }

        public string Shortcut(DiveAction action)
        {
            Refresh();
            foreach (var item in resolved)
                if (item.binding.action == action && item.controls.Count > 0)
                    return item.controls[0].shortDisplayName ?? item.controls[0].displayName;
            return "—";
        }

        public bool Pressed(DiveAction action) => down[(int)action] && !previous[(int)action];

        public void Tick(float dt)
        {
            Refresh();
            Array.Clear(values, 0, values.Length);
            foreach (var item in resolved)
            {
                int index = (int)item.binding.action;
                foreach (var control in item.controls)
                {
                    float value = item.binding.Value(control.ReadValue());
                    if (Mathf.Abs(value) > Mathf.Abs(values[index])) values[index] = value;
                }
            }
            Array.Copy(down, previous, down.Length);
            for (int i = 0; i < down.Length; i++) down[i] = Mathf.Abs(values[i]) >= 0.5f;
            float steer = values[(int)DiveAction.Helm];
            if (Mathf.Abs(steer) < 0.045f) steer = values[(int)DiveAction.HelmRight] - values[(int)DiveAction.HelmLeft];
            helm = Mathf.MoveTowards(helm, steer, dt * 3.3f);
        }

        void Refresh()
        {
            if (!dirty) return;
            resolved.Clear();
            foreach (var binding in bindings)
            {
                var entry = new Bound { binding = binding };
                try
                {
                    using var matches = InputSystem.FindControls<AxisControl>(binding.path);
                    for (int i = 0; i < matches.Count; i++) entry.controls.Add(matches[i]);
                }
                catch (ArgumentException) { }
                resolved.Add(entry);
            }
            dirty = false;
        }

        void DeviceChanged(InputDevice device, InputDeviceChange change) => dirty = true;
        public void Dispose() => InputSystem.onDeviceChange -= DeviceChanged;
    }
}
