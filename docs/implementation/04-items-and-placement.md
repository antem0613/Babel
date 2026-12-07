# 04 アイテムと配置

VR が持つアイテムが「どう決まり（抽選）」「どこに入り（インベントリ）」「どう置かれ（配置の判定）」「どう全員の画面に現れるか（置いた道の同期）」の章です。VR 側の操作（掴む・プレビュー）は [08 章](08-vr-player.md)、道の形の作り方は [05 章](05-piece-generation.md) にあります。

## 1. アイテムの定義

アイテムは ScriptableObject で、`Assets/Data/Items/` に 1 つ 1 アセットあります。全部を `Assets/Data/ItemCatalog.asset`（`ItemCatalog`）が並べて持ち、`GameManager.Catalog` から引けます。

```
ItemDefinition（abstract）           id, displayName, capsuleColor, weight
├─ DestroyerDefinition               破壊ハンマー（maxRange）
└─ PathPieceDefinition               道: prefab, miniature, difficulty, climbable, style, requiresVR, bounds, randomizeVariant
   ├─ AttachmentDefinition           追加オブジェクト: anchors（支えが要る点）, supportDistance
   │  └─ ZiplineDefinition           ジップライン: 長さ・傾きの範囲、ソケットへの吸い付き、ケーブルの高さ、滑る速さ
   │     └─ WarpDefinition           ワープの穴: 反応する半径、穴の色
   └─ GeneratedPieceDefinition       生成の道（abstract）: skin, abilities, canBeClimbable/canBeFlat, maxSize
      ├─ RoadDefinition (60)  CrumbleRoadDefinition (61)  RotatingPlankDefinition (62)
      ├─ SpinBarsDefinition (63)  InvisibleFloorDefinition (64)  BobbingStairsDefinition (65)
      ├─ SensorHallGenDefinition (66)
      └─ ComboPieceDefinition (67)
```

- **`id` はネットワークでやり取りする番号**です。公開後（一緒に遊ぶビルドを配ったあと）は変えないこと。カタログ内で重複するとエラーログが出ます。
- `weight` が 0 のアイテムは抽選に出ません（テストや展示のために残している「（旧）」の道）。
- `difficulty`（1〜5）は抽選の解禁に、`climbable` は「登れる道」の割合をそろえるのに使います。`style`（地形 / アスレチック / パズル / 両方 / 助け）と `requiresVR` は表示と調整用です。
- `boundsCenter / boundsSize` は配置判定用の外形です。手作りの道で形を変えたら合わせて直す必要があります（ビルダーが作る道はビルダーが入れる）。生成の道は形から計算するので不要です。

### 今のアイテム一覧（`Assets/Data/Items/`）

| ID | 名前 | 種類 | 備考 |
|---|---|---|---|
| 1, 2, 3, 5, 6, 18, 19, 20 | 真っすぐな道・長い道・階段・坂・曲がり角・短い道・カーブ左右（旧） | 手作り・地形 | weight 0。ID 60「道」に置き換え済み |
| 4 | 広場 | 手作り・地形 | |
| 7, 9, 22, 23, 45 | 隙間・足場・段差ブロック・細い道・長い隙間 | 手作り・アスレチック | |
| 8 | 動く床 | 手作り・アスレチック | |
| 10, 11, 12 | ボタン扉・時限式の橋・エレベーター | 手作り・パズル | PC のボタン |
| 13, 14, 15, 32 | 色の橋・色の扉・色の段・色の階段 | 手作り・パズル | VR の色ボタン |
| 16, 17, 35, 36 | 交互に変わる色・一緒に開ける扉・色のジャンプ台・スイッチ渡り | 手作り・アスレチック＋パズル | |
| 21 | らせん階段 | 手作り・地形 | |
| 25 | 手すり付きの橋 | 手作り・助け | weight 0.5 |
| 26, 33, 46 | ジャンプ台・ベルトコンベア・氷の道 | 手作り・アスレチック | 床の性質（`PCSurface`） |
| 27, 28, 29, 39, 54 | 崩れる床・回る足場・動く階段・回るバー・見えない床（旧） | 手作り | weight 0。ID 61〜65 に置き換え済み |
| 30, 44 | 風の道・伏せる風の道 | 手作り・パズル | 風（`PCForceZone`）と色ボタンで止める |
| 31 | シーソー | 手作り・パズル | |
| 34 | 崩れる階段 | 手作り・アスレチック | |
| 38, 40, 43 | 低いトンネル・下りてくる天井・抜け穴の近道 | 手作り・アスレチック | しゃがみ |
| 41 | シャッター | 手作り・パズル | |
| 42 | センサーの通路 | 手作り・アスレチック＋パズル | 色ボタンで帯を消す協力版（生成版は 66） |
| 47 | 合図の橋 | 手作り・アスレチック | |
| 48, 49 | 補給箱・選べる箱 | 手作り・助け | PC が開けると VR にアイテムが入る |
| 55, 56 | 暗闇の道・偽の道 | 手作り | ロールごとの見え方 |
| 24, 37, 50, 52, 53 | 梯子・大砲・ロープ・トランポリン・手すり | **追加オブジェクト** | 置いた道の上に付ける |
| 51 | ジップライン | **追加オブジェクト**（ソケット式） | |
| 57 | ワープの穴 | **追加オブジェクト**（ソケット式） | |
| 60〜66 | 道・崩れる床・回る足場・回るバー・見えない床・動く階段・センサーの通路 | **生成の道** | 形がパターン番号で変わる |
| 67 | 組み合わせの道 | **生成の道** | 61〜63, 65, 66 と 60 を 2〜3 個つなぐ |
| 100 | 破壊ハンマー | 破壊 | |

