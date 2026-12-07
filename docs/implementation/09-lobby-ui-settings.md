# 09 ロビーと UI・設定

UI は作り方が 3 種類混ざっています。デザインを触る前に、どれがどれかを押さえておくと迷いません。

| 作り方 | どこ | 見た目を変えるには |
|---|---|---|
| **プレハブ・シーンに置いた uGUI**（テンプレート由来） | ロビー画面（`Lobby UI.prefab` の PC 用 / VR 用）、待機画面のプレイヤー一覧 | Unity でプレハブを開いて普通に編集 |
| **コードで組み立てる uGUI** | 起動画面（`LaunchModeScreen`）、設定画面（`SettingsPanel`）、エモートメニュー（`PCEmoteWheel`） | コードの色・大きさの定数 / `[SerializeField]` を変える |
| **IMGUI / 実行時に作る 3D** | PC の HUD（`PCHud`、`OnGUI`）、VR の状態表示（`VRStatusDisplay`、TextMeshPro）、配置プレビュー・カプセル・ピン | コード。`VisualSettings` の色・素材 |

HUD と VR の状態表示は「仮の見た目」です。作り込むときは、表示に使っている情報（`GameManager` などのプロパティ / イベント）はそのまま、表示だけを置き換える想定です。

## 1. 起動画面（`LaunchModeScreen`）

`Assets/Scripts/Lobby/LaunchModeScreen.cs`。「VR で遊ぶ」「デスクトップで遊ぶ」の 2 択。アプリの起動中に 1 回だけ、デスクトップの画面に重ねて出します（VR を選ぶまで HMD には何も出ない）。

- 選ぶと `RoleResolver.SetOverride` し、VR なら `RoleResolver.TryStartXR()`。
- 起動引数 `-babelRole`、MPPM のタグ、テストの指定があれば出しません（Steam の起動オプションにそれぞれの引数を登録すれば飛ばせる）。
- 画面はコードで作ります（Canvas・ボタン）。色は `m_Background` / `m_Button` / `m_ButtonPrimary`、フォントは `m_Font`（`Lobby UI` のルートのインスペクター）。

## 2. ロビー

### 状態と操作（`LobbyController`）

`Assets/Scripts/Lobby/LobbyController.cs`（約 900 行）。**ロビーの状態と操作を 1 か所にまとめたもの**で、PC 用と VR 用の画面はここを読んで表示し、ボタンからここを呼ぶだけです。最初に `LobbyController.Instance` を読んだときにコードで作られ、DontDestroyOnLoad で残ります。

| `LobbyPhase` | 画面 |
|---|---|
| `Browsing` | 部屋の一覧（または作成画面） |
| `Connecting` | 接続中（`StatusText`） |
| `Connected` | 待機画面（部屋に入っている） |
| `Failed` | 失敗（`FailureText`） |
| `RejoinPrompt` | 「戻りますか？」（`RejoinPromptText`） |

主な操作: `SetPlayerName` / `SetRoomName` / `RefreshSessions`（5 秒ごとに自動でも）/ `CreateRoom`（オンライン）/ `CreateLanRoom` / `JoinEntry`（一覧の 1 行。オンラインか LAN かで切り替える）/ `JoinByCode` / `Leave` / `Cancel` / `AcceptRejoin` / `DeclineRejoin` / `StartGame(sceneName)` / `QuitGame`。

一覧（`Sessions`、`LobbyEntry` のリスト）はオンラインの部屋と LAN の部屋を混ぜたもの。入れない部屋も `Joinable = false` と理由（`Note`：「バージョンが違います」「満員」「ゲーム中」など）付きで出ます。

名前は PlayerPrefs（`Babel.PlayerName`）に保存されます。

### 画面（`LobbyList`、`GameStartButton` ほか）

| クラス | 役割 |
|---|---|
| `LobbyList` | 名前・一覧・作成・接続中・待機・失敗のパネル（`m_ConnectionSubPanels` の 5 つ）を `LobbyPhase` で切り替える。PC 用と VR 用の UI に 1 つずつ。**公開メソッドの名前はプレハブのボタンから呼ばれているので変えない** |
| `LobbySlot` | 一覧の 1 行 |
| `GameStartButton` | 開始ボタン。PC 1 人と VR 1 人がそろい、自分が部屋の主のときだけ押せる。押せない理由をラベルに出す（`LobbyController.EvaluateStart`） |
| `PlayerListUI` / `PlayerSlot` | 待機画面のプレイヤー一覧（名前・ロール・ミュート） |
| `SwitchUI` | ロールに合う方（PC 用 / VR 用）の UI だけを出す |
| `SwitchEventCamera` | ロールに合わせてカメラと UI の入力カメラを切り替える。VR では遠くの大きな Canvas を VR カメラを中心に縮めて手の届く距離へ寄せる（見た目は変わらない） |

`Lobby UI.prefab` はビルダー（`ContentBuilder.PatchLobbyPrefabs`）が `LaunchModeScreen` の付け足しや外れたスクリプトの掃除をします。それ以外のレイアウトは手で編集したものが残ります。

## 3. 設定画面

### 値と保存

