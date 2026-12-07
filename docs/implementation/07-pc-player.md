# 07 PC プレイヤー

PC プレイヤーは 2 つのオブジェクトでできています。

| | ローカルのリグ（`PC Game Rig`） | ネットワーク上のプレイヤー（`PC Network Player`） |
|---|---|---|
| どこにある | ゲームのシーン（`Player Rigs` の子、PC ロールのときだけ有効） | 接続ごとに NGO が生成（ロビーからずっと残る） |
| 役割 | 自分の操作：キャラクター、カメラ、入力、HUD、設定画面 | 相手に見せる：アバター（Vexa のモデル）、名前、エモート、ピン、壁越しの輪郭 |
| 付いているもの | `PCPlayerController` `PCPlayerPOV` `PCInputRouter` `PCInteractor` `PCRespawner` `PCHud` `PCSettingsMenu` `PCEmoteInput` `PCEmoteWheel` + `CharacterController` | `PCNetworkPlayer`（`NetworkPlayer` を継承） `PCEmoteController` `PCPingController` `PCSeeThroughOutline` + NetworkTransform |

`PCNetworkPlayer.LateUpdate` が、所有者の端末でルートの位置と向きをローカルのリグに毎フレーム合わせます。位置は NetworkTransform で相手に伝わります。しゃがんでいるかは `m_Crouching`（NetworkVariable）で伝え、アバターはアニメーションで表します（縮めない）。

`LocalRigSpawner`（[08 章](08-vr-player.md) 1 節）が PC ロールのときにリグを有効にしてスポーン位置へ置き、付け忘れたコンポーネントを足し、XR が動いていたら止めます。

## 1. キャラクター操作（`PCPlayerController`）

`Assets/Scripts/Player/PC/PCPlayerController.cs`（約 570 行）。`CharacterController` で動かします。`PCPlayerController.Local` が「この端末で操作している PC」（PC ロールでなければ null）で、ゲームのあちこちから参照されます。

### 調整値（`PC Game Rig` のインスペクター）

| 項目 | 既定 | 意味 |
|---|---|---|
| `speed` / `runSpeed` | 3 / 5.5 m/s | 歩き / 走り（Shift） |
| `jumpSpeed` / `gravity` | 7 / 15 | ジャンプの初速と重力（ジャンプの高さ ≈ 1.63 m） |
| `fallSpeed` / `initFallSpeed` | 10 / 2 | 落下速度の上限 / 接地中に下へ押す速さ |
| `coyoteTime` | 0.12 s | 接地が一瞬切れてもジャンプできる猶予 |
| `crouchHeightRatio` / `crouchSpeedMultiplier` / `crouchEyeSpeed` | 0.5 / 0.8 / 4 | しゃがみ（当たり判定の高さ、速さ、目線の動く速さ） |
| `handHeight` | 1.9 m | 手の高さ。空中でここがロープ・ジップラインに近づくとつかまる |

**これらの値を変えたら `Babel/Setup/Build Pieces` を実行**して `PlayerAbilities` を更新すること（生成の道が「渡れるか」の判定に使う。[05 章](05-piece-generation.md) 4 節）。ジャンプは地上で 1 回だけ（ダブルジャンプは廃止）。

### 1 フレームの処理（`Update` → `UpdateMove` など）

```
UpdateCrouch           しゃがみの入力と、頭の上が空いているか（立てるか）
UpdateCannon / UpdateCable / UpdateSwing   大砲・ジップライン・ロープ中ならそちらで動かして終わり
UpdateMove
 ├ はしご（PCLadder.Find）: 範囲内で前へ進むと重力なしで登る。登り切ったら上に立つ
 ├ 接地 / 空中: 着地の検出、落下の高さ、重力、落下速度の上限
 ├ 足元の床: PCSurface（ジャンプ台・ベルト・すべる床）と PlatformMotion（動く床）を探す
 ├ 移動量 = 入力 × 速さ（すべる床ではゆっくり追従）+ 空中の勢い + 縦の速さ
 │        + ベルト + 風（PCForceZone.TotalAt）+ 乗っている床の動き（PlatformMotion.DeltaAt / 回転）
 └ CharacterController.Move → 天井に当たれば上昇を止める、壁に当たれば飛ばされた勢いを消す
```

