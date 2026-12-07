# 05 道の生成

道には 2 つの作り方があります。

| | 手作りの道 | 生成の道 |
|---|---|---|
| 形 | Prefab（`Assets/Prefabs/Pieces/`）で固定 | パターン番号から**計算で**作る。Prefab は無い |
| パターン番号で変わるもの | 色の入れ替え・偽物の並び（`IVariantReceiver`）、数値（`VariantTuning`） | 長さ・幅・曲がり・上り・ギミックの並び・速さ… 形のすべて |
| 外形・難易度・登れるか | 定義アセットに手で書く | 形から計算 |
| 渡れるかの確認 | 無し（作る人が確かめる） | `PlayerAbilities` で自動 |
| 見た目 | Prefab の中のメッシュと素材 | `PieceSkin`（役割ごとの素材・差し替え部品） |
| 例 | 色の橋・ボタン扉・シーソー・センサーの通路（協力版） | 道・崩れる床・回る足場・回るバー・見えない床・動く階段・センサーの通路・組み合わせの道（ID 60〜67） |

方針（2026-12-04 に決めたこと）: 種類を増やしすぎず、**少ない種類をパターンで変化させる**。協力パズル（色の階段・スイッチ渡り・シーソー・シャッターなど）は手作りのまま数値だけ変え、追加オブジェクトは組み合わせに入れない。

この章のコードは `Assets/Scripts/Gameplay/Generation/` にあります。

## 1. 流れ

```
GeneratedPieceDefinition.GetLayout(variant)          （同じ番号は 256 個までキャッシュ）
 └ Generate(variant)
    ├ new PieceLayout()
    ├ Build(layout, new PieceRng(variant))            ← 道ごとに実装（抽象メソッド）
    │   PathSpine で床を並べる / AddBox で部品を足す / NewGroup で仕掛けを付ける
    ├ layout.ComputeBounds()                          部品の外形から bounds
    └ Validate(layout)                                大きさの上限・地面より下・渡れるか（PlayerAbilities）

GeneratedPieceDefinition.Create(variant, parent, visualOnly, name)
 └ PieceAssembler.Build(layout, skin, parent, visualOnly, name)   実物 / ミニチュア / プレビューを組み立てる
```

外形（`GetBounds`）、登れるか（`IsClimbable`）、難易度（`DifficultyOf`）はどれも `GetLayout(variant)` の結果から返すので、抽選・配置判定・表示がすべて同じ形を見ます。

## 2. 形のデータ（`PieceLayout`）

`Generation/PieceLayout.cs`。道 1 つのパターンの「設計図」です。座標の約束: **入口は原点、進む向きは +Z、床の上面は y = 0.5**（`PathSpine.FloorTop`）。

| フィールド | 中身 |
|---|---|
| `parts` | 部品（箱か円柱）。役割 `PartRole`、位置・向き・大きさ、当たり判定の有無、見た目の有無、まとまりの番号 `group` |
| `groups` | まとまりの番号 → 仕掛け `GroupBehaviour`（崩れる / 回る / 上下する / 迫る / 弾く / センサー / ロールにだけ見える） |
| `anchors` | 目印（ジップラインのソケット、装飾を置く場所） |
| `transitions` | 「次の足場へ移る」所の一覧（隙間・段差・天井の高さ）。渡れるかの確認に使う |
| `modules` | 組み合わせの道なら、つないだ部品の記録 |
| `exitPosition / exitYaw` | 出口 |
| `metrics` | 計算した数値（長さ・上る高さ・最大の隙間・最大の段差・最小の幅・曲がりの数・走り / しゃがみ / ジャンプが要るか） |
| `execution / coop` | 操作の難しさ・連携の難しさ（0〜5）。`Difficulty` は大きい方を切り上げて 1〜5 |
| `tags` | 形の特徴（"straight", "turn", "rise", "crumble" など。テストと展示用） |
| `valid / invalidReason` | 渡れない・収まらない形なら false。抽選で弾かれる |

