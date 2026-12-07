# 12 改造レシピ集

よくある改造の手順です。各手順の背景は、括弧の中の章にあります。

## 0. どの作業でも共通

1. 変える前に、**ビルダーが上書きするものか**を確かめる（[10 章](10-assets-and-editor.md) 2 節）。手作りの道の Prefab・マテリアルの色・カタログは `Build Pieces` で作り直されます。
2. 共有の状態（進行・インベントリ・置いた道・パズル）に触るなら、**権限者だけが書く**形を守る（[02 章](02-network.md) 3 節）。
3. 変えたら、関係するシナリオだけ流す（[11 章](11-testing.md) 3 節）。

```bash
cd /f/Babel && dotnet build Assembly-CSharp.csproj -nologo 2>&1 | tail -3
bash .claude/skills/run-scenarios/run.sh T06 pieces-data
```

---

## 1. 遊びの数値を変える（[03 章](03-game-flow.md) 4 節）

- 全シーン共通の既定: `Assets/Prefabs/Game Systems.prefab` を開く → `GameManager` → Rules。
- あるシーンだけ: そのシーンの `Game Systems` のインスタンスで変える（プレハブの上書きになる）。
- 本番は GameScene。テスト用シーン（T01〜T03, T06）は詰みなし・床なしに上書きされている。
- 確認: T04 all（通常の流れ）、T05 all（エンドレス）。

よく触る値: `initialFill` / `refillPerCheckpoint`（補充数）、`unlocks`（高さごとの難易度）、`climbableShare`、`stuckTimeout`、`checkpointsToClear`、`risingSpeed`、`vrPlayerScale`、`armReach` / `eyeHeight`（らせんの大きさ）。

## 2. アイテムの名前・出やすさ・難易度を変える（[04 章](04-items-and-placement.md) 1, 3 節）

`Assets/Data/Items/<ID>_<名前>.asset` のインスペクターで `displayName` / `weight` / `difficulty` / `capsuleColor`。これらはビルダーを実行しても残ります。抽選に出さないなら `weight = 0`。

生成の道の難易度は形から計算するので、`difficulty` は「出せる難易度の最小（解禁の目安）」です。形ごとの難しさを変えるなら、その道の `Build` の最後の `layout.execution` / `layout.coop` の式を変えます。

## 3. 生成の道の形の出方を変える（[05 章](05-piece-generation.md) 8 節）

1. まず `Assets/Data/Items/60_Road.asset` などのインスペクターにある範囲（`lengthRange`、`widthRange`、`shapeWeights`、`speedRange` …）を変える。
2. 作り方そのものを変えるなら、その道のクラス（`RoadDefinition.cs`、`GimmickDefinitions.cs` など）の `Build` を直す。
3. 確認: T06 `generated-pieces` / `generated-gimmicks` / `generated-combo`。T06 には形の特徴ごとの見本が並んでいるので、目でも確かめられる。

`Build` の中で乱数を引く順番を変えると、同じパターン番号でも形が変わります（ビルドをまたいで同じ形である必要はないが、テストの見本の番号は変わる）。

## 4. 生成の道の見た目を差し替える（[05 章](05-piece-generation.md) 6 節）

1. `Assets/Data/PieceSkin.asset` を開く。
2. 役割（Floor / FloorAlt / Step / Crumble / Edge / Pole / Button / Hazard / Decoration）ごとに、
   - 色や質感だけなら `material` を差し替える。
   - 形も変えるなら `prefab` に見た目の部品を入れる。**大きさ 1 の箱（中心が原点、1×1×1）に合わせて作る**と、部品の大きさに引き伸ばされる。Collider は付けても消される。
3. 当たり判定・仕掛け・難易度は変わらない。PC のジャンプで渡れるかは形のデータで決まっているので、見た目が当たり判定からはみ出しすぎないように気をつける。

引き伸ばされると困る飾り（手すりの柱など）は、`decorations`（目印の位置に置く）を使う想定です。目印を置くには、`Build` で `LayoutAnchor { kind = Decoration, role = … }` を足します。

