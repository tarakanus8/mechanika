using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;

namespace Lumen
{
    sealed class BindingCapture
    {
        public enum Mode { Append, Replace, ReplaceDevice }
        public enum Result { Waiting, Bound, Skipped, Canceled }
        readonly Dictionary<AxisControl, float> baseline = new Dictionary<AxisControl, float>();
        readonly HashSet<string> excluded;
        readonly DiveAction action;
        readonly Mode mode;
        float prepare = 0.45f, timeout, measure, extreme;
        AxisControl selected;

        public BindingCapture(DiveAction action, Mode mode, float timeout, HashSet<string> excluded = null)
        {
            this.action = action;
            this.mode = mode;
            this.timeout = timeout;
            this.excluded = excluded;
        }

        public DiveBinding Captured { get; private set; }
        public int Seconds => Mathf.CeilToInt(Mathf.Max(0, timeout));
        public string Phase => prepare > 0 ? "Отпусти кнопки и педали" : selected == null ? "Ожидаю ввод" : selected is ButtonControl ? "Кнопка найдена" : "Доведи ось до упора";

        public Result Tick(float dt, DiveControls controls)
        {
            var keyboard = Keyboard.current;
            if (keyboard?.backspaceKey.wasPressedThisFrame == true) return Result.Canceled;
            if (keyboard?.escapeKey.wasPressedThisFrame == true) return Result.Skipped;

            if (prepare > 0f)
            {
                prepare -= dt;
                if (prepare <= 0f) TakeBaseline();
                return Result.Waiting;
            }
            if (selected == null)
            {
                timeout -= dt;
                if (timeout <= 0f) return Result.Skipped;
                FindMovement();
                return Result.Waiting;
            }
            if (!selected.device.added) return Result.Skipped;

            float rest = baseline[selected];
            float current = selected.ReadValue();
            if (Mathf.Abs(current - rest) > Mathf.Abs(extreme - rest)) extreme = current;
            measure -= dt;
            if (measure > 0) return Result.Waiting;

            Captured = new DiveBinding
            {
                action = action, path = PathOf(selected), rest = rest,
                active = selected is ButtonControl ? 1f : extreme
            };
            controls.Apply(Captured, mode, selected.device);
            return Result.Bound;
        }

        void TakeBaseline()
        {
            foreach (var device in InputSystem.devices)
            {
                if (device is Mouse || device is Pen || device is Touchscreen || (device is TrackedDevice && !(device is XRController))) continue;
                foreach (var input in device.allControls)
                {
                    if (!(input is AxisControl axis) || axis.noisy || axis == Keyboard.current?.escapeKey || axis == Keyboard.current?.backspaceKey) continue;
                    if (axis.synthetic && !(axis is ButtonControl && (axis.parent is DpadControl || axis.parent is StickControl))) continue;
                    if (!Accepts(axis) || (excluded != null && excluded.Contains(PathOf(axis)))) continue;
                    baseline[axis] = axis.ReadValue();
                }
            }
        }

        bool Accepts(AxisControl axis)
        {
            if (action == DiveAction.Helm) return !(axis is ButtonControl);
            if (axis is ButtonControl)
            {
                if (axis.parent is StickControl && action >= DiveAction.Ahead && action <= DiveAction.Sink) return false;
                return true;
            }
            return action >= DiveAction.Ahead && action <= DiveAction.Sink;
        }

        void FindMovement()
        {
            float strongest = action == DiveAction.Helm ? 0.18f : 0.43f;
            foreach (var pair in baseline)
            {
                var control = pair.Key;
                if (!control.device.added) continue;
                float current = control.ReadValue();
                if (control is ButtonControl && (pair.Value >= 0.5f || current < 0.5f)) continue;
                float movement = Mathf.Abs(current - pair.Value);
                if (movement <= strongest) continue;
                strongest = movement;
                selected = control;
                extreme = current;
            }
            if (selected != null) measure = selected is ButtonControl ? 0.04f : 0.72f;
        }

        public static string PathOf(InputControl control)
        {
            string hand = "";
            foreach (var usage in control.device.usages)
                if (usage == CommonUsages.LeftHand || usage == CommonUsages.RightHand) { hand = "{" + usage + "}"; break; }
            return "<" + control.device.layout + ">" + hand + control.path.Substring(control.device.path.Length);
        }
    }
}
