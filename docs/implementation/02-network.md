# 02 ネットワークと権限

この章は「誰がどの値を書き換えてよいか」と「つながるまで・切れたとき」の話です。ゲームのコードを触るときに一番効いてくるのは **3 節の権限モデル**と **4 節の同期のパターン**です。

## 1. 接続の 2 つの方式

| | オンライン | LAN |
|---|---|---|
| `SessionType` | `DistributedAuthority` | `LocalOnly` |
| つなぎ方 | UGS の Multiplayer Services でセッション（部屋）を作り、DA（Distributed Authority）でつながる。Relay 経由 | `NetworkManager.StartHost()` / `StartClient()`。IP 直接 |
| 部屋の見つけ方 | セッションの一覧（UGS の Lobby） | `LanDiscovery` が UDP ブロードキャスト（ポート 47777、1 秒ごと）で部屋を知らせ合う |
| 権限者 | セッションオーナー（抜けると別の人に移る） | ホスト（抜けると部屋が消える） |
| プレイヤー Prefab | 各クライアントが自分のロールの Prefab を `NetworkConfig.PlayerPrefab` に入れて出す（`LocalPlayerData.SetPlayerPrefab`） | ホストが接続承認で接続者のロールに合う Prefab を選ぶ（`RolePrefabApproval`） |
| ボイスチャット | Vivox（`VCManager`） | 無し（`GameSession.SetupLocalTransport` が `VCManager` を止める） |
| ログイン | 必要（`MultiplayAuthentification` の匿名ログイン） | 不要 |

- インターネットにつながっていなければ自動で LAN になります（`GameSession.Awake`）。
- ロビーで「LAN で作る」「LAN の部屋に入る」を選ぶと `GameSession.UseLocalOnly()` で Transport を切り替え、オンラインの部屋を選ぶと `UseOnline()` で戻します。`Network Manager` には `UnityTransport` が 2 つ付く（最初からある方 = オンライン用、あとから足す方 = LAN 用）ので、Inspector で見て驚かないこと。
- テスト用シーンはどちらも使わず、`TestSessionBootstrap` が `127.0.0.1:7777` でホスト / クライアントを始めます（ホスト型 = LAN と同じ扱い）。

### 主なクラス

| クラス | ファイル | 役割 |
|---|---|---|
| `NetworkGameManager` | `Assets/Scripts/NetworkGameManager.cs` | 接続の窓口。認証の完了待ち、部屋の作成・参加・入り直し、LAN のホスト・参加、切断、待機画面へのシーン遷移。接続状態は `CurrentConnectionState` / `Connected`（BindableVariable）で UI に知らせる |
| `GameSession` | `Assets/Scripts/GameSession.cs` | UGS のセッション操作。部屋のプロパティ（ビルド ID・部屋主のロール・入れる人の制限）とプレイヤーのプロパティ（名前・ロール・ID）を管理 |
| `LobbyController` | `Assets/Scripts/Lobby/LobbyController.cs` | ロビーの状態と操作（[09 章](09-lobby-ui-settings.md)）。ここから `NetworkGameManager` を呼ぶ |
| `LanDiscovery` | `Assets/Scripts/Lobby/LanDiscovery.cs` | LAN の部屋の知らせと受け取り |
| `RolePrefabApproval` | `Assets/Scripts/Core/RolePrefabApproval.cs` | ホスト型での接続承認（Prefab の選択と、入れない人を断る） |
| `PersistentManagerGuard` | `Assets/Scripts/Core/PersistentManagerGuard.cs` | StartMenu を読み直したときに出てくる 2 つ目の `Network Manager` を、何かが動く前に捨てる |

## 2. ロール（PC / VR）の決まり方

`RoleResolver`（`Assets/Scripts/Core/RoleResolver.cs`）が唯一の判定元です。`RoleResolver.Current` / `IsVR` / `IsPC` を見れば足ります（`LocalPlayerData.role` も中身はこれ）。

優先順位:

1. `RoleResolver.SetOverride(...)` — 起動画面（`LaunchModeScreen`）、`TestSessionBootstrap`、デバッグから
2. 起動引数 `-babelRole PC|VR`
3. エディターの Multiplayer Play Mode のタグ `PC` / `VR`
4. どれも無ければ PC（起動画面で選ぶまでの仮）