（`displayName` はアセットのインスペクターで変えられます。ビルダーを再実行しても、名前を変えたアセットは上書きされません。）

## 2. パターン番号（variant）とインベントリの 1 枠

インベントリの 1 枠は `InventoryItem { itemId, variant }`（`Data/InventoryItem.cs`）です。

- **パターン番号は補充のときに決まり、置いて消えるまで変わりません**。同じ番号からは、どの端末でも同じ形・同じ色の並び・同じ調整値になります。なので VR はカプセルの中のミニチュアや配置プレビューで、実際に置かれる形をそのまま見られます。
- パターンを持たない道は 0。持つかどうかは `PathPieceDefinition.UsesVariant`（`randomizeVariant` か、生成の道なら常に true）。
- 番号から中身を変える口は 3 つあります:
  1. 生成の道: 形そのもの（`GeneratedPieceDefinition.GetLayout(variant)`）
  2. 手作りの道の `IVariantReceiver`: 色の入れ替え（`ColorShuffle`）、偽の床の並び（`FakeTiles`）など
  3. 手作りの道の `VariantTuning`: ボタンの秒数・速さ・風の強さなどの数値（[05 章](05-piece-generation.md) 7 節）
- 乱数は `PieceRng`（xorshift32、`Generation/PieceVariant.cs`）。.NET / Unity の乱数は使いません。

## 3. 抽選（`ItemCatalog.PickRefill`）

補充（開始時・チェックポイント通過時）で権限者が呼びます。結果は**種と回数だけで決まる純粋な計算**です。

```
入力: seed（ゲームごと）, drawIndex（何回目の抽選か）, height（最高到達高さ）, count, rules
1. maxDifficulty = rules.MaxDifficultyAt(height)          高さごとの解禁表
2. 道のプール = weight > 0 かつ MinDifficulty <= maxDifficulty の道（追加オブジェクト以外）
   いちばん新しく解禁された難易度の道は重み × latestDifficultyWeightMultiplier
3. destroyerChancePerRefill の確率で、count 個のうち 1 枠を破壊ハンマーに
4. attachmentChancePerRefill の確率で、1 枠を追加オブジェクトに（破壊と重なったら隣の枠）
5. 残りの枠: climbableShare の確率で「登れる道」、それ以外は「登れない道」の中から重みで選ぶ
   → 選んだ道で、条件（登れるか・難易度）に合うパターン番号を最大 32 回探す
   → 見つからなければその道を候補から外して選び直す
```

- 生成の道は「登れる / 登れない」「難易度」がパターンごとに違うので、条件に合うパターンを探します（`TryPickVariant`）。渡れない形（`valid == false`）もここで弾かれます。
- 補給の箱は `PickSupply`（種類を絞る。`SupplyKind`: Any / Climbable / Flat / Attachment）。
- テスト用の `AuthorityAdd(IEnumerable<int> itemIds)` は種類だけ指定し、パターン番号は `UnityEngine.Random` でその場で決めます。

**出やすさを変えたいとき**は、アイテムの `weight`（種類ごと）か `GameRules` の Item Pool（全体の割合）を変えます。

## 4. インベントリ（`VRInventory`）

`Assets/Scripts/Gameplay/Network/VRInventory.cs`。`Game Systems` に付いています。

