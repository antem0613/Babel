# 01 全体像

## 1. ゲームの仕組み（実装から見た要約）

- 2 人協力。**PC プレイヤー**は一人称でキャラクターを動かし、上へ登る。**VR プレイヤー**は PC の 10 倍の大きさの巨人で、コースの中心に立ち、腰のインベントリから道を取り出して PC の行き先に置く。
- コースは VR プレイヤーのまわりを回る**らせん**。チェックポイントがらせん上に並び、通常モードは決まった数を通ってゴール、エンドレスは続く限り登る。
- VR のインベントリは開始時とチェックポイント通過時に**補充**される。中身は乱数で抽選され、高く登るほど難しい道が混ざる。
- 道には地形・アスレチック（PC の腕前が要る）・パズル（VR の色ボタンや PC のボタンで協力する）の種類がある。
- 時間制限として**せり上がる床**が下から追ってくる。インベントリが尽きて進めなくなる（**詰み**）か、床に飲まれるとゲームオーバー。通常モードは直前のチェックポイントからやり直し、エンドレスは結果表示へ。
- 通信は Netcode for GameObjects（NGO）。オンラインは Unity の Distributed Authority（DA）、LAN は普通のホスト / クライアント型。

## 2. フォルダ構成

自分で書いたコードはほぼすべて `Assets/Scripts/` と `Assets/Editor/Babel/` にあります。

```
Assets/
├─ Scripts/                     ゲームのコード（Assembly-CSharp）
│  ├─ (直下)                    接続まわり・テンプレート由来のもの
│  │   NetworkGameManager.cs    接続の窓口（認証・作成・参加・切断・シーン遷移）
│  │   GameSession.cs           Unity Multiplayer Services のセッション（部屋）操作
│  │   MultiplayAuthentification.cs  UGS の匿名ログイン
│  │   LocalPlayerData.cs       名前とプレイヤー Prefab の選択（PlayerRole の定義もここ）
│  │   VCManager.cs             Vivox ボイスチャット
│  │   Singleton.cs / UtilTools.cs / OptionsSetting.cs / WorldSpaceButton.cs
│  ├─ Core/                     ロール判定・権限判定・ビルド ID など横断的な小物
│  ├─ Lobby/                    起動画面・ロビー画面・LAN の部屋探し
│  ├─ Player/                   ネットワーク上のプレイヤー（共通・PC・VR）と PC のキャラ操作
│  ├─ Gameplay/                 ゲーム本体（namespace Babel.Gameplay）
│  │   ├─ Network/              同期の中心（GameManager, VRInventory, PlacedPieceRegistry, PuzzleStateStore, ColorSignalHub, RisingFloor）
│  │   ├─ Data/                 アイテム定義・カタログ・ルール
│  │   ├─ Generation/           生成の道（形の計算・組み立て・見た目の対応表）
│  │   ├─ Placement/            配置の判定・グリッド表示
│  │   ├─ Course/               コース・チェックポイント・ゴール
│  │   ├─ Athletic/             アスレチック系の部品
│  │   ├─ Puzzle/               パズルの信号・入力・出力
│  │   ├─ PC/                   PC の HUD・入力・使う・ピン・エモート
│  │   ├─ VR/                   VR の配置・インベントリ表示・色ボタン・状態表示
│  │   ├─ Settings/             設定画面と保存
│  │   ├─ Session/              ロールに合うリグを有効にする
│  │   ├─ Records/              自己ベスト
│  │   └─ Visual/               実行時に作る見た目の素材・作り方
│  └─ Testing/                  自動シナリオ・テスト用フック・デバッグ操作（namespace Babel.Testing）
├─ Editor/Babel/                ビルダー（Babel メニュー）とエディターブリッジ
├─ Prefabs/                     共有プレハブ（Game Systems, Player Rigs, Network Manager など）
│  └─ Pieces/                   手作りの道のプレハブ（ビルダーが生成）
├─ Data/                        データアセット（ItemCatalog, Items/, PieceSkin, PlayerAbilities, EmoteSet）
├─ Scenes/                      StartMenu, GameScene, Tests/T01〜T06（MultiplayTest は旧テンプレート）
├─ Materials/ Shaders/ Animation/ Settings/ …
├─ VRMPAssets/                  Unity の VR Multiplayer テンプレートの素材とスクリプト（別アセンブリ VRMP）
└─ Plugins/                     Easy Save 3, UniTask, ほか
```

