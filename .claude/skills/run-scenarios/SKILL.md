---
name: run-scenarios
description: 開いている Unity エディターでテスト用シーン（T01〜T06）を再生し、ScenarioRunner の自動テストシナリオを流して PASS/FAIL を確かめる。コードや Prefab・アセットを変えたあとの動作確認、「テストして」「シナリオを回して」と言われたときに使う。変更に関係するシナリオだけを選んで流す。
---

# テストシナリオを回す

Babel のゲーム動作の確認は、テスト用シーンを再生して `ScenarioRunner` のシナリオを流して行う。
ユーザーは Unity エディターを開いたままにしているので、batchmode ではなく EditorBridge（`Assets/Editor/Babel/EditorBridge.cs`）経由で操作する。

## 手順

1. **コンパイル確認（Unity を使わずに速く）**
   ```bash
   cd /f/Babel && dotnet build Assembly-CSharp.csproj -nologo 2>&1 | tail -3
   dotnet build Assembly-CSharp-Editor.csproj -nologo 2>&1 | tail -3   # Editor/ を変えたとき
   ```
   `0 エラー` でなければ直してから先へ進む。

2. **流すシナリオを選ぶ** — 変更に関係するシナリオだけ。`all` は変更の範囲が広いとき、または絞って流したシナリオが落ちたときに原因を広く探すときだけ使う。同じシーンでしか動かないシナリオは、下の表でシーンを選ぶ。

3. **実行**（再生 → シナリオ実行 → 結果表示 → 停止まで、スクリプトが自動でやる）
   ```bash
   bash /f/Babel/.claude/skills/run-scenarios/run.sh T06 attach-rules ladder-cable cannon
   bash /f/Babel/.claude/skills/run-scenarios/run.sh T02 vr-grab-release
   bash /f/Babel/.claude/skills/run-scenarios/run.sh T04          # 省略すると all（そのシーンの既定のシナリオ）
   ```
   - Bash の `timeout` は 600000 にする（T06 の all は 3〜4 分かかる）。
   - 終了コード: 0 = すべて PASS、1 = FAIL あり（失敗した確認を 1 行ずつ表示）、2 = 実行できなかった（エディターが応答しない、コンパイルエラー、名前違いなど）。
   - スクリプトは再生中なら止め、`refresh` で変更を取り込み、コンパイルを待ってから再生する。

4. **FAIL のとき**
   - 落ちたシナリオだけを数回流し直し、毎回落ちるのか、たまにだけ落ちるのかを確かめる。
   - 毎回落ちるなら原因を直す。たまにだけ落ちて今回の変更と関係ないなら、直さずに報告する。
   - 詳しいログは `bash /f/Babel/.claude/skills/run-scenarios/bridge.sh logs`、または `%LOCALAPPDATA%\Unity\Editor\Editor.log`。

5. **報告** — 何を何件流して、何件 PASS したかを書く。たまにだけ落ちたものも隠さずに書く。

## シーンとシナリオ

「既定」はそのシーンで `all` を指定したときに流れるもの。「ほか」は名前を指定したときだけ流れる。

| シーン | 既定 | ほか（このシーンで流す） |
|---|---|---|
| T01_PCMovement | pc-jump, pc-ledge-jump, pc-fall-respawn, emote | pc-settings, pc-ping |
| T02_VRPlacement（VR ロール） | vr-place, vr-destroy, vr-placer-ui | vr-grab-release, vr-settings, vr-foot-height, vr-color-buttons, vr-zipline, vr-generated |
| T03_Puzzles | puzzle-button-door, puzzle-red-bridge, puzzle-combo-door | |
| T04_CourseFlow | vr-place, course-flow, gameover-retry, rising-floor | partner-wait, pc-below-checkpoint |
| T05_Endless | endless-generate, rising-floor | piece-cleanup |
| T06_NewPieces | pieces-data, draw-weights, attach-rules, pc-run, pc-crouch, pad-bounce, conveyor-wind, crumble, ladder-cable, cannon, zipline-sockets, moving-pieces, color-pieces, crouch-pieces, run-pieces, supply-pieces, visibility-pieces, warp, generated-pieces, generated-gimmicks, generated-combo, puzzle-tuning, skip-guards | |

- `net-pc` / `net-vr` は 2 つのインスタンスをつないで流すもので、このスクリプトでは扱わない。
- 一覧の正本は `Assets/Scripts/Testing/ScenarioRunner.cs` の `Scenarios` 辞書と、各シーンの ScenarioRunner の `sceneScenarios`。表と食い違ったらそちらを信じて、この表を直す。
- シナリオを足したら、この表にも足す。

## 選び方の目安

| 変えたもの | 流すもの |
|---|---|
| PC の移動・ジャンプ（PCPlayerController） | T01 all、触った動き（はしご・しゃがみ等）の T06 シナリオ |
| VR の掴む・置く・インベントリ（VRPathPlacer, VRInventoryView, VRInventory） | T02 vr-grab-release と T02 all |
| 配置の判定（PlacementRules） | T02 vr-place、T06 attach-rules |
| 道・追加オブジェクトの Prefab やアイテム定義 | T06 pieces-data と、その道を使うシナリオ（例: はしご → ladder-cable） |
| 生成の道（Generation/） | T06 generated-pieces / generated-gimmicks / generated-combo、T02 vr-generated |
| 設定メニュー | T01 pc-settings、T02 vr-settings |
| コースの進行・せり上がる床 | T04 all、T05 all |
| 相手の切断・待つ処理（GameManager の WatchPartner など） | T04 partner-wait |
| パズル部品 | T03 all、T06 puzzle-tuning / color-pieces |

Prefab にまとめた共通オブジェクト（Game Systems・Player Rigs など）だけを変えたときは、確かめられるシーンを 1 つだけ選び、全シーンは回さない。

## ブリッジを直接使う

`bridge.sh <コマンド> [引数...]` で EditorBridge に 1 コマンドずつ送れる。返事の先頭 5 行は見出し（id・コマンド・時刻・`playing/compiling/compileFailed`・`---`）。

- `status` / `refresh` / `play <シーンのパス>` / `stop` / `logs` / `clear-logs` / `screenshot <png>` / `menu "Babel/..."`
- 再生中: `hook Run <名前> [名前...]|all`、`hook Scenario`（`running` か最後の `[Scenario] DONE pass=.. fail=..`）
- 1 回の呼び出しに最大 0.5 秒ほどかかる。タイミングが大事な確認はブリッジから順に呼ぶのではなく、ScenarioRunner のシナリオとして書く。