- **機器の自動検出はしません**（HMD がつながっていても PC として遊べる）。PC を選んだのに XR が動いていたら `RoleResolver.StopXRIfRunning()` で止めます（`LocalRigSpawner` が呼ぶ）。
- VR を選んだら `RoleResolver.TryStartXR()` で XR を起動します。
- ロールが変わると `RoleResolver.RoleChanged` が飛び、`SwitchUI` / `SwitchEventCamera` が UI とカメラを切り替えます。
- 自分のロールはネットワーク上のプレイヤーの `NetworkPlayer.playerRole`（NetworkVariable、所有者が書く）で相手にも伝わります。部屋のプロパティにも `HostRole`（部屋主のロール）と各プレイヤーの `Role` を入れ、同じロール同士が同じ部屋に入らないよう一覧で絞り込みます。

## 3. 権限モデル（いちばん大事）

### 3.1 権限者

共有の状態（ゲームの進行・VR のインベントリ・置いた道・パズルの状態・色ボタン・せり上がる床）を**書き換えてよいのは 1 台だけ**です。これを「権限者」と呼びます。

```csharp
// Assets/Scripts/Core/GameAuthority.cs
public static bool HasAuthority =>
    nm.DistributedAuthorityMode ? nm.LocalClient.IsSessionOwner   // オンライン: セッションオーナー
                                : nm.IsServer;                    // LAN / テスト: ホスト
```

`Game Systems`（`GameManager` ほか 6 つの NetworkBehaviour が付いたシーンの NetworkObject）は権限者が所有します。なので NetworkBehaviour の中では **`IsOwner` = 権限者** です。コードでは `if (!IsOwner) return;` がそのまま「権限者でなければ何もしない」という意味になります。

- DA では、セッションオーナーが抜けると別のクライアントがオーナーになり、`Game Systems` の所有も移ります。値はすべて NetworkVariable / NetworkList に入っているので、新しい権限者はそこから続きを進められます。**権限者だけが持つ「ローカルの変数」に進行に必要な値を置かない**のが約束です（タイマーなどは置いてもよいが、引き継がれない前提で）。
- PC と VR のどちらが権限者になるかは決まっていません（部屋を作った人）。**「VR の処理だから VR の端末で書き換える」とは限らない**ので、必ず Rpc で権限者に頼みます。

### 3.2 要求と判定の流れ

クライアントは状態を直接書かず、Rpc で権限者に「要求」します。権限者は**送り主のロールを確かめて**から判定し、書き換えます。

```
VR の端末                                   権限者の端末（PC かもしれないし VR 自身かもしれない）
VRPathPlacer
 └ VRInventory.RequestPlace(slot, itemId, pos, rot)
     └ PlaceRpc ──[Rpc(SendTo.Owner)]──▶ PlaceRpc
                                          └ AuthorityPlace
                                              ├ ゲーム中か / 送り主が VR か（GameAuthority.SenderIs）
                                              ├ その枠にそのアイテムがあるか
                                              ├ PlacementRules.Validate（重なり・高さ・支え）
                                              ├ m_Items.RemoveAt(slot)              ← NetworkList
                                              ├ PlacedPieceRegistry.AuthorityAdd(...) ← NetworkList
                                              └ GameManager.AuthorityOnInventoryUsed
     ◀──[Rpc(SendTo.SpecifiedInParams)]── AnswerRpc(result)   （要求した人にだけ結果を返す）
 RequestAnswered イベント（失敗の理由を表示）
全員: NetworkList の変更通知 → PlacedPieceRegistry が実体を作る / VRInventoryView がカプセルを並べ直す
```

命名の約束:

| 名前 | 呼ぶ場所 | 意味 |
|---|---|---|
| `Request*` / `Report*` | どの端末でも | 権限者へ Rpc を送るだけ |
| `*Rpc`（`[Rpc(SendTo.Owner)]`） | 権限者で実行 | 送り主の確認をして `Authority*` を呼ぶ |
| `Authority*` | 権限者だけ | 状態を書き換える。先頭で `if (!IsOwner) return;` |
| `Debug*` | テスト用 | `DebugFlags.Enabled` のときだけ。ロールの確認を飛ばせる |

送り主のロールの確認は `GameAuthority.SenderIs(clientId, PlayerRole.VR)` です。プレイヤーオブジェクトがまだ無いとき（1 人のテストなど）は許可します。テスト用シーンでは `DebugFlags.Enabled = true` になり、多くの確認が省かれます。

