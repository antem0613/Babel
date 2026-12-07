# 11 テストとデバッグ

## 1. テスト用シーン（`Assets/Scenes/Tests/`）

どのシーンも**開いて再生するだけで動きます**（ロビーを通さない）。`Test Session` プレハブの `TestSessionBootstrap` がロールを決め、自分でホストを始め、`DebugFlags.Enabled = true` にします。

| シーン | 内容 | ルール | 既定のロール |
|---|---|---|---|
| T01_PCMovement | PC の移動・ジャンプ・落下・エモート | Sandbox 相当 | PC |
| T02_VRPlacement | VR の配置・破壊・インベントリ・色ボタン | Sandbox 相当 | VR |
| T03_Puzzles | ボタン扉・色の橋・一緒に開ける扉 | Sandbox 相当 | PC |
| T04_CourseFlow | 通しの流れ（チェックポイント・ゴール・ゲームオーバー・せり上がる床） | Normal（上書きなし） | PC |
| T05_Endless | エンドレスのチェックポイント生成 | Endless | PC |
| T06_NewPieces | 全アイテムの展示と、道・追加オブジェクト・生成の道の確認 | Sandbox 相当 | PC |

シーンはビルダー（`SceneBuilder`）で作ったものです。`Recreate Test Scenes (overwrite)` を実行するとシーン上で変えた値が消えるので注意（[10 章](10-assets-and-editor.md)）。テスト用シーンは通常のビルドに入りません（`Babel/Tests/Include Test Scenes In Player Build` で切り替え）。

### `TestSessionBootstrap` の決め方

- ロール: MPPM のタグ `PC` / `VR` → `-babelRole` → MPPM の追加プレイヤーなら `defaultRole` の反対 → `defaultRole`
- 接続: メインのエディター（またはビルドの `-babelHost`）がホスト、それ以外（MPPM の追加プレイヤー、`-babelClient`）は `127.0.0.1:7777` にクライアントとしてつなぐ（つながるまで再試行）
- UGS の認証とボイスチャットは使わない
- `requireBothRoles`（既定 false）: true にすると 2 人そろうまで始まらない（2 人での通し用）

### 2 人で確かめる

エディターの Multiplayer Play Mode（Window > Multiplayer > Multiplayer Play Mode）で Player 2 を有効にすると、2 つ目がクライアントとして反対のロールで入ります。スタンドアロンでやるときは `Babel/Tests/Build Test Player (Windows)`。

## 2. デバッグ操作（`DebugCheats`、`DebugFlags.Enabled` のときだけ）

| キー | 動作 |
|---|---|
| F1 | 強制開始 |
| F2 | アイテムを目の前に置く |
| F3 | 補充 |
| F4 | ギブアップ |
| F5 | 次のチェックポイントへ |
| F6 | 最初から |
| F7 | インベントリを空に |
| F8 | 情報表示の切り替え |
| F9 | 破壊ハンマーを渡す |
| F10 | このシーンのシナリオを全部流す |
| F12 / Shift+F12 | 追加した道（ID 18〜）と追加オブジェクトを 1 つずつ VR に渡す |
| Z X C V（押している間） | 色ボタン 赤 青 黄 緑（1 人でパズルを試す） |

権限者側の処理は `GameManager.SendDebugCommand` / `SendDebugGive` を通ります（`DebugCommand` の enum）。

## 3. 自動シナリオ（`ScenarioRunner`）

`Assets/Scripts/Testing/ScenarioRunner.cs` と `ScenarioRunner.*.cs`（partial で機能ごとに分割）。

- シナリオは**キー入力を介さず、ゲームの処理を直接動かして結果を確かめる**コルーチンです（`PC.SetMoveInput`、`VRInventory.DebugRequestPlace` など）。
- 結果は `[Scenario] PASS/FAIL <確かめたこと>` と、最後に `[Scenario] DONE pass=.. fail=..` がコンソールに出ます。
- 実行: F10（そのシーンの `sceneScenarios`）、ブリッジの `hook Run <名前,名前…|all>`、ビルドでは `-babelScenario 名前 -babelQuitWhenDone`。
- 書き方の部品: `Check(bool, "何を確かめたか")`、`WaitUntil(条件, タイムアウト)`。シナリオの中で例外が出てもそのシナリオを FAIL にして次へ進みます。