`Climbable` は「入口から出口までに 1 m 以上上る」かどうか。

### 部品の役割（`PartRole`）

`Floor, FloorAlt, Step, Crumble, Edge, Pole, Button, Hazard, Decoration`。見た目は役割で決まるので、**形を作るコードは素材を一切知りません**。

### 仕掛け（`GroupBehaviour`）

同じ `group` 番号の部品は 1 つの親（`Group<n>`、原点は `pivot`）の下にまとめられ、そこに部品のスクリプトが付きます（`PieceAssembler.AddBehaviours`）。

| フラグ | 付くスクリプト | パラメーター |
|---|---|---|
| `crumble` | `CrumblingBlock` | `delay`（乗ってから崩れるまで） |
| `rotate` | `PlatformMotion` + `RotatingPlatform` | `degreesPerSecond`, `rotatePhase` |
| `bob` | `PlatformMotion` + `MovingPlatform`(PingPong) | `travel`, `period`, `bobPhase` |
| `sweep` | `LaserSweep` | `sweepTravel`, `sweepPeriod`, `sweepPhase` |
| `knockback` | `PCKnockback` | 当たり判定の箱、弾く向き |
| `sensor` | `PCSensor` | 判定の箱、戻す位置 `respawnPoint` |
| `roleOnly` | `RoleVisibility` | `visibleTo`（そのロールにだけ見える） |

組み合わせられます（「回りながら当たると弾く」など）。動きはどれもネットワーク時刻から計算するので同期は要りません（[06 章](06-gimmicks-and-puzzles.md)）。

## 3. 床を並べる道具（`PathSpine`）

`Generation/PathSpine.cs`。入口から順に床を足していくと、最後の位置と向きが出口になります。床は厚さ 0.5 m の板です。

| メソッド | すること |
|---|---|
| `Straight(length, role, tile)` | まっすぐ進む。`tile > 0` なら床を `tile` m ごとに分ける（崩れる床用） |
| `Turn(angle, radius, role)` | 曲がる（正で右）。11.25° ごとの板で近似 |
| `Stairs(rise, role)` | 段差 0.25 m・踏み面 0.5 m の階段。段ごとに `transitions` を足す |
| `Ramp(rise, slope, role)` | 坂 |
| `Socket(back)` | 今の位置にジップラインのソケット |
| `Finish()` | 出口を確定 |
| `tileStyle` | 床 1 枚ごとの役割とまとまりを返す関数（崩れる床をランダムに混ぜるのに使う） |

`metrics.length / rise / turns / minWidth` は `PathSpine` が自動で数えます。

ギミック用の小道具は `GimmickDefinitions.cs` の `GimmickParts`（`Pad` で床、`Finish` で出口とソケット）。

## 4. 渡れるかの確認（`PlayerAbilities`）

`Assets/Data/PlayerAbilities.asset`（`Generation/PlayerAbilities.cs`）。生成で前提にする PC の能力です。

| 値 | 既定 | 計算に使う |
|---|---|---|
| `walkSpeed / runSpeed` | 3 / 5.5 m/s | 歩き・走りジャンプで越えられる隙間（`WalkJumpDistance` / `RunJumpDistance`） |
| `jumpSpeed / gravity` | 7 / 15 | ジャンプの高さ（≈1.63 m）、滞空時間 |
| `stepOffset` | 0.3 m | ジャンプなしで上れる段差 |
| `standHeight / crouchHeight` | 1.8 / 0.9 m | 天井の高さの確認 |
| `margin` | 0.15 | ぎりぎり届く形は作らない（能力の 85% まで） |

`Check(transition, ref metrics, out reason)` が、隙間・段差・天井の高さを見て、渡れなければ理由を返し、走り / ジャンプ / しゃがみが要るかを `metrics` に記録します。

