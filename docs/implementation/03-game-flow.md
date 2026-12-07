# 03 ゲーム進行とコース

ゲーム 1 回分の進行を担当するのは `GameManager`（`Assets/Scripts/Gameplay/Network/GameManager.cs`）です。ルールの数値は同じオブジェクトの `GameRules`、コースの形は `CourseTrack`、時間制限は `RisingFloor` が持ちます。

## 1. 状態遷移

```mermaid
stateDiagram-v2
    [*] --> Waiting
    Waiting --> Playing: PC と VR がそろって 1.5 秒（requireBothRoles が false なら即）
    Playing --> Cleared: ゴールに入った（通常モード）
    Playing --> GameOver: 詰み / せり上がる床 / ギブアップ
    GameOver --> Playing: gameOverDelay 秒後にリトライ（通常モード）
    GameOver --> Ended: gameOverDelay 秒後（エンドレス）
    Cleared --> Playing: もう一度（RequestRestart）
    Ended --> Playing: もう一度（RequestRestart）
```

`GameState`（`Waiting / Playing / GameOver / Cleared / Ended`）は NetworkVariable で、権限者の `GameManager.Update` だけが進めます。ほかに「相手の接続が切れて止まっている」状態が `IsPartnerAway` として別にあり、その間は状態に関係なく進行が止まります（[02 章](02-network.md) 6 節）。

### 各状態で権限者がすること

| 状態 | 毎フレーム | 入るとき |
|---|---|---|
| Waiting | 両ロールがそろったら `m_StartDelay`（1.5 秒）数えて開始 | — |
| Playing | インベントリが空で `stuckTimeout` 秒進めなければゲームオーバー（詰み）。VR が抜けたら色ボタンを全部離す | `AuthorityStartGame`: 置いた道・パズル・床・色ボタン・インベントリを全部消し、種を決め直し、`initialFill` 個補充 |
| GameOver | `gameOverDelay` 秒後に、通常はリトライ、エンドレスは Ended | `AuthorityGameOver`（理由はログだけ。画面には GAME OVER だけ出す） |
| Cleared / Ended | 何もしない（結果表示。もう一度 / 待機画面へを待つ） | 各端末が自己ベストを記録 |

### 進行に使う値（すべて NetworkVariable）

| 値 | 意味 |
|---|---|
| `m_CurrentCheckpoint` | 通過した最後のチェックポイント（-1 = まだ）。区間 `Section` = これ + 1 |
| `m_MaxHeight` | PC の最高到達高さ（スポーン基準）。アイテムの難易度の解禁に使う |
| `m_Seed` / `m_DrawCount` | 抽選の種と、何回目の抽選か（[04 章](04-items-and-placement.md)） |
| `m_StartTime` / `m_EndTime` | 経過時間の計算用（ネットワーク時刻） |
| `m_LastProgressTime` | 最後に「進んだ」時刻。詰みの判定用。配置・破壊・高さの更新・チェックポイント・補給で更新 |
| `m_Attempt` | 挑戦回数（リトライで増える） |
| `m_PlacedTotal` | 使ったアイテムの数 |
| `m_PartnerAway` ほか | 相手を待っているか・いつから・誰を |

時刻は `Now`（`NetworkManager.ServerTime`）と `GameNow`（相手を待っている間は止まる）の 2 つがあり、進行の計算には `GameNow` を使います。

## 2. PC と VR からの報告・要求

| メソッド | 送る人 | 権限者がすること |
|---|---|---|
| `ReportCheckpoint(index)` | PC（`Checkpoint`） | 次の番号なら通過にして `refillPerCheckpoint` 個補充し、インベントリの状態を保存（リトライ用） |
| `ReportGoal()` | PC（`Goal`） | ゴールが有効なら Cleared |
| `ReportHeightRpc`（`ReportLocalHeight` が自動で送る） | PC | 最高到達高さを更新 |
| `GiveUp()` | どちらでも | ゲームオーバー |
| `RequestRestart()` | どちらでも | Cleared / Ended のときだけ最初から（テスト中はいつでも） |
| `RequestReturnToWaitingRoom()` | どちらでも | 全員を StartMenu へ（部屋はそのまま） |
| `SendDebugCommand` / `SendDebugGive` | テスト用 | 強制開始・補充・次のチェックポイント・床を上げる など |