### 3.3 ロールごとに「誰が判定するか」

全部が権限者に集まるわけではありません。**その端末にしか無い情報で判定するもの**はローカルで判定して結果だけ送ります。

| 判定 | どこで | 理由 |
|---|---|---|
| チェックポイント・ゴールに入った | PC の端末（`Checkpoint.Update` → `GameManager.ReportCheckpoint`） | PC の CharacterController は PC の端末にしか無い |
| 到達した高さ | PC の端末（`GameManager.ReportLocalHeight`、0.25 m 伸びるごと） | 同上 |
| 感圧板に乗った | PC の端末（`PressurePlate.FixedUpdate` → `RequestPlate`） | 同上 |
| 落下して復帰 | PC の端末だけで完結（`PCRespawner`） | 位置は NetworkTransform で伝わる |
| せり上がる床に触れた | 権限者（同期された PC アバターの位置で判定） | 床の高さは全員が同じ値を計算できる |
| 色ボタン | VR の端末 → `ColorSignalHub.SetHeld` | 入力は VR にしか無い |
| 配置の判定 | VR の端末でプレビュー用に、権限者で最終判定（**同じ `PlacementRules` を使う**） | 不正な配置を防ぐため最終判定は権限者 |

## 4. 同期のパターン

このプロジェクトでは、次の 4 つの組み合わせで同期しています。新しい仕組みを足すときもこのどれかに合わせると迷いません。

### パターン A: 値を NetworkVariable に置く（ほとんどの進行）

`GameManager` の状態・チェックポイント・最高到達高さ・開始時刻など。`NetworkVariableWritePermission.Owner`（= 権限者）で作り、全員が読みます。変化は `OnValueChanged` で受けてイベントに流します（`GameManager.StateChanged` など）。

### パターン B: リストを NetworkList に置き、各端末で実体を作る（置いた道）

`PlacedPieceRegistry` の `NetworkList<PlacedPiece>`。中身は「uid・アイテム ID・パターン番号・位置・90° 単位の向き・区間・ジップラインのつなぎ先」だけです。各端末は `OnListChanged` で `Reconcile()` し、リストにあって実体が無いものを作り、無いものを消します。

- 道は NetworkObject ではないので、**ネットワーク Prefab の登録は不要**。道の Prefab を増やしても NGO の設定は触りません。
- 同じアイテム ID とパターン番号からは、どの端末でも同じ形が作られる（[05 章](05-piece-generation.md)）。

### パターン C: 状態の表を 1 か所にまとめる（パズル部品）

道の中のパズル部品（ボタン・感圧板・色の受け口）は NetworkObject を持てないので、`PuzzleStateStore` の `NetworkList<PuzzleElementState>` に `(道の uid, 部品の番号) → on/off` を入れます。部品の番号は Prefab の中の `PuzzleElement` の並び順で、同じ Prefab ならどの端末でも一致します（[06 章](06-gimmicks-and-puzzles.md)）。

### パターン D: 状態を同期せず、共有の入力から計算する

- **時刻**: 回る床・往復する床・せり上がる床は `NetworkManager.ServerTime` から位置を計算します。位置そのものは送りません。
- **種**: アイテムの抽選・コースの並びは、`GameManager.m_Seed`（ゲーム開始時に権限者が決める）と回数から計算します。
- **パターン番号**: 道の形・色の入れ替え・調整値はパターン番号から計算します。
- **論理ゲート**: `LogicGate` は入力から毎回計算するので状態を持ちません。

### その他

- **お知らせ**: `GameManager.AnnounceRpc`（`SendTo.Everyone`）→ `GameManager.Announced` イベント → HUD に出す。
- **一斉の出来事**: `RespawnPCRpc`（全員の PC を瞬間移動）、`PCRespawned`（崩れた床を戻すなど）。
- **アバター**: プレイヤーの位置は NetworkTransform、VR の手は `VRHandReplicator`。PC のしゃがみ・VR の掴んでいる道のプレビューなどは各プレイヤーの NetworkVariable（所有者が書く）。

### `Instance` の扱い

`GameManager.Instance`、`VRInventory.Instance` などは「シーンに 1 つ」の静的参照です。**`IsSpawned` になるまでは値を読まない**こと（読むメソッドの多くは `IsSpawned` を見て既定値を返す）。テスト用の 1 人プレイや、ロビーにいる間は `null` のこともあるので、呼ぶ側は `?.` か null チェックを付けています。

