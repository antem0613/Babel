using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Babel.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Babel.Testing
{
    /// <summary>
    /// テスト用シーンで動く自動検証。シナリオはキー入力を介さず、ゲームの処理を直接動かして結果を確かめる。
    /// 結果は "[Scenario] PASS/FAIL" でコンソールに出る。
    ///
    /// 実行: F10 で今のシーン向けのシナリオをすべて実行 / ブリッジの "hook Run &lt;名前|all&gt;"。
    /// シナリオを足すときは <see cref="Scenarios"/> に追加する。
    /// </summary>
    public class ScenarioRunner : MonoBehaviour
    {
        public static ScenarioRunner Instance { get; private set; }

        [Tooltip("このシーンで F10 / all のときに実行するシナリオ名")]
        public string[] sceneScenarios = new string[0];

        public bool IsRunning { get; private set; }
        public string LastSummary { get; private set; } = "";

        int m_Pass, m_Fail;
        readonly List<string> m_Failures = new();

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f10Key.wasPressedThisFrame) Run("all");
        }

        static readonly Dictionary<string, Func<ScenarioRunner, IEnumerator>> Scenarios = new()
        {
            ["pc-jump"] = r => r.PCJump(),
            ["pc-ledge-jump"] = r => r.PCLedgeJump(),
            ["pc-fall-respawn"] = r => r.PCFallRespawn(),
            ["emote"] = r => r.EmoteScenario(),
            ["puzzle-button-door"] = r => r.ButtonDoor(),
            ["puzzle-red-bridge"] = r => r.RedBridge(),
            ["puzzle-combo-door"] = r => r.ComboDoor(),
            ["vr-place"] = r => r.VRPlace(),
            ["vr-destroy"] = r => r.VRDestroy(),
            ["vr-placer-ui"] = r => r.VRPlacerUI(),
            ["story-flow"] = r => r.StoryFlow(),
            ["story-gameover-retry"] = r => r.GameOverRetry(),
            ["endless-generate"] = r => r.EndlessGenerate(),
            ["rising-floor"] = r => r.RisingFloorScenario(),
            ["tuning-live"] = r => r.TuningLive(),
        };

        public static IEnumerable<string> Names => Scenarios.Keys;

        public string Run(string name)
        {
            if (IsRunning) return "already running";
            var names = name == "all" ? sceneScenarios.ToList() : new List<string> { name };
            foreach (var n in names)
                if (!Scenarios.ContainsKey(n)) return $"unknown scenario: {n}. known: {string.Join(", ", Scenarios.Keys)}";
            StartCoroutine(RunAll(names));
            return $"started: {string.Join(", ", names)}";
        }

        IEnumerator RunAll(List<string> names)
        {
            IsRunning = true;
            m_Pass = m_Fail = 0;
            m_Failures.Clear();
            // ゲーム開始を待つ
            float t = 0;
            while ((BabelGameManager.Instance == null || !BabelGameManager.Instance.IsSpawned || BabelGameManager.Instance.State == GameState.Waiting) && t < 10f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            foreach (var n in names)
            {
                Debug.Log($"[Scenario] ---- {n} ----");
                yield return RunSafe(n, Scenarios[n](this));
                if (PC != null) PC.SetMoveInput(Vector2.zero);
                yield return new WaitForSeconds(0.3f);
            }
            LastSummary = $"[Scenario] DONE pass={m_Pass} fail={m_Fail}" + (m_Fail > 0 ? " failures: " + string.Join(" | ", m_Failures) : "");
            Debug.Log(LastSummary);
            IsRunning = false;
        }

        /// <summary>シナリオ内で例外が出ても、そのシナリオを失敗にして次へ進む。</summary>
        IEnumerator RunSafe(string name, IEnumerator routine)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            while (stack.Count > 0)
            {
                object current;
                try
                {
                    if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                    current = stack.Peek().Current;
                }
                catch (Exception e)
                {
                    Check(false, $"{name}: 例外 {e.GetType().Name}: {e.Message}");
                    Debug.LogException(e);
                    yield break;
                }
                if (current is IEnumerator nested) stack.Push(nested);
                else yield return current;
            }
        }

        void Check(bool ok, string what)
        {
            if (ok) { m_Pass++; Debug.Log($"[Scenario] PASS {what}"); }
            else { m_Fail++; m_Failures.Add(what); Debug.LogWarning($"[Scenario] FAIL {what}"); }
        }

        static PCPlayerController PC => PCPlayerController.Local;
        static BabelGameManager Game => BabelGameManager.Instance;

        IEnumerator WaitGrounded(float timeout = 3f)
        {
            float t = 0;
            while (PC != null && !PC.IsGrounded && t < timeout) { t += Time.deltaTime; yield return null; }
            yield return null;
        }

        IEnumerator TeleportAndSettle(Vector3 pos, float yaw = 0f)
        {
            PC.Teleport(pos, Quaternion.Euler(0, yaw, 0));
            yield return new WaitForSeconds(0.2f);
            yield return WaitGrounded();
        }

        // ---------------- PC ----------------

        IEnumerator PCJump()
        {
            if (PC == null) { Check(false, "PC がいない"); yield break; }
            var spawn = Game.Track.SpawnPose.position;
            yield return TeleportAndSettle(spawn);
            float startY = PC.transform.position.y;

            PC.Jump();
            float peak1 = startY;
            for (float t = 0; t < 0.35f; t += Time.deltaTime) { peak1 = Mathf.Max(peak1, PC.transform.position.y); yield return null; }
            PC.Jump(); // 空中ジャンプ
            float peak2 = peak1;
            for (float t = 0; t < 0.6f; t += Time.deltaTime) { peak2 = Mathf.Max(peak2, PC.transform.position.y); yield return null; }
            PC.Jump(); // 3 回目は効かないはず
            float peak3 = peak2;
            float yAt3 = PC.transform.position.y;
            for (float t = 0; t < 0.4f; t += Time.deltaTime) { peak3 = Mathf.Max(peak3, PC.transform.position.y); yield return null; }

            Check(peak1 - startY > 1.0f, $"地上ジャンプで 1m 以上上がる ({peak1 - startY:0.00}m)");
            Check(peak2 - peak1 > 0.5f, $"空中ジャンプでさらに上がる ({peak2 - peak1:0.00}m)");
            Check(peak3 <= Mathf.Max(peak2, yAt3) + 0.05f, "3 回目のジャンプは効かない");
            yield return WaitGrounded();
        }

        /// <summary>調整値を再生中に変えると、すぐ動きに反映されるか。</summary>
        IEnumerator TuningLive()
        {
            if (PC == null) { Check(false, "PC がいない"); yield break; }
            var tuning = BabelTuning.Current;
            Check(tuning != null && tuning.name == BabelTuning.k_ResourcePath, "Resources の BabelTuning を読んでいる");
            float original = tuning.jumpSpeed;
            try
            {
                yield return TeleportAndSettle(Game.Track.SpawnPose.position);
                float y0 = PC.transform.position.y;
                PC.Jump();
                float peakA = y0;
                for (float t = 0; t < 1f; t += Time.deltaTime) { peakA = Mathf.Max(peakA, PC.transform.position.y); yield return null; }
                yield return WaitGrounded();

                tuning.jumpSpeed = original * 1.5f;
                y0 = PC.transform.position.y;
                PC.Jump();
                float peakB = y0;
                for (float t = 0; t < 1.2f; t += Time.deltaTime) { peakB = Mathf.Max(peakB, PC.transform.position.y); yield return null; }
                Check(peakB - y0 > (peakA - y0) * 1.8f, $"ジャンプ初速を 1.5 倍にすると高さが約 2.25 倍（{peakA - y0:0.00}m → {peakB - y0:0.00}m）");
            }
            finally
            {
                tuning.jumpSpeed = original;
            }
            yield return WaitGrounded();
        }

        IEnumerator PCLedgeJump()
        {
            if (PC == null) { Check(false, "PC がいない"); yield break; }
            // 高台から歩いて落ちたあと、空中ジャンプは 1 回だけ（以前は無限にできた）
            var deck = GameObject.Find("HighDeck");
            if (deck == null) { Check(false, "HighDeck が無い（T01 で実行）"); yield break; }
            var top = deck.transform.position + Vector3.up * 0.3f;
            // 横（+X）に歩いて落ちる。-Z 側は階段につながっているので使わない
            yield return TeleportAndSettle(top, 90f);
            PC.SetMoveInput(new Vector2(0, 1));
            // 接地判定は歩行中にちらつくので、0.25 秒続けて浮いたら「落ちた」とみなす
            float airborne = 0, t0 = 0;
            while (airborne < 0.25f && t0 < 4f)
            {
                airborne = PC.IsGrounded ? 0 : airborne + Time.deltaTime;
                t0 += Time.deltaTime;
                yield return null;
            }
            PC.SetMoveInput(Vector2.zero);

            float y0 = PC.transform.position.y;
            PC.Jump();
            float peakA = y0;
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { peakA = Mathf.Max(peakA, PC.transform.position.y); yield return null; }
            float yB = PC.transform.position.y;
            PC.Jump();
            float peakB = yB;
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { peakB = Mathf.Max(peakB, PC.transform.position.y); yield return null; }

            Check(peakA - y0 > 0.4f, $"落下中の 1 回目の空中ジャンプは効く ({peakA - y0:0.00}m)");
            // 1 回目の上昇の残り（約 0.2m）以上に上がっていなければ、2 回目は効いていない
            Check(peakB - yB < 0.5f, $"落下中の 2 回目は効かない ({peakB - yB:0.00}m)");
            yield return WaitGrounded(5f);
        }

        IEnumerator PCFallRespawn()
        {
            if (PC == null) { Check(false, "PC がいない"); yield break; }
            var respawner = PC.GetComponent<PCRespawner>();
            bool fired = false;
            Action onRespawn = () => fired = true;
            respawner.Respawned += onRespawn;
            // 地面のない遠く上空から落とす
            PC.Teleport(new Vector3(200, 40, 200), Quaternion.identity);
            float t = 0;
            while (!fired && t < 8f) { t += Time.deltaTime; yield return null; }
            respawner.Respawned -= onRespawn;
            Check(fired, "落下すると復帰する");
            var expected = Game.Track.RespawnPose(Game.CurrentCheckpoint, Game.Config).position;
            Check(Vector3.Distance(PC.transform.position, expected) < 2f, "復帰位置は最後のチェックポイント（またはスポーン）");
            yield return WaitGrounded();
        }

        IEnumerator EmoteScenario()
        {
            var emote = PCEmoteController.Local;
            if (emote == null || PC == null) { Check(false, "エモートコントローラーが無い"); yield break; }
            var cam = PC.TargetCamera.transform;
            var camHome = cam.localPosition;

            Check(emote.Set != null && emote.Set.entries.All(e => e.clip != null), "エモートのクリップがすべて設定されている");
            var animator = emote.GetComponentInChildren<Animator>();
            Check(animator != null && animator.runtimeAnimatorController != null, "アバターに Animator Controller がある");

            Check(emote.Request(0), "エモート 0 を要求できる");
            yield return new WaitForSeconds(0.6f);
            Check(emote.IsPlaying && emote.CurrentIndex == 0, "エモート再生中になる");
            var info = animator.GetCurrentAnimatorStateInfo(0);
            var next = animator.GetNextAnimatorStateInfo(0);
            Check(info.IsName(emote.Set.entries[0].stateName) || next.IsName(emote.Set.entries[0].stateName), "Animator がエモートのステートにいる");
            Check(Vector3.Distance(cam.localPosition, camHome) > 1f, "再生中はカメラが三人称に引く");

            var renderers = emote.GetComponentsInChildren<Renderer>();
            Check(renderers.Length == 0 || renderers.Any(r => r.enabled), "再生中は自分のアバターが見える");

            float duration = emote.Set.entries[0].Duration;
            yield return new WaitForSeconds(duration + 0.8f);
            Check(!emote.IsPlaying, "クリップの長さで終わる");
            Check(Vector3.Distance(cam.localPosition, camHome) < 0.2f, "終わるとカメラが一人称に戻る");
            Check(renderers.Length == 0 || renderers.All(r => !r.enabled), "一人称では自分のアバターを隠す");
        }

        // ---------------- Puzzles ----------------

        static PuzzleHost FindHost(string pieceName) =>
            PuzzleHost.All.FirstOrDefault(h => h != null && h.name.StartsWith(pieceName));

        IEnumerator ButtonDoor()
        {
            var host = FindHost("ButtonDoor");
            if (host == null || PC == null) { Check(false, "ButtonDoor が無い（T03 で実行）"); yield break; }
            var button = host.GetComponentInChildren<PCButton>();
            var door = host.GetComponentInChildren<SlidingDoor>();
            var doorClosedY = door.transform.position.y;

            // ボタンの手前に立って見る
            var bpos = button.transform.position;
            var stand = bpos + new Vector3(0, 0, -1.2f);
            stand.y = host.transform.position.y + 0.55f;
            yield return TeleportAndSettle(stand, 0f);
            var eye = PC.TargetCamera.transform.position;
            var toButton = bpos - eye;
            PC.POV.SetPitch(-Mathf.Atan2(toButton.y, new Vector2(toButton.x, toButton.z).magnitude) * Mathf.Rad2Deg);
            yield return null;
            yield return null;

            var interactor = PC.GetComponent<PCInteractor>();
            Check((interactor.Current as PCButton) == button, $"ボタンが「使う」の対象になる（{(interactor.Current != null ? interactor.Current.Prompt : "なし")}）");
            Check(!button.IsOn, "最初はボタン off");
            interactor.TryInteract();
            yield return new WaitForSeconds(0.4f);
            Check(button.IsOn, "使うとボタン on");
            yield return new WaitForSeconds(1.2f);
            Check(door.transform.position.y < doorClosedY - 1.5f, "扉が開く（沈む）");
            yield return new WaitForSeconds(button.duration);
            Check(!button.IsOn, $"{button.duration} 秒で off に戻る");
            PC.POV.SetPitch(0);
        }

        IEnumerator RedBridge()
        {
            var host = FindHost("RedBridge");
            var hub = ColorSignalHub.Instance;
            if (host == null || hub == null) { Check(false, "RedBridge が無い（T03 で実行）"); yield break; }
            var bridge = host.transform.Find("Bridge").gameObject;
            Check(!bridge.activeSelf, "赤を押す前は橋が無い");
            hub.DebugSetHeld(ColorId.Red, true);
            yield return new WaitForSeconds(0.3f);
            Check(hub.IsHeld(ColorId.Red), "赤の押下が同期される");
            Check(bridge.activeSelf, "赤を押している間は橋が出る");
            hub.DebugSetHeld(ColorId.Red, false);
            yield return new WaitForSeconds(0.3f);
            Check(!bridge.activeSelf, "離すと橋が消える");
        }

        IEnumerator ComboDoor()
        {
            var host = FindHost("ComboDoor");
            var hub = ColorSignalHub.Instance;
            if (host == null || hub == null) { Check(false, "ComboDoor が無い（T03 で実行）"); yield break; }
            var gate = host.GetComponent<LogicGate>();
            var button = host.GetComponentInChildren<PCButton>();
            PuzzleStateStore.Instance.RequestInteract(button);
            yield return new WaitForSeconds(0.3f);
            Check(button.IsOn && !gate.IsOn, "ボタンだけでは開かない（AND）");
            hub.DebugSetHeld(ColorId.Red, true);
            yield return new WaitForSeconds(0.3f);
            Check(gate.IsOn, "ボタン + 赤で開く");
            hub.DebugSetHeld(ColorId.Red, false);
            yield return new WaitForSeconds(0.3f);
            Check(!gate.IsOn, "赤を離すと閉じる");
        }

        // ---------------- VR placement ----------------

        IEnumerator EnsureItems()
        {
            Game.SendDebugCommand(DebugCommand.ClearInventory);
            yield return new WaitForSeconds(0.2f);
            Game.SendDebugCommand(DebugCommand.Refill);
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>VR ロールなら通常の要求、PC ロール（1 人テスト）ならロール検証だけ省いた要求で置く。</summary>
        static void RequestPlace(int slot, Vector3 pos, byte rot)
        {
            var inv = VRInventory.Instance;
            if (RoleResolver.IsVR) inv.RequestPlace(slot, inv[slot], pos, rot);
            else inv.DebugRequestPlace(slot, inv[slot], pos, rot);
        }

        int FirstPathSlot()
        {
            var inv = VRInventory.Instance;
            for (int i = 0; i < inv.Count; i++) if (Game.Catalog.Get(inv[i]) is PathPieceDefinition) return i;
            return -1;
        }

        IEnumerator VRPlace()
        {
            var inv = VRInventory.Instance;
            var registry = PlacedPieceRegistry.Instance;
            var station = Game.CurrentStation;
            if (inv == null || station == null || station.placementVolume == null) { Check(false, "配置範囲が無い（T02/T04 で実行）"); yield break; }
            yield return EnsureItems();

            int answered = -1;
            Action<PlacementResult> onAnswer = r => answered = (int)r;
            inv.RequestAnswered += onAnswer;

            // 範囲外
            int slot = FirstPathSlot();
            int before = registry.Count;
            answered = -1;
            RequestPlace(slot, station.placementVolume.bounds.max + Vector3.one * 20f, 0);
            yield return new WaitForSeconds(0.4f);
            Check(answered == (int)PlacementResult.OutOfArea, $"範囲外は OutOfArea で断られる ({(PlacementResult)answered})");
            Check(registry.Count == before, "断られたら道は増えない");

            // 範囲内の空中（何とも重ならない場所）
            var center = station.placementVolume.bounds.center;
            int countBefore = inv.Count;
            answered = -1;
            RequestPlace(slot, center, 1);
            yield return new WaitForSeconds(0.4f);
            Check(answered == (int)PlacementResult.Ok, $"範囲内なら置ける ({(PlacementResult)answered})");
            Check(registry.Count == before + 1, "道が 1 つ増える");
            Check(inv.Count == countBefore - 1, "インベントリが 1 つ減る");
            var placed = registry.Instances.Values.LastOrDefault();
            Check(placed != null && Mathf.Approximately(placed.transform.eulerAngles.y, 90f), "回転（90°）が反映される");
            Check(placed != null && Vector3.Distance(placed.transform.position, PlacementRules.Snap(center, Game.Config.gridSize)) < 0.01f, "グリッドにスナップされる");

            // 同じ場所に重ねる
            slot = FirstPathSlot();
            if (slot >= 0)
            {
                answered = -1;
                RequestPlace(slot, center, 1);
                yield return new WaitForSeconds(0.4f);
                Check(answered == (int)PlacementResult.Overlap, $"重なる場所は Overlap で断られる ({(PlacementResult)answered})");
            }
            inv.RequestAnswered -= onAnswer;
        }

        /// <summary>実際の VR リグの部品（腰のカプセル、配置プレビュー）が動くかの確認。掴む操作そのものは手で確認する。</summary>
        IEnumerator VRPlacerUI()
        {
            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin == null) { Check(false, "XR Origin が無い（VR ロールで実行）"); yield break; }
            yield return EnsureItems();
            yield return new WaitForSeconds(0.3f);

            var view = origin.GetComponent<VRInventoryView>();
            var placer = origin.GetComponent<VRPathPlacer>();
            Check(view != null && placer != null, "VR リグにインベントリ表示と配置コンポーネントが付く");
            var capsules = origin.transform.Find("Inventory Capsules");
            Check(capsules != null && capsules.childCount == VRInventory.Instance.Capacity, $"腰にカプセルが上限数並ぶ（{(capsules != null ? capsules.childCount : 0)}）");

            var interactor = origin.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>();
            Check(interactor != null, "手のインタラクターがある");
            int slot = FirstPathSlot();
            if (interactor == null || slot < 0) yield break;

            placer.Begin(slot, VRInventory.Instance[slot], interactor);
            yield return null;
            yield return null;
            var ghost = FindObjectsByType<PlacementIgnore>(FindObjectsSortMode.None).FirstOrDefault(p => p.name.StartsWith("Ghost"));
            Check(placer.IsActive && ghost != null, "掴むと配置プレビューが出る");
            Debug.Log($"[Scenario] info: プレビュー位置 {(ghost != null ? ghost.transform.position.ToString() : "-")} 判定 {placer.LastResult}");
            placer.Cancel();
            yield return null;
            ghost = FindObjectsByType<PlacementIgnore>(FindObjectsSortMode.None).FirstOrDefault(p => p.name.StartsWith("Ghost"));
            Check(!placer.IsActive && ghost == null, "離すとプレビューが消える");
        }

        IEnumerator VRDestroy()
        {
            var inv = VRInventory.Instance;
            var registry = PlacedPieceRegistry.Instance;
            if (inv == null || registry == null) { Check(false, "インベントリが無い"); yield break; }
            if (registry.Count == 0) yield return VRPlace();
            Game.SendDebugCommand(DebugCommand.GiveDestroyer);
            yield return new WaitForSeconds(0.3f);
            if (inv.Count == 0 || Game.Catalog.Get(inv[inv.Count - 1]) is not DestroyerDefinition)
            {
                // 上限で入らなかったら 1 つ使ってから
                Game.SendDebugCommand(DebugCommand.ClearInventory);
                yield return new WaitForSeconds(0.2f);
                Game.SendDebugCommand(DebugCommand.GiveDestroyer);
                yield return new WaitForSeconds(0.3f);
            }
            int slot = inv.Count - 1;
            Check(slot >= 0 && Game.Catalog.Get(inv[slot]) is DestroyerDefinition, "破壊アイテムを持っている");
            if (registry.Count == 0) { Check(false, "壊す道が無い"); yield break; }
            int target = registry.Instances.Keys.Last();
            int before = registry.Count;
            int destroyersBefore = inv.ToList().Count(id => Game.Catalog.Get(id) is DestroyerDefinition);
            inv.RequestDestroy(slot, inv[slot], target);
            yield return new WaitForSeconds(0.4f);
            Check(registry.Count == before - 1 && !registry.Instances.ContainsKey(target), "狙った道が消える");
            int destroyersAfter = inv.ToList().Count(id => Game.Catalog.Get(id) is DestroyerDefinition);
            Check(destroyersAfter == destroyersBefore - 1, "破壊アイテムは使うと 1 つ消える");
        }

        // ---------------- Flow ----------------

        IEnumerator StoryFlow()
        {
            if (Game.Mode != GameMode.Story) { Check(false, "ストーリーのシーンで実行"); yield break; }
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
            var inv = VRInventory.Instance;
            Check(Game.State == GameState.Playing && Game.CurrentCheckpoint == -1, "開始時はチェックポイント未通過");
            Check(inv.Count == Mathf.Min(Game.Config.initialFill, Game.Config.inventoryCapacity), $"初期アイテム数 = {Game.Config.initialFill}");

            // 2 個使ってからチェックポイント
            Game.SendDebugCommand(DebugCommand.ClearInventory);
            yield return new WaitForSeconds(0.3f);
            var stationBefore = Game.CurrentStation;
            var cp0 = Game.Track.GetCheckpoint(0, Game.Config);
            PC.Teleport(cp0.transform.position + Vector3.up * 0.2f, Quaternion.identity);
            yield return new WaitForSeconds(1f);
            Check(Game.CurrentCheckpoint == 0, "チェックポイント 0 に触れると通過になる");
            Check(inv.Count == Game.Config.refillPerCheckpoint, $"通過で {Game.Config.refillPerCheckpoint} 個補充される（{inv.Count}）");
            Check(Game.CurrentStation != stationBefore, "VR の立ち位置（区間）が切り替わる");

            // 順番を飛ばしたゴールは無効
            if (Game.StoryCheckpointCount > 1)
            {
                PC.Teleport(Game.Track.goal.transform.position + Vector3.up * 0.2f, Quaternion.identity);
                yield return new WaitForSeconds(0.8f);
                Check(Game.State == GameState.Playing, "最後のチェックポイント前のゴールは無効");
            }

            for (int i = Game.CurrentCheckpoint + 1; i < Game.StoryCheckpointCount; i++)
            {
                var cp = Game.Track.GetCheckpoint(i, Game.Config);
                PC.Teleport(cp.transform.position + Vector3.up * 0.2f, Quaternion.identity);
                yield return new WaitForSeconds(0.8f);
            }
            Check(Game.IsGoalActive, "全チェックポイントでゴールが有効になる");
            PC.Teleport(Game.Track.goal.transform.position + Vector3.up * 0.2f, Quaternion.identity);
            yield return new WaitForSeconds(0.8f);
            Check(Game.State == GameState.Cleared, "ゴールでクリア");
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.6f);
            Check(Game.State == GameState.Playing && Game.CurrentCheckpoint == -1, "リスタートで最初から");
        }

        IEnumerator GameOverRetry()
        {
            if (Game.Mode != GameMode.Story) { Check(false, "ストーリーのシーンで実行"); yield break; }
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
            var inv = VRInventory.Instance;
            var registry = PlacedPieceRegistry.Instance;
            var snapshot = inv.ToList();

            // 1 個置いてからギブアップ
            int slot = FirstPathSlot();
            var center = Game.CurrentStation.placementVolume.bounds.center;
            RequestPlace(slot, center, 0);
            yield return new WaitForSeconds(0.4f);
            Check(registry.Count == 1, "道を 1 つ置いた");
            Game.GiveUp();
            yield return new WaitForSeconds(0.3f);
            Check(Game.State == GameState.GameOver, "ギブアップでゲームオーバー");
            yield return new WaitForSeconds(Game.Config.gameOverDelay + 0.6f);
            Check(Game.State == GameState.Playing, "しばらくするとリトライ");
            Check(registry.Count == 0, "その区間に置いた道は消える");
            Check(inv.ToList().SequenceEqual(snapshot), "インベントリはチェックポイント時点に戻る");

            // 詰み判定: 空にして待つ（stuckTimeout が長い設定なら省略）
            if (Game.Config.stuckTimeout <= 40f)
            {
                Game.SendDebugCommand(DebugCommand.ClearInventory);
                float t = 0;
                while (Game.State == GameState.Playing && t < Game.Config.stuckTimeout + 3f) { t += Time.deltaTime; yield return null; }
                Check(Game.State == GameState.GameOver, $"アイテム切れで {Game.Config.stuckTimeout} 秒動けないとゲームオーバー（{t:0.0}s）");
                yield return new WaitForSeconds(Game.Config.gameOverDelay + 0.6f);
            }
        }

        IEnumerator RisingFloorScenario()
        {
            var floor = RisingFloor.Instance;
            if (floor == null || !Game.Config.risingFloorEnabled) { Check(false, "せり上がる床が無効（T04/T05 で実行）"); yield break; }
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.6f);
            Check(!floor.IsActive, "開始直後は床が動いていない");

            // 開始高さより上の足場（ゴールの台）に立つ
            var high = Game.Track.goal != null ? Game.Track.goal.transform.position : Game.Track.GetCheckpoint(Game.Track.checkpoints.Count - 1, Game.Config).transform.position;
            PC.Teleport(high + Vector3.up * 0.2f, Quaternion.identity);
            float t = 0;
            while (!floor.IsActive && t < 4f) { t += Time.deltaTime; yield return null; }
            Check(floor.IsActive, $"最高到達高さ {Game.Config.risingStartHeight}m 超えで上昇開始（高さ {Game.MaxHeight:0.0}m）");
            Check(floor.Height < PC.transform.position.y - Game.Config.risingStartDepth + 1f, $"開始位置は {Game.Config.risingStartDepth}m 下（{PC.transform.position.y - floor.Height:0.0}m 下）");

            float h1 = floor.Height;
            yield return new WaitForSeconds(2f);
            float rise = floor.Height - h1;
            Check(rise > Game.Config.risingSpeed * 1.5f, $"上昇している（2 秒で {rise:0.00}m）");

            // 足元まで上げる → ゲームオーバー
            Game.SendDebugCommand(DebugCommand.RaiseFloor);
            t = 0;
            while (Game.State == GameState.Playing && t < 4f) { t += Time.deltaTime; yield return null; }
            Check(Game.State == GameState.GameOver, "床に触れるとゲームオーバー");
            float frozen = floor.Height;
            yield return new WaitForSeconds(1f);
            Check(Mathf.Abs(floor.Height - frozen) < 0.01f, "ゲームオーバー中は止まる");

            if (Game.Mode == GameMode.Story)
            {
                t = 0;
                while (Game.State != GameState.Playing && t < Game.Config.gameOverDelay + 3f) { t += Time.deltaTime; yield return null; }
                yield return new WaitForSeconds(1f);
                Check(Game.State == GameState.Playing, "リトライで再開（すぐ再ゲームオーバーにならない）");
                Check(PC.transform.position.y - floor.Height > Game.Config.risingRetryMargin - 1f, $"リトライ時は床が復帰位置の下まで戻る（{PC.transform.position.y - floor.Height:0.0}m 下）");
            }
            else
            {
                yield return new WaitForSeconds(Game.Config.gameOverDelay + 0.6f);
                Check(Game.State == GameState.Ended, "エンドレスでは結果表示へ");
            }
        }

        IEnumerator EndlessGenerate()
        {
            if (Game.Mode != GameMode.Endless) { Check(false, "エンドレスのシーンで実行"); yield break; }
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
            int placedCount = Game.Track.checkpoints.Count;
            for (int i = 0; i < placedCount + 2; i++)
            {
                Game.SendDebugCommand(DebugCommand.NextCheckpoint);
                yield return new WaitForSeconds(0.6f);
            }
            Check(Game.CurrentCheckpoint == placedCount + 1, $"事前配置を越えてチェックポイントが続く（{Game.CurrentCheckpoint}）");
            var generated = Game.Track.GetCheckpoint(placedCount + 1, Game.Config);
            Check(generated != null && generated.transform.position.y > Game.Track.checkpoints[placedCount - 1].transform.position.y, "生成されたチェックポイントは上にある");
            Check(Game.CurrentStation != null && Game.CurrentStation.placementVolume != null, "生成区間にも VR の立ち位置と配置範囲がある");
            Check(Game.State == GameState.Playing, "ゴールが無いので続く");
            Game.GiveUp();
            yield return new WaitForSeconds(Game.Config.gameOverDelay + 0.6f);
            Check(Game.State == GameState.Ended, "エンドレスのゲームオーバーは結果表示へ");
        }
    }
}