権限者側から他のシステムが呼ぶ口: `AuthorityGrantItems`（補給の箱）、`AuthorityTriggerGameOver`（せり上がる床）、`AuthorityOnInventoryUsed`（配置・破壊）、`AuthorityAnnounce`。

各端末で受け取れるイベント: `StateChanged`、`CheckpointChanged`、`Announced`（お知らせの文）、静的な `PCRespawned`（PC が戻った。崩れた床を戻すのに使う）。

## 3. リトライ（通常モード）

ゲームオーバーから `gameOverDelay` 秒後、`AuthorityRetry` が次をします。

1. **今の区間に置いた道を消す**（`PlacedPieceRegistry.AuthorityRemoveFromSection(Section)`）。それより前の区間の道は残る。
2. **インベントリをチェックポイント通過時点に戻す**（`VRInventory.AuthorityRestoreSnapshot`）。スナップショットは開始時とチェックポイント通過時に撮る。
3. PC を復帰位置へ瞬間移動（`RespawnPCRpc`）、せり上がる床を復帰位置の `risingRetryMargin` m 下まで戻す。

エンドレスはリトライせず Ended（結果表示）になります。

## 4. ルールの数値（`GameRules`）

`Assets/Scripts/Gameplay/Data/GameRules.cs`。`GameManager` のインスペクターの「Rules」で調整します。**シーンごとに持つ**ので、GameScene と各テスト用シーンで値が違います（`Game Systems` プレハブの値 + シーンの上書き）。

| グループ | 項目 | 既定 | 意味 |
|---|---|---|---|
| — | `mode` | Normal | Normal / Endless |
| Inventory | `inventoryCapacity` | 8 | VR が持てる数（`Game Systems` プレハブも 8。今はどのシーンも上書きしていない） |
| | `initialFill` / `refillPerCheckpoint` | 6 / 5 | 開始時・チェックポイントごとの補充数 |
| Item Pool | `unlocks` | 0m→1, 15m→2, 30m→3, 50m→4, 75m→5 | 最高到達高さごとに出せる難易度の上限 |
| | `latestDifficultyWeightMultiplier` | 2 | いちばん新しく解禁された難易度の重み倍率 |
| | `destroyerChancePerRefill` | 0.15 | 補充 1 回で 1 個が破壊ハンマーになる確率 |
| | `climbableShare` | 0.4 | 道のうち「登れる道」の割合 |
| | `attachmentChancePerRefill` | 0.3 | 補充 1 回で 1 個が追加オブジェクトになる確率 |
| Normal | `checkpointsToClear` | 4 | クリアに要るチェックポイント数（コースの数が上限） |
| Game Over | `stuckTimeout` | 30 | 詰みと判定するまでの秒数 |
| | `gameOverDelay` | 3 | GAME OVER 表示からリトライ / 結果までの秒数 |
| Course | `armReach` / `eyeHeight` | 0.7 / 1.5 | らせんの半径・1 周で登る高さ（VR の等倍の m。`vrPlayerScale` を掛けた値がワールドの値） |
| | `checkpointAngleRange` | 80〜160° | チェックポイントの間隔（らせんを回る角度） |
| | `checkpointRadiusRange` | 0.75〜1.0 | チェックポイントの中心からの距離（半径に対する割合） |
| Rising Floor | `risingFloorEnabled` ほか | 15m で開始, 0.1 m/s | 6 節 |
| Old Pieces | `pieceSwallowMargin` | 1 | 床より上端がこれ以上沈んだ道を消す（m） |
| | `keepPieceSections` | 2 | これを超えて前の区間の道は、床が届かなくても消す（0 以下で無効） |
| Placement | `gridSize` | 0.5 | 配置のマス目（m） |
| | `placementTouchMargin` | 0.05 | 接しているだけなら重なりとみなさない余白 |
| | `playerRadius` / `playerHeight` | 0.45 / 1.9 | 配置判定で PC を近似するカプセル |
| VR | `vrPlayerScale` | 10 | VR プレイヤーの大きさ（PC に対する倍率） |
| PC | `fallRespawnDistance` | 30 | 最後に立った高さからこれだけ落ちたら復帰 |
| | `belowCheckpointRespawnDepth` | 4 | 今のチェックポイントの高さからこれ以上下で、今の区間の道以外に立ったら復帰（0 以下で無効） |

