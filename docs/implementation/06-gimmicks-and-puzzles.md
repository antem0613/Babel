# 06 ギミックとパズル

道の中で動くもの・PC に作用するもの（`Assets/Scripts/Gameplay/Athletic/`）と、協力パズルの信号の仕組み（`Assets/Scripts/Gameplay/Puzzle/`）の章です。手作りの道はこれらの部品を Prefab の中で組み合わせて作られ、生成の道は `GroupBehaviour` から同じ部品が付きます（[05 章](05-piece-generation.md)）。

## 1. 同期の考え方（部品ごと）

道の実体は各端末でローカルに作られる（NetworkObject ではない）ので、部品は次のどれかで全員の画面をそろえます。

| やり方 | 部品 |
|---|---|
| **ネットワーク時刻から計算**（`NetClock` / `ServerTime`） | `RotatingPlatform`、`MovingPlatform`(PingPong)、`LaserSweep` |
| **各端末が PC の位置から判定**（自分の PC か、ネットワーク上の PC アバター） | `CrumblingBlock`（乗ったら崩れる）、`Seesaw`（乗った側へ傾く） |
| **パターン番号から決める** | `FakeTiles`、`DarkCorridor`、`ColorShuffle`、`VariantTuning` |
| **信号（共有の状態）を見る** | `SlidingDoor`、`SignalActivator`、`SignalLamp`、`MovingPlatform`(HoldToEnd)、`SignalSlider`、`PCForceZone` の停止、`DarkZone` の明かり |
| **PC の端末だけで作用**（PC の動きは NetworkTransform で伝わる） | `PCSurface`、`PCForceZone`、`PCLadder`、`PCSwingRope`、`PCCable`、`Cannon`、`PCKnockback`、`PCSensor`、`PCWarp` |

PC に作用する部品は、`PCPlayerController.Local`（自分の操作キャラ）がいる端末でだけ意味を持ちます。

## 2. アスレチック系の部品

### 床と動き

| 部品 | 内容 | 主な調整値 |
|---|---|---|
| `PCSurface` | 立った床の性質。ベルト（流される）、すべる床、ジャンプ台・トランポリン（跳ね上げる） | `beltSpeed`, `beltReverse`(信号で逆回転), `slippery`, `slipAcceleration`, `bounceSpeed` |
| `PlatformMotion` | 動く・回る・傾く床の「このフレームの動き」を記録。乗った PC はこれで運ばれる。実行順 -50 の部品が動かしたあと、PC（実行順 0）の前に記録する | — |
| `RotatingPlatform` | 縦軸まわりに一定の速さで回る（`rotor` を回す） | `degreesPerSecond`, `phase` |
| `MovingPlatform` | PingPong: 2 点を往復（信号があれば on の間だけ）/ HoldToEnd: 信号が on の間は終点へ（エレベーター） | `travel`, `period`, `speed`, `phase`, `signal` |
| `CrumblingBlock` | 乗ってしばらくすると崩れる（当たり判定と見た目が消える）。PC が復帰したら戻る（`GameManager.PCRespawned`） | `delay`, `shake` |
| `Seesaw` | PC が乗った側へ傾く。信号が on の間はその角度で止まる（VR が押さえる） | `maxAngle`, `restAngle`, `speed`, `hold` |
| `SignalSlider` | 信号が on の間だけ終点へ動く（風よけを PC の横に合わせる） | |

### PC をつかまらせる・飛ばす

| 部品 | 内容 | 主な調整値 |
|---|---|---|
| `PCLadder` | 範囲内で前へ進むと重力なしで登る。`freeStanding` なら前後から登れて、先端まで来たら上に立つ | `climbSpeed`, `center/size`, `topHeight` |
| `PCSwingRope` | 空中で手が近づいたら（または「使う」で）つかまる振り子。前後でこぎ、ジャンプで離す | `pivot`, `length`, `grabRadius`, `pumpAcceleration`, `damping` |
| `PCCable` | ジップライン。「使う」でつかまり、低い方の端へ加速して滑る。端で勢いのまま放り出す | `start/end`, `grabRadius`, `startSpeed`, `acceleration`, `speed` |
| `Cannon` | 「使う」で入り、`delay` 秒後に放物線で撃ち出す。飛んでいる間は操作できない | `angle`, `launchSpeed`, `delay` |
| `PCWarp` | 2 つの穴の片方に足元が入ると、もう片方へ移す | `a/b`, `radius` |

つかまる・登る・飛ぶの実際の動きは `PCPlayerController` 側に書いてあります（[07 章](07-pc-player.md)）。部品はその「場所と数値」を持つだけです。

### 当たると何かが起きる

