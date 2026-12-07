# 08 VR プレイヤー

VR プレイヤーも PC と同じく、ローカルのリグとネットワーク上のプレイヤーの 2 つでできています。

| | ローカルのリグ（`VR Game Rig`） | ネットワーク上のプレイヤー（`VR Network Player`） |
|---|---|---|
| どこにある | ゲームのシーン（`Player Rigs` の子、VR ロールのときだけ有効）。中身は `VR Local Player`（XRI の XR Origin）のバリアント | 接続ごとに NGO が生成 |
| 役割 | 自分の操作：頭・手、掴む、配置、インベントリ、色ボタン、状態表示、設定画面 | 相手に見せる：頭と手のアバター、名前、掴んでいる道のプレビュー |
| 付いているもの | `VRPlayerScale` `VRCourseFollower` `VRInventoryView` `VRPathPlacer` `VRColorButtons` `VRStatusDisplay` `VRSettingsMenu` | `VRNetworkPlayer` `VRHandReplicator` `VRAvatarVisual` `XRAvatarIK` `ClientNetworkTransform` ほか（テンプレート由来） |

ロビー（StartMenu）では別の `VR Local Player`（UI を触るだけの XR リグ）を使い、ゲームのシーンに入ると `VR Game Rig` に切り替わります。`VRNetworkPlayer` は今のシーンの有効な XR Origin を探して、頭と手の追従先をそこに付け替えます。

## 1. リグの有効化（`LocalRigSpawner`）

`Gameplay/Session/LocalRigSpawner.cs`。`Player Rigs` プレハブのルートに付き、実行順 -500 で動きます。

- `RoleResolver.IsVR` なら VR リグを、そうでなければ PC リグを有効にし、**使わない方は Destroy** します。
- VR のとき: リグをコースの中心に置き、ロビーから持ち込まれた XR Origin を止め、HMD が無ければ XR Interaction Simulator を出し（エディターで VR を試すため）、足りないコンポーネントを足し、PC 用のカメラを止めます。
- PC のとき: [07 章](07-pc-player.md)。

## 2. 巨人の大きさ（`VRPlayerScale`）

XR Origin ごと `GameRules.vrPlayerScale` 倍（既定 10 倍）に拡大します。目の高さ・手の届く範囲・アバター・移動の速さが全部その倍率になり、世界が小さく見えます。倍率は `GameManager` から引くので、ロビーでは等倍。

コードで「VR から見た距離」を扱うときは `VRPlayerScale.Current`（今の倍率）か `VRPlayerScale.Of(transform)` を掛けます。`VRPathPlacer` などの「等倍のとき」と書いてある数値はこれを掛けて使われます。

## 3. コースの中心に立つ（`VRCourseFollower`）

VR はらせんの中心（`CourseTrack.Center`）に立ちます。開始時とチェックポイントが変わったとき、床の高さを PC の足元の高さ（スポーン / 最後のチェックポイントの復帰位置）に合わせ、PC の方を向かせます。酔い対策で、連続的には動かしません（段階的に上がる）。しゃがむと PC の足元に手が届きます。

| 設定 | 既定 | 意味 |
|---|---|---|
| `m_MatchPCFootHeight` | true | 床の高さを PC の足元に合わせる |
| `m_FacePC` | true | 移動したときに PC の方を向く |

## 4. 腰のインベントリ（`VRInventoryView`）

`Gameplay/VR/VRInventoryView.cs`。インベントリを腰のまわりに半円状のカプセルで並べます（2 段。奥の段ほど外側で少し高い）。

- ふだんは腰に小さくまとめておき、手が近づくと広がります（`m_ExpandDistance` / `m_CollapseDistance` で境目のちらつきを防ぐ）。
- カプセルの中には道のミニチュア（パターン番号どおりの形、`PathPieceDefinition.Create(visualOnly)`）。色は `capsuleColor`。
- 体の向きは頭の向きにゆっくり追いつきます（`m_YawFollowSpeed`）。
- カプセルを掴む（グリップ）と `VRPathPlacer` が配置を始めます。掴んでいる間はカプセルの中身を隠し、手をカプセルに戻して（`m_ReturnRadius`）、またはレイでカプセルを指して離すと、置かずに戻します。
- `VRInventory.Changed` で並べ直します。

主な調整値: `m_Radius`（0.42 m）、`m_WaistRatio`（頭の高さに対する腰の高さ 0.58）、`m_ArcHalfAngle`（40°）、`m_Rows`（2）、`m_RowSpacing` / `m_RowRise`、`m_CapsuleSize`、`m_MiniatureSize`、縮小時の `m_CollapsedRadius` / `m_CollapsedScale`。すべて等倍の m です。

カプセルの見た目は `VisualSettings`（`GameManager` のインスペクター、[09 章](09-lobby-ui-settings.md) 6 節）の素材で作っています。

## 5. 配置操作（`VRPathPlacer`）

`Gameplay/VR/VRPathPlacer.cs`（約 700 行）。モードは `None / Place / Destroy / ZipA / ZipB`。

### 操作

| 入力 | 動作 |
|---|---|
| グリップ（カプセルを掴む） | 配置を始める。プレビューが手に付く（底面が手の高さ） |
| グリップを離す | 確定（`VRInventory.RequestPlace` / `RequestDestroy` / `RequestPlaceZipline`） |
| 右スティック左右 | 90° 回転 |
| 右スティック前後 | 掴んでいる物を手のレイの向きに遠ざける・近づける（中心から `m_MaxReach` まで） |
| 左スティック左右 / 前後 | 腰のカプセルの左右 / 奥・手前の段の物に持ち替える |
| 手をカプセルに戻して離す | 取り消し（アイテムは減らない） |