`GameRules.Sandbox()` は機能テスト用（詰みなし・床なし・チェックポイント 99）。T01 / T02 / T03 / T06 はシーンの上書きでこれと同じ値（`stuckTimeout` 99999・`checkpointsToClear` 99・床なし）になっており、T05 は `mode` を Endless に上書きしています。GameScene と T04 は上書きなし（プレハブの値そのまま）です。

## 5. コース（らせん）

`CourseTrack`（`Assets/Scripts/Gameplay/Course/CourseTrack.cs`）がスポーン・チェックポイント・ゴールの並びを持ちます。シーンの `Course` オブジェクトに付いています。

```
          上から見た図                         横から見た図
                                          ▲ 高さ
         CP1 ●                             │        ● Goal
       ╱        ╲                          │    ● CP3
     ●CP2   VR    ● Spawn (角度 0)          │  ● CP2        1 周で eyeHeight × vrPlayerScale（= 15 m）登る
       ╲  (中心)  ╱                          │ ● CP1
         ●──────                            │● Spawn
        CP3                                 └────────────▶
   半径 = armReach × vrPlayerScale（= 7 m）
```

- **VR プレイヤーは中心**（`CourseTrack` の位置）に立ち、PC はそのまわりをらせん状に登ります。半径は「VR が腕を伸ばした長さ」、1 周で登る高さは「VR の目線の高さ」なので、VR から見て常に手の届く範囲に PC がいます。
- `spiralLayout` がオンなら、スポーン・チェックポイント・ゴールの位置は**コードが毎回並べ直します**。シーンでチェックポイントを動かしても再生すると戻るので、位置を変えたいときは `GameRules` の Course の数値を変えます。
- チェックポイントの間隔（角度）と中心からの距離は、ゲームごとの種（`GameManager.m_Seed` → `CourseTrack.SetLayoutSeed`）から自前のハッシュで決まるので、全員の画面で同じ位置になります。高さは角度で決まります。
- **エンドレス**では、シーンに置いた数を使い切ると、`endlessCheckpointTemplate`（無ければ最後のチェックポイント）を複製して、らせんの続きに同じ位置で生成します。
- 区間 s の途中の点は `SectionPoint(section, t)`。VR の状態表示や案内に使えます。

### チェックポイントとゴール

`Checkpoint`（`Course/Checkpoint.cs`）:

- 判定は PC の端末だけ。ローカルの PC が `triggerCenter / triggerSize` の箱に入り、それが次の番号なら `ReportCheckpoint`（0.5 秒に 1 回まで）。
- 見え方は 3 段階: 通過済み（緑）/ 次の目標（黄、`markers` を出す）/ その先（灰、`platform` も隠す＝当たり判定も無い）。**次のチェックポイントしか見えない**のは意図した仕様です。
- 復帰位置は `respawnPoint`（無ければ自分の位置）。

`Goal` は `Checkpoint` を継承し、最後のチェックポイントを通過したあとだけ有効になります（`activeVisual` を出す）。

### 配置できる高さ

VR は「今の復帰位置の高さ」から「次の目標の高さ」の間にしか道を置けません（`PlacementRules.TryGetHeightRange`、[04 章](04-items-and-placement.md)）。先の区間に道を作っておく、という遊び方を防ぐためです。

### VR の立ち位置

`VRCourseFollower` が、開始時とチェックポイントが変わったときに VR の床の高さを PC の足元の高さに合わせ、PC の方を向かせます（[08 章](08-vr-player.md)）。