- **値は `PC Game Rig` の `PCPlayerController` から毎回写されます**（`Babel/Setup/Build Pieces` などのビルダー実行時、`ContentBuilder.BuildAbilities`）。PC のジャンプ力などを変えたら、ビルダーを実行してこのアセットを更新しないと、生成が古い能力のまま形を作ります。
- 実行中の PC の値ではなくアセットの値を使うのは、どの端末でも同じ形にするためです。
- 今の数値の目安（ダブルジャンプは廃止）: ジャンプの高さ約 1.6 m、歩きジャンプ約 2.8 m、走りジャンプ約 5.1 m。

## 5. 組み立て（`PieceAssembler`）

`Generation/PieceAssembler.cs`。`PieceLayout` から GameObject を作ります。

```
<道の名前>
├─ Visual          見た目（まとまりに入らない部品）
├─ Collision       当たり判定（まとまりに入らない部品）。visualOnly なら作らない
├─ Group1          仕掛けのまとまり（原点 = pivot）。当たり判定と見た目の両方がこの下。スクリプトもここに付く
├─ Group2 …
├─ ZiplineSocket…  ソケット（visualOnly なら作らない）
└─ Respawn…        センサーで戻す位置
```

- **当たり判定と見た目は必ず別のオブジェクト**。当たり判定は BoxCollider / CapsuleCollider、見た目は `PieceSkin` の差し替え部品か、プリミティブのメッシュ + 役割の素材。
- `visualOnly`（ミニチュア・プレビュー）では当たり判定もスクリプトも作らず、そのロールに見せないまとまり（`roleOnly`）も作りません。
- パターン番号は実物にだけ `ApplyVariant` で渡します。

## 6. 見た目の対応表（`PieceSkin`）

`Assets/Data/PieceSkin.asset`（`Generation/PieceSkin.cs`）。**生成の道の見た目を変えるならここ**です。

| 項目 | 意味 |
|---|---|
| `entries[]` | 役割ごとに、`material`（プリミティブに使う素材）と `prefab`（差し替える見た目の部品、任意） |
| `decorations[]` | 目印（`LayoutAnchor.Kind.Decoration`）の役割ごとに置く飾り |
| `fallback` | 対応が無い役割の素材 |

- 差し替え部品は**大きさ 1 の箱に合わせて作る**と、部品の大きさに引き伸ばして使われます（円柱は y を半分に）。部品の中の Collider は消されます。
- 形と遊び方は skin に依存しないので、ここを変えても当たり判定・仕掛け・難易度は変わりません。
- 今の中身はビルダーが入れた初期値（これまでのプリミティブ用の素材）。ビルダーは**足りない役割だけを足し、変えた素材・部品は上書きしません**。

## 7. 手作りの道の調整値（`VariantTuning`）

`Generation/VariantTuning.cs`。手作りの道の Prefab のルートに付け、パターン番号から部品の数値を変えます。

```
entries[]:
  target  … 変える部品（Component）
  field   … フィールド名（float か Vector3。private でもよい、リフレクションで書く）
  axis    … Vector3 のときの成分（float なら -1）
  min/max/step … 範囲と刻み
  harderWhenHigh … 大きいほど難しいか
hardThreshold … 全体の難しさがこれ以上なら難易度を +1
```

- 今付いている道: 10, 11, 15, 17, 30, 31, 33, 41, 44, 47（ボタンの秒数、橋の時間、風の強さ、ベルトの速さなど）。項目はビルダー（`ContentBuilder.AddTuning`）が足しています。
- `PCButton.prompt` の `{秒}` はボタンの時間に置き換わるので、変えた秒数が案内に出ます。
- パターン番号 0（シーンに直接置いた見本）では何もしません。

## 8. 今ある生成の道

アセットは `Assets/Data/Items/60_Road.asset` 〜 `67_Combo.asset`。各アセットのインスペクターに範囲の数値（長さ・幅・速さ…）が出ているので、**形の出方を変えるならまずそこ**、作り方そのものを変えるなら `Build` を直します。