- 中身は `NetworkList<InventoryItem> m_Items`（権限者が書く）。上限は `GameRules.inventoryCapacity`。上限を超えた補充は捨てられます。
- `m_Snapshot` はチェックポイント通過時点の中身で、通常モードのリトライで戻します。
- 要求（VR → 権限者）:

| メソッド | 中身 | 権限者の判定 |
|---|---|---|
| `RequestPlace(slot, itemId, position, rotationStep)` | 道・追加オブジェクトを置く | ゲーム中 / 送り主が VR / その枠にそのアイテムがある / `PlacementRules.Validate` |
| `RequestPlaceZipline(slot, itemId, a, b)` | ジップライン・ワープ | 同上 + `ZiplineRules.Validate` |
| `RequestDestroy(slot, itemId, targetUid)` | 破壊ハンマー | 同上 + 狙った道の上に PC がいないか |

- **パターン番号は送りません**。権限者がその枠の値を使います（通信の形を変えずに済むように）。
- 結果は要求した人にだけ `RequestAnswered(PlacementResult)` で返ります。失敗の理由の文は `PlacementResultText.ToJapanese`。
- 置くと `GameManager.AuthorityOnInventoryUsed`（詰みのタイマーを戻し、使った数を数える）。

## 5. 配置の判定（`PlacementRules`）

`Assets/Scripts/Gameplay/Placement/PlacementRules.cs`。**VR のプレビューと権限者の最終判定で同じ関数を使います**。

位置は `gridSize`（0.5 m）のマス目に丸め（`Snap`）、向きは Y 軸まわり 90° 単位（`rotationStep` 0〜3）です。

`Validate(def, variant, position, rotation)` の順番:

1. **高さの範囲**（`TryGetHeightRange`）: 道の箱が「今の復帰位置の高さ」〜「次の目標（チェックポイント / 有効ならゴール）の高さ」に少しでも掛かっているか → `OutOfHeightRange`
2. **PC と重ならないか**（`OverlapsAnyPlayer`）: PC の足元から頭まで 3 点を、外形を `playerRadius` だけ広げた箱で調べる → `OverlapsPlayer`
3. **ほかの物と重ならないか**: 外形を `placementTouchMargin` だけ縮めた箱で `Physics.OverlapBox` → `Overlap`。トリガーと `PlacementIgnore` の下にある当たり判定は無視（カプセル・プレビュー・せり上がる床など）
4. **追加オブジェクトなら支えがあるか**（`HasSupport`）: `anchors` の各点の真下 `supportDistance` 以内に、追加オブジェクト以外の固い物があるか → `NoSupport`

「どこにでも置ける」が基本で、断るのは重なり・高さ・支えだけです（以前あった「置ける範囲」の制限は外しています）。

## 6. 置いた道の同期（`PlacedPieceRegistry`）

`Assets/Scripts/Gameplay/Network/PlacedPieceRegistry.cs`。

```csharp
struct PlacedPiece {
    int uid;            // 権限者が振る通し番号
    int itemId, variant;
    Vector3 position; byte rotationStep;
    int section;        // 置いたときの区間（リトライで消す範囲）
    int linkA, socketA, linkB, socketB;   // ジップライン・ワープのつなぎ先（道の uid とソケット番号）
}
```

- `NetworkList<PlacedPiece>` が変わるたびに各端末が `Reconcile()` し、足りない実体を `def.Create(variant, ...)` で作り、要らない実体を消します。実体は `Placed Pieces` という親の下にできます。
- 作った実体には `PlacedPieceInstance`（uid・アイテム・パターン・区間・定義を持つ目印）と `PuzzleHost`（uid を割り当て。パズル部品の状態を引くのに使う）が付きます。
- カタログに無い ID は灰色の箱で代わりに出します（ビルドが混ざったときの保険）。
- 権限者用: `AuthorityAdd` / `AuthorityAddZipline` / `AuthorityRemove`（その道のパズル状態と、立っていたジップラインも消す）/ `AuthorityRemoveFromSection` / `AuthorityRemoveWhere`（条件に合う道をまとめて。下の階層の掃除に使う）/ `AuthorityClear`。
- コライダーからどの道かを引くには `PlacedPieceInstance.FromCollider(collider)`。

## 7. 破壊ハンマー

VR がハンマーのカプセルを掴むと、手のレイで狙った道が赤く示され、離すと `RequestDestroy`。権限者は狙った道の外形（少し上まで広げる）に PC がいれば断ります（`Protected`、乗っている PC を落とさない）。消した道のパズル状態と、その道に立っていたジップラインも消えます。