| クラス | 役割 |
|---|---|
| `GameSettings` | 設定の値の一覧（`FloatSetting` / `BoolSetting`）。`Changed` イベント |
| `SettingsStore` | Easy Save の `settings.es3` への保存。メモリ上のキャッシュに書き、少し遅らせてまとめて書く（スライダーで毎フレーム書かない）。終了時・アプリが裏に回ったときにも書く |
| `PCControls` | キー割り当て（[07 章](07-pc-player.md) 2 節）。`pc.bindings` として同じファイルに保存 |

`GameSettings` の項目:

| 共通 | VR | PC |
|---|---|---|
| `MasterVolume` `EffectsVolume` `MusicVolume` `VoiceInputVolume` `VoiceOutputVolume` `PushToTalk` | `SnapTurnAngle` `SmoothTurn` `SmoothTurnSpeed` `HeightOffset` | `MouseSensitivity` `PadSensitivity` `InvertY` `FieldOfView` `RunToggle` `CrouchToggle` |

PC と VR で別の項目はキーを分けている（`pc.*` / `vr.*`）ので、同じ PC で両方のロールを試しても混ざりません。効果音・BGM の音量は項目だけあり、音はまだ入っていません（`SoundVolume` が受け口）。

### 画面

| クラス | 役割 |
|---|---|
| `SettingsPanel` | 設定画面の見た目をコードで組み立てる（上にタブ、真ん中に項目、下に「初期値に戻す」「閉じる」）。項目の部品: `Slider` / `Toggle` / `Choice` / `ActionButton` / `Paragraph` / キー割り当て |
| `SettingsPages` | タブの中身（共通・ボイスチャット・遊び方など）を `SettingsPanel` の部品で並べる |
| `PCSettingsMenu` | PC: Esc で開閉。開いている間はキャラを操作できず、カーソルが出る。タブ: 共通 / ボイスチャット / 操作 / 画面 / キー割り当て |
| `VRSettingsMenu` | VR: 左のメニューボタンか手首のボタンで開閉。頭の前に浮かべる。タブ: 共通 / ボイスチャット / VR |

「待機画面へ戻る」「ルームを出る」「ゲームを終了」も設定画面の共通タブにあります。

**項目を足すには**: `GameSettings` に `FloatSetting` / `BoolSetting` を足す → `SettingsPages`（または `PCSettingsMenu` / `VRSettingsMenu` のページ）に `page.Slider(...)` などを足す → 値を使う側で `GameSettings.X.Value` を読み、`GameSettings.Changed` で反映する。

## 4. ボイスチャット（`VCManager`）

`Assets/Scripts/VCManager.cs`（テンプレート由来）。Vivox。オンラインの部屋だけで使い、LAN では止めます。「押している間だけ話す」は `PushToTalkInput`（PC は T / LB、VR は左スティック押し込み）。

## 5. お知らせの流れ

```
権限者: GameManager.AuthorityAnnounce / AnnounceRpc
  → 全員: GameManager.Announced(string)
       ├ PCHud（画面上部）
       └ VRStatusDisplay（視界の下のパネル）
```

文言はコードに直接書いてあります（`GameManager` の `AnnounceRpc("…")`、`PlacementResultText.ToJapanese` など）。チェックポイントの通過やゲームオーバーではお知らせを出さない方針です（画面中央の表示だけ）。

## 6. 実行時の見た目の設定（`VisualSettings`）

`Gameplay/Visual/VisualSettings.cs`。`GameManager` のインスペクターの「Visuals」。実行時にコードで作る見た目（配置プレビュー、カプセル、マス目、VR の状態表示の文字、せり上がる床）の素材と色です。

| 項目 | 用途 |
|---|---|
| `transparent` / `opaque` / `grid` | 素材（ビルドに含めるため `Shader.Find` せず参照で持つ） |
| `font` | VR の状態表示などの TextMeshPro のフォント |
| `ghostValid` / `ghostInvalid` | 配置プレビューの色（置ける / 置けない） |
| `destroyTarget` | 破壊で狙っている道の色 |
| `gridColor` | 補助のマス目の色 |
| `capsuleEmpty` / `capsuleAlpha` | カプセルの色 |

`VisualSettings.Current` で今のシーンの設定を引けます（`GameManager` が無ければ既定値）。

## 7. 文字（フォント）

日本語は `Assets/SU3DJPFont/` の M+ 2c（TextMeshPro）。Dynamic の SDF フォントアセット（`mplus-2c-medium SDF Dynamic.asset`）は再生するたびに文字が追加されて差分が出るので、**git の skip-worktree を付けてあり、変更はコミットしません**。フォントアセットの設定をわざと変えるときは、先に `git update-index --no-skip-worktree "<パス>"` で外し、コミットしてから付け直します。

## 8. 触るときの注意

- `LobbyList` の公開メソッド名を変えるとプレハブのボタンの参照が切れます。
- ロビーの処理は `LobbyController` に、表示は `LobbyList` に、という分け方を保つ（PC 用と VR 用の 2 画面があるので、処理を画面に書くと 2 か所になる）。
- 設定画面の見た目はコードの中なので、色や大きさは `SettingsPanel` の定数を見る。
- ロビーを触ったら、2 人での通し（`LobbyTestDriver`、[11 章](11-testing.md)）で確かめる。設定画面は `pc-settings` / `vr-settings`。