## 5. 手作りの道を足す

### 5a. ビルダーのコードで足す（今のやり方）

1. `Assets/Editor/Babel/ContentBuilder.NewPieces.cs` の `BuildNewPieces` に `Piece(...)` を足す。

   ```csharp
   Piece(58, "MyPiece", "わたしの道", 3, k_D3,
       new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 6),     // 配置判定の外形（中心・大きさ）
       r =>
       {
           Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 6), s_M.path);
           // 部品を足す（AddButton / AddDoor / AddBridge などの小道具がある）
       },
       climbable: false, style: PieceStyle.Athletic);
   ```

   - ID は空いている番号（今は 58, 59, 68〜99 が空き）。
   - 原点は底面の中央、進む向きはローカル +Z。
   - 外形はできるだけ実物に合わせる（小さいと重なって置ける、大きいと置けない場所が増える）。
2. ジップラインのソケットを付けるなら `AddZiplineSockets`（`ContentBuilder.cs`）の表に足す。
3. 数値をパターン番号で変えるなら、`Tune(r, 部品, "フィールド名", min, max, step, harderWhenHigh)` を足す。
4. `Babel/Setup/Build Pieces` を実行 → `Assets/Prefabs/Pieces/MyPiece.prefab` と `Assets/Data/Items/58_MyPiece.asset` ができ、カタログに入る。
5. T06 で見るなら `Babel/Tests/Recreate T06 New Pieces (overwrite)`、または `DebugCheats` の F12 で VR に渡す。
6. 確認: T06 `pieces-data`、`attach-rules`。

### 5b. Unity 上で手で作る（ビルダーを使わない）

1. 道の Prefab を作る（原点は底面の中央、+Z が進む向き）。当たり判定と見た目は別のオブジェクトにしておくと、あとで見た目だけ差し替えやすい。
2. パズル部品（`PuzzleElement` を継承したもの）があれば、ルートに `PuzzleHost` を付ける。
3. 色を使うなら、ルートに `ColorShuffle` を付けて色の素材（`solid` / `ghost` / `locked`）を設定する。
4. ジップラインを立てさせるなら、子に `ZiplineSocket` を置く。
5. `Create > Babel > Path Piece` で定義アセットを作り、`id`（空き番号）、`prefab`、`displayName`、`difficulty`、`climbable`、`style`、`boundsCenter / boundsSize`、`weight` を入れる。パターン番号で中身が変わる部品（`IVariantReceiver`）があれば `randomizeVariant` をオン。
6. `Assets/Data/ItemCatalog.asset` の `items` に足す。

**注意**: `Build Pieces` を実行するとカタログの `items` がビルダーの知っているアイテムだけに作り直され、5b で足したアイテムが外れます。手で作る道が増えてきたら、`ContentBuilder.BuildCatalog` を「既存の items にビルダーのものを足す」形に変えるか、ビルダーを使うのをやめる（6 節）。

## 6. 手作りの道の見た目を手で作り込む

手作りの道の Prefab は `Build Pieces` のたびに作り直されるので、作り込む前に、その道をビルダーの管理から外します。

1. `ContentBuilder.cs` / `ContentBuilder.NewPieces.cs` で、その道の `Piece(...)` 呼び出しを消す（またはコメントにする）。
2. `ContentBuilder.BuildCatalog` が、ビルダーが作らなかったアイテムもカタログに残すようにする（例: 既存の `catalog.items` のうち、今回作らなかったものを残して足す）。
3. 以後は `Assets/Prefabs/Pieces/<名前>.prefab` を Unity で自由に編集できる。`id` と定義アセットはそのまま使う。
4. マテリアル（`Assets/Materials/`）を手で調整するなら、`BuildMaterials` が色を書き戻すので、`BuilderUtil.Material` を「既にあれば色を変えない」ようにするか、ビルダーを使わない。

見た目の作り直しを本格的に始めるなら、**ビルダーは「最初の仮素材を作った道具」として役目を終えた**と考え、メニューを使わなくするのが一番安全です。その場合も、テスト用シーンの作り直し（`Recreate Test Scenes`）は使えなくなる点に注意（シーンは手で直す）。