## 5. 接続の承認と「入れない」理由

入ろうとした人を断る理由は 4 つあり、オンラインと LAN で確かめる場所が違います。

| 断る理由 | オンライン | LAN / テスト |
|---|---|---|
| ビルドが違う（`BuildIdentity`） | 一覧で絞り込み + 参加後に `GameSession.JoinLobby` で確認して抜ける | `RolePrefabApproval.Approve` |
| 同じロールの人がいる | 一覧で `HostRole` を見て絞り込み + 参加後に確認 | 同上 |
| 満員（2 人） | `MaxPlayers = 2` | 同上 |
| 切断した人の戻りを待っている | 部屋のプロパティ `Reserved` | 同上（`GameManager.IsReservedFor`） |

- `BuildIdentity.Current` はビルドごとの `Application.buildGUID`。**エディターは `"editor"` で、どのビルドとも一緒に遊べます**（開発中の確認用）。
- `PlayerIdentity.Current` は端末ごとに保存した ID（PlayerPrefs）。同じ PC で複数起動したとき（`-PlayerArg:N`、MPPM の追加プレイヤー）は別の ID になります。

## 6. 切断と入り直し

### ゲーム中に相手が抜けたとき（`GameManager.WatchPartner`、権限者で動く）

- **自分から抜けた**（ログアウトなど。抜ける直前に `GameManager.NotifyLeavingByChoice` で全員に知らせる）: 残った人に「相手が部屋を出ました」と出して、3 秒後に待機画面へ戻す。
- **接続が切れた**: その場で進行を止める（`m_PartnerAway = true`）。止めている間は時間・詰み判定・せり上がる床が止まり（`GameManager.GameNow` が止まる）、操作も受け付けません。抜けた人の ID を部屋の `Reserved` に入れ、その人だけが戻れるようにします。
  - 本人が戻ってきたら `AuthorityResume`: 止めていた時間だけ開始時刻などを後ろへずらして続きから。
  - 60 秒たつと残った人に「待機画面へ戻るか」を聞く（`IsAskingToLeave`。「待ち続ける」を選ぶとまた 60 秒後に聞く）。
- 一瞬見えなくなるだけのことがあるので、1 秒待ってから判定します。

### 自分の接続が切れたとき（`LobbyController`）

- 入っていた部屋を PlayerPrefs に記録しておき（15 秒ごとに更新）、切れたら「戻りますか？」と聞きます（`LobbyPhase.RejoinPrompt`）。戻ると 90 秒の間、同じ部屋への入り直しを試し続けます。
- クラッシュや電源断のあと起動し直したときも、15 分以内の記録があれば聞きます。
- LAN のホストは、自分が抜けると部屋が消えるので記録しません。

### 権限者が抜けたとき（オンライン）

DA が別のクライアントをセッションオーナーにし、`Game Systems` の所有が移ります。新しい権限者は NetworkVariable の値から続きを進めます。部屋のプロパティ（`HostRole` / `Reserved`）は `GameSession.OnSessionHostChanged` で新しい主が書き直します。

## 7. 触るときの注意

- **新しい共有の状態を足すなら、権限者が書く NetworkVariable / NetworkList に置く**。所有者でない端末から書くと NGO が例外を出します。クライアント側からは必ず Rpc で頼む。
- Rpc の受け口では**送り主のロールを確かめる**（`GameAuthority.SenderIs`）。テスト用に飛ばす口は `DebugFlags.Enabled` で閉じる。
- 権限者のローカル変数は引き継がれない。オーナーの交代で困る値は NetworkVariable に。
- NetworkBehaviour を新しく作って `Game Systems` に付ける場合、Netcode の ILPP（コード生成）は Unity の中でしか走りません。`dotnet build` が通っても Unity でのコンパイルを確かめること。
- `ServerTime` を基準に計算するものは、相手を待っている間に止める必要があるか考える（止めるなら `GameManager.GameNow` を使い、`AuthorityResume` でずらす）。
- 接続まわり（`NetworkGameManager` / `GameSession` / `LobbyController`）を変えたら、2 人で通しの確認をする（[11 章](11-testing.md) の `LobbyTestDriver`）。