## 8. 追加オブジェクト

置いた道の上に付けるもの。置き方は道と同じで、違いは「支え」が要ることだけです（5 節の 4）。抽選も別枠（`attachmentChancePerRefill`）。

| ID | 名前 | 中身 |
|---|---|---|
| 24 | 梯子 | `PCLadder`（単体で立つ。面に向かって進むと登る） |
| 37 | 大砲 | `Cannon`（使うと入り、少しして撃ち出される） |
| 50 | ロープ | `PCSwingRope`（空中で手が近づくとつかまり、振り子で揺れる） |
| 52 | トランポリン | `PCSurface`（跳ねる床） |
| 53 | 手すり | 落下防止の柵 |

方針として、**追加オブジェクトは生成の組み合わせの道には入れず、いつも単体**で出します。

### ジップラインとワープ（ソケット式）

`ZiplineDefinition` / `WarpDefinition` は、置いた道の**ソケット**（`ZiplineSocket`。道の Prefab の子、または生成の道の `LayoutAnchor`）2 か所を結びます。

1. VR がカプセルを掴んでソケットにかざして離すと 1 本目の場所が決まる。
2. そのまま 2 本目が手に付いてくるので、別のソケットにかざして握って離すと 2 つがつながる。
3. 1 本目の場所から長さ・傾き（`minLength`〜`maxLength`、`minSlope`〜`maxSlope`）の範囲につなげるソケットが無ければ、1 本目だけを置く（ゲートだけ / 穴だけ）。

- 判定は `ZiplineRules`（`Athletic/ZiplineRules.cs`）。使ったソケットはほかでは使えません（`SocketUsed`）。
- 実体は `ZiplineVisual.Build` が作ります（ジップラインはゲートとケーブル `PCCable`、ワープは穴と `PCWarp`）。ソケットの位置は、そのソケットを持つ道の実体から毎回求めます。
- 立っていた道が消えると、ジップラインも消えます（`AuthorityRemoveOrphanZiplines`）。
- ワープは傾きの制限が無く（0〜89°）、長さ 3〜25 m。

## 9. 補給の箱（ID 48, 49）

`SupplyChest`（`Athletic/SupplyChest.cs`）は `PuzzleElement` で、「開いたか」を `PuzzleStateStore` に持ちます。PC が「使う」と権限者が `GameManager.AuthorityGrantItems(count, kind)` を呼び、VR のインベントリに入ります（PC が VR を助ける仕組み）。同じ道の中で `group` が同じ箱は 1 つしか開けません（選べる箱）。

## 10. 見た目（ミニチュア・プレビュー）

- `PathPieceDefinition.Create(variant, parent, visualOnly: true, name)` で、当たり判定とスクリプトの無い「見た目だけ」の複製ができます（`PieceVisualFactory.CreateStripped`）。カプセルのミニチュアと配置プレビューはこれです。
- 色は `VisualSettings`（`GameManager` のインスペクター）の素材を使います（[09 章](09-lobby-ui-settings.md) 6 節）。
- 配置中の補助のマス目は `PlacementGrid`（`Babel/PlacementGrid` シェーダー）。
- VR が掴んでいる道のプレビューは、PC の画面にも半透明で出ます（`VRNetworkPlayer` の NetworkVariable → `RemotePlacementPreview`）。

## 11. 触るときの注意

- アイテムの `id` を変えない・使い回さない。新しいアイテムは空いている番号で（60 番台は生成の道、100 は破壊）。
- カタログ（`ItemCatalog.asset`）に入れないと抽選にもカタログ引きにも出ません。ビルダーで作るアイテムはビルダーが入れます。
- 手作りの道の形を変えたら `boundsCenter / boundsSize` を直す。外形が実物より小さいと重なって置けてしまい、大きいと置けない場所が増えます。
- 道の Prefab の中の `PuzzleElement` と `ZiplineSocket` の**並び順が番号**です。Prefab を作り直して順番が変わると、置いてある道と状態が食い違う（同じビルド同士なら問題ないが、入れ替えるときは注意）。
- 配置の判定を変えるなら `PlacementRules` だけを直す（プレビューと最終判定の両方に効く）。
- 道の実体は各端末でローカルに作られます。道の中で「乱数」を使うときは `UnityEngine.Random` ではなくパターン番号から作ること（端末ごとに違う結果になる）。