## 7. 追加オブジェクトを足す（[04 章](04-items-and-placement.md) 8 節）

5 と同じ流れで、定義を `AttachmentDefinition`（`Create > Babel > Attachment`）にし、`anchors`（支えが要る点、ローカル座標）と `supportDistance` を設定します。ビルダーでは `ContentBuilder.NewPieces.cs` の `Attachment(...)`。追加オブジェクトは組み合わせの道に入れず、単体で出す方針です。

## 8. 新しい生成の道を足す（[05 章](05-piece-generation.md)）

1. `Assets/Scripts/Gameplay/Generation/` にクラスを作る。

   ```csharp
   [CreateAssetMenu(menuName = "Babel/Generated/My Gimmick", fileName = "MyGimmick")]
   public class MyGimmickDefinition : GeneratedPieceDefinition
   {
       public Vector2 lengthRange = new(4f, 8f);

       protected override void Build(PieceLayout l, PieceRng rng)
       {
           float width = rng.Step(1.5f, 2.5f, 0.5f);
           var spine = new PathSpine(l, width);   // 入口は原点・+Z・床の上面 y = 0.5
           spine.Socket(-0.5f);
           spine.Straight(rng.Step(lengthRange.x, lengthRange.y, 0.5f));
           // 仕掛け: int g = l.NewGroup(new GroupBehaviour { pivot = …, rotate = true, degreesPerSecond = 30 });
           //        l.AddBox(PartRole.FloorAlt, 位置, 大きさ, Quaternion.identity, true, g);
           // PC が渡る所は l.transitions.Add(new Transition { gap = …, rise = …, headroom = … });
           spine.Socket(0.5f);
           spine.Finish();
           l.execution = 2f;   // 操作の難しさ（0〜5）
           l.coop = 0f;        // 連携の難しさ（0〜5）
           l.tags.Add("my-gimmick");
       }
   }
   ```

   - 乱数は `rng` だけを使う（`UnityEngine.Random` は使わない）。
   - 素材は指定しない（役割 `PartRole` だけ）。
2. アセットを作る: `ContentBuilder.Generated.cs` の `BuildGeneratedPieces` に `Generated<MyGimmickDefinition>(68, "MyGimmick", "わたしのギミック", 2, k_D3, skin, abilities, PieceStyle.Athletic, canClimb: false, canFlat: true)` を足して `Build Pieces`。手で作るなら `Create > Babel > Generated > My Gimmick` で作って `id` / `skin` / `abilities` / `maxSize` などを入れ、カタログに足す。
3. 組み合わせの道に入れるなら、`67_Combo.asset` の `gimmicks` に足す（ビルダーなら `combo.gimmicks` の配列）。
4. 新しい仕掛けが要るなら、`GroupBehaviour` にフラグとパラメーターを足し、`PieceAssembler.AddBehaviours` で部品のスクリプトを付ける。組み合わせの道で使うなら `ComboPieceDefinition.Compose` の向きの変換（`travel` などを回す処理）にも足す。
5. 確認: T06 `generated-gimmicks` に、このクラスの確認を足す（同じ番号から同じ形 / 渡れる形しか出ない / 大きさの上限）。

## 9. パズルを作る（[06 章](06-gimmicks-and-puzzles.md) 3 節）

- **既存の部品を組み合わせる**: 入力（`PCButton` / `PressurePlate` / `ColorReceiver`）→ 必要なら `LogicGate` → 出力（`SlidingDoor` / `SignalActivator` / `MovingPlatform` …）の `SignalRef.source` にドラッグ。ルートに `PuzzleHost`、色を使うなら `ColorShuffle`。
- **新しい入力部品**: `PuzzleElement` を継承し、`AuthorityInteract` / `AuthorityPlate` などで `AuthoritySetStored(on, 秒数)` を呼ぶ。PC から呼ぶ口は `PuzzleStateStore.RequestInteract`（Rpc）を通す。
- **新しい出力部品**: `MonoBehaviour` に `public SignalRef signal = new();` を持たせ、`Update` で `signal.IsOn` を見て動かすだけ。状態は持たない。時間で動くなら `NetClock` から計算。
- 確認: T03 のシナリオを参考に、シナリオを足す。

