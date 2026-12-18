using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace Lumen
{
    [StructLayout(LayoutKind.Explicit, Size = 9)]
    struct G29Report : IInputStateTypeInfo
    {
        public FourCC format => new FourCC('H', 'I', 'D');

        [FieldOffset(1)]
        [InputControl(name = "confirm", layout = "Button", bit = 4)]
        [InputControl(name = "sonar", layout = "Button", bit = 5)]
        [InputControl(name = "cancel", layout = "Button", bit = 6)]
        [InputControl(name = "recenter", layout = "Button", bit = 7)]
        [InputControl(name = "up", layout = "DiscreteButton", bit = 0, sizeInBits = 4, format = "BIT", parameters = "minValue=7,maxValue=1,nullValue=8,wrapAtValue=7")]
        [InputControl(name = "down", layout = "DiscreteButton", bit = 0, sizeInBits = 4, format = "BIT", parameters = "minValue=3,maxValue=5")]
        [InputControl(name = "left", layout = "DiscreteButton", bit = 0, sizeInBits = 4, format = "BIT", parameters = "minValue=5,maxValue=7")]
        [InputControl(name = "right", layout = "DiscreteButton", bit = 0, sizeInBits = 4, format = "BIT", parameters = "minValue=1,maxValue=3")]
        [InputControl(name = "hat", layout = "Axis", bit = 0, sizeInBits = 4, format = "BIT", noisy = true, defaultState = 8f / 15f)]
        public byte buttons;

        [FieldOffset(2)]
        [InputControl(name = "rise", layout = "Button", bit = 0)]
        [InputControl(name = "sink", layout = "Button", bit = 1)]
        [InputControl(name = "menu", layout = "Button", bit = 5)]
        public byte paddles;

        [FieldOffset(5)]
        [InputControl(name = "steering", layout = "Axis", format = "USHT", defaultState = 0f,
            parameters = "normalize=true,normalizeMin=0,normalizeMax=1,normalizeZero=0.5")]
        public ushort steering;

        [FieldOffset(7)]
        [InputControl(name = "ahead", layout = "Axis", format = "BYTE", defaultState = 1f)]
        public byte pedal;

        [FieldOffset(8)]
        [InputControl(name = "astern", layout = "Axis", format = "BYTE", defaultState = 1f)]
        public byte brake;
    }

    [InputControlLayout(stateType = typeof(G29Report), displayName = "Lumen G29")]
    sealed class G29Wheel : InputDevice
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => InputSystem.RegisterLayout<G29Wheel>("LumenG29", new InputDeviceMatcher()
            .WithInterface("HID").WithCapability("vendorId", 0x046D).WithCapability("productId", 0xC24F));
    }

}
