using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Babel.Gameplay
{
    /// <summary>
    /// PC プレイヤーの操作（移動・ジャンプ・走る・しゃがむ・使う・エモートメニュー・ピン・押して話す）。設定画面でキーボードの割り当てを変えられる。
    /// 変えた割り当ては Easy Save のファイル（<see cref="SettingsStore"/>）に保存し、起動時に読み込む。ゲームパッドの割り当ては固定。
    /// アクションは常に有効にしておき、各コンポーネントは読むだけにする（設定画面を開いている間は
    /// <see cref="PCSettingsMenu.IsOpen"/> を見て無視する）。
    /// </summary>
    public static class PCControls
    {
        const string k_SaveKey = "pc.bindings";

        static InputActionMap s_Map;

        public static InputActionMap Map
        {
            get
            {
                if (s_Map == null) Create();
                return s_Map;
            }
        }

        public static InputAction Move => Map.FindAction("Move", true);
        public static InputAction Jump => Map.FindAction("Jump", true);
        public static InputAction Run => Map.FindAction("Run", true);
        public static InputAction Crouch => Map.FindAction("Crouch", true);
        public static InputAction Interact => Map.FindAction("Interact", true);
        /// <summary>押している間エモートのラジアルメニューを開く（<see cref="PCEmoteWheel"/>）。</summary>
        public static InputAction EmoteWheel => Map.FindAction("EmoteWheel", true);
        /// <summary>ボイスチャットを「押している間だけ話す」にしたときに押すキー。</summary>
        public static InputAction PushToTalk => Map.FindAction("PushToTalk", true);
        /// <summary>見ている先にピンを立てる（<see cref="PCPingController"/>）。</summary>
        public static InputAction Ping => Map.FindAction("Ping", true);

        /// <summary>割り当てを変えられる 1 か所（アクションと、そのキーボードの割り当ての位置）。</summary>
        public readonly struct Rebindable
        {
            public readonly string Label;
            public readonly InputAction Action;
            public readonly int BindingIndex;

            public Rebindable(string label, InputAction action, int bindingIndex)
            {
                Label = label;
                Action = action;
                BindingIndex = bindingIndex;
            }

            public string DisplayName => BindingLabel(Action, BindingIndex);
            public string EffectivePath => Action.bindings[BindingIndex].effectivePath;
        }

        /// <summary>設定画面に並べる順の、割り当てを変えられる場所。</summary>
        public static IReadOnlyList<Rebindable> Rebindables
        {
            get
            {
                var move = Move;
                var list = new List<Rebindable>
                {
                    new("前へ", move, CompositePart(move, "up")),
                    new("後ろへ", move, CompositePart(move, "down")),
                    new("左へ", move, CompositePart(move, "left")),
                    new("右へ", move, CompositePart(move, "right")),
                    new("ジャンプ", Jump, FirstPCBinding(Jump)),
                    new("走る", Run, FirstPCBinding(Run)),
                    new("しゃがむ", Crouch, FirstPCBinding(Crouch)),
                    new("使う", Interact, FirstPCBinding(Interact)),
                };
                list.Add(new("エモートメニュー", EmoteWheel, FirstPCBinding(EmoteWheel)));
                list.Add(new("ピン", Ping, FirstPCBinding(Ping)));
                list.Add(new("話す", PushToTalk, FirstPCBinding(PushToTalk)));
                return list;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Map?.Dispose();
            s_Map = null;
        }

        static void Create()
        {
            s_Map = new InputActionMap("PC");

            var move = s_Map.AddAction("Move", InputActionType.Value);
            // 1 つ目の WASD を設定画面で変えられるようにする。矢印キーは固定
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            move.AddBinding("<Gamepad>/leftStick");

            AddButton("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            AddButton("Run", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            AddButton("Crouch", "<Keyboard>/leftCtrl", "<Gamepad>/buttonEast");
            AddButton("Interact", "<Keyboard>/e", "<Gamepad>/buttonWest");
            AddButton("EmoteWheel", "<Keyboard>/b", "<Gamepad>/dpad/up");
            AddButton("PushToTalk", "<Keyboard>/t", "<Gamepad>/leftShoulder");
            AddButton("Ping", "<Mouse>/middleButton", "<Gamepad>/rightShoulder");

            Load();
            s_Map.Enable();
        }

        static void AddButton(string name, params string[] paths)
        {
            var a = s_Map.AddAction(name, InputActionType.Button);
            foreach (var p in paths) a.AddBinding(p);
        }

        /// <summary>最初のキーボードかマウスの割り当て（設定画面で変えられるもの）の位置。</summary>
        static int FirstPCBinding(InputAction action)
        {
            var bindings = action.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                if (bindings[i].isComposite || bindings[i].isPartOfComposite) continue;
                var path = bindings[i].path;
                if (path.StartsWith("<Keyboard>") || path.StartsWith("<Mouse>")) return i;
            }
            return -1;
        }

        /// <summary>割り当ての表示名。マウスのボタンは日本語にする。</summary>
        static string BindingLabel(InputAction action, int index)
        {
            if (index < 0) return action.GetBindingDisplayString();
            switch (action.bindings[index].effectivePath)
            {
                case "<Mouse>/middleButton": return "中クリック";
                case "<Mouse>/rightButton": return "右クリック";
                case "<Mouse>/forwardButton": return "マウス進む";
                case "<Mouse>/backButton": return "マウス戻る";
                default: return action.GetBindingDisplayString(index);
            }
        }

        /// <summary>最初の合成（WASD）のうち、名前が <paramref name="part"/> の部分。</summary>
        static int CompositePart(InputAction action, string part)
        {
            var bindings = action.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                if (!bindings[i].isComposite) continue;
                for (int j = i + 1; j < bindings.Count && bindings[j].isPartOfComposite; j++)
                    if (string.Equals(bindings[j].name, part, StringComparison.OrdinalIgnoreCase)) return j;
                break;
            }
            return -1;
        }

        /// <summary>画面の案内に出す、キーボード（かマウス）の割り当ての名前（例: "E"、"中クリック"）。</summary>
        public static string KeyLabel(InputAction action) => BindingLabel(action, FirstPCBinding(action));

        // 保存の形式: 「操作の名前/割り当ての番号」→ キー（例: "Jump/0" → "<Keyboard>/j"）。
        // Input System の SaveBindingOverridesAsJson は割り当ての ID で照合するが、コードで作るアクションの ID は
        // 起動のたびに変わるので使えない。割り当ての順番は Create で決まっているので番号で照合する。
        public static void Save()
        {
            var overrides = new Dictionary<string, string>();
            foreach (var action in Map.actions)
            {
                var bindings = action.bindings;
                for (int i = 0; i < bindings.Count; i++)
                    if (!string.IsNullOrEmpty(bindings[i].overridePath))
                        overrides[$"{action.name}/{i}"] = bindings[i].overridePath;
            }
            SettingsStore.Save(k_SaveKey, overrides);
        }

        /// <summary>保存した割り当て（キーは「操作の名前/割り当ての番号」）。テスト用。</summary>
        public static Dictionary<string, string> Saved => SettingsStore.Load(k_SaveKey, new Dictionary<string, string>());

        /// <summary>保存した割り当てを読み直す（起動時と同じ処理。テスト用）。</summary>
        public static void LoadSaved()
        {
            Map.RemoveAllBindingOverrides();
            Load();
        }

        static void Load()
        {
            foreach (var kv in Saved)
            {
                int slash = kv.Key.LastIndexOf('/');
                if (slash <= 0 || !int.TryParse(kv.Key.Substring(slash + 1), out int index)) continue;
                var action = Map.FindAction(kv.Key.Substring(0, slash));
                if (action == null || index < 0 || index >= action.bindings.Count) continue;
                action.ApplyBindingOverride(index, kv.Value);
            }
        }

        public static void ResetAll()
        {
            Map.RemoveAllBindingOverrides();
            SettingsStore.Delete(k_SaveKey);
        }

        /// <summary>
        /// 次に押したキー（かマウスのボタン）を <paramref name="target"/> に割り当てる。Esc で取りやめ。
        /// ほかの操作に同じキーが割り当ててあったら、そちらには元のキーを入れ替えで入れる。
        /// </summary>
        public static InputActionRebindingExtensions.RebindingOperation StartRebind(Rebindable target, Action<bool> done)
        {
            var action = target.Action;
            string oldPath = target.EffectivePath;
            bool wasEnabled = action.enabled;
            action.Disable();

            var op = action.PerformInteractiveRebinding(target.BindingIndex)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithControlsHavingToMatchPath("<Mouse>")
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .WithControlsExcluding("<Mouse>/scroll")
                .WithControlsExcluding("<Mouse>/leftButton")
                .WithControlsExcluding("<Keyboard>/anyKey")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnMatchWaitForAnother(0.05f);

            op.OnComplete(o =>
            {
                o.Dispose();
                if (wasEnabled) action.Enable();
                string newPath = action.bindings[target.BindingIndex].effectivePath;
                // 入れ替え: 同じキーを使っていたほかの操作に、元のキーを入れる
                foreach (var other in Rebindables)
                {
                    if (other.Action == action && other.BindingIndex == target.BindingIndex) continue;
                    if (other.BindingIndex < 0 || other.EffectivePath != newPath) continue;
                    other.Action.ApplyBindingOverride(other.BindingIndex, oldPath);
                }
                Save();
                done?.Invoke(true);
            });
            op.OnCancel(o =>
            {
                o.Dispose();
                if (wasEnabled) action.Enable();
                done?.Invoke(false);
            });
            return op.Start();
        }
    }
}