| 部品 | 内容 |
|---|---|
| `PCKnockback` | 箱が PC の当たり判定と重なったら弾き飛ばす（回るバー、下りてくる天井、シャッター）。しゃがむ・跳ぶでかわせる。向きは動いている向きか指定の向き |
| `PCSensor` | 触れた PC を道のスタート（`respawn`）へ戻す。オブジェクトを無効にすると止まる（色ボタンで消す） |
| `LaserSweep` | 始点から終点へ一定の速さで動き、端まで来たら始点から繰り返す（迫ってくるレーザー） |
| `PCForceZone` | 範囲に入った PC を押し流す（風）。`stop` の信号で止まる。風上との間に `WindBlocker` があれば当たらない。しゃがむと弱まる（`crouchMultiplier`） |

### ロールごとの見え方

| 部品 | 内容 |
|---|---|
| `RoleVisibility` | 決まったロールの画面にだけ見せる（当たり判定はそのまま）。見えない床の足場は VR にだけ、偽の道の印は VR にだけ |
| `DarkZone` | 入った PC の画面を暗くする（`PCHud` が重ねる）。`lit` の信号が on（VR が色ボタンを押している）間は明るい。VR からは普通に見える |
| `FakeTiles` | 2 列の床の各段の片方が偽物（すぐ消える）。どれが偽物かはパターン番号から。偽物には VR にだけ見える印 |
| `DarkCorridor` | 暗闇の道の床がどこにあるかをパターン番号から決める（ジグザグ、ところどころ隙間） |
| `PCSeeThroughOutline` | VR の画面でだけ、壁に隠れた PC の輪郭を出す（Highlight Plus。PC Network Player に付く） |

### ジップラインのソケット

`ZiplineSocket` は道の中の「ジップライン・ワープを立てられる場所」の目印です（[04 章](04-items-and-placement.md) 8 節）。手作りの道ではビルダーが道ごとに決まった位置に置きます（`ContentBuilder.AddZiplineSockets`）。

## 3. パズルの信号

### 3.1 全体像

```
入力（状態を持つ）                組み合わせ（状態なし）         出力（信号を見て動く）
PCButton        ─┐                                         ┌─ SlidingDoor（扉が開く）
PressurePlate   ─┼─ ISignal ──▶ LogicGate (And/Or/Xor/   ──┼─ SignalActivator（床・橋を出す）
ColorReceiver   ─┤                Not/Nand)                 ├─ SignalLamp（ランプの色）
SupplyChest     ─┘                                         ├─ MovingPlatform / SignalSlider / Seesaw.hold
                                                           └─ PCForceZone.stop / PCSurface.beltReverse / DarkZone.lit
```

- **`ISignal`**（`IsOn` だけを持つ）が共通の口です。入力部品（`PuzzleElement`）も `LogicGate` も `ISignal`。
- 出力部品は **`SignalRef`**（`source` に `ISignal` を実装したコンポーネント、`invert` で反転）を持ち、毎フレーム `IsOn` を見て動きます。`source` が空なら常に on。
- 配線はインスペクターで `SignalRef.source` / `LogicGate.inputs` にコンポーネントをドラッグするだけです。

### 3.2 入力部品と状態の置き場所

入力部品は `PuzzleElement`（`Puzzle/PuzzleElement.cs`）を継承し、on/off を `PuzzleStateStore` に持ちます。

```
PlacedPieceRegistry が道の実体を作る
 └ 道のルートの PuzzleHost.AssignUid(uid)
     └ 子の PuzzleElement をすべて集めて番号を振る（並び順 = 番号）
         └ 状態は PuzzleStateStore の (uid, 番号) → on/off, offAt
```

- `PuzzleHost`（道のルートに 1 つ）: 配置した道なら uid、シーンに直接置いたものなら `fixedUid`（1000000 以上）。
- `PuzzleStateStore`（`Game Systems`）: `NetworkList<PuzzleElementState>`。書くのは権限者だけ。`offAt` が付いた状態（時間制限付きの on）は権限者が時刻になったら off に戻します。

| 入力部品 | どう on になるか | モード |
|---|---|---|
| `PCButton` | PC が近づいて「使う」→ `PuzzleStateStore.RequestInteract` → 権限者の `AuthorityInteract` | Toggle（押すたびに切り替え）/ Timed（`duration` 秒だけ on）。`prompt` の `{秒}` は秒数に置き換わる |
| `PressurePlate` | PC の端末が乗っているかを判定し、変わったとき（と乗っている間 1 秒ごと）に `RequestPlate` | 乗っている間 on |
| `ColorReceiver` | VR の色ボタン（`ColorSignalHub`） | Hold: 押している間 on（状態を保存せず `ColorSignalHub.IsHeld` を直接見る）/ Toggle / Timed（押した瞬間に権限者が状態を保存） |
| `SupplyChest` | PC が「使う」（1 回だけ） | 開いたら on |

