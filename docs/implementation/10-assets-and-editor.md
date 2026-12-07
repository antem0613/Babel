# 10 アセット・プレハブ・エディター拡張

手でデザインや値を触るときに一番事故が起きやすいのがこの章の内容です。**ビルダー（`Babel` メニュー）が何を作り直し、何を残すか**を先に把握してください。

## 1. ビルダーとは

`Assets/Editor/Babel/` のコードは、仮素材（プリミティブで作った道・マテリアル・データ・リグ・テスト用シーン）を**コードから生成**します。開発の初期に、Unity を手で操作せずに中身を作るために書いたものです。

- 何度実行しても同じ結果になり、既存のアセットの **GUID は保ちます**（参照は切れない）。
- 「調整値」は残すように書いてありますが、**形（Prefab の中身）は毎回作り直すものがあります**。下の表で確認してください。

## 2. メニューと、それぞれが上書きするもの

| メニュー | すること | 上書きするもの | 残すもの |
|---|---|---|---|
| `Babel/Setup/Build Pieces` | 道・追加オブジェクト・破壊・カタログを作り直す | **手作りの道の Prefab（`Assets/Prefabs/Pieces/*.prefab`）を毎回作り直す**。**マテリアル（`Assets/Materials/` の Path, Door, Color_* など）の色とシェーダー**。**`ItemCatalog.items` の並び**（ビルダーが知っているアイテムだけになる）。アイテム定義の `id / prefab / bounds / climbable / style / requiresVR / randomizeVariant`。`PlayerAbilities` の値（PC Game Rig から写す） | アイテム定義の `displayName / difficulty / capsuleColor / weight`（最初に作ったときだけ書く）。生成の道の範囲の数値。`PieceSkin` で変えた素材・部品（足りない役割だけ足す）。ジップライン・ワープなど一部の調整値（`ExistingValue`） |
| `Babel/Setup/Build Content` | 上に加えて、エモート、PC Network Player の補修、ロビーのプレハブの補修、PC リグ（無いときだけ）、共有プレハブ（無いときだけ） | 上と同じ ＋ `EmoteSet`・Animator の一部、`PC Network Player` の Animator とエモートの参照 | PC Game Rig・Game Systems・Player Rigs など共有プレハブ（あれば作らない） |
| `Babel/Build All (Content + Test Scenes)` | Build Content ＋ **無い**テスト用シーンだけ作る | Build Content と同じ | 既にあるテスト用シーン |
| `Babel/Tests/Recreate Test Scenes (overwrite)` | Build Content ＋ テスト用シーンを全部作り直す | **T01〜T06 のシーン全部**（シーン上で変えた値は初期値に戻る） | — |
| `Babel/Tests/Recreate T06 New Pieces (overwrite)` | 道とカタログを作り直してから T06 だけ作り直す | T06 | ほかのシーン |
| `Babel/Setup/Populate GameScene` | GameScene にゲーム本体を置く（**既にあれば何もしない**） | — | 既存の GameScene |
| `Babel/Setup/Recreate GameScene (overwrite)` | GameScene の生成物（Course, Ground, Game Systems, Player Rigs …）を消して作り直す | **GameScene のコースとシステム** | それ以外のルートオブジェクト |
| `Babel/Setup/Patch Lobby Prefabs` | Network Manager / Lobby UI の補修（`PersistentManagerGuard`、`LaunchModeScreen` を足す、外れたスクリプトの掃除） | 該当のコンポーネントだけ | レイアウト |
| `Babel/Setup/Move Shared Scene Objects To Prefabs` | 古い作りのシーンの共通オブジェクトをプレハブのインスタンスに置き換える（移行用。もう使わない） | — | — |
| `Babel/Setup/Add Missing VR Game Components` | VR Game Rig に足りないゲーム用コンポーネントを足す | — | 調整した値 |
| `Babel/Setup/Set Up PC Outline For VR` | URP のレンダラーに Highlight Plus を足し、PC Network Player に輪郭を付ける | — | — |
| `Babel/Tests/Build Test Player (Windows)` / `Build Game Player (Windows)` | 2 人テスト用のスタンドアロンをビルド | — | — |
| `Babel/Tests/Open T0x …` | テスト用シーンを開く | — | — |
| `Babel/Tests/Include Test Scenes In Player Build` | テスト用シーンを通常のビルドに入れるかの切り替え（既定はオフ） | — | — |
| `Babel/Editor Bridge/Enable / Disable` | エディターブリッジの有効 / 無効 | — | — |