## 10. PC の動きを変える（[07 章](07-pc-player.md) 1 節）

1. `Assets/Prefabs/PC Game Rig.prefab` の `PCPlayerController`（速さ・ジャンプ・重力・しゃがみ）。
2. **`Babel/Setup/Build Pieces` を実行**して `PlayerAbilities` を更新する（生成の道が新しい能力で形を作るように）。
3. 手作りの道の隙間・段差が新しい能力で渡れるかを確かめる（T01 all、T06 `run-pieces` `crouch-pieces` など）。

## 11. HUD や VR の表示を作り直す（[09 章](09-lobby-ui-settings.md)）

- PC の HUD（`PCHud`、IMGUI）と VR の状態表示（`VRStatusDisplay`）は仮です。表示している情報はすべて `GameManager` / `VRInventory` / `RisingFloor` / `PersonalRecords` などのプロパティとイベントから読んでいるので、それを読む新しい UI を作り、古いコンポーネントを外せば置き換えられます。
- テストが `PCHud.IsRiseWarningShowing`、`VRStatusDisplay.IsStuckGaugeShowing` などを見ているので、置き換えるなら同じ情報を出す口を残すか、シナリオを直す。
- `LocalRigSpawner` が `PCHud` などを「付け忘れ対策」で自動で足すので、外すなら `LocalRigSpawner.SetupPC` / `SetupVR` の `Ensure<…>` も消す。

## 12. 同期する状態を足す（[02 章](02-network.md) 4 節）

1. どのパターンかを決める: 値なら `GameManager` などの NetworkVariable、リストなら NetworkList、道の中の部品なら `PuzzleStateStore`、時間や種から計算できるなら同期しない。
2. `NetworkVariableWritePermission.Owner` で作る（`Game Systems` の所有者 = 権限者）。
3. クライアントからは `Request…` → `[Rpc(SendTo.Owner)] …Rpc` → 送り主のロールを確かめる → `Authority…` で書く。
4. ゲーム開始時の初期化（`GameManager.AuthorityStartGame`）、リトライ時の扱い（`AuthorityRetry`）、相手を待っている間の扱い（`AuthorityPause` / `AuthorityResume`）を決める。
5. 新しい NetworkBehaviour を `Game Systems` に付けたら、Unity でコンパイル（ILPP）を確かめ、2 人で確かめる。

## 13. エモートを差し替える（[07 章](07-pc-player.md) 5 節）

`Assets/Data/EmoteSet.asset` の `entries` を編集するだけ（クリップ・表示名）。Animator のステートは自動で同期されます。

## 14. 設定項目を足す（[09 章](09-lobby-ui-settings.md) 3 節）

`GameSettings` に項目 → `SettingsPages` などにスライダー / トグル → 使う側で `GameSettings.X.Value` と `GameSettings.Changed`。

## 15. シナリオを足す（[11 章](11-testing.md) 3 節）

1. `Assets/Scripts/Testing/ScenarioRunner.<機能>.cs`（partial）にコルーチンを書く。`Check(条件, "確かめたこと")`、`yield return WaitUntil(() => …, 秒)`。
2. `ScenarioRunner.Scenarios` に `["名前"] = r => r.メソッド()` を足す。
3. 既定で流すなら、そのシーンの `Test Session` の `ScenarioRunner.sceneScenarios` に名前を足す。
4. `.claude/skills/run-scenarios/SKILL.md` の表に足す。

## 16. コミット前に

- `git status` に `mplus-2c-medium SDF Dynamic.asset` が出ていないこと（skip-worktree なので通常は出ない）。
- ビルダーを実行したなら、意図しない Prefab・マテリアル・カタログの差分が入っていないか見る。
- 有料アセット（Highlight Plus、Easy Save）の中身は git に入らない。