- `canMove = false` の間は移動とジャンプを受け付けません（エモート中・メニュー中）。
- 外から動かす口: `Teleport(position, rotation)`（復帰・リスポーン）、`Launch(velocity, lockControl)`（ジャンプ台・大砲などで飛ばす）、`EnterCannon`、`UseSwing` / `UseCable`（「使う」から。つかまっていれば離す）、`ReleaseCable(jump)`。入力の口は `SetMoveInput` / `SetRun` / `SetCrouch` / `Jump`（`PCInputRouter` とテストが使う）。
- 状態を見る口: `IsGrounded` `IsRunning` `IsCrouching` `IsClimbing` `IsOnCable` `IsSwinging` `IsInCannon` `LastGroundedY` など（テストとアバターの見た目に使う）。
- テスト用: `debugForceRun` / `debugForceCrouch`。

### 視点（`PCPlayerPOV`）

一人称。左右は本体、上下は首（`neck`）を回します。マウス感度・上下反転は `GameSettings`（[09 章](09-lobby-ui-settings.md)）。

## 2. 入力（`PCControls` と `PCInputRouter`）

- `PCControls`（`Gameplay/Settings/PCControls.cs`）が**コードで作る InputActionMap** です（`InputSystem_Actions.inputactions` は使っていません）。アクションは常に有効で、各コンポーネントが読むだけ。
- キーボードの割り当ては設定画面で変えられ、Easy Save の `settings.es3` に保存されます。ゲームパッドは固定。

| アクション | キーボード / マウス | ゲームパッド |
|---|---|---|
| Move | WASD / 矢印 | 左スティック |
| Jump | Space | South（A） |
| Run | 左 Shift | 左スティック押し込み |
| Crouch | 左 Ctrl | East（B） |
| Interact（使う） | E | West（X） |
| EmoteWheel | B | 十字キー上 |
| Ping | マウス中ボタン | RB |
| PushToTalk | T | LB |
| 設定画面 | Esc | Start |

- `PCInputRouter` が `PCControls` を読んで `PCPlayerController` と `PCPlayerPOV` に渡します。設定画面・エモートメニューを開いている間は止め、走る / しゃがむの「押している間 / 切り替え」は `GameSettings` に従います。

## 3. 使う（`PCInteractor`）と落下復帰（`PCRespawner`）

- `PCInteractor`: 画面中央の先にある `IInteractable`（`PCButton`、`SupplyChest`、`Cannon`、`PCCable`、`PCSwingRope`）を探し、「使う」で `Interact()`。狙っていなくても手の届くロープ・ジップラインがあればそれを使います。`Current` が今の対象で、HUD がその `Prompt` を出します。
- `PCRespawner`: [03 章](03-game-flow.md) 7 節。

## 4. HUD（`PCHud`）

`Gameplay/PC/PCHud.cs`。**IMGUI（`OnGUI`）の仮実装**です。UI を作り込むときは、同じ情報を uGUI などに置き換える前提で書いてあります。

出しているもの（上から）:

| 表示 | 条件 / 情報源 |
|---|---|
| 画面を暗くする | 目が `DarkZone` の中で照らされていない（`DarkZone.DarknessAt`） |
| 詰みまでのゲージ | VR のインベントリが空（`GameManager.StuckRemaining / stuckTimeout`） |
| 照準の「+」と「[E] 押す」などの案内 | `PCInteractor.Current.Prompt` |
| お知らせ | `GameManager.Announced` |
| WARNING!（点滅） | せり上がる床が動き始めた瞬間から数秒（`RisingFloor.RiseStarted`） |
| 相手を待っています | `GameManager.IsPartnerAway`（60 秒後に [L] 待機画面へ / [Enter] 待ち続ける） |
| GAME OVER / CLEAR! / RESULT | `GameManager.State`。[R] もう一度 / [L] 待機画面へ。自己ベストの行（`PersonalRecords.ResultLine`） |
| 下部の操作の案内 | エモート・ピンのキー |

