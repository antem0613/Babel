using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Babel.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace Babel.Testing
{
    /// <summary>
    /// 自動テスト・外部ツール用の操作口。エディタのブリッジ（"hook" コマンド）から呼ばれる。
    /// 引数はすべて文字列で、結果を文字列で返す。キー入力を介さずにゲームの処理を直接動かす。
    /// </summary>
    public static class TestHooks
    {
        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        static int I(string s) => int.Parse(s, CultureInfo.InvariantCulture);

        public static string Dump(string[] args)
        {
            var sb = new StringBuilder();
            var nm = NetworkManager.Singleton;
            sb.AppendLine($"role={RoleResolver.Current} listening={nm != null && nm.IsListening} host={nm != null && nm.IsHost} authority={GameAuthority.HasAuthority} clients={(nm != null && nm.IsServer ? nm.ConnectedClientsIds.Count : -1)}");
            var game = GameManager.Instance;
            if (game != null && game.IsSpawned)
                sb.AppendLine($"state={game.State} mode={game.Mode} cp={game.CurrentCheckpoint} section={game.Section} cpsToClear={game.CheckpointsToClear} goalActive={game.IsGoalActive} maxHeight={game.MaxHeight:0.00} placedTotal={game.PlacedTotal} attempt={game.Attempt} elapsed={game.ElapsedSeconds:0.0} stuckIn={game.StuckRemaining:0.0}");
            else sb.AppendLine("game=not spawned");

            var inv = VRInventory.Instance;
            if (inv != null && inv.IsSpawned) sb.AppendLine($"inventory=[{string.Join(",", inv.ToList())}] cap={inv.Capacity}");

            var reg = PlacedPieceRegistry.Instance;
            if (reg != null && reg.IsSpawned)
            {
                sb.Append($"pieces={reg.Count}:");
                foreach (var kv in reg.Instances)
                    if (kv.Value != null) sb.Append($" #{kv.Key}(item {kv.Value.ItemId} @ {Fmt(kv.Value.transform.position)} sec {kv.Value.Section})");
                sb.AppendLine();
            }

            var hub = ColorSignalHub.Instance;
            if (hub != null && hub.IsSpawned) sb.AppendLine($"colorsHeld=0b{System.Convert.ToString(hub.HeldMask, 2).PadLeft(4, '0')}");

            var pc = PCPlayerController.Local;
            if (pc != null) sb.AppendLine($"pc pos={Fmt(pc.transform.position)} grounded={pc.IsGrounded} canMove={pc.canMove}");
            var emote = PCEmoteController.Local;
            if (emote != null) sb.AppendLine($"emote playing={emote.IsPlaying} index={emote.CurrentIndex}");
            var interactor = pc != null ? pc.GetComponent<PCInteractor>() : null;
            if (interactor != null) sb.AppendLine($"interactable={(interactor.Current != null ? interactor.Current.Prompt : "-")}");

            foreach (var p in Object.FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
                sb.AppendLine($"player owner={p.OwnerClientId} role={p.playerRole} pos={Fmt(p.transform.position)} local={p.IsLocalPlayer}");

            foreach (var host in PuzzleHost.All)
            {
                if (host == null) continue;
                sb.Append($"puzzle {host.name} uid={host.Uid}:");
                foreach (var e in host.Elements) sb.Append($" {e.GetType().Name}={(e.IsOn ? "ON" : "off")}");
                sb.AppendLine();
            }
            return sb.ToString();
        }

        static string Fmt(Vector3 v) => $"({v.x:0.00},{v.y:0.00},{v.z:0.00})";

        /// <summary>tree &lt;ルートの名前&gt; [深さ] — シーンの階層を、有効かどうかと主なコンポーネント付きで出す。</summary>
        public static string Tree(string[] args)
        {
            string rootName = args.Length > 0 ? args[0] : "";
            int maxDepth = args.Length > 1 ? I(args[1]) : 6;
            var sb = new StringBuilder();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.parent == null && t.name == rootName) Dump(t, 0);
            return sb.ToString();

            void Dump(Transform t, int depth)
            {
                var comps = new List<string>();
                foreach (var c in t.GetComponents<Component>())
                {
                    if (c == null) continue;
                    var n = c.GetType().Name;
                    if (n is "Transform" or "RectTransform" or "CanvasRenderer" or "LayoutElement") continue;
                    comps.Add(n);
                }
                var text = t.GetComponent<TMPro.TMP_Text>();
                var rt = t as RectTransform;
                sb.AppendLine($"{new string(' ', depth * 2)}{t.name}{(t.gameObject.activeSelf ? "" : " (off)")} [{string.Join(",", comps)}]" +
                    (rt != null ? $" pos={rt.anchoredPosition} size={rt.sizeDelta}" : "") +
                    (text != null ? $" '{text.text.Replace("\n", " ")}'" : ""));
                if (depth >= maxDepth) return;
                foreach (Transform c in t) Dump(c, depth + 1);
            }
        }

        /// <summary>
        /// overview x y z tx ty tz | off — 確認用のカメラを置いて (tx,ty,tz) を見る。画面写真で見た目を確かめる用。
        /// </summary>
        public static string Overview(string[] args)
        {
            var existing = GameObject.Find("Test Overview Camera");
            if (args.Length > 0 && args[0] == "off") { if (existing != null) Object.Destroy(existing); return "removed"; }
            if (args.Length < 6) return "usage: overview x y z tx ty tz | off";
            var go = existing != null ? existing : new GameObject("Test Overview Camera");
            if (!go.TryGetComponent<Camera>(out var cam)) cam = go.AddComponent<Camera>();
            cam.depth = 100;
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            go.transform.position = new Vector3(F(args[0]), F(args[1]), F(args[2]));
            go.transform.LookAt(new Vector3(F(args[3]), F(args[4]), F(args[5])));
            return $"overview at {Fmt(go.transform.position)}";
        }

        /// <summary>
        /// vrhold [スロット|off] — 右手でカプセルを掴んだ状態にする（配置プレビューとマス目を見る用）。off で取り消す。
        /// </summary>
        public static string VRHold(string[] args)
        {
            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            var placer = origin != null ? origin.GetComponent<VRPathPlacer>() : null;
            if (placer == null) return "no VRPathPlacer (VR role in a game scene)";
            if (args.Length > 0 && args[0] == "off") { placer.Cancel(); return "canceled"; }
            if (args.Length > 0 && args[0] == "info")
            {
                var grid = Object.FindFirstObjectByType<PlacementGrid>();
                var mesh = grid != null ? grid.GetComponent<MeshFilter>().sharedMesh : null;
                return $"active={placer.IsActive} result={placer.LastResult} grid={(mesh != null ? $"center {Fmt(mesh.bounds.center)} size {Fmt(mesh.bounds.size)}" : "none")} head={Fmt(origin.Camera.transform.position)}";
            }
            var inv = VRInventory.Instance;
            int slot = args.Length > 0 ? I(args[0]) : 0;
            if (inv == null || slot >= inv.Count) return $"no item in slot {slot}";
            UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor right = null;
            foreach (var n in origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>())
                if (n.transform.parent.name.Contains("Right")) right = n;
            placer.Begin(slot, inv[slot], right);
            var game = GameManager.Instance;
            if (args.Length > 1 && args[1] == "aim" && right != null && game != null && game.Track != null)
            {
                // 手のトラッキングを止め、手を今の区間のらせんの途中へ動かす（道は手元に出る）
                var hand = right.transform.parent;
                foreach (var mb in hand.GetComponents<MonoBehaviour>())
                    if (mb.GetType().Name.Contains("TrackedPoseDriver")) mb.enabled = false;
                var point = game.Track.SectionPoint(game.Section, 0.5f, game.Rules) + Vector3.up;
                hand.position += point - right.transform.position;
                return $"holding slot {slot}, hand at {Fmt(right.transform.position)}";
            }
            return $"holding slot {slot} active={placer.IsActive}";
        }

        /// <summary>
        /// avatars — 各プレイヤーのネットワーク上の見た目。描画するもの（Renderer）が有効か、どこにあるか、
        /// 今のカメラに映るレイヤーか。相手のアバターが見えないときの調査用。
        /// </summary>
        public static string Avatars(string[] args)
        {
            var sb = new StringBuilder();
            var cam = Camera.main;
            sb.AppendLine(cam != null
                ? $"camera {PathOf(cam.transform)} pos={Fmt(cam.transform.position)} mask=0x{cam.cullingMask:X}"
                : "camera=none");
            foreach (var p in Object.FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
            {
                sb.AppendLine($"player {p.name} owner={p.OwnerClientId} role={p.playerRole} local={p.IsLocalPlayer} spawned={p.IsSpawned} active={p.gameObject.activeInHierarchy} pos={Fmt(p.transform.position)} scene={p.gameObject.scene.name}");
                foreach (var r in p.GetComponentsInChildren<Renderer>(true))
                {
                    bool layerVisible = cam != null && (cam.cullingMask & (1 << r.gameObject.layer)) != 0;
                    sb.AppendLine($"  {PathOf(r.transform, 4)} [{r.GetType().Name}] enabled={r.enabled} active={r.gameObject.activeInHierarchy} layer={LayerMask.LayerToName(r.gameObject.layer)}{(layerVisible ? "" : "(culled)")} pos={Fmt(r.bounds.center)} size={Fmt(r.bounds.size)} visible={r.isVisible}");
                }
            }
            foreach (var slot in Object.FindObjectsByType<PlayerSlot>(FindObjectsSortMode.None))
                sb.AppendLine($"slot {PathOf(slot.transform, 6)} id={slot.playerID} name='{slot.playerSlotName.text}' role='{slot.playerRole.text}' active={slot.isActiveAndEnabled}");
            return sb.ToString();
        }

        /// <summary>
        /// ui [vr|pc] — UI の入力の状態。EventSystem が使っている入力モジュールと、
        /// UI を操作できるレイ（XRI のインタラクター）が XRUIInputModule に登録されているか、何を指しているか。
        /// 引数を渡すとそのロールに切り替えてから調べる。
        /// </summary>
        public static string UI(string[] args)
        {
            if (args.Length > 0 && (args[0] == "vr" || args[0] == "pc")) RoleResolver.SetOverride(args[0] == "vr" ? PlayerRole.VR : PlayerRole.PC);
#if UNITY_EDITOR
            // ui vr sim — 実機が無いときに XR Interaction Simulator を出してコントローラーを動かす
            if (args.Length > 1 && args[1] == "sim" && GameObject.Find("XR Interaction Simulator") == null)
            {
                var sim = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Samples/XR Interaction Toolkit/3.2.0/XR Interaction Simulator/XR Interaction Simulator.prefab");
                if (sim != null) Object.Instantiate(sim).name = sim.name;
            }
#endif
            var sb = new StringBuilder();
            var systems = Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None);
            var es = UnityEngine.EventSystems.EventSystem.current;
            sb.AppendLine($"role={RoleResolver.Current} eventSystems={systems.Length} current={(es != null ? es.name : "-")} module={(es != null && es.currentInputModule != null ? es.currentInputModule.GetType().Name : "-")}");
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas) continue;
                var raycasters = string.Join(",", System.Linq.Enumerable.Select(canvas.GetComponents<UnityEngine.EventSystems.BaseRaycaster>(), r => r.GetType().Name + (r.enabled ? "" : "(off)")));
                var groups = string.Join(",", System.Linq.Enumerable.Select(
                    System.Linq.Enumerable.Where(canvas.GetComponentsInChildren<CanvasGroup>(), g => !g.blocksRaycasts || !g.interactable),
                    g => $"{g.name}(blocks={g.blocksRaycasts},interactable={g.interactable})"));
                sb.AppendLine($"canvas {canvas.name} mode={canvas.renderMode} raycasters=[{raycasters}] cam={(canvas.worldCamera != null ? canvas.worldCamera.name : "-")} groups=[{groups}]");
            }
            var module = es != null ? es.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule>() : null;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (es != null && mouse != null)
            {
                // マウスのカーソルが指している UI（Game ビューのカーソル位置を、UI のカメラ（VR ではヘッドセット）で見たもの）
                var pd = new UnityEngine.EventSystems.PointerEventData(es) { position = mouse.position.ReadValue() };
                var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
                es.RaycastAll(pd, hits);
                sb.AppendLine($"mouse enabled={(module != null && module.enableMouseInput)} pos={pd.position} over={(hits.Count > 0 ? PathOf(hits[0].gameObject.transform) : "-")}");
            }
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb is not UnityEngine.XR.Interaction.Toolkit.UI.IUIInteractor ui) continue;
                if (!mb.isActiveAndEnabled) { sb.AppendLine($"  {mb.GetType().Name} {mb.transform.parent?.name}/{mb.name} inactive"); continue; }
                bool registered = module != null && module.GetTrackedDeviceModel(ui, out _);
                string target = "-";
                if (registered && module.GetTrackedDeviceModel(ui, out var model) && model.currentRaycast.gameObject != null)
                    target = model.currentRaycast.gameObject.name;
                sb.AppendLine($"  {mb.GetType().Name} {mb.transform.parent?.name}/{mb.name} registered={registered} pointing={target}");
            }
            return sb.ToString();
        }

        /// <summary>
        /// uiprobe — 表示中のボタン・入力欄それぞれに、右手のレイの位置から XR のレイを飛ばし、最初に当たる UI を調べる。
        /// 当たったのがそのボタン（か子）でなければ、前にある何かに遮られている。
        /// </summary>
        public static string UIProbe(string[] args)
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null) return "no EventSystem";
            Vector3 origin = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            foreach (var nf in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>(FindObjectsSortMode.None))
                if (nf.transform.parent.name.Contains("Right")) origin = nf.transform.position;
            var sb = new StringBuilder($"origin={Fmt(origin)}\n");
            var results = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            foreach (var sel in Object.FindObjectsByType<UnityEngine.UI.Selectable>(FindObjectsSortMode.None))
            {
                if (!sel.IsActive() || sel.GetComponentInParent<Canvas>().renderMode != RenderMode.WorldSpace) continue;
                var rt = (RectTransform)sel.transform;
                var target = rt.TransformPoint(rt.rect.center);
                var data = new UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceEventData(es)
                {
                    rayPoints = new System.Collections.Generic.List<Vector3> { origin, target + (target - origin).normalized * 0.5f },
                    layerMask = ~0,
                };
                results.Clear();
                es.RaycastAll(data, results);
                var hit = results.Count > 0 ? results[0].gameObject : null;
                bool ok = hit != null && hit.transform.IsChildOf(sel.transform);
                var label = sel.GetComponentInChildren<TMPro.TMP_Text>();
                if (!ok && hit != null) sb.AppendLine($"  blocker full path: {PathOf(hit.transform, 20)} / target: {PathOf(sel.transform, 20)}");
                sb.Append($"[{Vector3.Distance(origin, target):0.00}m] ");
                sb.AppendLine($"{(ok ? "OK  " : "BLOCKED")} {sel.GetType().Name} '{(label != null ? label.text : sel.name)}' ({PathOf(sel.transform)}) hit={(hit != null ? PathOf(hit.transform) + (results[0].module != null ? " via " + results[0].module.GetType().Name : "") : "-")} interactable={sel.IsInteractable()}");
            }
            return sb.ToString();
        }

        static string PathOf(Transform t, int depth = 3)
        {
            var s = t.name;
            for (int i = 0; i < depth && t.parent != null; i++) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }

        /// <summary>
        /// uiaim &lt;ボタンの文字&gt; [ずらす角度] — 右手のコントローラーをボタンへ向ける（トラッキングを止めて直接回す）。
        /// 角度を渡すと、そこから横にずらす（押している間の手ぶれの再現）。
        /// </summary>
        public static string UIAim(string[] args)
        {
            string text = args.Length > 0 ? args[0] : "";
            float offset = args.Length > 1 ? F(args[1]) : 0f;
            UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor nf = null;
            foreach (var n in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>(FindObjectsSortMode.None))
                if (n.transform.parent.name.Contains("Right")) nf = n;
            if (nf == null) return "no right Near-Far interactor";
            UnityEngine.UI.Selectable target = null;
            foreach (var s in Object.FindObjectsByType<UnityEngine.UI.Selectable>(FindObjectsSortMode.None))
            {
                var label = s.GetComponentInChildren<TMPro.TMP_Text>();
                if (s.IsActive() && label != null && label.text.Contains(text)) { target = s; break; }
            }
            if (target == null) return $"no selectable '{text}'";

            var controller = nf.transform.parent;
            foreach (var mb in controller.GetComponents<MonoBehaviour>())
                if (mb.GetType().Name.Contains("TrackedPoseDriver")) mb.enabled = false;
            var origin = nf.curveOrigin;
            var rt = (RectTransform)target.transform;
            var point = rt.TransformPoint(rt.rect.center);
            var turn = Quaternion.FromToRotation(origin.forward, point - origin.position);
            turn = Quaternion.AngleAxis(offset, Vector3.up) * turn;
            controller.rotation = turn * controller.rotation;
            var lobby = LobbyController.Instance;
            var drivers = string.Join(",", System.Linq.Enumerable.Select(controller.GetComponents<MonoBehaviour>(), m => m.GetType().Name + (m.enabled ? "" : "(off)")));
            return $"aimed at '{text}' offset={offset} phase={lobby.Phase} errorBefore={Vector3.Angle(origin.forward, point - origin.position):0.0}deg origin={origin.name}@{Fmt(origin.position)} controller={controller.name}@{Fmt(controller.position)} [{drivers}]";
        }

        /// <summary>poses — 各 TrackedPoseDriver の位置・回転の入力（アクションとバインド）と、いま値を出しているデバイス。</summary>
        public static string Poses(string[] args)
        {
            var sb = new StringBuilder();
            foreach (var tpd in Object.FindObjectsByType<UnityEngine.InputSystem.XR.TrackedPoseDriver>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var rot = tpd.rotationInput.action;
                sb.AppendLine($"{tpd.transform.parent?.name}/{tpd.name} active={tpd.isActiveAndEnabled} type={tpd.trackingType} rot={tpd.transform.localRotation.eulerAngles}");
                if (rot == null) continue;
                sb.AppendLine($"  rotation action '{rot.actionMap?.name}/{rot.name}' active control={(rot.activeControl != null ? rot.activeControl.path : "-")}");
                foreach (var b in rot.bindings) sb.AppendLine($"    binding {b.effectivePath}");
            }
            foreach (var d in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (d is not UnityEngine.InputSystem.TrackedDevice) continue;
                sb.AppendLine($"device {d.layout} '{d.name}' usages=[{string.Join(",", d.usages)}]");
            }
            sb.AppendLine($"openxr runtime='{UnityEngine.XR.OpenXR.OpenXRRuntime.name}' version={UnityEngine.XR.OpenXR.OpenXRRuntime.version} api={UnityEngine.XR.OpenXR.OpenXRRuntime.apiVersion} plugin={UnityEngine.XR.OpenXR.OpenXRRuntime.pluginVersion}");
            foreach (var cvo in Object.FindObjectsByType<ControllerVisualOrientation>(FindObjectsSortMode.None))
            {
                var visual = cvo.transform.Find(cvo.name + " Visual");
                sb.AppendLine($"visual {cvo.name}: rolled={cvo.Rolled} visualLocalRot={(visual != null ? visual.localEulerAngles.ToString() : "-")}");
            }
            // XR の入力（Input System を介さない）での握り（device）と先端（pointer）の向き。頭の向きと比べる
            var cam = Camera.main != null ? Camera.main.transform : null;
            foreach (var node in new[] { UnityEngine.XR.XRNode.Head, UnityEngine.XR.XRNode.LeftHand, UnityEngine.XR.XRNode.RightHand })
            {
                var dev = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
                if (!dev.isValid) { sb.AppendLine($"xr {node}: invalid"); continue; }
                sb.Append($"xr {node} '{dev.name}'");
                if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out var grip)) sb.Append($" device={grip.eulerAngles}");
                if (dev.TryGetFeatureValue(new UnityEngine.XR.InputFeatureUsage<Quaternion>("PointerRotation"), out var aim)) sb.Append($" pointer={aim.eulerAngles}");
                sb.AppendLine();
            }
            return sb.ToString();
        }

        /// <summary>uiclick &lt;ボタンの文字&gt; — 表示中のボタンを文字で探して押す（画面の移動用）。</summary>
        public static string UIClick(string[] args)
        {
            var text = string.Join(" ", args);
            foreach (var b in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
            {
                var label = b.GetComponentInChildren<TMPro.TMP_Text>();
                if (b.IsActive() && label != null && label.text.Contains(text)) { b.onClick.Invoke(); return $"clicked '{label.text}'"; }
            }
            return $"no button '{text}'";
        }

        /// <summary>
        /// uipress &lt;left|right&gt; &lt;down|up&gt; — コントローラーのレイの「UI を押す」入力を直接入れる（実機の無い環境で UI を押す確認用）。
        /// down で押し、up で離すとクリックになる。
        /// </summary>
        public static string UIPress(string[] args)
        {
            string hand = args.Length > 0 ? args[0] : "right";
            bool down = args.Length < 2 || args[1] == "down";
            foreach (var nf in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>(FindObjectsSortMode.None))
            {
                if (!nf.transform.parent.name.ToLowerInvariant().Contains(hand)) continue;
                var press = nf.uiPressInput;
                press.inputSourceMode = UnityEngine.XR.Interaction.Toolkit.Inputs.Readers.XRInputButtonReader.InputSourceMode.ManualValue;
                press.QueueManualState(down, down ? 1f : 0f);
                return $"{nf.transform.parent.name} ui press {(down ? "down" : "up")}";
            }
            return $"no active Near-Far interactor for {hand}";
        }

        /// <summary>
        /// settings [open|close] [タブの名前] — 設定画面（PC / VR のどちらか今のリグの方）を開く・閉じる・タブを切り替える。
        /// 返すのは開いているかと、表示中のタブ。
        /// </summary>
        public static string Settings(string[] args)
        {
            var pc = Object.FindFirstObjectByType<PCSettingsMenu>();
            var vr = Object.FindFirstObjectByType<VRSettingsMenu>();
            if (pc == null && vr == null) return "no settings menu";
            if (args.Length > 0 && (args[0] == "open" || args[0] == "close"))
            {
                bool open = args[0] == "open";
                if (pc != null) pc.SetOpen(open); else vr.SetOpen(open);
            }
            var panel = pc != null ? pc.Panel : vr.Panel;
            if (args.Length > 1 && panel != null && !panel.Show(string.Join(" ", args, 1, args.Length - 1))) return $"no tab '{args[1]}'";
            bool isOpen = pc != null ? PCSettingsMenu.IsOpen : vr.IsOpen;
            return $"{(pc != null ? "pc" : "vr")} open={isOpen} tab={(panel != null && panel.Current != null ? panel.Current.Title : "-")} cursor={Cursor.lockState}";
        }

        /// <summary>run &lt;シナリオ名 [シナリオ名...]|all&gt; — <see cref="ScenarioRunner"/> を実行。複数なら順に続けて実行。</summary>
        public static string Run(string[] args)
        {
            var r = ScenarioRunner.Instance;
            if (r == null) return "no ScenarioRunner in scene";
            return r.Run(args.Length > 0 ? string.Join(",", args) : "all");
        }

        /// <summary>rejoinprompt [部屋の名前] — ロビーに「戻りますか？」を出す（見た目の確認用）。</summary>
        public static string RejoinPrompt(string[] args)
        {
            LobbyController.Instance.DebugShowRejoinPrompt(args.Length > 0 ? string.Join(" ", args) : "テストの部屋");
            return $"phase={LobbyController.Instance.Phase}";
        }

        /// <summary>シナリオの実行状況。</summary>
        public static string Scenario(string[] args)
        {
            var r = ScenarioRunner.Instance;
            if (r == null) return "no ScenarioRunner in scene";
            return r.IsRunning ? "running" : r.LastSummary;
        }

        /// <summary>lobbytest host|join|joincode:XXXX — 本番シーンでロビーの通しを確かめる。</summary>
        public static string LobbyTest(string[] args) => LobbyTestDriver.Begin(args.Length > 0 ? args[0] : "host");

        public static string LobbyTestStatus(string[] args)
        {
            var d = LobbyTestDriver.Instance;
            if (d == null) return "not started";
            return d.IsRunning ? "running" : d.Summary;
        }

        public static string Emote(string[] args)
        {
            var e = PCEmoteController.Local;
            if (e == null) return "no local emote controller";
            return e.Request(I(args[0])) ? $"emote {args[0]} requested" : "rejected";
        }

        /// <summary>PC のカメラの中央の先にピンを立てる（見た目の確認用）。</summary>
        public static string Ping(string[] args)
        {
            var p = PCPingController.Local;
            if (p == null) return "no local ping controller";
            // 引数があれば、PC の前方その距離の床に向けて立てる（例: Ping 6）
            if (args.Length > 0 && PCPlayerController.Local != null)
            {
                var cam = PCPlayerController.Local.TargetCamera.transform;
                var flat = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
                var target = cam.position + flat * F(args[0]) + Vector3.down * 3f;
                if (p.FindTarget(new Ray(cam.position, (target - cam.position).normalized), out var pt, out var n) )
                {
                    p.PlaceLocal(pt, n, true);
                    return $"placed at {pt}";
                }
                return "no surface";
            }
            return p.RequestFromCamera() ? $"pinged (pins={p.Pins.Count})" : "rejected";
        }

        /// <summary>エモートのラジアルメニューを開いて、指定した位置の項目を指す（見た目の確認用）。引数なしで閉じる。</summary>
        public static string EmoteWheel(string[] args)
        {
            var wheel = Object.FindFirstObjectByType<PCEmoteWheel>();
            if (wheel == null) return "no emote wheel";
            if (args.Length == 0) { wheel.Close(); return "closed"; }
            wheel.Open();
            wheel.PointAtSlot(I(args[0]));
            return $"open highlighted={wheel.Highlighted}";
        }

        public static string Jump(string[] args)
        {
            var pc = PCPlayerController.Local;
            if (pc == null) return "no PC";
            pc.Jump();
            return "jump";
        }

        /// <summary>move x y — 移動入力を設定（0 0 で停止）。</summary>
        public static string Move(string[] args)
        {
            var pc = PCPlayerController.Local;
            if (pc == null) return "no PC";
            pc.SetMoveInput(new Vector2(F(args[0]), F(args[1])));
            return "move set";
        }

        /// <summary>face yaw — 向きを度で設定。</summary>
        public static string Face(string[] args)
        {
            var pc = PCPlayerController.Local;
            if (pc == null) return "no PC";
            pc.transform.rotation = Quaternion.Euler(0, F(args[0]), 0);
            return "faced";
        }

        public static string Teleport(string[] args)
        {
            var pc = PCPlayerController.Local;
            if (pc == null) return "no PC";
            pc.Teleport(new Vector3(F(args[0]), F(args[1]), F(args[2])), pc.transform.rotation);
            return "teleported";
        }

        public static string Interact(string[] args)
        {
            var pc = PCPlayerController.Local;
            var i = pc != null ? pc.GetComponent<PCInteractor>() : null;
            if (i == null) return "no interactor";
            if (i.Current == null) return "nothing to interact";
            i.TryInteract();
            return $"interacted: {i.Current.Prompt}";
        }

        /// <summary>look pitch — 首の角度（下向きが正）。</summary>
        public static string Look(string[] args)
        {
            var pc = PCPlayerController.Local;
            if (pc == null || pc.POV == null || pc.POV.neck == null) return "no POV";
            pc.POV.SetPitch(F(args[0]));
            return "pitch set";
        }

        public static string Debug(string[] args)
        {
            var game = GameManager.Instance;
            if (game == null) return "no game";
            if (!System.Enum.TryParse<DebugCommand>(args[0], out var cmd)) return "unknown command";
            game.SendDebugCommand(cmd);
            return $"sent {cmd}";
        }

        /// <summary>color Red 1 — 色ボタンを押す / 離す。</summary>
        public static string Color(string[] args)
        {
            var hub = ColorSignalHub.Instance;
            if (hub == null) return "no hub";
            if (!System.Enum.TryParse<ColorId>(args[0], out var c)) return "unknown color";
            bool held = args.Length < 2 || args[1] == "1";
            if (RoleResolver.IsVR) hub.SetHeld(c, held); else hub.DebugSetHeld(c, held);
            return $"{c} {(held ? "pressed" : "released")}";
        }

        /// <summary>place slot x y z rot — VR として配置を要求。</summary>
        public static string Place(string[] args)
        {
            var inv = VRInventory.Instance;
            if (inv == null) return "no inventory";
            int slot = I(args[0]);
            if (slot >= inv.Count) return "empty slot";
            var pos = new Vector3(F(args[1]), F(args[2]), F(args[3]));
            if (RoleResolver.IsVR) inv.RequestPlace(slot, inv[slot], pos, (byte)I(args[4]));
            else inv.DebugRequestPlace(slot, inv[slot], pos, (byte)I(args[4]));
            return $"place requested item {inv[slot]}";
        }

        /// <summary>validate slot x y z rot — 配置判定だけ行う（ローカル）。</summary>
        public static string Validate(string[] args)
        {
            var inv = VRInventory.Instance;
            var game = GameManager.Instance;
            if (inv == null || game == null) return "no game";
            int slot = I(args[0]);
            var def = game.Catalog.Get(inv[slot]) as PathPieceDefinition;
            var pos = PlacementRules.Snap(new Vector3(F(args[1]), F(args[2]), F(args[3])), game.Rules.gridSize);
            return PlacementRules.Validate(def, pos, PlacementRules.RotationFromStep((byte)I(args[4]))).ToString();
        }

        /// <summary>destroy slot uid — 破壊アイテムを使う。</summary>
        public static string Destroy(string[] args)
        {
            var inv = VRInventory.Instance;
            if (inv == null) return "no inventory";
            int slot = I(args[0]);
            inv.RequestDestroy(slot, inv[slot], I(args[1]));
            return "destroy requested";
        }

        public static string PlaceInFront(string[] args)
        {
            var pc = PCPlayerController.Local;
            var inv = VRInventory.Instance;
            if (pc == null || inv == null) return "no PC/inventory";
            var f = Vector3.ProjectOnPlane(pc.transform.forward, Vector3.up).normalized;
            var pos = pc.transform.position + f * (args.Length > 0 ? F(args[0]) : 3f);
            pos.y = pc.transform.position.y - 0.5f;
            inv.DebugPlaceFirst(pos, (byte)(Mathf.RoundToInt(pc.transform.eulerAngles.y / 90f) & 3));
            return "debug place requested";
        }

        /// <summary>
        /// invhand [expand スロット|away|track] — 右手のトラッキングを止めて、腰のカプセル（広げたときの位置）へ伸ばす / 前へ離す。
        /// track でトラッキングに戻す。インベントリの縮小・展開を見る用。
        /// </summary>
        public static string InvHand(string[] args)
        {
            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            var view = origin != null ? origin.GetComponent<VRInventoryView>() : null;
            if (view == null) return "no VRInventoryView (VR role in a game scene)";
            UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor right = null;
            foreach (var n in origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>())
                if (n.transform.parent.name.Contains("Right")) right = n;
            if (right == null) return "no right hand";
            var hand = right.transform.parent;
            string mode = args.Length > 0 ? args[0] : "expand";
            foreach (var mb in hand.GetComponents<MonoBehaviour>())
                if (mb.GetType().Name.Contains("TrackedPoseDriver")) mb.enabled = mode == "track";
            if (mode == "track") return "tracking restored";
            var head = origin.Camera.transform;
            float scale = VRPlayerScale.Of(origin.transform);
            var target = mode == "away"
                ? head.position + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 1.2f * scale
                : view.ExpandedSlotPosition(args.Length > 1 ? I(args[1]) : 0);
            hand.position += target - right.transform.position;
            return $"hand at {Fmt(right.transform.position)} expansion {view.Expansion:0.00}";
        }

        /// <summary>
        /// headcam [pitch|off] — VR の頭の位置から、自分のアバターを映さない設定で、指定の角度だけ下を向いて映すカメラを置く。
        /// </summary>
        public static string HeadCam(string[] args)
        {
            var existing = GameObject.Find("Test Head Camera");
            if (args.Length > 0 && args[0] == "off") { if (existing != null) Object.Destroy(existing); return "removed"; }
            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin == null) return "no XR Origin";
            var head = origin.Camera;
            var go = existing != null ? existing : new GameObject("Test Head Camera");
            if (!go.TryGetComponent<Camera>(out var cam)) cam = go.AddComponent<Camera>();
            cam.CopyFrom(head);
            cam.depth = 100;
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            cam.fieldOfView = args.Length > 1 ? F(args[1]) : 90f;
            float pitch = args.Length > 0 ? F(args[0]) : 50f;
            var flat = Vector3.ProjectOnPlane(head.transform.forward, Vector3.up).normalized;
            go.transform.SetPositionAndRotation(head.transform.position, Quaternion.LookRotation(flat) * Quaternion.Euler(pitch, 0f, 0f));
            return $"head cam pitch {pitch}";
        }
    }
}
