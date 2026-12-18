using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using XRUsages = UnityEngine.XR.CommonUsages;

namespace Lumen
{
    public sealed class DiveHeadset : MonoBehaviour
    {
        bool requested, starting, running, centered;
        Quaternion origin = Quaternion.identity;
        Vector3 positionOffset;
        Vector2 look;

        public string Status => !requested ? "выкл" : starting ? "запуск" : centered ? "на связи" : running ? "ожидание шлема" : "проверь OpenXR";

        public void Toggle()
        {
            requested = !requested;
            if (requested) StartCoroutine(StartHeadset());
            else StopHeadset();
        }

        IEnumerator StartHeadset()
        {
            if (starting || running) yield break;
            starting = true;
            yield return null;
            if (requested)
            {
                try
                {
                    var manager = XRGeneralSettings.Instance?.Manager;
                    if (manager != null)
                    {
                        if (manager.activeLoader == null) manager.InitializeLoaderSync();
                        if (manager.activeLoader != null)
                        {
                            manager.StartSubsystems();
                            running = true;
                        }
                    }
                }
                catch (System.Exception error)
                {
                    Debug.LogWarning("Lumen OpenXR: " + error.Message);
                }
            }
            starting = false;
            centered = false;
        }

        void StopHeadset()
        {
            if (running)
            {
                var manager = XRGeneralSettings.Instance?.Manager;
                manager?.StopSubsystems();
                manager?.DeinitializeLoader();
            }
            running = false;
            centered = false;
        }

        public void Recenter()
        {
            centered = false;
            look = Vector2.zero;
        }

        void OnEnable() => Application.onBeforeRender += ApplyTracking;
        void OnDisable() => Application.onBeforeRender -= ApplyTracking;
        void OnDestroy() => StopHeadset();

        void Update()
        {
            if (running)
            {
                ApplyTracking();
                return;
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                var delta = mouse.delta.ReadValue() * 0.12f;
                look.x = Mathf.Clamp(look.x + delta.x, -75f, 75f);
                look.y = Mathf.Clamp(look.y - delta.y, -45f, 45f);
            }
            else look = Vector2.Lerp(look, Vector2.zero, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 5f));
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.Euler(look.y, look.x, 0f);
        }

        void ApplyTracking()
        {
            if (!running) return;
            var headset = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            if (!headset.TryGetFeatureValue(XRUsages.centerEyeRotation, out Quaternion rotation) &&
                !headset.TryGetFeatureValue(XRUsages.deviceRotation, out rotation)) return;
            if (!headset.TryGetFeatureValue(XRUsages.centerEyePosition, out Vector3 position))
                headset.TryGetFeatureValue(XRUsages.devicePosition, out position);
            if (!centered)
            {
                origin = Quaternion.Euler(0, -rotation.eulerAngles.y, 0);
                positionOffset = -(origin * position);
                centered = true;
            }
            transform.localPosition = origin * position + positionOffset;
            transform.localRotation = origin * rotation;
        }
    }
}