## 6. せり上がる床（`RisingFloor`）

`Assets/Scripts/Gameplay/Network/RisingFloor.cs`。`Game Systems` に付いています。

- 高さは `m_BaseY + m_Speed × (GameNow - m_BaseTime)` で、**全員が同じ式で計算**します。基準（BaseY / BaseTime / Speed）を変えるのは権限者だけ。
- PC の最高到達高さが `risingStartHeight`（15 m）を超えたら、最高到達高さの `risingStartDepth`（15 m）下から上がり始めます。始まった瞬間に `RisingFloor.RiseStarted` が飛び、HUD が警告を出します（常時の距離表示はしない方針）。
- PC が開始・リトライ以降に届いた一番高い位置から `risingMaxLag`（15 m）以上離れないよう、引き上げます。
- PC の足元が床より下になったらゲームオーバー（権限者が、同期された PC の位置で判定。開始・リトライ直後の 2 秒は判定しない）。
- 見た目は見ている人の真下に置く大きな半透明の四角（端が見えないように）。`m_Color` / `m_VisualSize` で変えられます。
- **下の階層の道を消す**（`GameManager.AuthorityRemoveOldPieces`、権限者が 0.5 秒ごと）: 今のチェックポイントより `belowCheckpointRespawnDepth` 以上下にある道のうち、上端が床より `pieceSwallowMargin` 以上沈んだもの、または `keepPieceSections` を超えて前の区間に置いたものを `PlacedPieceRegistry.AuthorityRemoveWhere` で消します。登るほど同期する一覧と各端末の実体が増え続けないようにするためです。PC が乗っている道は消しません。チェックポイントより下の道は PC が立つと復帰するので（7 節）、遊びには影響しません。

## 7. 落下と復帰

`PCRespawner`（PC のリグ）: 最後に立った高さから `fallRespawnDistance` 以上落ちるか、スポーンより大きく下に落ちたら、最後に通過したチェックポイントへ瞬間移動します。また、今のチェックポイントより `belowCheckpointRespawnDepth` 以上下で、**今の区間に置いた道以外**（前の区間の古い道やコースの地面）に立ったときも戻します。下の階層からは戻れないことがあり、VR もそこへは道を置けないためです。今の区間の道はチェックポイントより低く置かれることがあるので対象外です（足元の判定が取れないときも戻しません）。ローカルだけで完結し、`GameManager.NotifyPCRespawned` で全員に「PC が戻った」を知らせます（崩れた床が戻る）。

## 8. 記録

- 自己ベスト: `PersonalRecords`（`Gameplay/Records/PersonalRecords.cs`）。Cleared / Ended になると**各端末が自分の端末に**保存します（Easy Save の `records.es3`、キーは「シーン名/モード」）。通常はクリアタイムが短いほど、エンドレスは高さが高いほど良い記録。
- 結果画面（PC は `PCHud`、VR は `VRStatusDisplay`）が `PersonalRecords.Last` / `LastIsNew` / `Best` を表示します。

## 9. 触るときの注意

- 遊びの数値を変えたいときは、まず `GameManager` のインスペクターの Rules。**GameScene と、確認に使うテスト用シーン（T04 / T05）の両方**の値を見ること（シーンごとに上書きされている）。`GameRules` の既定値を変えても、既存のシーンの値は変わりません。
- 状態を足す・遷移を変えるなら、`Update` の switch と、各状態を見ている表示（`PCHud`、`VRStatusDisplay`）を合わせて直す。
- 「進んだ」とみなす出来事を足したら `m_LastProgressTime` を更新しないと、詰みの判定に引っかかります。
- 進行の値を増やすときは NetworkVariable（権限者が書く）にし、`AuthorityStartGame` で初期化、必要なら `AuthorityResume` でずらす。
- コースの見た目（チェックポイントの旗や足場）はシーンの `Course` の中のオブジェクトです。位置はコードが決めるので、形と見た目だけを変えます。