### シナリオの一覧

| シーン | 既定（all で流れる） | 名前を指定したときだけ |
|---|---|---|
| T01 | pc-jump, pc-ledge-jump, pc-fall-respawn, emote | pc-settings, pc-ping |
| T02 | vr-place, vr-destroy, vr-placer-ui | vr-grab-release, vr-settings, vr-foot-height, vr-color-buttons, vr-zipline, vr-generated |
| T03 | puzzle-button-door, puzzle-red-bridge, puzzle-combo-door | |
| T04 | vr-place, course-flow, gameover-retry, rising-floor | partner-wait |
| T05 | endless-generate, rising-floor | |
| T06 | pieces-data, draw-weights, attach-rules, pc-run, pc-crouch, pad-bounce, conveyor-wind, crumble, ladder-cable, cannon, zipline-sockets, moving-pieces, color-pieces, crouch-pieces, run-pieces, supply-pieces, visibility-pieces, warp, generated-pieces, generated-gimmicks, generated-combo, puzzle-tuning, skip-guards | |
| 2 台で | | net-pc, net-vr |

正本は `ScenarioRunner.Scenarios`（辞書）と各シーンの `ScenarioRunner.sceneScenarios`。

### 何を変えたら何を流すか

| 変えたもの | 流すもの |
|---|---|
| PC の移動・ジャンプ（`PCPlayerController`） | T01 all ＋ 触った動きの T06 シナリオ |
| VR の掴む・置く・インベントリ | T02 vr-grab-release と T02 all |
| 配置の判定（`PlacementRules`） | T02 vr-place、T06 attach-rules |
| 道・追加オブジェクトの Prefab やアイテム定義 | T06 pieces-data と、その道を使うシナリオ |
| 生成の道（`Generation/`） | T06 generated-pieces / generated-gimmicks / generated-combo、T02 vr-generated |
| 設定画面 | T01 pc-settings、T02 vr-settings |
| コースの進行・せり上がる床 | T04 all、T05 all |
| 相手の切断・待つ処理 | T04 partner-wait |
| パズル部品 | T03 all、T06 puzzle-tuning / color-pieces |

共有プレハブだけを変えたときは、変化が見える 1 つのシーンで足ります。

## 4. ロビーの通しテスト（`LobbyTestDriver`）

本番のシーン構成（StartMenu → GameScene）で、ロビーからゲームまでを 2 つのプロセスで自動で確かめます。起動引数 `-babelLobbyTest <モード>`（同じ PC で 2 つ動かすときは `-PlayerArg:2` も）。

| モード | 確かめること |
|---|---|
| `host` / `join` | 部屋を作る → 相手を待つ → 開始 → GameScene → 待機画面へ戻る |
| `joincode:XXXX` | コードで入り、同じロールなら断られる |
| `leave:…` / `stay:…` | 待機画面とゲーム中にログアウトしたときの戻り先・残った側 |
| `waitrejoin:…` / `crash:…` / `rejoin` | ゲーム中のクラッシュからの戻り |

結果は `[LobbyTest] PASS/FAIL`。ビルドは `Babel/Tests/Build Game Player (Windows)`。エディターからは `TestHooks.LobbyTest`。

## 5. エディターブリッジ（CLI から操作する）

`Assets/Editor/Babel/EditorBridge.cs`。Unity を開いたまま、外からファイル経由でコマンドを送れます（Claude Code などのアシスタントが使っている口）。