`SwitchMode`: `Hold`（色ボタンのみ）/ `Toggle` / `Timed`。

### 3.3 VR の色ボタン（`ColorSignalHub`）

`Gameplay/Network/ColorSignalHub.cs`。`Game Systems` に付いています。

- 4 色（`ColorId`: 赤・青・黄・緑）の押下状態を 1 バイトのビットマスク（NetworkVariable）で全員に配ります。
- VR の端末: `VRColorButtons` がコントローラーのボタン（緑 = 右 A / 赤 = 右 B / 青 = 左 X / 黄 = 左 Y）を読んで `SetHeld(color, held)`。
- 権限者: 押された瞬間に `AuthorityPressed(color)` イベント（Toggle / Timed の受け口が使う）。
- VR が抜けた・接続が切れたときは `AuthorityReleaseAll` で全部離す。
- テスト用: `DebugSetHeld`、`DebugCheats` の Z X C V キー。

色は**色だけで区別**する方針です（記号は付けない）。

### 3.4 色の入れ替え（`ColorShuffle`）

色を使う道の Prefab のルートに付き、4 色の並べ替えをパターン番号から決めます（無ければ uid から）。入れ替えるのは `ColorReceiver` の色、色の素材（実体・半透明・ごく薄い）、`SignalLamp` の点灯色。並べ替えなので「この色だけ」「2 色同時に」といった関係は保たれます。ビルダーが色の部品を含む道に自動で付けます（`ContentBuilder.AddColorShuffle`）。

色の付いた半透明の見た目（「まだ出ていない」床の姿）は PC の画面にだけ出します（ビルダーの `ShowColorGhostsToPCOnly`）。

### 3.5 論理ゲート（`LogicGate`）

`inputs[]` の `ISignal` を `And / Or / Xor / Not / Nand` で組み合わせます。状態を持たず毎回計算するので同期は不要。循環配線は深さ 8 で打ち切ります。

例（ビルダーの `Exclusive`）: 「その色**だけ**を押している」= その色 AND NOT(ほかの色の OR)。

## 4. 手作りの道の作り方（ビルダーのコード）

手作りの道の Prefab は `Assets/Editor/Babel/ContentBuilder.cs`（ID 1〜17）と `ContentBuilder.NewPieces.cs`（ID 18〜57）の**コードで組み立てています**。例（ボタン扉）:

```csharp
Piece(10, "ButtonDoor", "ボタン扉", 3, d3, boundsCenter, boundsSize, r =>
{
    Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 5), s_M.path);   // 床
    var button = AddButton(r, new Vector3(-0.7f, 0.5f, -1.8f), SwitchMode.Timed, 6f, "押す");
    AddDoor(r, new Vector3(0, 0.5f, 1f), button, s_M.door);                       // 扉の signal.source = button
    Tune(r, button, "duration", 4.5f, 7f, 0.5f, harderWhenHigh: false);            // VariantTuning の項目
}, style: PieceStyle.Puzzle);
```

`Piece(...)` が実行のたびに Prefab を作り直して保存し、ソケット・色の入れ替え・`PuzzleHost` を足します。**Unity 上で Prefab を直接いじっても、ビルダーを実行すると消えます**（[10 章](10-assets-and-editor.md)）。手作りの道を手で作り込みたいときの進め方は [12 章](12-howto.md) にまとめています。

## 5. 触るときの注意

- 新しい入力部品は `PuzzleElement` を継承し、状態を変えるのは `Authority*` の中で `AuthoritySetStored` を使う。要求は `PuzzleStateStore` の Rpc を経由する（直接書くと権限者以外では何も起きない）。
- 出力部品は `SignalRef` を持たせて `IsOn` を見るだけにする（状態を持たない）。
- 位置が時間で決まる部品は `NetClock` / `ServerTime` から計算する。`Time.time` で動かすと端末ごとにずれます。動きが PC を運ぶなら `PlatformMotion` を付け、実行順を -50 にする。
- PC にだけ作用する部品は `PCPlayerController.Local` を見る。VR の端末やロビーでは null。
- 道の Prefab の中の `PuzzleElement` の並び順が状態の番号なので、順番を入れ替えると置いてある道の状態がずれる（作り直しは問題ない。遊んでいる途中に差し替えない）。
- 確認: T03（ボタン扉・色の橋・一緒に開ける扉）、T06 のギミック系シナリオ。