### 手で触るときに決めておくこと

**手作りの道の Prefab を Unity 上で直接作り込む**なら、それ以降 `Build Pieces` / `Build Content` / `Build All` / `Recreate …` を実行すると作り込みが消えます。進め方は 2 通りです（[12 章](12-howto.md) 6 節）。

1. **ビルダーのコードを直す**（形を数値で決める今のやり方のまま）。`ContentBuilder.cs` / `ContentBuilder.NewPieces.cs` の `Piece(id, …, r => { … })` の中身を変える。
2. **ビルダーから外して手で管理する**。その道の `Piece(...)` 呼び出しを消す（またはスキップする）と、Prefab と定義アセットはそのまま残り、以後は Unity 上で自由に編集できる。カタログの並びも作り直されるので、`BuildCatalog` に手で管理するアイテムを残す処理を足すか、ビルダーをもう使わない。

マテリアルの色も `BuildMaterials` が毎回書き戻すので、マテリアルを手で調整するなら同じく `BuilderUtil.Material` の色を変えるか、ビルダーを使わないようにします。見た目を本格的に作り直す段階では、**ビルダーは「最初の仮素材を作った道具」と割り切って使わなくする**のが素直です。

## 3. 共有プレハブ（`Assets/Prefabs/`）

シーンをまたいで共通のものはプレハブにし、**調整値はプレハブに持たせ、シーンにはシーンごとの違いだけを上書きとして残す**方針です。

| プレハブ | 中身 | シーンごとの上書き |
|---|---|---|
| `Game Systems` | `GameManager`（ルール・カタログ・見た目の設定）、`VRInventory`、`PlacedPieceRegistry`、`PuzzleStateStore`、`ColorSignalHub`、`RisingFloor` ＋ NetworkObject（所有はセッションオーナー） | `m_Rules`（ルール）、`m_RequireBothRoles` |
| `Player Rigs` | `LocalRigSpawner` ＋ `PC Game Rig` ＋ `VR Game Rig` のインスタンス | なし（位置とコースは実行時に決まる） |
| `PC Game Rig` | PC のキャラ・カメラ・入力・HUD など（[07 章](07-pc-player.md)） | — |
| `VR Game Rig` | `VR Local Player` のバリアント ＋ VR のゲーム用コンポーネント（[08 章](08-vr-player.md)） | — |
| `PC Network Player` / `VR Network Player` | ネットワーク上のプレイヤー | — |
| `Network Manager` | NetworkManager・接続まわり一式（StartMenu に置く） | — |
| `Lobby UI` / `PC Lobby Room UI Prefab` / `VR Lobby Room UI Prefab` / `Lobby Room UI Prefab` / `Connected_Player_UI_Slot_Prefab` | ロビーの画面（テンプレート由来） | — |
| `Test NetworkManager` / `Test Session` | テスト用シーンの接続（`TestSessionBootstrap`）とシナリオ（`ScenarioRunner`、`DebugCheats`） | ロール・シナリオの一覧 |
| `PlayerPrefabs.asset` | NGO のネットワーク Prefab の一覧 | — |
| `Pieces/` | 手作りの道（ビルダーが生成） | — |

`SharedPrefabs.EnsureAll` は、これらが**無いときだけ**作ります（あるものは触らない。VR Game Rig には足りないコンポーネントだけ足す）。

### 値をどこで変えるか