- `Assets/Scripts` には asmdef が無く、すべて `Assembly-CSharp` に入ります（`Assets/VRMPAssets/VRMP.asmdef` だけ別）。
- `Babel.Gameplay` / `Babel.Testing` / `Babel.EditorTools` 以外の古いクラス（接続まわり・ロビー・プレイヤー）は名前空間なしです。VR Multiplayer テンプレートから持ってきて改造したものが多く、英語のコメントはテンプレートの名残です。

## 3. シーン

| シーン | 役割 | 置いてあるもの |
|---|---|---|
| `Scenes/StartMenu.unity` | 起動画面とロビー（待機画面） | `Network Manager`（プレハブ）、`Lobby UI`、`VR Local Player`（ロビー用の XR リグ）、カメラ |
| `Scenes/GameScene.unity` | 本番のゲーム | `Game Systems`、`Player Rigs`（どちらもプレハブ）、`Course`（スポーン・チェックポイント 0〜3・ゴール・地面） |
| `Scenes/Tests/T01〜T06` | 機能ごとのテスト用（ロビーを通さない） | GameScene と同じもの ＋ `Test NetworkManager`、`Test Session`、展示用の道 |
| `Scenes/MultiplayTest.unity` | テンプレートの名残（使っていない） | — |

ビルドに入るのは StartMenu → GameScene。テスト用シーンは `TestScenesBuildFilter` が通常のビルドから外します（[11 章](11-testing.md)）。

## 4. 主要なオブジェクトと担当

```
[StartMenu]                                   [GameScene]
Network Manager (DontDestroyOnLoad)  ──────▶  （そのまま残る）
 ├ NetworkManager + UnityTransport             Game Systems（NetworkObject, シーンに置いたもの）
 ├ NetworkGameManager   接続の窓口              ├ GameManager          進行・ルール・コース参照
 ├ GameSession          部屋（UGS セッション）   ├ VRInventory          VR の所持アイテム
 ├ MultiplayAuthentification  ログイン          ├ PlacedPieceRegistry  置いた道の一覧 → 各端末で実体を作る
 ├ LocalPlayerData      名前・Prefab 選択       ├ PuzzleStateStore     パズル部品の on/off
 ├ VCManager            ボイスチャット          ├ ColorSignalHub       VR の色ボタンの押下状態
 └ PersistentManagerGuard 二重生成の防止         └ RisingFloor          せり上がる床
LobbyController (コードで生成, DontDestroyOnLoad)  Player Rigs
Lobby UI（PC 用 / VR 用）                        ├ LocalRigSpawner     ロールに合う方だけ有効にする
                                                ├ PC Game Rig         PCPlayerController ほか
                                                └ VR Game Rig         XR Origin + VRPathPlacer ほか
ネットワーク上のプレイヤー（接続ごとに 1 つ生成）   Course
 PC Network Player / VR Network Player           └ CourseTrack + Checkpoint ×n + Goal
```

- **ネットワーク上のプレイヤー**（`PC Network Player` / `VR Network Player`）は相手に見せるアバターと名前・ロールなどの同期を担当します。自分の操作は**ローカルのリグ**（`PC Game Rig` / `VR Game Rig`）で行い、ネットワーク上のプレイヤーがそれに追従します。
- **置いた道は NetworkObject ではありません**。`PlacedPieceRegistry` が「何をどこに置いたか」のリストだけを同期し、各端末がそのリストから同じ実体をローカルに作ります。パズル部品の状態も `PuzzleStateStore` にまとめて同期します。この設計が全体の基本になっています（[02 章](02-network.md)、[04 章](04-items-and-placement.md)）。

## 5. 起動からゲーム終了までの流れ

```mermaid
sequenceDiagram
    participant App as 起動
    participant Lobby as StartMenu（ロビー）
    participant Game as GameScene
    App->>Lobby: StartMenu を読み込む
    Lobby->>Lobby: LaunchModeScreen「VR で遊ぶ / デスクトップで遊ぶ」→ RoleResolver.SetOverride
    Lobby->>Lobby: 名前を決める → 部屋の一覧（オンライン + LAN）
    Lobby->>Lobby: 部屋を作る / 入る（NetworkGameManager → GameSession / LAN）
    Lobby->>Lobby: 接続 → ネットワーク上のプレイヤーが生成される → 待機画面
    Lobby->>Game: 部屋の主が「開始」→ LobbyController.StartGame → NGO のシーン管理で全員 GameScene へ
    Game->>Game: LocalRigSpawner がロールに合うリグを有効化
    Game->>Game: GameManager: Waiting → 両ロールがそろって 1.5 秒で Playing
    Game->>Game: 補充 → 配置 → 登る → チェックポイント → 補充 …
    Game->>Game: Cleared / GameOver（通常はリトライ）/ Ended（エンドレス）
    Game->>Lobby: 「待機画面へ」→ NetworkGameManager.ReturnToWaitingRoom（部屋はそのまま）
```

