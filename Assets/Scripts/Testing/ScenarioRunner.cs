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
    /// 実行: F10 で今のシーン向けのシナリオをすべて実行 / ブリッジの "hook Run &lt;名前[,名前...]|all&gt;"。
    /// シナリオを足すときは <see cref="Scenarios"/> に追加する。
    /// </summary>
    public partial class ScenarioRunner : MonoBehaviour
    {
        public static ScenarioRunner Instance { get; private set; }

        [Tooltip("このシーンで F10 / all のときに実行するシナリオ名")]
        public string[] sceneScenarios = new string[0];

        public bool IsRunning { get; private set; }
        public string LastSummary { get; private set; } = "";

        int m_Pass, m_Fail;
        readonly List<string> m_Failures = new();

        void Awake() => Instance = this;

        /// <summary>
        /// ビルドしたテスト用プレイヤーで使う: <c>-babelScenario 名前</c> で起動時にシナリオを実行し、
        /// <c>-babelQuitWhenDone</c> があれば終わったら終了する（結果はログファイルに出る）。
        /// </summary>
        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (!args[i].Equals("-babelScenario", StringComparison.OrdinalIgnoreCase)) continue;
                bool quit = args.Any(a => a.Equals("-babelQuitWhenDone", StringComparison.OrdinalIgnoreCase));
                StartCoroutine(AutoRun(args[i + 1], quit));
                break;
            }
        }

        IEnumerator AutoRun(string names, bool quit)
        {
            yield return new WaitForSeconds(1f);
            Debug.Log($"[Scenario] auto-run: {names}");
            var list = names.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToList();
            foreach (var n in list)
                if (!Scenarios.ContainsKey(n)) { Debug.LogError($"[Scenario] unknown scenario {n}"); yield break; }
            yield return RunAll(list);
            if (quit)
            {
                yield return new WaitForSeconds(2f);
                Application.Quit();
            }
        }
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
            ["pc-below-checkpoint"] = r => r.PCBelowCheckpoint(),
            ["piece-cleanup"] = r => r.PieceCleanup(),
            ["emote"] = r => r.EmoteScenario(),
            ["puzzle-button-door"] = r => r.ButtonDoor(),
            ["puzzle-red-bridge"] = r => r.RedBridge(),
            ["puzzle-combo-door"] = r => r.ComboDoor(),
            ["vr-place"] = r => r.VRPlace(),
            ["vr-destroy"] = r => r.VRDestroy(),
            ["vr-placer-ui"] = r => r.VRPlacerUI(),
            ["vr-grab-release"] = r => r.VRGrabRelease(),
            ["vr-foot-height"] = r => r.VRFootHeight(),
            ["course-flow"] = r => r.CourseFlow(),
            ["gameover-retry"] = r => r.GameOverRetry(),
            ["endless-generate"] = r => r.EndlessGenerate(),
            ["net-pc"] = r => r.NetPC(),
            ["net-vr"] = r => r.NetVR(),
            ["rising-floor"] = r => r.RisingFloorScenario(),
            ["vr-color-buttons"] = r => r.VRColorButtonsScenario(),
            ["pieces-data"] = r => r.PiecesData(),
            ["draw-weights"] = r => r.DrawWeights(),
            ["attach-rules"] = r => r.AttachRules(),
            ["pad-bounce"] = r => r.PadBounce(),
            ["conveyor-wind"] = r => r.ConveyorWind(),
            ["crumble"] = r => r.Crumble(),
            ["ladder-cable"] = r => r.LadderCable(),
            ["pc-run"] = r => r.PCRun(),
            ["pc-crouch"] = r => r.PCCrouch(),
            ["crouch-pieces"] = r => r.CrouchPieces(),
            ["run-pieces"] = r => r.RunPieces(),
            ["supply-pieces"] = r => r.SupplyPieces(),
            ["visibility-pieces"] = r => r.VisibilityPieces(),
            ["warp"] = r => r.WarpScenario(),
            ["generated-pieces"] = r => r.GeneratedPieces(),
            ["generated-gimmicks"] = r => r.GeneratedGimmicks(),
            ["generated-combo"] = r => r.GeneratedCombo(),
            ["puzzle-tuning"] = r => r.PuzzleTuning(),
            ["skip-guards"] = r => r.SkipGuards(),
            ["cannon"] = r => r.CannonScenario(),
            ["zipline-sockets"] = r => r.ZiplineSockets(),
            ["vr-zipline"] = r => r.VRZipline(),
            ["vr-generated"] = r => r.VRGenerated(),
            ["moving-pieces"] = r => r.MovingPieces(),
            ["color-pieces"] = r => r.ColorPieces(),
            ["pc-settings"] = r => r.PCSettings(),
            ["pc-ping"] = r => r.PCPing(),
            ["vr-settings"] = r => r.VRSettings(),
            ["partner-wait"] = r => r.PartnerWait(),
        };

        public static IEnumerable<string> Names => Scenarios.Keys;

        public string Run(string name)
        {
            if (IsRunning) return "already running";
            // "all" はこのシーンの既定のシナリオ。ほかはカンマか空白で区切って複数指定できる
            var names = name == "all" ? sceneScenarios.ToList()
                : name.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            if (names.Count == 0) return "no scenario given";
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
            while ((GameManager.Instance == null || !GameManager.Instance.IsSpawned || GameManager.Instance.State == GameState.Waiting) && t < 10f)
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
        static GameManager Game => GameManager.Instance;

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
            float yAt2 = PC.transform.position.y;
            PC.Jump(); // 空中では効かないはず（2 段ジャンプは廃止）
            float peak2 = peak1;
            for (float t = 0; t < 0.6f; t += Time.deltaTime) { peak2 = Mathf.Max(peak2, PC.transform.position.y); yield return null; }

            Check(peak1 - startY > 1.0f, $"地上ジャンプで 1m 以上上がる ({peak1 - startY:0.00}m)");
            // 1 回目の上昇の残り（0.35 秒時点で約 0.2m）より上がっていなければ、空中のジャンプは効いていない
            Check(peak2 - yAt2 < 0.35f, $"空中ではジャンプできない（{peak2 - yAt2:0.00}m）");
            yield return WaitGrounded();
        }

        IEnumerator PCLedgeJump()
        {
            if (PC == null) { Check(false, "PC がいない"); yield break; }
            // 高台から歩いて落ちたあとは、もうジャンプできない（2 段ジャンプは廃止。落ちた直後の短い猶予を過ぎたあと）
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

            Check(peakA - y0 < 0.05f, $"足場から落ちている最中はジャンプできない ({peakA - y0:0.00}m)");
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
            var expected = Game.Track.RespawnPose(Game.CurrentCheckpoint, Game.Rules).position;
            Check(Vector3.Distance(PC.transform.position, expected) < 2f, "復帰位置は最後のチェックポイント（またはスポーン）");
            yield return WaitGrounded();
        }

        /// <summary>今のチェックポイントより下の階層（前の区間の道）に立つと復帰し、今の区間の道なら低くても復帰しない。</summary>
        IEnumerator PCBelowCheckpoint()
        {
            var registry = PlacedPieceRegistry.Instance;
            if (PC == null || registry == null || Game.Track == null) { Check(false, "コースが無い（T04 で実行）"); yield break; }
            float depth = Game.Rules.belowCheckpointRespawnDepth;
            if (depth <= 0f) { Check(false, "belowCheckpointRespawnDepth が無効"); yield break; }

            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
            var cp0 = Game.Track.GetCheckpoint(0, Game.Rules);
            if (cp0 == null) { Check(false, "チェックポイントが無い"); yield break; }
            PC.Teleport(cp0.transform.position + Vector3.up * 0.2f, Quaternion.identity);
            yield return new WaitForSeconds(1f);
            Check(Game.CurrentCheckpoint == 0, "チェックポイント 0 を通過した");
            var respawnAt = Game.Track.RespawnPose(0, Game.Rules).position;

            var respawner = PC.GetComponent<PCRespawner>();
            bool fired = false;
            Action onRespawn = () => fired = true;
            respawner.Respawned += onRespawn;

            // 地面のない遠くに、チェックポイントより depth + 3 m 下を上面にした広場を置く
            const int plazaId = 4;
            var def = Game.Catalog.Get(plazaId) as PathPieceDefinition;
            if (def == null) { Check(false, "広場（ID 4）が無い"); respawner.Respawned -= onRespawn; yield break; }
            float top = respawnAt.y - depth - 3f;
            var spot = Game.Track.Center + new Vector3(200f, 0f, 200f);
            var origin = new Vector3(spot.x, top - def.GetBounds(0).max.y, spot.z);
            var standAt = new Vector3(spot.x, top + 0.2f, spot.z) + def.GetBounds(0).center.x * Vector3.right + def.GetBounds(0).center.z * Vector3.forward;

            // 前の区間の道（下の階層）→ 復帰する
            int oldUid = registry.AuthorityAdd(plazaId, 0, origin, 0, Game.Section - 1);
            yield return new WaitForSeconds(0.2f);
            PC.Teleport(standAt, Quaternion.identity);
            float t = 0;
            while (!fired && t < 2f) { t += Time.deltaTime; yield return null; }
            Check(fired, "前の区間の道（チェックポイントより下）に立つと復帰する");
            Check(Vector3.Distance(PC.transform.position, respawnAt) < 2f, "復帰先は今のチェックポイント");
            registry.AuthorityRemove(oldUid);
            yield return new WaitForSeconds(0.2f);

            // 今の区間の道 → 低くても復帰しない
            fired = false;
            int curUid = registry.AuthorityAdd(plazaId, 0, origin, 0, Game.Section);
            yield return new WaitForSeconds(0.2f);
            PC.Teleport(standAt, Quaternion.identity);
            yield return WaitGrounded();
            yield return new WaitForSeconds(1f);
            string ground = PC.TryGetGround(out var hit)
                ? $"{hit.collider.name} / 区間 {(PlacedPieceInstance.FromCollider(hit.collider) is { } gp ? gp.Section.ToString() : "道でない")}"
                : "なし";
            Check(!fired && PC.IsGrounded && PC.transform.position.y < respawnAt.y - depth,
                $"今の区間の道ならチェックポイントより下でも復帰しない（復帰 {fired} / 接地 {PC.IsGrounded} / 高さ {PC.transform.position.y:0.0} / 基準 {respawnAt.y - depth:0.0} / 足元 {ground} / 今の区間 {Game.Section}）");
            registry.AuthorityRemove(curUid);

            respawner.Respawned -= onRespawn;
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>
        /// 下の階層の道が消える: 床に沈んだ道と、古すぎる区間の道は消え、
        /// 今のチェックポイントの近く・新しい区間で床より上の道は残る。
        /// </summary>
        IEnumerator PieceCleanup()
        {
            var registry = PlacedPieceRegistry.Instance;
            var floor = RisingFloor.Instance;
            if (Game.Mode != GameMode.Endless || registry == null || floor == null || !Game.Rules.risingFloorEnabled)
            { Check(false, "エンドレスで床ありのシーン（T05）で実行"); yield break; }
            const int plazaId = 4;
            var def = Game.Catalog.Get(plazaId) as PathPieceDefinition;
            if (def == null) { Check(false, "広場（ID 4）が無い"); yield break; }

            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
            for (int i = 0; i < 4; i++)
            {
                Game.SendDebugCommand(DebugCommand.NextCheckpoint);
                yield return new WaitForSeconds(0.4f);
            }
            Check(Game.CurrentCheckpoint == 3, $"チェックポイント 3 まで進んだ（{Game.CurrentCheckpoint}）");
            float cpY = Game.Track.RespawnPose(Game.CurrentCheckpoint, Game.Rules).position.y;

            // 地面のない遠くに足場を作って立ち、床を動かす
            var deckAt = Game.Track.Center + new Vector3(200f, 0f, 200f);
            deckAt.y = Mathf.Max(cpY, Game.Track.SpawnHeight + Game.Rules.risingStartHeight + 2f);
            var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "Test Cleanup Deck";
            deck.transform.position = deckAt + Vector3.down * 0.25f;
            deck.transform.localScale = new Vector3(4f, 0.5f, 4f);
            PC.Teleport(deckAt + Vector3.up * 0.2f, Quaternion.identity);
            yield return WaitUntil(() => floor.IsActive, 4f);
            Check(floor.IsActive, "床が動き出した");

            float belowY = cpY - Mathf.Max(0f, Game.Rules.belowCheckpointRespawnDepth);
            float swallowY = floor.Height - Game.Rules.pieceSwallowMargin;
            if (swallowY > belowY - 3f) { Check(false, $"床が高すぎて確かめられない（床 {floor.Height:0.0} / 基準 {belowY:0.0}）"); Destroy(deck); yield break; }
            int cur = Game.Section;
            int old = cur - Game.Rules.keepPieceSections - 1;
            int n = 0;
            int Add(int section, float top)
            {
                var spot = Game.Track.Center + new Vector3(260f + 20f * n++, 0f, 260f);
                return registry.AuthorityAdd(plazaId, 0, new Vector3(spot.x, top - def.GetBounds(0).max.y, spot.z), 0, section);
            }
            int oldLow = Add(old, belowY - 1f);        // 古い区間・チェックポイントより下 → 消える
            int oldNear = Add(old, belowY + 1f);       // 古い区間でもチェックポイントの近く → 残る
            int newLow = Add(cur - 1, belowY - 1f);    // 新しい区間・床より上 → 残る
            int sunk = Add(cur - 1, swallowY - 2f);    // 新しい区間でも床に沈んだ → 消える
            yield return new WaitForSeconds(1.5f);

            Check(!registry.TryGet(oldLow, out _), $"前の区間（{old}）の下の道は、床が届かなくても消える");
            Check(registry.TryGet(oldNear, out _), "今のチェックポイントの近くの道は、古い区間でも残る");
            Check(registry.TryGet(newLow, out _), "新しい区間で床より上の道は残る");
            Check(!registry.TryGet(sunk, out _), $"床に沈んだ道は消える（床 {floor.Height:0.0}）");
            Check(!registry.Instances.ContainsKey(oldLow) && !registry.Instances.ContainsKey(sunk), "消えた道は実体も消える");

            Destroy(deck);
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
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
            if (animator != null)
            {
                var missing = Enumerable.Range(0, emote.Set.Count).Select(emote.Set.StateNameOf)
                    .Where(s => !animator.HasState(0, Animator.StringToHash(s))).ToList();
                Check(missing.Count == 0, $"EmoteSet のすべてのエモートのステートが Animator にある（無い: {string.Join(", ", missing)}）");
            }

            Check(emote.Request(0), "エモート 0 を要求できる");
            yield return new WaitForSeconds(0.6f);
            Check(emote.IsPlaying && emote.CurrentIndex == 0, "エモート再生中になる");
            var info = animator.GetCurrentAnimatorStateInfo(0);
            var next = animator.GetNextAnimatorStateInfo(0);
            string state0 = emote.Set.StateNameOf(0);
            Check(info.IsName(state0) || next.IsName(state0), "Animator がエモートのステートにいる");
            Check(Vector3.Distance(cam.localPosition, camHome) > 1f, "再生中はカメラが三人称に引く");

            var renderers = emote.GetComponentsInChildren<Renderer>();
            Check(renderers.Length == 0 || renderers.Any(r => r.enabled), "再生中は自分のアバターが見える");

            float duration = emote.Set.entries[0].Duration;
            yield return new WaitForSeconds(duration + 0.8f);
            Check(!emote.IsPlaying, "クリップの長さで終わる");
            Check(Vector3.Distance(cam.localPosition, camHome) < 0.2f, "終わるとカメラが一人称に戻る");
            Check(renderers.Length == 0 || renderers.All(r => !r.enabled), "一人称では自分のアバターを隠す");

            // ラジアルメニューから選ぶ
            var wheel = PC.GetComponent<PCEmoteWheel>();
            Check(wheel != null, "PC リグにエモートのラジアルメニューがある");
            if (wheel == null || emote.Set.Count < 2) yield break;
            wheel.Open();
            yield return null;
            Check(PCEmoteWheel.IsOpen, "メニューが開く");
            Check(wheel.Highlighted == -1, "開いた直後は何も選んでいない");
            wheel.PointAtSlot(1);
            Check(wheel.Highlighted == 1, $"2 番目の方向へ向けると 2 番目を指す（{wheel.Highlighted}）");
            int started = -1;
            System.Action<int, float> onStarted = (i, _) => started = i;
            emote.EmoteStarted += onStarted;
            Check(wheel.Confirm(), "決定するとエモートを要求できる");
            Check(!PCEmoteWheel.IsOpen, "決定するとメニューが閉じる");
            yield return WaitUntil(() => started >= 0, 3f);
            emote.EmoteStarted -= onStarted;
            Check(started == 1, $"メニューで選んだエモートが再生される（{started}）");
            yield return new WaitForSeconds(0.2f);
            string state1 = emote.Set.StateNameOf(1);
            Check(!emote.IsPlaying || animator.GetCurrentAnimatorStateInfo(0).IsName(state1) || animator.GetNextAnimatorStateInfo(0).IsName(state1), "Animator が選んだエモートのステートにいる");
            emote.RequestStop();
            yield return WaitUntil(() => !emote.IsPlaying, 3f);
            Check(!emote.IsPlaying, "止められる");

            // 何も指さずに閉じると再生しない
            wheel.Open();
            Check(!wheel.Confirm() && !PCEmoteWheel.IsOpen, "真ん中のまま決定すると何もせずに閉じる");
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
            hub.DebugSetHeld(C(host.transform, ColorId.Red), true);
            yield return new WaitForSeconds(0.3f);
            Check(hub.IsHeld(C(host.transform, ColorId.Red)), "赤の押下が同期される");
            Check(bridge.activeSelf, "赤を押している間は橋が出る");
            hub.DebugSetHeld(C(host.transform, ColorId.Red), false);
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
            hub.DebugSetHeld(C(host.transform, ColorId.Red), true);
            yield return new WaitForSeconds(0.3f);
            Check(gate.IsOn, "ボタン + 赤で開く");
            hub.DebugSetHeld(C(host.transform, ColorId.Red), false);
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

        /// <summary>今の区間のらせんの途中（チェックポイントの足場から離れた空中）。道を試しに置く場所。</summary>
        Vector3 FreeSpot(float t = 0.5f) => Game.Track.SectionPoint(Game.Section, t, Game.Rules) + Vector3.up * 1f;

        int FirstPathSlot()
        {
            var inv = VRInventory.Instance;
            // 追加オブジェクトは支えが要るので、どこにでも置ける道を選ぶ。形の小さい固定の道を優先する（生成の道は最大 10m あり、コースの足場と重なりやすい）
            for (int i = 0; i < inv.Count; i++) if (Game.Catalog.Get(inv[i]) is PathPieceDefinition and not AttachmentDefinition and not GeneratedPieceDefinition) return i;
            for (int i = 0; i < inv.Count; i++) if (Game.Catalog.Get(inv[i]) is PathPieceDefinition and not AttachmentDefinition) return i;
            return -1;
        }

        IEnumerator VRPlace()
        {
            var inv = VRInventory.Instance;
            var registry = PlacedPieceRegistry.Instance;
            if (inv == null || Game.Track == null) { Check(false, "コースが無い（T02/T04 で実行）"); yield break; }
            yield return EnsureItems();

            int answered = -1;
            Action<PlacementResult> onAnswer = r => answered = (int)r;
            inv.RequestAnswered += onAnswer;

            // 置ける高さ: 今の復帰先から次のチェックポイントまで
            Check(PlacementRules.TryGetHeightRange(out float low, out float high), "ゲーム中は置ける高さの範囲がある");
            int slot = FirstPathSlot();
            var def = Game.Catalog.Get(inv[slot]) as PathPieceDefinition;
            var far = Game.Track.Center + new Vector3(30f, 0f, 30f);
            Check(PlacementRules.Validate(def, inv.VariantAt(slot), new Vector3(far.x, low - 20f, far.z), Quaternion.identity) == PlacementResult.OutOfHeightRange,
                "復帰先のチェックポイントより下には置けない");
            if (!float.IsPositiveInfinity(high))
                Check(PlacementRules.Validate(def, inv.VariantAt(slot), new Vector3(far.x, high + 20f, far.z), Quaternion.identity) == PlacementResult.OutOfHeightRange,
                    "次のチェックポイントより上には置けない");

            // コースから水平に離れた場所（高さが範囲内なら水平方向の制限は無い）
            int before = registry.Count;
            answered = -1;
            RequestPlace(slot, new Vector3(far.x, low + 0.5f, far.z), 0);
            yield return new WaitForSeconds(0.4f);
            Check(answered == (int)PlacementResult.Ok, $"コースから離れた場所にも置ける ({(PlacementResult)answered})");
            Check(registry.Count == before + 1, "離れた場所に置いた道も増える");
            before = registry.Count;
            slot = FirstPathSlot();

            // コースの途中の空中（何とも重ならない場所）
            var center = FreeSpot();
            int countBefore = inv.Count;
            answered = -1;
            RequestPlace(slot, center, 1);
            yield return new WaitForSeconds(0.4f);
            Check(answered == (int)PlacementResult.Ok, $"コースの途中に置ける ({(PlacementResult)answered})");
            Check(registry.Count == before + 1, "道が 1 つ増える");
            Check(inv.Count == countBefore - 1, "インベントリが 1 つ減る");
            var placed = registry.Instances.Values.LastOrDefault();
            Check(placed != null && Mathf.Approximately(placed.transform.eulerAngles.y, 90f), "回転（90°）が反映される");
            Check(placed != null && Vector3.Distance(placed.transform.position, PlacementRules.Snap(center, Game.Rules.gridSize)) < 0.01f, "グリッドにスナップされる");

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

            // シミュレーターのコントローラーが有効になるまで、手のインタラクターは無効なことがある
            UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor interactor = null;
            for (float t = 0; t < 5f && interactor == null; t += 0.2f)
            {
                interactor = origin.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>();
                if (interactor == null) yield return new WaitForSeconds(0.2f);
            }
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
            int destroyersBefore = inv.ToList().Count(it => Game.Catalog.Get(it.itemId) is DestroyerDefinition);
            inv.RequestDestroy(slot, inv[slot], target);
            yield return new WaitForSeconds(0.4f);
            Check(registry.Count == before - 1 && !registry.Instances.ContainsKey(target), "狙った道が消える");
            int destroyersAfter = inv.ToList().Count(it => Game.Catalog.Get(it.itemId) is DestroyerDefinition);
            Check(destroyersAfter == destroyersBefore - 1, "破壊アイテムは使うと 1 つ消える");
        }

        // ---------------- Flow ----------------

        IEnumerator CourseFlow()
        {
            if (Game.Mode != GameMode.Normal) { Check(false, "通常モードのシーンで実行"); yield break; }
            CheckSpiral();
            PersonalRecords.Clear(GameMode.Normal);
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
            var inv = VRInventory.Instance;
            Check(Game.State == GameState.Playing && Game.CurrentCheckpoint == -1, "開始時はチェックポイント未通過");
            Check(inv.Count == Mathf.Min(Game.Rules.initialFill, Game.Rules.inventoryCapacity), $"初期アイテム数 = {Game.Rules.initialFill}");

            // 2 個使ってからチェックポイント
            Game.SendDebugCommand(DebugCommand.ClearInventory);
            yield return new WaitForSeconds(0.3f);
            var cp0 = Game.Track.GetCheckpoint(0, Game.Rules);
            CheckVisibility(0, "開始時");
            PC.Teleport(cp0.transform.position + Vector3.up * 0.2f, Quaternion.identity);
            yield return new WaitForSeconds(1f);
            Check(Game.CurrentCheckpoint == 0, "チェックポイント 0 に触れると通過になる");
            CheckVisibility(1, "チェックポイント 0 の通過後");
            Check(inv.Count == Game.Rules.refillPerCheckpoint, $"通過で {Game.Rules.refillPerCheckpoint} 個補充される（{inv.Count}）");
            Check(Game.Section == 1, "区間が進む");

            // 順番を飛ばしたゴールは無効
            if (Game.CheckpointsToClear > 1)
            {
                PC.Teleport(Game.Track.goal.transform.position + Vector3.up * 0.2f, Quaternion.identity);
                yield return new WaitForSeconds(0.8f);
                Check(Game.State == GameState.Playing, "最後のチェックポイント前のゴールは無効");
            }

            for (int i = Game.CurrentCheckpoint + 1; i < Game.CheckpointsToClear; i++)
            {
                var cp = Game.Track.GetCheckpoint(i, Game.Rules);
                PC.Teleport(cp.transform.position + Vector3.up * 0.2f, Quaternion.identity);
                yield return new WaitForSeconds(0.8f);
            }
            Check(Game.IsGoalActive, "全チェックポイントでゴールが有効になる");
            PC.Teleport(Game.Track.goal.transform.position + Vector3.up * 0.2f, Quaternion.identity);
            yield return new WaitForSeconds(0.8f);
            Check(Game.State == GameState.Cleared, "ゴールでクリア");
            var best = PersonalRecords.Best(GameMode.Normal);
            Check(best != null && PersonalRecords.LastIsNew && System.Math.Abs(best.time - Game.ElapsedSeconds) < 0.5,
                $"初めてのクリアは自己ベストとして保存される（{(best != null ? VRStatusDisplay.FormatTime(best.time) : "なし")} / {VRStatusDisplay.FormatTime(Game.ElapsedSeconds)}）");
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.6f);
            Check(Game.State == GameState.Playing && Game.CurrentCheckpoint == -1, "リスタートで最初から");
        }

        /// <summary>目印が出ているのは次の目標（next）だけで、その先の足場は隠れている。</summary>
        void CheckVisibility(int next, string when)
        {
            var track = Game.Track;
            bool ok = true;
            string detail = "";
            for (int i = 0; i < track.checkpoints.Count; i++)
            {
                var cp = track.checkpoints[i];
                bool marker = cp.markers != null && cp.markers.Length > 0 && cp.markers[0].activeSelf;
                bool platform = cp.platform == null || cp.platform.activeSelf;
                ok &= marker == (i == next) && platform == (i <= next);
                detail += $" CP{i}:{(marker ? "目印" : "-")}/{(platform ? "足場" : "-")}";
            }
            if (track.goal != null && track.goal.platform != null)
            {
                ok &= track.goal.platform.activeSelf == (next >= track.checkpoints.Count);
                detail += $" ゴール:{(track.goal.platform.activeSelf ? "足場" : "-")}";
            }
            Check(ok, $"{when}は次のチェックポイントだけ目印が出て、その先は隠れる{detail}");
        }

        /// <summary>スポーン・チェックポイント・ゴールが、中心のまわりのらせん上に並んでいる。</summary>
        void CheckSpiral()
        {
            var track = Game.Track;
            var rules = Game.Rules;
            float Radius(Vector3 p) => Vector3.ProjectOnPlane(p - track.Center, Vector3.up).magnitude;
            Check(Mathf.Abs(Radius(track.SpawnPose.position) - rules.SpiralRadius) < 0.05f, $"スポーンはらせんの上（半径 {Radius(track.SpawnPose.position):0.00} / 腕の長さ×倍率 {rules.SpiralRadius:0.00}）");
            bool ok = true;
            float prevY = track.SpawnHeight;
            float minStep = Mathf.Min(rules.checkpointAngleRange.x, rules.checkpointAngleRange.y) / 360f * rules.SpiralRisePerTurn;
            float maxStep = Mathf.Max(rules.checkpointAngleRange.x, rules.checkpointAngleRange.y) / 360f * rules.SpiralRisePerTurn;
            float minR = Mathf.Min(rules.checkpointRadiusRange.x, rules.checkpointRadiusRange.y) * rules.SpiralRadius - 0.05f;
            float maxR = Mathf.Max(rules.checkpointRadiusRange.x, rules.checkpointRadiusRange.y) * rules.SpiralRadius + 0.05f;
            var points = new List<Vector3>();
            foreach (var cp in track.checkpoints) points.Add(cp.transform.position);
            if (track.goal != null) points.Add(track.goal.transform.position);
            string detail = "";
            foreach (var p in points)
            {
                float step = p.y - prevY, r = Radius(p);
                ok &= step >= minStep - 0.05f && step <= maxStep + 0.05f && r >= minR && r <= maxR;
                detail += $" (+{step:0.0}m, r{r:0.0})";
                prevY = p.y;
            }
            Check(ok, $"チェックポイントとゴールは中心のまわりを登る（間隔・距離が範囲内）{detail}");

            // 種を変えると並びが変わる（ゲームごとにランダム）
            int seed = track.LayoutSeed;
            var before = track.checkpoints[0].transform.position;
            track.SetLayoutSeed(seed + 12345);
            var after = track.checkpoints[0].transform.position;
            track.SetLayoutSeed(seed);
            Check(Vector3.Distance(before, after) > 0.1f && Vector3.Distance(before, track.checkpoints[0].transform.position) < 0.001f,
                $"種でチェックポイントの位置が変わる（{before} → {after}）");
        }

        IEnumerator GameOverRetry()
        {
            if (Game.Mode != GameMode.Normal) { Check(false, "通常モードのシーンで実行"); yield break; }
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
            var inv = VRInventory.Instance;
            var registry = PlacedPieceRegistry.Instance;
            var snapshot = inv.ToList();

            // 1 個置いてからギブアップ
            int slot = FirstPathSlot();
            RequestPlace(slot, FreeSpot(), 0);
            yield return new WaitForSeconds(0.4f);
            Check(registry.Count == 1, "道を 1 つ置いた");
            Game.GiveUp();
            yield return new WaitForSeconds(0.3f);
            Check(Game.State == GameState.GameOver, "ギブアップでゲームオーバー");
            yield return new WaitForSeconds(Game.Rules.gameOverDelay + 0.6f);
            Check(Game.State == GameState.Playing, "しばらくするとリトライ");
            Check(registry.Count == 0, "その区間に置いた道は消える");
            Check(inv.ToList().SequenceEqual(snapshot), "インベントリはチェックポイント時点に戻る");

            // 詰み判定: 空にして待つ（stuckTimeout が長い設定なら省略）
            if (Game.Rules.stuckTimeout <= 40f)
            {
                Game.SendDebugCommand(DebugCommand.ClearInventory);
                yield return new WaitForSeconds(0.5f);
                var vrStatus = FindFirstObjectByType<VRStatusDisplay>();
                if (vrStatus != null) Check(vrStatus.IsStuckGaugeShowing, "アイテム切れの間は VR に詰みまでのゲージが出る");
                float t = 0.5f;
                while (Game.State == GameState.Playing && t < Game.Rules.stuckTimeout + 3f) { t += Time.deltaTime; yield return null; }
                Check(Game.State == GameState.GameOver, $"アイテム切れで {Game.Rules.stuckTimeout} 秒動けないとゲームオーバー（{t:0.0}s）");
                yield return new WaitForSeconds(Game.Rules.gameOverDelay + 0.6f);
            }
        }

        IEnumerator RisingFloorScenario()
        {
            var floor = RisingFloor.Instance;
            if (floor == null || !Game.Rules.risingFloorEnabled) { Check(false, "せり上がる床が無効（T04/T05 で実行）"); yield break; }
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.6f);
            Check(!floor.IsActive, "開始直後は床が動いていない");

            // 開始高さより上に仮の足場を作って立つ（先のチェックポイントの台は隠れているので使えない）
            var high = Game.Track.SectionPoint(0, 0.5f, Game.Rules);
            high.y = Game.Track.SpawnHeight + Game.Rules.risingStartHeight + 2f;
            var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "Test High Deck";
            deck.transform.position = high + Vector3.down * 0.25f;
            deck.transform.localScale = new Vector3(4f, 0.5f, 4f);
            Destroy(deck, 30f);
            int riseEvents = 0;
            void OnRise() => riseEvents++;
            RisingFloor.RiseStarted += OnRise;
            var hud = FindFirstObjectByType<PCHud>();
            Check(hud == null || !hud.IsRiseWarningShowing, "上昇前は警告が出ていない");
            PC.Teleport(high + Vector3.up * 0.2f, Quaternion.identity);
            float t = 0;
            while (!floor.IsActive && t < 4f) { t += Time.deltaTime; yield return null; }
            yield return null;
            RisingFloor.RiseStarted -= OnRise;
            Check(floor.IsActive, $"最高到達高さ {Game.Rules.risingStartHeight}m 超えで上昇開始（高さ {Game.MaxHeight:0.0}m）");
            Check(riseEvents == 1, $"上昇開始の通知が 1 回だけ来る（{riseEvents} 回）");
            Check(hud == null || hud.IsRiseWarningShowing, "上昇開始で PC の画面に警告が出る");
            Check(floor.Height < PC.transform.position.y - Game.Rules.risingStartDepth + 1f, $"開始位置は {Game.Rules.risingStartDepth}m 下（{PC.transform.position.y - floor.Height:0.0}m 下）");

            float h1 = floor.Height;
            yield return new WaitForSeconds(2f);
            float rise = floor.Height - h1;
            Check(rise > Game.Rules.risingSpeed * 1.5f, $"上昇している（2 秒で {rise:0.00}m）");

            // 足元まで上げる → ゲームオーバー
            Game.SendDebugCommand(DebugCommand.RaiseFloor);
            t = 0;
            while (Game.State == GameState.Playing && t < 4f) { t += Time.deltaTime; yield return null; }
            Check(Game.State == GameState.GameOver, "床に触れるとゲームオーバー");
            float frozen = floor.Height;
            yield return new WaitForSeconds(1f);
            Check(Mathf.Abs(floor.Height - frozen) < 0.01f, "ゲームオーバー中は止まる");

            if (Game.Mode == GameMode.Normal)
            {
                t = 0;
                while (Game.State != GameState.Playing && t < Game.Rules.gameOverDelay + 3f) { t += Time.deltaTime; yield return null; }
                yield return new WaitForSeconds(1f);
                Check(Game.State == GameState.Playing, "リトライで再開（すぐ再ゲームオーバーにならない）");
                Check(PC.transform.position.y - floor.Height > Game.Rules.risingRetryMargin - 1f, $"リトライ時は床が復帰位置の下まで戻る（{PC.transform.position.y - floor.Height:0.0}m 下）");
            }
            else
            {
                yield return new WaitForSeconds(Game.Rules.gameOverDelay + 0.6f);
                Check(Game.State == GameState.Ended, "エンドレスでは結果表示へ");
            }
        }

        // ---------------- Network (2 人) ----------------
        // 片方で net-pc、もう片方で net-vr を同時に動かす。ホスト/クライアントはどちらでもよい。

        static NetworkPlayer FindPlayer(PlayerRole role, bool remoteOnly)
        {
            foreach (var p in FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
                if (p.IsSpawned && p.playerRole == role && (!remoteOnly || !p.IsOwner)) return p;
            return null;
        }

        IEnumerator WaitUntil(Func<bool> cond, float timeout)
        {
            float t = 0;
            while (!cond() && t < timeout) { t += Time.deltaTime; yield return null; }
        }

        string NetRoleLabel => Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsHost ? "ホスト" : "クライアント";

        /// <summary>PC 側: VR の配置・色ボタンが届くか、自分の到達・エモートが相手に届く状況を作る。</summary>
        IEnumerator NetPC()
        {
            Debug.Log($"[Scenario] info: PC / {NetRoleLabel}");
            NetworkPlayer vr = null;
            yield return WaitUntil(() => (vr = FindPlayer(PlayerRole.VR, true)) != null, 120f);
            Check(vr != null, "VR プレイヤーが接続してアバターが出る");
            if (vr == null) yield break;
            Check(FindPlayer(PlayerRole.PC, false) != null && FindPlayer(PlayerRole.PC, false).IsOwner, "自分は PC ロールのプレイヤー");
            yield return WaitUntil(() => Game.State == GameState.Playing, 20f);
            Check(Game.State == GameState.Playing, "ゲームが開始している");

            yield return TeleportAndSettle(Game.Track.SpawnPose.position);

            // VR が道を掴んでいる間、そのプレビューがこちらにも出る（マス目は出ない）
            var vrPlayer = vr as VRNetworkPlayer;
            GameObject remoteGhost = null;
            yield return WaitUntil(() => vrPlayer != null && vrPlayer.RemotePreview != null && (remoteGhost = vrPlayer.RemotePreview.Ghost) != null, 60f);
            Check(remoteGhost != null, "VR が掴んでいる道のプレビューがこちらにも出る");
            if (remoteGhost != null)
            {
                yield return new WaitForSeconds(0.5f);
                var sent = vrPlayer.PlacementPreview;
                Check(Vector3.Distance(remoteGhost.transform.position, sent.position) < 0.01f, $"プレビューの位置が VR 側と同じ（{remoteGhost.transform.position} / {sent.position}）");
                Check(FindObjectsByType<PlacementGrid>(FindObjectsInactive.Include, FindObjectsSortMode.None).All(g => !g.gameObject.activeInHierarchy), "こちらにはマス目は出ない");
                yield return WaitUntil(() => vrPlayer.RemotePreview.Ghost == null, 20f);
                Check(vrPlayer.RemotePreview.Ghost == null, "VR が離すとプレビューが消える");
            }

            var registry = PlacedPieceRegistry.Instance;
            int before = registry.Count;
            yield return WaitUntil(() => registry.Count > before, 90f);
            Check(registry.Count > before, "VR が置いた道がこちらにも出る");
            var inst = registry.Instances.Values.LastOrDefault();
            Check(inst != null && inst.GetComponentInChildren<Collider>() != null, "置かれた道に当たり判定がある（乗れる）");

            var hub = ColorSignalHub.Instance;
            yield return WaitUntil(() => hub.HeldMask != 0, 60f);
            Check(hub.IsHeld(ColorId.Red), "VR の赤ボタンがこちらに届く");
            yield return WaitUntil(() => hub.HeldMask == 0, 20f);
            Check(hub.HeldMask == 0, "VR が離すと解除される");

            // チェックポイントへ（PC 側の到達報告 → 権限者 → 全員）
            var cp0 = Game.Track.GetCheckpoint(0, Game.Rules);
            int invBefore = VRInventory.Instance.Count;
            PC.Teleport(cp0.transform.position + Vector3.up * 0.2f, Quaternion.identity);
            yield return WaitUntil(() => Game.CurrentCheckpoint >= 0, 10f);
            Check(Game.CurrentCheckpoint == 0, "チェックポイント通過が反映される");
            yield return WaitUntil(() => VRInventory.Instance.Count > invBefore, 5f);
            Check(VRInventory.Instance.Count > invBefore || VRInventory.Instance.Count == Game.Rules.inventoryCapacity, "通過で VR のインベントリが補充される");

            yield return new WaitForSeconds(1.5f);
            Check(PCEmoteController.Local != null && PCEmoteController.Local.Request(1), "エモートを送る");
            // 相手が見届けるまで待つ
            yield return new WaitForSeconds(8f);
        }

        /// <summary>VR 側: 自分の配置・色ボタンが通るか、PC の位置・到達・エモートが見えるか。</summary>
        IEnumerator NetVR()
        {
            Debug.Log($"[Scenario] info: VR / {NetRoleLabel}");
            NetworkPlayer pc = null;
            yield return WaitUntil(() => (pc = FindPlayer(PlayerRole.PC, true)) != null, 120f);
            Check(pc != null, "PC プレイヤーが接続してアバターが出る");
            if (pc == null) yield break;
            yield return WaitUntil(() => Game.State == GameState.Playing && VRInventory.Instance.Count > 0, 20f);
            Check(Game.State == GameState.Playing, "ゲームが開始している");
            Check(VRInventory.Instance.Count > 0, $"インベントリが同期されている（{VRInventory.Instance.Count} 個）");

            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            Check(origin != null, "VR リグがある");
            yield return new WaitForSeconds(2f); // PC 側がスポーンに戻るのを待つ

            // 道を掴んでプレビューを相手に見せる（数秒持ってから戻す）
            var placer = origin != null ? origin.GetComponent<VRPathPlacer>() : null;
            var hand = origin != null ? origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>(true).FirstOrDefault() : null;
            int holdSlot = FirstPathSlot();
            if (placer != null && hand != null && holdSlot >= 0)
            {
                placer.Begin(holdSlot, VRInventory.Instance[holdSlot], hand);
                yield return new WaitForSeconds(0.5f);
                Check(placer.PreviewState.itemId > 0, "掴んだ道のプレビューを送っている");
                yield return new WaitForSeconds(4f);
                placer.Cancel();
                yield return new WaitForSeconds(1f);
            }
            else Check(false, "配置の部品・手・道のアイテムがそろわない");

            // 配置（本物の VR ロールとして要求）
            var inv = VRInventory.Instance;
            var registry = PlacedPieceRegistry.Instance;
            int answered = -1;
            Action<PlacementResult> onAnswer = r => answered = (int)r;
            inv.RequestAnswered += onAnswer;
            int slot = FirstPathSlot();
            int countBefore = inv.Count, piecesBefore = registry.Count;
            inv.RequestPlace(slot, inv[slot], FreeSpot(), 0);
            yield return WaitUntil(() => answered >= 0, 5f);
            inv.RequestAnswered -= onAnswer;
            Check(answered == (int)PlacementResult.Ok, $"配置要求が権限者に通る（{(PlacementResult)answered}）");
            yield return WaitUntil(() => registry.Count > piecesBefore && inv.Count < countBefore, 5f);
            Check(registry.Count == piecesBefore + 1, "置いた道が自分の画面にも出る");
            Check(inv.Count == countBefore - 1, "インベントリが 1 つ減る");

            // 色ボタン
            var hub = ColorSignalHub.Instance;
            hub.SetHeld(ColorId.Red, true);
            yield return WaitUntil(() => hub.IsHeld(ColorId.Red), 5f);
            Check(hub.IsHeld(ColorId.Red), "赤ボタンの押下が反映される");
            yield return new WaitForSeconds(3f);
            hub.SetHeld(ColorId.Red, false);
            yield return WaitUntil(() => !hub.IsHeld(ColorId.Red), 5f);
            Check(!hub.IsHeld(ColorId.Red), "離すと解除される");

            // PC のチェックポイント通過 → 自分（VR）の床が PC の足元の高さへ上がる（中心に立ったまま）
            yield return WaitUntil(() => Game.CurrentCheckpoint >= 0, 60f);
            Check(Game.CurrentCheckpoint == 0, "PC のチェックポイント通過が見える");
            var cp0 = Game.Track.GetCheckpoint(0, Game.Rules);
            yield return new WaitForSeconds(0.5f);
            Check(Vector3.Distance(pc.transform.position, cp0.transform.position) < 3f, $"PC の位置が同期されている（CP まで {Vector3.Distance(pc.transform.position, cp0.transform.position):0.0}m）");
            Check(Game.Section >= 1, "区間が進む");
            if (origin != null)
            {
                var flat = Vector3.ProjectOnPlane(origin.Camera.transform.position - Game.Track.Center, Vector3.up);
                Check(flat.magnitude < 0.5f, $"自分（VR）はコースの中心に立ったまま（中心から {flat.magnitude:0.00} m）");
                float foot = Game.Track.FootHeight(Game.CurrentCheckpoint, Game.Rules);
                Check(Mathf.Abs(origin.transform.position.y - foot) < 0.05f, $"自分（VR）の床が PC の足元の高さへ上がる（{origin.transform.position.y:0.00} / {foot:0.00}）");
            }

            // PC のエモート
            var emote = pc.GetComponent<PCEmoteController>();
            yield return WaitUntil(() => emote != null && emote.IsPlaying, 15f);
            Check(emote != null && emote.IsPlaying, "PC のエモートがこちらでも再生される");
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
            var generated = Game.Track.GetCheckpoint(placedCount + 1, Game.Rules);
            Check(generated != null && generated.transform.position.y > Game.Track.checkpoints[placedCount - 1].transform.position.y, "生成されたチェックポイントは上にある");
            if (generated != null)
            {
                float r = Vector3.ProjectOnPlane(generated.transform.position - Game.Track.Center, Vector3.up).magnitude;
                var range = Game.Rules.checkpointRadiusRange * Game.Rules.SpiralRadius;
                Check(r >= Mathf.Min(range.x, range.y) - 0.05f && r <= Mathf.Max(range.x, range.y) + 0.05f, $"生成されたチェックポイントも中心のまわり（距離 {r:0.00} / 範囲 {range.x:0.0}〜{range.y:0.0}）");
            }
            Check(Game.State == GameState.Playing, "ゴールが無いので続く");
            Game.GiveUp();
            yield return new WaitForSeconds(Game.Rules.gameOverDelay + 0.6f);
            Check(Game.State == GameState.Ended, "エンドレスのゲームオーバーは結果表示へ");
        }
    }
}