| ID | クラス（ファイル） | パターンで変わるもの | 難しさの付け方 |
|---|---|---|---|
| 60 道 | `RoadDefinition`（RoadDefinition.cs） | 長さ 4〜10 m・幅 1.5〜3 m、形（まっすぐ / 45°・90° 曲がり / S 字 / 階段か坂で上る、`shapeWeights`） | 地形なので 1〜2（細い・曲がる・長いで少し上がる） |
| 61 崩れる床 | `CrumbleRoadDefinition`（CrumbleRoadDefinition.cs） | 長さ・幅・曲がり、崩れる床の割合と並び、崩れるまでの秒数 | 崩れる床が多い・早い・細い・曲がるほど上がる |
| 62 回る足場 | `RotatingPlankDefinition`（GimmickDefinitions.cs） | 板 1 枚 / 2 枚 / 十字、長さ・幅、速さと向き | 速い・2 枚・細いほど上がる |
| 63 回るバー | `SpinBarsDefinition` | 通路の長さ・幅、バーの本数（1〜3）・高さ（跳ぶ / しゃがむ）・速さ・向き | |
| 64 見えない床 | `InvisibleFloorDefinition` | 広さ、足場の道筋（VR にだけ見える 1 m 四方の足場） | 連携が要る（coop） |
| 65 動く階段 | `BobbingStairsDefinition` | 段の数・高さ・上下の幅・周期、動き方（となりと逆 / 順番にずれる） | |
| 66 センサーの通路 | `SensorHallGenDefinition` | 長さ・幅、レーザーの帯の数・高さの並び・迫る速さ | 触れると道のスタートへ戻される |
| 67 組み合わせの道 | `ComboPieceDefinition`（ComboPieceDefinition.cs） | 61, 62, 63, 65, 66 から 1〜2 個 + つなぎの 60 を 2〜3 個つなぐ | 部品の難しさから計算 |

### 組み合わせの道（67）の作り方

1. 部品の数（`threeChance` で 3、それ以外 2）と並びを決める。ギミックは 1〜2 個で、同じギミックは続けない（3 個のときは「ギミック・道・ギミック」）。
2. 部品ごとにパターン番号を選ぶ（長さの上限あり、下る形は使わない）。
3. 前の部品の出口に次の部品の入口を合わせてつなぐ（`Compose`）。まとまりの番号は振り直し、センサーは自分の部品の入口へ戻すようにする。
4. 大きさの上限（`maxSize` 12×5×14）と、部品どうしの重なり（`Overlaps`）を確かめ、だめなら選び直す（`attempts` 回）。

部品はそれぞれ単体と同じ形（向きと位置だけ変える）なので、単体で覚えた遊び方がそのまま通じます。見えない床（64）は VR の案内が要るので組み合わせに入れていません。

## 9. 触るときの注意

- **`Build` の中で乱数を使うときは、渡された `rng`（`PieceRng`）だけを使う**。呼ぶ順番が変わると形が変わるので、既存の道の `Build` で乱数を引く順番を変えると、**同じパターン番号でも違う形になります**（同じビルド同士で遊ぶ限り問題はないが、テストの「同じ番号から同じ形」の確認や、見本の番号は変わる）。
- 床の上面 y = 0.5、入口は原点・+Z、の約束を守る（組み合わせの道がつなげなくなる）。
- PC が渡る所は `transitions` に足す。足さないと渡れるかの確認をすり抜けます（回る足場のようにタイミングで渡るものは、隙間ではなく「回る板」で作る）。
- 見た目を作り込むときは `PieceSkin` か差し替え部品で。`PieceAssembler` に素材や形の都合を書き込まない（当たり判定と見た目を分ける方針）。
- 新しい生成の道を足す手順は [12 章](12-howto.md)。
- 確認: T06 の `generated-pieces` / `generated-gimmicks` / `generated-combo` / `puzzle-tuning`（[11 章](11-testing.md)）。