1. **起動とロール**: StartMenu の `LaunchModeScreen` が VR かデスクトップかを聞きます。起動引数 `-babelRole VR|PC` や、エディターの Multiplayer Play Mode のタグ（`PC` / `VR`）があれば聞きません。決まったロールは `RoleResolver` が一元管理します（[02 章](02-network.md)）。
2. **ロビー**: `LobbyController` が状態と操作を持ち、PC 用・VR 用の画面（`LobbyList`）は表示とボタンの受け口だけです（[09 章](09-lobby-ui-settings.md)）。
3. **接続**: オンラインは `NetworkGameManager.CreateNewLobby / JoinLobbySpecific / JoinLobbyByCode` → `GameSession` が UGS のセッションを作り、DA でつながります。LAN は `HostLocalConnection / JoinLocalConnection`（`NetworkManager.StartHost/StartClient`）。
4. **開始**: PC と VR が 1 人ずつそろい、部屋の主が開始を押すと `NetworkManager.SceneManager.LoadScene("GameScene")` で全員が移ります。
5. **ゲーム**: `GameManager`（[03 章](03-game-flow.md)）が進行を管理します。
6. **戻る**: 結果画面などから `GameManager.RequestReturnToWaitingRoom` → 権限者が StartMenu を読み込み直します。`Network Manager` は DontDestroyOnLoad で残り、StartMenu に置いてある 2 つ目は `PersistentManagerGuard` が捨てます。

テスト用シーンでは 1〜3 を飛ばし、`TestSessionBootstrap` がロールを決めて自分でホスト（MPPM の 2 人目はクライアント）を始めます（[11 章](11-testing.md)）。

## 6. 使っている主なパッケージ

| パッケージ | 版 | 用途 |
|---|---|---|
| Unity 本体 | 6000.2.14f1 | |
| Netcode for GameObjects | 2.7.0 | 同期（NetworkVariable / NetworkList / Rpc） |
| Unity Transport | 2.6.0（`Packages/com.unity.transport` に埋め込み・改造あり） | 通信 |
| Multiplayer Services | 1.1.8 | 部屋（セッション）、DA、Relay |
| Authentication | 3.5.2 | 匿名ログイン |
| Vivox | 16.7.0 | ボイスチャット（オンラインのみ） |
| Multiplayer Play Mode | 1.6.1 | エディターで 2 人を同時に動かす |
| XR Interaction Toolkit | 3.2.2 | VR の掴む・レイ・移動・UI |
| OpenXR | 1.19.0 | VR ランタイム（Quest Link で確認） |
| Input System | 1.16.0 | 入力 |
| URP | 17.2.0 | 描画 |
| Easy Save 3（Plugins） | — | 設定と自己ベストの保存 |
| UniTask（Plugins） | — | 接続まわりの非同期 |
| Highlight Plus（Assets） | — | VR から見た PC の壁越しの輪郭 |
| TextMeshPro + SU3DJPFont | — | 日本語の文字（Dynamic フォントは git の skip-worktree 指定。変更をコミットしない） |

## 7. 設計の約束ごと（コード全体に共通）

- **共有の状態は権限者だけが書く**。他の端末は `Request*` / `Report*` で Rpc を送り、権限者が判定して書き換える。メソッド名は権限者側が `Authority*`、要求側が `Request*` / `Report*`。
- **乱数で決まるものは「種 + 回数」から計算**する。抽選・形の生成・コースの並びは、同じ入力ならどの端末でも同じ結果になる（`PieceRng`、自前のハッシュ）。`UnityEngine.Random` は権限者が種を決めるときだけ使う。
- **時刻で動くものはネットワーク時刻から計算**する（回る床、往復する床、せり上がる床）。位置を同期しない。
- **当たり判定と見た目を分ける**。生成の道は `Collision` と `Visual` を別のオブジェクトにし、見た目は `PieceSkin` から決める（今の見た目は仮）。
- **調整値はシーンかプレハブのインスペクター**。専用のエディターウィンドウや中央の設定アセットは作らない。シーンをまたいで共通のものはプレハブに持たせ、シーンごとの違いだけをプレハブの上書きにする。
- **ビルダーは何度実行しても同じ結果**になり、既存のアセットの GUID と、インスペクターで変えた値を上書きしない（[10 章](10-assets-and-editor.md)）。
- 名前に `Babel` を付けない（名前空間は `Babel.*`）。コメント・ログ・UI の文は日本語。