配置中は移動・回転（ロコモーション）を止めます（終わったら戻す）。それ以外のときは、左スティックが持ち替え用、右スティックが回転・ターン用です。

### 1 フレームの処理（Place のとき）

```
手の位置（+ 押し出した距離）→ PlacementRules.Snap でマス目に丸める
 → PlacementRules.Validate(def, variant, pos, rot)   ← 権限者と同じ判定
 → プレビューの色を OK / NG で変える（VisualSettings の色）
 → PlacementGrid（補助のマス目）を道のまわりに描く
 → VRNetworkPlayer の m_PlacementPreview に書く（PC の画面に半透明で出る）
離したら RequestPlace → 結果（RequestAnswered）を VRStatusDisplay が出す
```

- 破壊ハンマー（Destroy）: 手のレイ（最大 `m_MaxRayDistance`）で狙った道を赤く示し、離すと壊す。
- ジップライン・ワープ（ZipA → ZipB）: 1 本目をソケットにかざして離す → 2 本目が手に付いてくる → 別のソケットにかざして握って離す（[04 章](04-items-and-placement.md) 8 節）。

| 調整値 | 既定 | 意味 |
|---|---|---|
| `m_MaxRayDistance` | 40 m（等倍） | 破壊のレイの長さ |
| `m_PushSpeed` | 1.5 m/s（等倍） | 右スティック前後で押し出す速さ |
| `m_MaxReach` | 1.2 m（等倍） | 押し出せる、体の軸からの水平距離 |

### PC の画面に出るプレビュー

`VRNetworkPlayer.m_PlacementPreview`（NetworkVariable、`PlacementPreviewState`：アイテム・パターン・位置・向き・OK か）を所有者が書き、相手の端末の `RemotePlacementPreview` が半透明の道を出します。PC は「VR が今どこに何を置こうとしているか」を見られます。

## 6. 色ボタン（`VRColorButtons`）

コントローラーのフェイスボタンを色ボタンとして `ColorSignalHub.SetHeld` に送ります（[06 章](06-gimmicks-and-puzzles.md) 3.3）。

| ボタン（Quest の配置） | 色 |
|---|---|
| 右 A | 緑 |
| 右 B | 赤 |
| 左 X | 青 |
| 左 Y | 黄 |

結果画面では色ではなくボタンで判定し、A = もう一度、B = 待機画面へ。

## 7. 状態表示（`VRStatusDisplay`）

視界の下の方に浮かぶパネル（TextMeshPro + 半透明の板。コードで作る）。進行状況、お知らせ（`GameManager.Announced`）、配置の失敗の理由（`VRInventory.RequestAnswered`）、詰みまでのゲージ、床のせり上がり開始の警告、相手を待っている表示、結果を出します。

| 調整値 | 既定 | 意味 |
|---|---|---|
| `m_Distance` / `m_Down` | 1.1 / 0.45 m | 頭からの距離・下への位置（等倍） |
| `m_FollowSpeed` | 3 | 頭の向きに追いつく速さ |
| `m_MessageSeconds` | 4 s | お知らせを出しておく時間 |
| `m_RiseWarningSeconds` | 3.5 s | 床の警告を出しておく時間 |

文字のフォントは `VisualSettings.font`。経過時間の書式 `VRStatusDisplay.FormatTime` は PC の HUD も使っています。

## 8. 設定画面（`VRSettingsMenu`）

左コントローラーのメニューボタンか、手首のボタン（手のひらを上に向けると出る）で開き、頭の前に浮かべてレイで操作します。タブ: 共通 / ボイスチャット / VR（回り方、角度・速さ、視点の高さの補正）。[09 章](09-lobby-ui-settings.md)。

## 9. アバターと手の同期（テンプレート由来）

`Assets/Scripts/Player/VR/` は Unity の VR Multiplayer テンプレートを元にしたものです。

| クラス | 役割 |
|---|---|
| `VRNetworkPlayer` | 頭・手の追従先を今の XR Origin に付け替える。自分のアバターを自分のカメラに映らないレイヤーへ移す。配置プレビューの同期 |
| `VRHandReplicator` | ハンドトラッキングの手の形の同期 |
| `VRAvatarVisual` | アバターの見た目（ローカルでは頭を隠すなど） |
| `VRInputActionManager` / `VRDeviceUnderstanding` | 入力アクションと機器の種類 |
| `VROfflineAvatar` / `VRPlayerNotification` | オフライン時のアバター、VR の画面への通知（接続状態など） |

コントローラーのモデルの向きは `ControllerVisualOrientation`（`Core/`）が実行環境に合わせて直します（Quest Link で上下が逆になる問題の対策）。実機の HMD を使っている間はマウスでの UI 操作を止めます（`VRMouseUIGuard`）。

## 10. 触るときの注意

- 距離・大きさの数値は「等倍の m」で書き、使うときに `VRPlayerScale` の倍率を掛ける（今のコードの約束）。
- 配置の判定は `PlacementRules` を直す（`VRPathPlacer` に判定を書かない。権限者の判定とずれる）。
- 配置中に入力を奪うものを足すときは、ロコモーションを止める・戻す処理（`m_DisabledLocomotion`）と、持ち替えの入力との取り合いに注意。
- 実機で確かめるときは Quest Link でエディターの Play。HMD なしでは XR Interaction Simulator が出ます。ヘッドセットなしで手の状態を作るテスト用フック（`vrhold` など）は [11 章](11-testing.md)。
- XR のパッケージ（OpenXR など）を更新したら、Play する前にエディターを再起動する（古いネイティブ DLL のままだと落ちた）。
- 確認: T02（`vr-place` `vr-destroy` `vr-placer-ui` `vr-grab-release` `vr-foot-height` `vr-color-buttons` `vr-zipline` `vr-generated` `vr-settings`）。
