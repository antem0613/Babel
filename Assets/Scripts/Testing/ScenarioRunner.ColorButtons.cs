using System.Collections;
using Babel.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace Babel.Testing
{
    public partial class ScenarioRunner
    {
        const string k_TestControllerLayout = @"{
            ""name"": ""BabelTestTouchController"",
            ""extend"": ""XRController"",
            ""controls"": [
                { ""name"": ""primaryButton"", ""layout"": ""Button"", ""usages"": [""PrimaryButton""] },
                { ""name"": ""secondaryButton"", ""layout"": ""Button"", ""usages"": [""SecondaryButton""] }
            ]
        }";

        /// <summary>
        /// 仮想の左右コントローラーで A / B / X / Y を押し、決めた色だけが押された状態になるかを確かめる。
        /// 入力から ColorSignalHub までを通す（VR ロールのシーン、T02 で実行）。
        /// </summary>
        IEnumerator VRColorButtonsScenario()
        {
            var buttons = FindAnyObjectByType<VRColorButtons>();
            var hub = ColorSignalHub.Instance;
            if (buttons == null || !buttons.isActiveAndEnabled || hub == null) { Check(false, "VRColorButtons が無い（VR ロールのシーン T02 で実行）"); yield break; }

            InputSystem.RegisterLayout(k_TestControllerLayout);
            var right = InputSystem.AddDevice("BabelTestTouchController");
            var left = InputSystem.AddDevice("BabelTestTouchController");
            InputSystem.SetDeviceUsage(right, CommonUsages.RightHand);
            InputSystem.SetDeviceUsage(left, CommonUsages.LeftHand);
            yield return null;

            try
            {
                var cases = new (InputDevice dev, string control, string label, ColorId color)[]
                {
                    (right, "primaryButton", "A", ColorId.Green),
                    (right, "secondaryButton", "B", ColorId.Red),
                    (left, "primaryButton", "X", ColorId.Blue),
                    (left, "secondaryButton", "Y", ColorId.Yellow),
                };
                foreach (var c in cases)
                {
                    var control = (ButtonControl)c.dev[c.control];
                    Press(c.dev, control, 1f);
                    yield return new WaitForSeconds(0.3f);
                    bool onlyThis = true;
                    foreach (ColorId other in System.Enum.GetValues(typeof(ColorId)))
                        if (other != c.color && hub.IsHeld(other)) onlyThis = false;
                    Check(hub.IsHeld(c.color) && onlyThis, $"{c.label} を押している間は{Name(c.color)}だけが押された状態");
                    Press(c.dev, control, 0f);
                    yield return new WaitForSeconds(0.3f);
                    Check(!hub.IsHeld(c.color), $"{c.label} を離すと{Name(c.color)}が離れる");
                }
            }
            finally
            {
                InputSystem.RemoveDevice(right);
                InputSystem.RemoveDevice(left);
                InputSystem.RemoveLayout("BabelTestTouchController");
            }
        }

        static void Press(InputDevice device, ButtonControl control, float value)
        {
            using (StateEvent.From(device, out var eventPtr))
            {
                control.WriteValueIntoEvent(value, eventPtr);
                InputSystem.QueueEvent(eventPtr);
            }
        }

        static string Name(ColorId c) => c switch
        {
            ColorId.Red => "赤",
            ColorId.Blue => "青",
            ColorId.Yellow => "黄",
            _ => "緑",
        };
    }
}