| 変えたいもの | 場所 |
|---|---|
| ゲームのルール・数値（全シーン共通の既定） | `Game Systems` プレハブの `GameManager` → Rules |
| あるシーンだけのルール | そのシーンの `Game Systems` インスタンス（プレハブの上書き） |
| PC の動き | `PC Game Rig` プレハブの `PCPlayerController`（変えたら `Build Pieces` で `PlayerAbilities` 更新） |
| VR のインベントリの並び・配置操作 | `VR Game Rig` プレハブの各コンポーネント |
| 実行時の見た目の色・素材 | `Game Systems` の `GameManager` → Visuals |
| 生成の道の見た目 | `Assets/Data/PieceSkin.asset` |
| 生成の道の形の範囲 | `Assets/Data/Items/60_Road.asset` 〜 `67_Combo.asset` |
| アイテムの名前・出やすさ・難易度 | `Assets/Data/Items/*.asset`（`displayName` / `weight` / `difficulty`） |
| エモート | `Assets/Data/EmoteSet.asset` |
| コースの見た目 | 各シーンの `Course` の中（位置はコードが決める） |

**専用のエディターウィンドウや中央の設定アセットは作らない**方針です（インスペクターで直接触る）。

## 4. データアセット（`Assets/Data/`）

| アセット | 型 | 中身 |
|---|---|---|
| `ItemCatalog.asset` | `ItemCatalog` | 全アイテムの一覧（ビルダーが作り直す） |
| `Items/*.asset` | `PathPieceDefinition` ほか | アイテム 1 つずつ（[04 章](04-items-and-placement.md)） |
| `PieceSkin.asset` | `PieceSkin` | 生成の道の見た目（[05 章](05-piece-generation.md) 6 節） |
| `PlayerAbilities.asset` | `PlayerAbilities` | 生成の前提にする PC の能力（ビルダーが PC Game Rig から写す） |
| `EmoteSet.asset` | `EmoteSet` | エモートの一覧（編集すると Animator が自動で同期） |

## 5. そのほかのエディター拡張

| ファイル | 役割 |
|---|---|
| `EditorBridge.cs` | 外部ツール（CLI のアシスタント）からエディターを操作するためのファイル経由のコマンド受付（[11 章](11-testing.md) 5 節） |
| `EmoteAnimatorSync.cs` | `EmoteSet` を編集したら Animator のステートをそろえる（git pull で変わったときも） |
| `OutlineSetup.cs` | PC の輪郭の準備（メニュー） |
| `TestPlayerBuilder.cs` | テスト用 / 本番構成のスタンドアロンのビルド |
| `TestScenesBuildFilter.cs` | テスト用シーンを通常のビルドから外す（NGO はシーン管理のため、再生したシーンを Build Settings に自動で足すので、その対策） |
| `BuilderUtil.cs` | ビルダーの共通の小道具（`LoadOrCreate`、`Material`、`Box`、`SetPrivate` …） |
| `Assets/Editor/EditorUtils/` ほか | テンプレート由来（ビルド番号の自動加算、メッシュの保存、チュートリアル） |

## 6. git で管理していないもの

- 有料アセット: `Assets/HighlightPlus/`、`Assets/HighlightPlusBundle/`、`Assets/Plugins/Easy Save 3/`（`.gitignore`）。別の環境では Asset Store から入れ直す。
- Dynamic フォント（`mplus-2c-medium SDF Dynamic.asset`）は skip-worktree（[09 章](09-lobby-ui-settings.md) 7 節）。
- ルートの `*.csproj` / `*.sln` は Unity が作るもので git の管理外（`Babel.slnx` だけコミットしてあり、埋め込んだ Unity Transport のプロジェクトも入っている）。
- `Packages/com.unity.transport` は 2.6.0 を埋め込んで手を入れたもの（受信に失敗したときのバッファの解放）。パッケージの更新で上書きしないこと。

## 7. 触るときの注意

- **ビルダーを実行する前に、何が上書きされるか（2 節の表）を確認する**。特に `Build Pieces` は手作りの道の Prefab とマテリアルの色とカタログを作り直します。
- 共有プレハブの値はプレハブで変える。シーンのインスタンスで変えると、そのシーンだけの上書きになる（意図していればよい）。
- 新しい共有オブジェクトを作るならプレハブにする。
- プレハブだけを変えたときの確認は、変化が見える 1 つのシーンで足ります（全シーンを流し直さない）。