- `Temp/EditorBridge/request.txt` に「1 行目 = ID、2 行目 = コマンド、3 行目以降 = 引数」を書くと、`response-<ID>.txt` に結果が返る（0.5 秒ごとに見る）。
- コマンド: `ping` `status` `refresh` `menu "Babel/…"` `open <シーン>` `play [シーン]` `stop` `screenshot <png>` `logs [keep]` `clear-logs` `hook <TestHooks のメソッド> [引数…]`
- Unity は**ウィンドウが前に出たときだけ**変更を取り込むので、外から編集したあとは `refresh` を送る。
- 実行できるメニューは `Babel/` で始まるものだけ。

`.claude/skills/run-scenarios/` に、これを包んだスクリプトがあります:

```bash
bash .claude/skills/run-scenarios/run.sh T06 attach-rules ladder-cable cannon   # 指定したシナリオ
bash .claude/skills/run-scenarios/run.sh T04                                    # そのシーンの既定（all）
bash .claude/skills/run-scenarios/bridge.sh logs                                 # 1 コマンドずつ
```

再生中なら止め、`refresh` してコンパイルを待ち、再生 → シナリオ → 結果表示 → 停止まで自動でやります。終了コード 0 = PASS、1 = FAIL あり、2 = 実行できなかった。

### テスト用フック（`TestHooks`）

`hook <名前> [引数]` で呼べる、キー入力を介さない操作口と状態の書き出しです。

| 種類 | フック |
|---|---|
| 状態を見る | `Dump`（進行・インベントリ・置いた道・色ボタン・PC・プレイヤー・パズルの状態をまとめて出す）、`Tree <ルート> [深さ]`（階層）、`Avatars`、`Poses`（XR の姿勢・ランタイム）、`UI` / `UIProbe`、`Scenario`、`LobbyTestStatus` |
| PC を動かす | `Move` `Jump` `Face` `Look` `Teleport` `Interact` `Emote` `EmoteWheel` `Ping` |
| VR を動かす | `VRHold [スロット｜off]`（右手でカプセルを掴んだ状態にする）、`Place` `PlaceInFront` `Validate` `Destroy` `Color` `InvHand` `HeadCam` |
| UI | `UIAim` `UIClick` `UIPress` `Settings` `RejoinPrompt` |
| そのほか | `Run`（シナリオ）、`Debug`（デバッグコマンド）、`Overview x y z tx ty tz`（確認用カメラ）、`LobbyTest` |

## 6. コンパイルだけを速く確かめる

Unity を使わずに `dotnet build` で確かめられます（Netcode のコード生成は Unity の中でしか走らないので、最後は Unity でも確かめる）。

```bash
cd /f/Babel && dotnet build Assembly-CSharp.csproj -nologo 2>&1 | tail -3
dotnet build Assembly-CSharp-Editor.csproj -nologo 2>&1 | tail -3   # Editor/ を変えたとき
```

Unity が作る `.csproj` には新しく足したファイルが入っていないことがあります（Unity が一度取り込むと更新される）。

## 7. ログとよく見る場所

- Unity のログ: `%LOCALAPPDATA%\Unity\Editor\Editor.log`
- ログの見出し: `[Game]` 進行、`[Scenario]` シナリオ、`[LobbyTest]` ロビーの通し、`[TestSession]` テスト用の接続、`[Lobby Manager]` / `[Network Game Manager]` 接続まわり、`[EditorBridge]`
- ゲームオーバーの理由は画面に出さず、ログ（`[Game] ゲームオーバー: …`）にだけ出ます。

## 8. 触るときの注意

- 新しい機能にはシナリオを 1 つ足す（`Scenarios` 辞書と、流すシーンの `sceneScenarios`）。足したら `.claude/skills/run-scenarios/SKILL.md` の表も直す。
- シナリオはゲームの処理を直接呼ぶので、`Debug*` / `Request*` の口を通す。権限者の判定（ロールの確認など）は `DebugFlags.Enabled` で外れていることを忘れない（本番の確認は 2 人で）。
- タイミングが大事な確認は、ブリッジから順にフックを呼ぶのではなくシナリオに書く（ブリッジは 1 回 0.5 秒ほどかかる）。
