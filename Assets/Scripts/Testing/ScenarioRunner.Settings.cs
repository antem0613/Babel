using System.Collections;
using System.Linq;
using Babel.Gameplay;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.Hands;

namespace Babel.Testing
{
    /// <summary>設定画面。pc-settings は T01、vr-settings は T02 で実行する。キーボードは疑似の入力で押す。</summary>
    public partial class ScenarioRunner
    {
        static IEnumerator HoldKeys(float seconds, params Key[] keys)
        {
            var kb = Keyboard.current;
            InputSystem.QueueStateEvent(kb, new KeyboardState(keys));
            if (seconds <= 0f) yield return null;
            else yield return new WaitForSeconds(seconds);
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return null;
            yield return null;
        }

        static UnityEngine.UI.Button FindButton(string label) =>
            Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.IsActive() && b.GetComponentInChildren<TMPro.TMP_Text>()?.text == label);

        IEnumerator PCSettings()
        {
            if (PC == null) { Check(false, "PC がいない"); yield break; }
            if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();
            var menu = PC.GetComponent<PCSettingsMenu>();
            Check(menu != null, "PC リグに設定画面が付いている");
            if (menu == null) yield break;
            PCControls.ResetAll();
            GameSettings.FieldOfView.Reset();

            var spawn = Game.Track.SpawnPose.position;
            yield return TeleportAndSettle(spawn, 0f);

            // 閉じているときは W で進める（疑似のキー入力が届いているかの確認も兼ねる）
            var p0 = PC.transform.position;
            yield return HoldKeys(0.6f, Key.W);
            Check(Vector3.Distance(p0, PC.transform.position) > 0.5f, $"閉じているときは W で進む（{Vector3.Distance(p0, PC.transform.position):0.00}m）");

            // Esc で開く: カーソルが出て、W を押しても進まない
            yield return HoldKeys(0f, Key.Escape);
            Check(PCSettingsMenu.IsOpen && Cursor.lockState == CursorLockMode.None, $"Esc で開き、カーソルが出る（open={PCSettingsMenu.IsOpen} cursor={Cursor.lockState}）");
            yield return TeleportAndSettle(spawn, 0f);
            p0 = PC.transform.position;
            yield return HoldKeys(0.6f, Key.W, Key.Space);
            Check(Vector3.Distance(p0, PC.transform.position) < 0.05f, $"開いている間は動かない・跳ばない（{Vector3.Distance(p0, PC.transform.position):0.00}m）");

            // キー割り当て: 画面のボタン（今の表示 Space）を押してから J を押すと、ジャンプが J になる
            menu.Panel.Show("キー割り当て");
            yield return null;
            var jumpButton = FindButton("Space");
            Check(jumpButton != null, "キー割り当てに「Space」のボタンがある");
            if (jumpButton != null)
            {
                jumpButton.onClick.Invoke();
                yield return null;
                yield return HoldKeys(0.1f, Key.J);
                yield return new WaitForSeconds(0.1f);
                Check(PCControls.KeyLabel(PCControls.Jump) == "J", $"ジャンプを J に変えられる（{PCControls.KeyLabel(PCControls.Jump)}）");
                Check(PCControls.Saved.TryGetValue("Jump/0", out var savedJump) && savedJump == "<Keyboard>/j", "変えた割り当てが保存される");
                // ファイル（settings.es3）にも書かれている
                SettingsStore.Flush();
                var onDisk = ES3.FileExists(SettingsStore.k_File)
                    ? ES3.Load("pc.bindings", new System.Collections.Generic.Dictionary<string, string>(), new ES3Settings(SettingsStore.k_File, ES3.Location.File))
                    : null;
                Check(onDisk != null && onDisk.TryGetValue("Jump/0", out var diskJump) && diskJump == "<Keyboard>/j", "割り当てが Easy Save のファイル（settings.es3）に書かれる");
                // 起動し直したときと同じ読み込みで、割り当てが戻る（アクションの ID は起動ごとに変わるので番号で照合している）
                PCControls.Map.RemoveAllBindingOverrides();
                PCControls.LoadSaved();
                Check(PCControls.KeyLabel(PCControls.Jump) == "J", $"保存した割り当てを読み直せる（{PCControls.KeyLabel(PCControls.Jump)}）");
            }

            // 入れ替え: 走る（Shift）を E にすると、E を使っていた「使う」は Shift になる
            var runButton = FindButton("Shift");
            if (runButton != null)
            {
                runButton.onClick.Invoke();
                yield return null;
                yield return HoldKeys(0.1f, Key.E);
                yield return new WaitForSeconds(0.1f);
            }
            Check(PCControls.KeyLabel(PCControls.Run) == "E" && PCControls.KeyLabel(PCControls.Interact) == "Shift",
                $"同じキーを割り当てると入れ替わる（走る={PCControls.KeyLabel(PCControls.Run)} 使う={PCControls.KeyLabel(PCControls.Interact)}）");

            // 割り当て待ちの Esc は取りやめで、画面は閉じない
            var crouchButton = FindButton("Ctrl");
            if (crouchButton != null)
            {
                crouchButton.onClick.Invoke();
                yield return null;
                yield return HoldKeys(0f, Key.Escape);
                yield return null;
            }
            Check(PCSettingsMenu.IsOpen && PCControls.KeyLabel(PCControls.Crouch) == "Ctrl", "割り当て待ちの Esc は取りやめになり、画面は閉じない");

            // Esc で閉じる。J で跳べて、Space では跳ばない
            yield return HoldKeys(0f, Key.Escape);
            Check(!PCSettingsMenu.IsOpen, "もう一度 Esc で閉じる");
            yield return TeleportAndSettle(spawn, 0f);
            float y0 = PC.transform.position.y, peak = y0;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.Space));
            for (float t = 0; t < 0.4f; t += Time.deltaTime) { peak = Mathf.Max(peak, PC.transform.position.y); yield return null; }
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            Check(peak - y0 < 0.2f, $"変えたあとは Space で跳ばない（{peak - y0:0.00}m）");
            yield return WaitGrounded();
            y0 = PC.transform.position.y; peak = y0;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.J));
            for (float t = 0; t < 0.4f; t += Time.deltaTime) { peak = Mathf.Max(peak, PC.transform.position.y); yield return null; }
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            Check(peak - y0 > 0.8f, $"J で跳ぶ（{peak - y0:0.00}m）");
            yield return WaitGrounded();

            // キー割り当ての「初期値に戻す」
            menu.SetOpen(true);
            menu.Panel.Show("キー割り当て");
            menu.Panel.Current.Reset();
            Check(PCControls.KeyLabel(PCControls.Jump) == "Space" && PCControls.KeyLabel(PCControls.Run) == "Shift" && PCControls.KeyLabel(PCControls.Interact) == "E",
                "初期値に戻すと元の割り当てになる");

            // 視野角はすぐカメラに入り、初期値に戻せる
            float defaultFov = GameSettings.FieldOfView.Default;
            GameSettings.FieldOfView.Value = 90f;
            Check(Mathf.Approximately(PC.TargetCamera.fieldOfView, 90f), $"視野角を変えるとカメラに入る（{PC.TargetCamera.fieldOfView}）");
            menu.Panel.Show("画面");
            menu.Panel.Current.Reset();
            Check(Mathf.Approximately(PC.TargetCamera.fieldOfView, defaultFov), $"初期値に戻すとリグの視野角（{defaultFov}）になる");

            // 「閉じる」ボタン
            FindButton("閉じる")?.onClick.Invoke();
            yield return null;
            Check(!PCSettingsMenu.IsOpen, "「閉じる」で閉じる");

            // しゃがむ「切り替え」: 1 回押すとしゃがんだまま、もう 1 回で立つ
            GameSettings.CrouchToggle.Value = true;
            yield return TeleportAndSettle(spawn, 0f);
            yield return HoldKeys(0.05f, Key.LeftCtrl);
            yield return new WaitForSeconds(0.3f);
            bool crouched = PC.IsCrouching;
            yield return HoldKeys(0.05f, Key.LeftCtrl);
            yield return new WaitForSeconds(0.3f);
            Check(crouched && !PC.IsCrouching, $"しゃがむを「切り替え」にすると、押して離してもしゃがんだまま、もう一度で立つ（{crouched} → {PC.IsCrouching}）");
            GameSettings.CrouchToggle.Reset();

            // 走る「切り替え」: 押して離しても走り続け、止まると歩きに戻る
            GameSettings.RunToggle.Value = true;
            yield return TeleportAndSettle(spawn, 0f);
            yield return HoldKeys(0.05f, Key.LeftShift);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W));
            yield return new WaitForSeconds(0.4f);
            bool running = PC.IsRunning;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return new WaitForSeconds(0.2f);
            Check(running && !PC.IsRunning, $"走るを「切り替え」にすると、押して離しても走り、止まると歩きに戻る（{running} → {PC.IsRunning}）");
            GameSettings.RunToggle.Reset();
            yield return HoldKeys(0.05f, Key.LeftShift);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W));
            yield return new WaitForSeconds(0.3f);
            Check(!PC.IsRunning, "「押している間」に戻すと、離したあとは歩く");
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return null;

            // 押して話す: 既定は T
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.T));
            yield return null;
            yield return null;
            bool talking = PushToTalkInput.IsPressed;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return null;
            yield return null;
            Check(talking && !PushToTalkInput.IsPressed && PushToTalkInput.Label == "T", $"「話す」キー（{PushToTalkInput.Label}）を押している間だけ押されている");

            // 効果音 / BGM の音量は、SoundVolume を付けた AudioSource に掛かる
            var audioGo = new GameObject("Test Sound", typeof(AudioSource));
            audioGo.GetComponent<AudioSource>().volume = 0.8f;
            var sound = audioGo.AddComponent<SoundVolume>();
            sound.Category = SoundCategory.Music;
            GameSettings.MusicVolume.Value = 0.5f;
            GameSettings.EffectsVolume.Value = 0.25f;
            float musicVol = audioGo.GetComponent<AudioSource>().volume;
            sound.Category = SoundCategory.Effects;
            float effectVol = audioGo.GetComponent<AudioSource>().volume;
            GameSettings.MusicVolume.Reset();
            GameSettings.EffectsVolume.Reset();
            Check(Mathf.Approximately(musicVol, 0.4f) && Mathf.Approximately(effectVol, 0.2f) && Mathf.Approximately(audioGo.GetComponent<AudioSource>().volume, 0.8f),
                $"BGM・効果音の音量が AudioSource に掛かり、戻すと元の音量（{musicVol:0.00} / {effectVol:0.00} / {audioGo.GetComponent<AudioSource>().volume:0.00}）");
            Object.Destroy(audioGo);
            yield return BackToSpawn();
        }

        IEnumerator VRSettings()
        {
            var menu = Object.FindFirstObjectByType<VRSettingsMenu>();
            Check(menu != null, "VR リグに設定画面が付いている");
            if (menu == null) yield break;
            var origin = menu.GetComponentInParent<XROrigin>();
            yield return null;

            Check(!menu.IsOpen, "最初は閉じている");
            menu.SetOpen(true);
            yield return null;
            var root = menu.Panel.Root.parent;
            var head = origin.Camera.transform;
            float scale = origin.transform.lossyScale.y;
            float dist = Vector3.Distance(Vector3.ProjectOnPlane(root.position - head.position, Vector3.up), Vector3.zero) / scale;
            Check(menu.IsOpen && dist > 0.5f && dist < 1f && Vector3.Dot(root.forward, head.forward) > 0f,
                $"開くと頭の前（{dist:0.00}m × 倍率 {scale:0.0}）にこちらを向いて出る");
            Check(root.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>() != null, "コントローラーのレイで操作できる（TrackedDeviceGraphicRaycaster）");
            Check(origin.GetComponentsInChildren<OptionsSetting>(true).All(o => !o.gameObject.activeSelf), "テンプレートの設定パネルは出ない");

            // 手首のボタンも同じ画面を出し入れする
            var wrist = origin.GetComponentsInChildren<ToggleGameObject>(true).Where(t => t.activationGameObject == root.gameObject).ToList();
            Check(wrist.Count > 0, $"手首のボタンがこの設定画面につながっている（{wrist.Count}）");
            if (wrist.Count > 0)
            {
                wrist[0].ToggleActiveState();
                yield return null;
                bool closed = !menu.IsOpen;
                wrist[0].ToggleActiveState();
                yield return null;
                Check(closed && menu.IsOpen, "手首のボタンで閉じて、もう一度で開く");
            }

            // スナップターンの角度
            var turn = origin.GetComponentInChildren<SnapTurnProvider>(true);
            float defaultTurn = GameSettings.SnapTurnAngle.Default;
            GameSettings.SnapTurnAngle.Value = 90f;
            Check(turn != null && Mathf.Approximately(turn.turnAmount, 90f), $"スナップターンの角度が入る（{(turn != null ? turn.turnAmount : -1)}）");

            // 回り方: なめらかにすると、左右のコントローラーのスティックがなめらかな回転になる
            var managers = origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets.ControllerInputActionManager>(true);
            var smooth = origin.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.ContinuousTurnProvider>(true);
            bool defaultSmooth = GameSettings.SmoothTurn.Default;
            GameSettings.SmoothTurn.Value = true;
            GameSettings.SmoothTurnSpeed.Value = 120f;
            Check(managers.Length > 0 && managers.All(m => m.isSmoothTurnEnabled) && smooth != null && Mathf.Approximately(smooth.turnSpeed, 120f),
                $"「なめらか」にすると回り方と速さが入る（{managers.Length} 個, 速さ {(smooth != null ? smooth.turnSpeed : -1)}）");
            const UnityEngine.XR.Interaction.Toolkit.Inputs.Readers.XRInputValueReader.InputSourceMode unusedInput = UnityEngine.XR.Interaction.Toolkit.Inputs.Readers.XRInputValueReader.InputSourceMode.Unused;
            Check(smooth != null && turn != null && smooth.rightHandTurnInput.inputSourceMode != unusedInput && turn.rightHandTurnInput.inputSourceMode == unusedInput,
                "「なめらか」の間、右スティックはなめらかな回転だけを読む（スナップターンは止まる）");

            // 視点の高さ: Camera Offset が補正の分だけ動く
            var offset = origin.CameraFloorOffsetObject.transform;
            float baseY = offset.localPosition.y;
            GameSettings.HeightOffset.Value = -0.3f;
            yield return null;
            yield return null;
            Check(Mathf.Abs(offset.localPosition.y - (baseY - 0.3f)) < 0.001f, $"視点の高さを下げると Camera Offset が下がる（{baseY:0.00} → {offset.localPosition.y:0.00}）");

            menu.Panel.Show("VR");
            menu.Panel.Current.Reset();
            yield return null;
            yield return null;
            Check(managers.All(m => m.isSmoothTurnEnabled == defaultSmooth), $"初期値に戻すと回り方も戻る（{defaultSmooth}）");
            Check((turn.rightHandTurnInput.inputSourceMode != unusedInput) == !defaultSmooth && (smooth.rightHandTurnInput.inputSourceMode != unusedInput) == defaultSmooth,
                "初期値に戻すと、右スティックが読む回転も戻る");
            Check(Mathf.Approximately(turn.turnAmount, defaultTurn) && Mathf.Abs(offset.localPosition.y - baseY) < 0.001f,
                $"初期値に戻す（角度 {turn.turnAmount} / 高さ {offset.localPosition.y:0.00}）");

            FindButton("閉じる")?.onClick.Invoke();
            yield return null;
            Check(!menu.IsOpen, "「閉じる」で閉じる");
        }
    }
}