キーの表示名は `PCControls.KeyLabel(action)` で、割り当てを変えると表示も変わります。

## 5. エモート

| クラス | 付く場所 | 役割 |
|---|---|---|
| `EmoteSet`（`Assets/Data/EmoteSet.asset`） | データ | エモートの一覧（最大数あり）。並び順がラジアルメニューの並び（上から時計回り） |
| `PCEmoteWheel` | PC のリグ | B を押している間ラジアルメニューを開き、マウスの方向のエモートを離したときに再生。すぐ離したら開いたまま（クリックで決定、右クリックで閉じる） |
| `PCEmoteInput` | PC のリグ | 再生中はカメラを後ろへ引いて三人称にし、動いたら取りやめる |
| `PCEmoteController` | PC Network Player | 所有者が `Request` すると全員のアバターで同じアニメーションを再生（Rpc） |

**エモートを足す・変えるには `EmoteSet.asset` の `entries` を編集するだけ**です。エディターが `animatorController` の Base Layer に `Emote0, Emote1, …` のステートを自動で作ってクリップを入れます（`Assets/Editor/Babel/EmoteAnimatorSync.cs`）。ブレンドツリーなど自分で作ったステートを使うときは `Entry.customState` にステート名を書きます。今の 4 つは仮で、作り直す前提です。

## 6. ピン（`PCPingController` / `PingMarker`）

PC Network Player に付きます。所有者がピンのキーを押すと、カメラの中央からレイを出して当たった点（当たらなければ届く限界の点）にピンを立て、全員（VR 側も）に出します。自分の体とトリガーには当たりません。`PingMarker` が見た目（輪・光の柱・揺れる菱形、距離に合わせて大きくなり、最後は薄くなって消える）を作ります。当たり判定は持ちません。

## 7. アバターの見た目

- モデルは `Assets/Vefects/Stylized Female Character - Vexa/`（Vefects_Vexa_Selector_01）。`PC Network Player.prefab` の中に入っています。
- 自分のアバターは自分のカメラには映しません（一人称）。エモート中だけ三人称で見えます。
- VR の画面では、壁に隠れた PC の輪郭が見えます（`PCSeeThroughOutline`、Highlight Plus。URP のレンダラーに Renderer Feature が要る。`Babel/Setup/Set Up PC Outline For VR` で入れる）。Highlight Plus は有料アセットで git に入っていないので、別の環境では Asset Store から入れ直します。

## 8. 触るときの注意

- 動きの数値を変えたら `Build Pieces` で `PlayerAbilities` を更新（上記）。変えた数値で既存の手作りの道（隙間の幅など）が渡れるかは、T01 / T06 のシナリオで確かめる。
- `PCPlayerController` に新しい「つかまる・乗る」動きを足すときは、部品側（`Athletic/`）に場所と数値、コントローラー側に動き、と分けると既存と同じ形になります。
- HUD に情報を足すなら、情報源（`GameManager` などのプロパティ / イベント）から読むだけにし、HUD に状態を持たせない（uGUI に移すときに楽）。
- 入力を足すなら `PCControls.Create` にアクションを足し、変えられるようにするなら `Rebindables` にも足す。設定画面を開いている間は `PCSettingsMenu.IsOpen` を見て無視すること。
- 確認: T01（`pc-jump` `pc-ledge-jump` `pc-fall-respawn` `emote` `pc-settings` `pc-ping`）、T06 の動き系。
