using System.Collections.Generic;
using Babel.Gameplay;
using UnityEditor;
using UnityEngine;
using static Babel.EditorTools.BuilderUtil;

namespace Babel.EditorTools
{
    /// <summary>
    /// 追加の道（ID 18〜36）と、置いた道の上に付ける追加オブジェクト（ID 50〜53）。
    /// 原点は底面の中央（カーブだけは入口の中央）、進む向きはローカル +Z。
    /// </summary>
    public static partial class ContentBuilder
    {
        static readonly Color k_D1 = new(0.95f, 0.92f, 0.85f);
        static readonly Color k_D2 = new(0.55f, 0.8f, 1f);
        static readonly Color k_D3 = new(1f, 0.6f, 0.3f);
        static readonly Color k_D4 = new(0.4f, 0.85f, 0.75f);
        static readonly Color k_D5 = new(0.75f, 0.45f, 1f);
        static readonly Color k_Attach = new(1f, 0.85f, 0.55f);

        static void BuildNewPieces()
        {
            // ---- 難易度 1: 基本 ----
            Piece(18, "Short", "みじかいみち", 1, k_D1, new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 2), r =>
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 2), s_M.path));

            Piece(19, "CurveLeft", "カーブ（左）", 1, k_D1, new Vector3(-0.76f, 0.25f, 2.4f), new Vector3(3.6f, 0.5f, 5.1f), r => Curve(r, 1f));
            Piece(20, "CurveRight", "カーブ（右）", 1, k_D1, new Vector3(0.76f, 0.25f, 2.4f), new Vector3(3.6f, 0.5f, 5.1f), r => Curve(r, -1f));

            Piece(21, "SpiralStairs", "らせんかいだん", 1, k_D1, new Vector3(0, 2.125f, 0), new Vector3(3, 4.25f, 3), r =>
            {
                Cylinder(r, "Pole", new Vector3(0, 2.125f, 0), 0.4f, 4.25f, s_M.pole);
                // 22.5° ずつ回りながら 0.25m ずつ上がる 16 段（1 周で 4m）
                for (int i = 0; i < 16; i++)
                {
                    float top = (i + 1) * 0.25f;
                    var step = Box(r, $"Step{i}", Vector3.zero, new Vector3(0.62f, 0.25f, 1.3f), i % 2 == 0 ? s_M.path : s_M.pathDark);
                    var rot = Quaternion.Euler(0, i * 22.5f, 0);
                    step.transform.localRotation = rot;
                    step.transform.localPosition = rot * new Vector3(0, 0, 0.85f) + Vector3.up * (top - 0.125f);
                }
            }, climbable: true);

            // ---- 難易度 2: 少し操作が要る ----
            Piece(22, "StepBlocks", "だんさブロック", 2, k_D2, new Vector3(0, 1.5f, 0), new Vector3(2, 3, 4), r =>
            {
                Box(r, "Low", new Vector3(0, 0.75f, -1), new Vector3(2, 1.5f, 2), s_M.path);
                Box(r, "High", new Vector3(0, 1.5f, 1), new Vector3(2, 3f, 2), s_M.pathDark);
            }, climbable: true, style: PieceStyle.Athletic);

            Piece(23, "Narrow", "ほそいみち", 2, k_D2, new Vector3(0, 0.25f, 0), new Vector3(0.2f, 0.5f, 6), r =>
                Box(r, "Beam", new Vector3(0, 0.25f, 0), new Vector3(0.2f, 0.5f, 6), s_M.path), style: PieceStyle.Athletic);

            Piece(25, "RailBridge", "てすりのはし", 2, k_D2, new Vector3(0, 0.75f, 0), new Vector3(2, 1.5f, 8), r =>
            {
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 8), s_M.path);
                Box(r, "RailL", new Vector3(-0.95f, 1f, 0), new Vector3(0.1f, 1f, 8), s_M.rail);
                Box(r, "RailR", new Vector3(0.95f, 1f, 0), new Vector3(0.1f, 1f, 8), s_M.rail);
            }, style: PieceStyle.Assist, weight: 0.5f);

            // ---- 難易度 3: タイミングが要る ----
            Piece(26, "JumpPad", "ジャンプだい", 3, k_D3, new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 2), r =>
            {
                Box(r, "Base", new Vector3(0, 0.15f, 0), new Vector3(2, 0.3f, 2), s_M.pathDark);
                var pad = Box(r, "Pad", new Vector3(0, 0.4f, 0), new Vector3(1.6f, 0.2f, 1.6f), s_M.spring);
                pad.AddComponent<PCSurface>().bounceSpeed = 12f; // 約 5m
            }, climbable: true, style: PieceStyle.Athletic);

            Piece(27, "CrumbleFloor", "くずれるゆか", 3, k_D3, new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 6), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -2.5f), new Vector3(2, 0.5f, 1), s_M.path);
                Box(r, "End", new Vector3(0, 0.25f, 2.5f), new Vector3(2, 0.5f, 1), s_M.path);
                for (int i = 0; i < 4; i++)
                {
                    var tile = Box(r, $"Tile{i}", new Vector3(0, 0.25f, -1.5f + i), new Vector3(1.96f, 0.5f, 0.96f), s_M.crumble);
                    var cb = tile.AddComponent<CrumblingBlock>();
                    cb.delay = 0.6f;
                }
            }, style: PieceStyle.Athletic);

            // 回る速さは Prefab のルートの RotatingPlatform で調整する（作り直しても調整した値を残す）
            float rotatingSpeed = ExistingValue<RotatingPlatform, float>("Rotating", c => c.degreesPerSecond, 30f);
            Piece(28, "Rotating", "まわるあしば", 3, k_D3, new Vector3(0, 0.25f, 0), new Vector3(4.2f, 0.5f, 7), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -2.75f), new Vector3(2, 0.5f, 1.5f), s_M.path);
                Box(r, "End", new Vector3(0, 0.25f, 2.75f), new Vector3(2, 0.5f, 1.5f), s_M.path);
                var rotor = Empty(r, "Rotor", Vector3.zero);
                Box(rotor.transform, "Plank", new Vector3(0, 0.25f, 0), new Vector3(1, 0.5f, 4), s_M.pathDark);
                rotor.AddComponent<PlatformMotion>();
                var rp = r.gameObject.AddComponent<RotatingPlatform>();
                rp.rotor = rotor.transform;
                rp.degreesPerSecond = rotatingSpeed; // 30 なら 6 秒ごとに道がつながる
            }, style: PieceStyle.Athletic);

            // 隣どうしが逆向きに 2.4m 上下する。差が小さくなった瞬間に飛び移る（いつでもジャンプで届くわけではない）
            Piece(29, "BobbingStairs", "うごくかいだん", 3, k_D3, new Vector3(0, 2.3f, 0.5f), new Vector3(2, 4.6f, 7), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -2.25f), new Vector3(2, 0.5f, 1.5f), s_M.path);
                Box(r, "Landing", new Vector3(0, 1.8f, 3.25f), new Vector3(2, 3.6f, 1.5f), s_M.path);
                for (int i = 0; i < 4; i++)
                {
                    float top = 0.4f + 0.6f * i;
                    var step = Empty(r, $"Step{i}", new Vector3(0, top - 0.15f, -1f + i));
                    Box(step.transform, "Slab", Vector3.zero, new Vector3(2, 0.3f, 1), i % 2 == 0 ? s_M.path : s_M.pathDark);
                    step.AddComponent<PlatformMotion>();
                    var mp = step.AddComponent<MovingPlatform>();
                    mp.mode = MovingPlatform.Mode.PingPong;
                    mp.travel = new Vector3(0, 2.4f, 0);
                    mp.period = 4f;
                    mp.phase = i % 2 == 0 ? 0f : 0.5f;
                }
            }, climbable: true, style: PieceStyle.Athletic);

            // ---- 難易度 4: 二人の協力が要る ----
            // 横から強い風が吹く道。風よけの板は VR が青を押している間だけ奥へ動く（離すと止まる）。
            // 押したり離したりして、歩いている PC の横に板を合わせて風を遮る
            Piece(30, "WindPath", "かぜのみち", 4, k_D4, new Vector3(0.6f, 1.0f, 0), new Vector3(3.2f, 2.0f, 6), r =>
            {
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 6), s_M.path);
                Box(r, "Fan", new Vector3(1.95f, 0.9f, 0), new Vector3(0.3f, 1.6f, 6f), s_M.pole);
                Box(r, "Rail", new Vector3(1.3f, 0.45f, 0), new Vector3(0.3f, 0.1f, 6f), s_M.rail, collider: false);
                var move = AddColorPole(r, new Vector3(-0.8f, 0.5f, -2.7f), ColorId.Blue, SwitchMode.Hold, 0f);
                var shield = Empty(r, "Shield", new Vector3(1.3f, 0, -2.25f));
                Box(shield.transform, "Panel", new Vector3(0, 1.2f, 0), new Vector3(0.15f, 1.6f, 1.5f), s_M.solid[ColorId.Blue]);
                shield.AddComponent<WindBlocker>();
                var slider = shield.AddComponent<SignalSlider>();
                slider.signal.source = move;
                slider.travel = new Vector3(0, 0, 4.5f);
                slider.speed = 2f;
                slider.returnSpeed = 1f; // 離すと少しずつ始点へ戻る
                slider.resetAtEnd = false;
                var zone = r.gameObject.AddComponent<PCForceZone>();
                zone.center = new Vector3(0, 1.2f, 0);
                zone.size = new Vector3(2.2f, 2.4f, 6f);
                zone.push = new Vector3(-4f, 0, 0); // 歩く速さより強い。風よけの陰でしか進めない
                // パターンで変わる: 風よけの戻る速さ・風の強さ（どれでも歩く速さ 3m/s より強い）
                Tune(r, slider, "returnSpeed", 0.5f, 1.5f, 0.25f);
                Tune(r, zone, "push", -5f, -3.5f, 0.25f, harderWhenHigh: false, axis: 0);
                zone.blockerCheckDistance = 2.5f;
                var streaks = new List<GameObject>();
                for (int i = 0; i < 4; i++)
                    streaks.Add(Box(r, $"Wind{i}", new Vector3(0, 0.8f + (i % 2) * 0.5f, -2.25f + i * 1.5f), new Vector3(2f, 0.05f, 0.6f), s_M.wind, collider: false));
                zone.visuals = streaks.ToArray();
            }, requiresVR: true, style: PieceStyle.Puzzle);

            Piece(31, "Seesaw", "シーソー", 4, k_D4, new Vector3(0, 1.2f, 0.25f), new Vector3(2, 2.4f, 8.5f), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -3.5f), new Vector3(2, 0.5f, 1), s_M.path);
                Box(r, "Landing", new Vector3(0, 1.15f, 3.75f), new Vector3(2, 2.3f, 1.5f), s_M.path);
                Box(r, "Fulcrum", new Vector3(0, 0.5f, 0), new Vector3(0.5f, 1f, 0.5f), s_M.pole);
                var hold = AddColorPole(r, new Vector3(-0.8f, 0.5f, -3.6f), ColorId.Green, SwitchMode.Hold, 0f);
                var pivot = Empty(r, "Board", new Vector3(0, 1.3f, 0));
                Box(pivot.transform, "Plank", new Vector3(0, -0.15f, 0), new Vector3(2, 0.3f, 6), s_M.pathDark);
                pivot.AddComponent<PlatformMotion>();
                var seesaw = pivot.AddComponent<Seesaw>();
                seesaw.maxAngle = 20f;
                seesaw.restAngle = -20f; // 何も乗っていなければ手前（-Z）が下がる
                seesaw.hold.source = hold;
                seesaw.boardHalfSize = new Vector3(1f, 1.2f, 3f);
                Tune(r, seesaw, "speed", 30f, 55f, 5f);
            }, requiresVR: true, climbable: true, style: PieceStyle.Puzzle);

            Piece(32, "ColorStairs", "いろのかいだん", 4, k_D4, new Vector3(0, 1.65f, -0.25f), new Vector3(2, 3.3f, 5.5f), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -2.5f), new Vector3(2, 0.5f, 1), s_M.path);
                Box(r, "Landing", new Vector3(0, 1.65f, 1.75f), new Vector3(2, 3.3f, 1.5f), s_M.path);
                var colors = new[] { ColorId.Red, ColorId.Blue, ColorId.Yellow };
                var receivers = new ColorReceiver[3];
                for (int i = 0; i < 3; i++)
                    receivers[i] = AddColorPole(r, new Vector3(-0.8f + i * 0.8f, 0.5f, -2.7f), colors[i], SwitchMode.Hold, 0f);
                for (int i = 0; i < 3; i++)
                {
                    var pos = new Vector3(0, 0.9f + i * 0.8f - 0.15f, -1.5f + i);
                    var step = Box(r, $"Step{i}", pos, new Vector3(2, 0.3f, 1), s_M.solid[colors[i]]);
                    var ghost = Box(r, $"StepGhost{i}", pos, new Vector3(2, 0.3f, 1), s_M.ghost[colors[i]], collider: false);
                    // その色「だけ」を押しているときに出る（他の色も押すと消える）
                    var others = new List<MonoBehaviour>();
                    for (int k = 0; k < 3; k++) if (k != i) others.Add(receivers[k]);
                    var gate = Exclusive(r, $"Only{colors[i]}", receivers[i], others.ToArray());
                    var act = Empty(r, $"Switch{i}", Vector3.zero).AddComponent<SignalActivator>();
                    act.signal.source = gate;
                    act.targets = new[] { step };
                    act.offVisuals = new[] { ghost };
                }
            }, requiresVR: true, climbable: true, style: PieceStyle.Puzzle);

            // ベルトは 6.5m（走ってジャンプでも越えられない）。走る速さ（5.5m/s）より速く手前へ流れるので、
            // VR が黄色で向きを変えないと進めない
            Piece(33, "Conveyor", "ベルトコンベア", 4, k_D4, new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 8.5f), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -3.75f), new Vector3(2, 0.5f, 1), s_M.path);
                Box(r, "End", new Vector3(0, 0.25f, 3.75f), new Vector3(2, 0.5f, 1), s_M.path);
                var reverse = AddColorPole(r, new Vector3(-0.8f, 0.5f, -3.85f), ColorId.Yellow, SwitchMode.Toggle, 0f);
                var belt = Box(r, "Belt", new Vector3(0, 0.2f, 0), new Vector3(2, 0.4f, 6.5f), s_M.belt);
                var surface = belt.AddComponent<PCSurface>();
                surface.beltSpeed = -6.5f; // 手前（-Z）へ流れる。黄色で逆になる
                surface.beltReverse.source = reverse;
                Tune(r, surface, "beltSpeed", -7.5f, -6f, 0.25f, harderWhenHigh: false);
                for (int i = 0; i < 5; i++)
                    Box(r, $"Stripe{i}", new Vector3(0, 0.41f, -2.6f + i * 1.3f), new Vector3(1.8f, 0.02f, 0.15f), s_M.pathDark, collider: false);
            }, requiresVR: true, style: PieceStyle.Athletic);

            // ---- 難易度 5: 両方が要る ----
            Piece(34, "CrumbleStairs", "くずれるかいだん", 5, k_D5, new Vector3(0, 1.5f, 0.5f), new Vector3(2, 3, 7), r =>
            {
                Box(r, "Landing", new Vector3(0, 1.5f, 3.5f), new Vector3(2, 3f, 1), s_M.path);
                // 0.25m ずつ 12 段。歩いて登れるが、止まると崩れる
                for (int i = 0; i < 12; i++)
                {
                    float top = (i + 1) * 0.25f;
                    var step = Box(r, $"Step{i}", new Vector3(0, top - 0.125f, -2.75f + i * 0.5f), new Vector3(2, 0.25f, 0.5f), s_M.crumble);
                    var cb = step.AddComponent<CrumblingBlock>();
                    cb.delay = 0.3f;
                }
            }, climbable: true, style: PieceStyle.Athletic);

            Piece(35, "ColorJumpPad", "いろのジャンプだい", 5, k_D5, new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 2), r =>
            {
                Box(r, "Base", new Vector3(0, 0.15f, 0), new Vector3(2, 0.3f, 2), s_M.pathDark);
                var red = AddColorPole(r, new Vector3(-0.85f, 0.3f, -0.85f), ColorId.Red, SwitchMode.Hold, 0f);
                var pad = Box(r, "Pad", new Vector3(0, 0.4f, 0), new Vector3(1.4f, 0.2f, 1.4f), s_M.solid[ColorId.Red]);
                var surface = pad.AddComponent<PCSurface>();
                surface.bounceSpeed = 13f; // 約 5.6m。赤を押している間だけ
                surface.bounceEnabled.source = red;
            }, requiresVR: true, climbable: true, style: PieceStyle.Both);

            float cannonAngle = ExistingValue<Cannon, float>("Cannon", c => c.angle, 45f);
            float cannonSpeed = ExistingValue<Cannon, float>("Cannon", c => c.launchSpeed, 13.4f);
            float cannonDelay = ExistingValue<Cannon, float>("Cannon", c => c.delay, 0.8f);

            // 1 枚目はその色を押せば出る。2 枚目からは「その色を押している」かつ「PC が前の床に乗った」とき出る。
            // 乗ったことは覚えていて、スタートの床に戻るとやり直しになる。
            // 床は全部見える: まだ乗れない床はごく薄く、次に押せる床は半透明、押している間は実体
            // 入口と出口の床の間は 6.5m（走ってジャンプでも届かない）
            Piece(36, "SwitchCrossing", "スイッチわたり", 5, k_D5, new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 8.5f), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -3.75f), new Vector3(2, 0.5f, 1), s_M.path);
                Box(r, "End", new Vector3(0, 0.25f, 3.75f), new Vector3(2, 0.5f, 1), s_M.path);
                var colors = new[] { ColorId.Red, ColorId.Blue, ColorId.Yellow, ColorId.Green };
                var receivers = new ColorReceiver[4];
                for (int i = 0; i < 4; i++)
                    receivers[i] = AddColorPole(r, new Vector3(-0.8f + i * 0.53f, 0.5f, -3.95f), colors[i], SwitchMode.Hold, 0f);
                var plates = new List<PuzzleElement>();
                PressurePlate previous = null;
                for (int i = 0; i < 4; i++)
                {
                    var pos = new Vector3(0, 0.3f, -2.4f + i * 1.6f);
                    var tile = Box(r, $"Tile{i}", pos, new Vector3(2, 0.3f, 1), s_M.solid[colors[i]]);
                    var ghost = Box(r, $"TileGhost{i}", pos, new Vector3(2, 0.3f, 1), s_M.ghost[colors[i]], collider: false);
                    var holder = Empty(r, $"Logic{i}", Vector3.zero);
                    var notHeld = holder.AddComponent<LogicGate>();
                    notHeld.operation = LogicGate.Operation.Not;
                    notHeld.inputs = new MonoBehaviour[] { receivers[i] };
                    MonoBehaviour show = receivers[i];
                    MonoBehaviour hint = notHeld;
                    if (previous != null)
                    {
                        var showGate = holder.AddComponent<LogicGate>();
                        showGate.operation = LogicGate.Operation.And;
                        showGate.inputs = new MonoBehaviour[] { receivers[i], previous };
                        var hintGate = holder.AddComponent<LogicGate>();
                        hintGate.operation = LogicGate.Operation.And;
                        hintGate.inputs = new MonoBehaviour[] { previous, notHeld };
                        show = showGate;
                        hint = hintGate;
                    }
                    var act = Empty(r, $"Switch{i}", Vector3.zero).AddComponent<SignalActivator>();
                    act.signal.source = show;
                    act.targets = new[] { tile };
                    var hintAct = Empty(r, $"Hint{i}", Vector3.zero).AddComponent<SignalActivator>();
                    hintAct.signal.source = hint;
                    hintAct.targets = new[] { ghost };
                    if (previous != null)
                    {
                        var locked = Box(r, $"TileLocked{i}", pos, new Vector3(2, 0.3f, 1), s_M.locked[colors[i]], collider: false);
                        var notVisited = holder.AddComponent<LogicGate>();
                        notVisited.operation = LogicGate.Operation.Not;
                        notVisited.inputs = new MonoBehaviour[] { previous };
                        var lockAct = Empty(r, $"Lock{i}", Vector3.zero).AddComponent<SignalActivator>();
                        lockAct.signal.source = notVisited;
                        lockAct.targets = new[] { locked };
                    }
                    // 床に乗ったか（一度乗ったら覚えておく）。床が消えているときに落ちながら通っても数えない
                    var plate = Empty(r, $"Plate{i}", pos).AddComponent<PressurePlate>();
                    plate.detectCenter = new Vector3(0, 0.6f, 0);
                    plate.detectSize = new Vector3(2f, 1f, 1f);
                    plate.latch = true;
                    plate.requireActive = tile;
                    plates.Add(plate);
                    previous = plate;
                }
                // スタートの床に乗るとやり直し
                var reset = Empty(r, "ResetPlate", new Vector3(0, 0.5f, -3.75f)).AddComponent<PressurePlate>();
                reset.detectCenter = new Vector3(0, 0.5f, 0);
                reset.detectSize = new Vector3(2f, 1f, 1f);
                reset.resetTargets = plates.ToArray();
            }, requiresVR: true, style: PieceStyle.Both);

            // 大砲: 道の上に据える追加オブジェクト。土台の対角 2 点の下に道が要る
            Attachment(37, "Cannon", "たいほう", 3, new Vector3(0, 1.55f, 0.25f), new Vector3(2, 3.1f, 2.8f),
                new[] { new Vector3(-0.7f, 0, -1f), new Vector3(0.7f, 0, 0.4f) }, r =>
            {
                Box(r, "Base", new Vector3(0, 0.4f, -0.3f), new Vector3(1.6f, 0.8f, 1.6f), s_M.pole);
                var barrel = Empty(r, "Barrel", new Vector3(0, 1.0f, -0.6f));
                var tube = Cylinder(barrel.transform, "Tube", new Vector3(0, 0, 1.25f), 1.0f, 2.5f, s_M.pathDark, collider: false);
                tube.transform.localRotation = Quaternion.Euler(90, 0, 0);
                // 「使う」で狙えるように、砲身には通り抜けられる判定だけを付ける（中に入っても押し出されない）
                var trigger = barrel.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.center = new Vector3(0, 0, 1.25f);
                trigger.size = new Vector3(1f, 1f, 2.5f);
                var cannon = r.gameObject.AddComponent<Cannon>();
                cannon.barrel = barrel.transform;
                cannon.barrelLength = 2.5f;
                // 角度・速さ・待ち時間は Prefab のルートで調整する（作り直しても残す）
                cannon.angle = cannonAngle;
                cannon.launchSpeed = cannonSpeed;
                cannon.delay = cannonDelay;
                barrel.transform.localRotation = Quaternion.Euler(-cannonAngle, 0, 0);
            }, PieceStyle.Athletic);

            // ---- しゃがみが要る道 ----
            // ひくいトンネル: 天井の低い通路（高さ 1.1m）。しゃがんで進むので遅い
            Piece(38, "LowTunnel", "ひくいトンネル", 2, k_D2, new Vector3(0, 1.0f, 0), new Vector3(2.4f, 2.0f, 6), r =>
            {
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 6), s_M.path);
                Box(r, "WallL", new Vector3(-1.1f, 1.0f, 0), new Vector3(0.2f, 1.0f, 6), s_M.pathDark);
                Box(r, "WallR", new Vector3(1.1f, 1.0f, 0), new Vector3(0.2f, 1.0f, 6), s_M.pathDark);
                // 下端は床から 1.1m。上面は床から 2m（ジャンプで屋根に乗れない）
                Box(r, "Ceiling", new Vector3(0, 2.05f, 0), new Vector3(2.4f, 0.9f, 6), s_M.pathDark);
            }, style: PieceStyle.Athletic);

            // まわるバー: 低いバー（ジャンプで越える）と高いバー（しゃがんでくぐる）が道の上を回る。当たると弾き飛ばされる
            float barSpeed = ExistingValue<RotatingPlatform, float>("SpinBars", c => c.degreesPerSecond, 120f);
            Piece(39, "SpinBars", "まわるバー", 3, k_D3, new Vector3(0, 0.95f, 0), new Vector3(2.8f, 1.9f, 7), r =>
            {
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 7), s_M.path);
                foreach (var (z, height, name, phase) in new[] { (-1.75f, 0.35f, "Low", 0f), (1.75f, 1.25f, "High", 90f) })
                {
                    Cylinder(r, $"Pole{name}", new Vector3(0, 0.5f + (height + 0.2f) / 2f, z), 0.15f, height + 0.2f, s_M.pole);
                    var rotor = Empty(r, $"Rotor{name}", new Vector3(0, 0.5f + height, z));
                    Box(rotor.transform, "Bar", Vector3.zero, new Vector3(2.6f, 0.15f, 0.15f), s_M.solid[ColorId.Red], collider: false);
                    rotor.AddComponent<PlatformMotion>();
                    var hit = rotor.AddComponent<PCKnockback>();
                    hit.size = new Vector3(2.6f, 0.2f, 0.25f);
                    hit.alongMotion = true;
                    var rp = r.gameObject.AddComponent<RotatingPlatform>();
                    rp.rotor = rotor.transform;
                    rp.degreesPerSecond = barSpeed;
                    rp.phase = phase;
                }
            }, style: PieceStyle.Athletic);

            // おりてくるてんじょう: 3 枚の天井が順に 1.1m まで下りてくる。立ったままだと横へ弾き出される
            Piece(40, "PressCeiling", "おりてくるてんじょう", 3, k_D3, new Vector3(0, 1.6f, 0), new Vector3(2.4f, 3.2f, 6), r =>
            {
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 6), s_M.path);
                // 支柱は天井の板の継ぎ目に置く（横へ弾き出された PC がぶつからないように）
                for (int k = 0; k < 4; k++)
                {
                    float pz = -3f + k * 2f;
                    Box(r, $"PostL{k}", new Vector3(-1.1f, 1.8f, pz), new Vector3(0.15f, 2.6f, 0.15f), s_M.pole);
                    Box(r, $"PostR{k}", new Vector3(1.1f, 1.8f, pz), new Vector3(0.15f, 2.6f, 0.15f), s_M.pole);
                }
                for (int i = 0; i < 3; i++)
                {
                    float z = -2f + i * 2f;
                    var plate = Empty(r, $"Ceiling{i}", new Vector3(0, 0.5f + 2.4f + 0.15f, z));
                    // 板は固くしない（めり込んだ PC が動けなくならないように）。触れたら PCKnockback で横へ弾き出す
                    var slabCollider = Box(plate.transform, "Plate", Vector3.zero, new Vector3(2f, 0.3f, 1.96f), s_M.pathDark).GetComponent<Collider>();
                    slabCollider.isTrigger = true;
                    var mp = plate.AddComponent<MovingPlatform>();
                    mp.mode = MovingPlatform.Mode.PingPong;
                    mp.travel = new Vector3(0, -1.3f, 0); // 下端は床から 1.1m まで下りる
                    mp.period = 3f;
                    mp.phase = i / 3f;
                    var hit = plate.AddComponent<PCKnockback>();
                    // 天井の板とほぼ同じ大きさ（下端から 3cm だけ広げる）。しゃがんだ頭（床から約 0.95m）には届かない
                    hit.center = new Vector3(0, -0.015f, 0);
                    hit.size = new Vector3(2f, 0.33f, 1.96f);
                    hit.alongMotion = false;
                    hit.direction = Vector3.right;
                    hit.force = 8f;
                    hit.upward = 0f; // 上は天井なので真横に弾き出す
                }
            }, style: PieceStyle.Athletic);

            // シャッター: VR が赤を押している間だけ半分（床から 1.1m）まで開く。しゃがんでくぐる。閉まると弾き戻される
            Piece(41, "Shutter", "シャッター", 4, k_D4, new Vector3(0, 1.75f, 0), new Vector3(2.4f, 3.5f, 5), r =>
            {
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 5), s_M.path);
                Box(r, "Frame", new Vector3(0, 3.4f, 0.5f), new Vector3(2.6f, 0.2f, 0.4f), s_M.pole);
                var open = AddColorPole(r, new Vector3(-0.8f, 0.5f, -2.2f), ColorId.Red, SwitchMode.Hold, 0f);
                var door = Empty(r, "Door", new Vector3(0, 0.5f, 0.5f));
                Box(door.transform, "Panel", new Vector3(0, 1.4f, 0), new Vector3(2.4f, 2.8f, 0.3f), s_M.solid[ColorId.Red]);
                var sd = door.AddComponent<SlidingDoor>();
                sd.openOffset = new Vector3(0, 1.1f, 0);
                sd.speed = 2f;
                Tune(r, sd, "speed", 1.2f, 3f, 0.2f); // 閉まる速さ
                sd.signal.source = open;
                var hit = door.AddComponent<PCKnockback>();
                // 扉の下端より 15cm 下まで判定する（閉まってくる扉が頭にめり込む前に弾く）
                hit.center = new Vector3(0, 1.4f - 0.075f, 0);
                hit.size = new Vector3(2.4f, 2.95f, 0.4f);
                hit.alongMotion = false;
                hit.direction = Vector3.back;
                hit.force = 4f;
                hit.upward = 2f;
            }, requiresVR: true, style: PieceStyle.Puzzle);

            // センサーのつうろ: 高い帯（しゃがんでくぐる）と低い帯（跳び越える）が交互に、出口側から入口側へ迫ってくる。
            // 入口側の端まで来ると出口側から繰り返し出てくる。触れるとスタートへ戻される。VR が青を押している間は高い帯が消える
            Piece(42, "SensorHall", "センサーのつうろ", 4, k_D4, new Vector3(0, 1.0f, 0), new Vector3(2.4f, 2.0f, 8), r =>
            {
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 8), s_M.path);
                var respawn = Empty(r, "Respawn", new Vector3(0, 0.55f, -3.5f));
                var hide = AddColorPole(r, new Vector3(-0.8f, 0.5f, -3.7f), ColorId.Blue, SwitchMode.Hold, 0f);
                const float zFar = 2.8f, zNear = -2.8f, speed = 1.5f;
                foreach (float pz in new[] { zFar, zNear })
                {
                    Box(r, $"PostL{pz}", new Vector3(-1.1f, 1.4f, pz), new Vector3(0.12f, 1.8f, 0.12f), s_M.pole);
                    Box(r, $"PostR{pz}", new Vector3(1.1f, 1.4f, pz), new Vector3(0.12f, 1.8f, 0.12f), s_M.pole);
                }
                var highBeams = new List<GameObject>();
                for (int i = 0; i < 4; i++)
                {
                    bool high = i % 2 == 0;
                    // 動く台（帯を消しても動き続ける）。帯は等間隔で順に迫ってくる
                    var mover = Empty(r, $"Mover{i}", new Vector3(0, 0, zFar));
                    var sweep = mover.AddComponent<LaserSweep>();
                    sweep.travel = new Vector3(0, 0, zNear - zFar);
                    sweep.period = (zFar - zNear) / speed;
                    sweep.phase = i / 4f;
                    // 高い帯は床から 1.05〜1.65m（しゃがむ高さ 0.9m より上）、低い帯は 0.15〜0.45m
                    var beam = Box(mover.transform, high ? $"HighBeam{i}" : $"LowBeam{i}", new Vector3(0, 0.5f + (high ? 1.35f : 0.3f), 0),
                        new Vector3(2.1f, high ? 0.6f : 0.3f, 0.06f), s_M.solid[ColorId.Red], collider: false);
                    var sensor = beam.AddComponent<PCSensor>();
                    sensor.size = new Vector3(1f, 1f, 4f); // 箱の大きさに対する割合（帯の厚みを少し広げる）
                    sensor.respawn = respawn.transform;
                    if (high) highBeams.Add(beam);
                }
                var act = Empty(r, "HideHigh", Vector3.zero).AddComponent<SignalActivator>();
                act.signal.source = hide;
                act.signal.invert = true; // 青を押していないときに出る
                act.targets = highBeams.ToArray();
            }, requiresVR: true, style: PieceStyle.Both);

            // ぬけあなのちかみち: 壁の低い穴（高さ 1.1m）をしゃがんでくぐり、中のはしごで上（3.3m）へ出る
            Piece(43, "Crawlway", "ぬけあなのちかみち", 3, k_D3, new Vector3(0, 1.65f, 0), new Vector3(2, 3.3f, 4), r =>
            {
                Box(r, "Floor", new Vector3(0, 0.15f, 0), new Vector3(2, 0.3f, 4), s_M.path);
                Box(r, "WallL", new Vector3(-0.8f, 1.8f, 0), new Vector3(0.4f, 3f, 4), s_M.path);
                Box(r, "WallR", new Vector3(0.8f, 1.8f, 0), new Vector3(0.4f, 3f, 4), s_M.path);
                Box(r, "HoleTop", new Vector3(0, 2.35f, -1.25f), new Vector3(1.2f, 1.9f, 1.5f), s_M.pathDark); // 穴の上（下端は床から 1.1m）
                Box(r, "Back", new Vector3(0, 1.8f, 1.35f), new Vector3(1.2f, 3f, 1.3f), s_M.path);
                var ladder = r.gameObject.AddComponent<PCLadder>();
                ladder.center = new Vector3(0, 2.4f, 0.1f);
                ladder.size = new Vector3(1.1f, 4.2f, 1.1f);
                ladder.climbSpeed = 2.5f;
                for (int i = 0; i < 7; i++)
                    Box(r, $"Rung{i}", new Vector3(0, 0.7f + i * 0.4f, 0.67f), new Vector3(0.9f, 0.06f, 0.06f), s_M.rope, collider: false);
            }, climbable: true, style: PieceStyle.Athletic);

            // ふせるかぜのみち: かぜのみちより強い風。しゃがむと受ける風が半分になり、少しずつなら進める。風よけと組み合わせる
            Piece(44, "WindCrouch", "ふせるかぜのみち", 4, k_D4, new Vector3(0.6f, 1.0f, 0), new Vector3(3.2f, 2.0f, 8), r =>
            {
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 8), s_M.path);
                Box(r, "Fan", new Vector3(1.95f, 0.9f, 0), new Vector3(0.3f, 1.6f, 8f), s_M.pole);
                Box(r, "Rail", new Vector3(1.3f, 0.45f, 0), new Vector3(0.3f, 0.1f, 8f), s_M.rail, collider: false);
                var move = AddColorPole(r, new Vector3(-0.8f, 0.5f, -3.7f), ColorId.Blue, SwitchMode.Hold, 0f);
                var shield = Empty(r, "Shield", new Vector3(1.3f, 0, -3.25f));
                Box(shield.transform, "Panel", new Vector3(0, 1.2f, 0), new Vector3(0.15f, 1.6f, 1.5f), s_M.solid[ColorId.Blue]);
                shield.AddComponent<WindBlocker>();
                var slider = shield.AddComponent<SignalSlider>();
                slider.signal.source = move;
                slider.travel = new Vector3(0, 0, 6.5f);
                slider.speed = 2f;
                slider.returnSpeed = 1f;
                slider.resetAtEnd = false;
                Tune(r, slider, "returnSpeed", 0.5f, 1.5f, 0.25f);
                var zone = r.gameObject.AddComponent<PCForceZone>();
                zone.center = new Vector3(0, 1.2f, 0);
                zone.size = new Vector3(2.2f, 2.4f, 8f);
                zone.push = new Vector3(-4.4f, 0, 0); // しゃがむと 2.2m/s（しゃがみ歩き 2.4m/s よりわずかに弱い）
                zone.crouchMultiplier = 0.5f;
                // しゃがめば少しずつ進める強さの範囲（しゃがむと半分 = 2.1〜2.3m/s、しゃがみ歩きは 2.4m/s）
                Tune(r, zone, "push", -4.6f, -4.2f, 0.1f, harderWhenHigh: false, axis: 0);
                zone.blockerCheckDistance = 2.5f;
                var streaks = new List<GameObject>();
                for (int i = 0; i < 5; i++)
                    streaks.Add(Box(r, $"Wind{i}", new Vector3(0, 0.8f + (i % 2) * 0.5f, -3f + i * 1.5f), new Vector3(2f, 0.05f, 0.6f), s_M.wind, collider: false));
                zone.visuals = streaks.ToArray();
            }, requiresVR: true, style: PieceStyle.Puzzle);

            // ---- 走りを使う道 ----
            // ながいすきま: 4m の隙間。歩いてのジャンプ（約 2.8m）では届かず、走ってジャンプ（約 5.1m）すると越えられる
            Piece(45, "LongGap", "ながいすきま", 2, k_D2, new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 8f), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -3f), new Vector3(2, 0.5f, 2), s_M.path);
                Box(r, "End", new Vector3(0, 0.25f, 3f), new Vector3(2, 0.5f, 2), s_M.path);
            }, style: PieceStyle.Athletic);

            // こおりのみち: 細いすべる床。止まりにくく、走って入ると止まれない
            var ice = Material("Ice", new Color(0.7f, 0.9f, 1f), smoothness: 0.95f);
            Piece(46, "IceRoad", "こおりのみち", 3, k_D3, new Vector3(0, 0.25f, 0), new Vector3(1.4f, 0.5f, 8), r =>
            {
                var slab = Box(r, "Ice", new Vector3(0, 0.25f, 0), new Vector3(1.4f, 0.5f, 8), ice);
                var surface = slab.AddComponent<PCSurface>();
                surface.slippery = true;
                surface.slipAcceleration = 2.5f;
            }, style: PieceStyle.Athletic);

            // あいずのはし: ボタンを押すと 2.3 秒だけ橋が出る。歩くと間に合わず、走らないと渡れない
            // 橋の長さは 6.5m（走ってジャンプでも届かない）
            Piece(47, "SignalBridge", "あいずのはし", 3, k_D3, new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 10.5f), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -4.25f), new Vector3(2, 0.5f, 2), s_M.path);
                Box(r, "End", new Vector3(0, 0.25f, 4.25f), new Vector3(2, 0.5f, 2), s_M.path);
                var button = AddButton(r, new Vector3(0.7f, 0.5f, -4.85f), SwitchMode.Timed, 2.3f, "押す");
                Tune(r, button, "duration", 2.1f, 2.6f, 0.1f, harderWhenHigh: false);
                AddBridge(r, new Vector3(0, 0.35f, 0), new Vector3(2, 0.3f, 6.5f), button, s_M.pathDark, s_M.ghost[ColorId.Yellow]);
            }, style: PieceStyle.Athletic);

            // ---- 補給（PC が VR を助ける） ----
            var chestMat = Material("Chest", new Color(0.75f, 0.5f, 0.25f));
            Piece(48, "SupplyBox", "ほきゅうばこ", 2, k_D2, new Vector3(0, 0.7f, 0), new Vector3(3, 1.4f, 3), r =>
            {
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(3, 0.5f, 3), s_M.path);
                AddChest(r, "Chest", new Vector3(0, 0.5f, 0.6f), SupplyKind.Any, 0, "ほきゅうばこ", chestMat, chestMat);
            }, style: PieceStyle.Assist, weight: 0.7f);

            // えらぶばこ: 3 つの箱（登れる道 / つなぐ道 / 追加オブジェクト）のどれか 1 つだけ開けられる
            Piece(49, "ChoiceBox", "えらぶばこ", 3, k_D3, new Vector3(0, 0.7f, 0), new Vector3(4, 1.4f, 3), r =>
            {
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(4, 0.5f, 3), s_M.path);
                AddChest(r, "ChestClimb", new Vector3(-1.3f, 0.5f, 0.6f), SupplyKind.Climbable, 1, "のぼるみちのはこ", chestMat, s_M.solid[ColorId.Green]);
                AddChest(r, "ChestFlat", new Vector3(0, 0.5f, 0.6f), SupplyKind.Flat, 1, "つなぐみちのはこ", chestMat, s_M.solid[ColorId.Blue]);
                AddChest(r, "ChestSpecial", new Vector3(1.3f, 0.5f, 0.6f), SupplyKind.Attachment, 1, "とくべつなはこ", chestMat, s_M.solid[ColorId.Yellow]);
            }, style: PieceStyle.Assist, weight: 0.7f);

            // ---- 片方にしか見えない道 ----
            // みえないゆか: ジグザグの足場が VR にしか見えない。PC は VR の声を頼りに渡る
            var hidden = Material("HiddenTile", new Color(0.55f, 0.85f, 1f));
            Piece(54, "InvisibleFloor", "みえないゆか", 4, k_D4, new Vector3(0, 0.25f, 0), new Vector3(3, 0.5f, 9), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -4f), new Vector3(3, 0.5f, 1), s_M.path);
                Box(r, "End", new Vector3(0, 0.25f, 4f), new Vector3(3, 0.5f, 1), s_M.path);
                var xs = new[] { -1f, 0f, 1f, 1f, 0f, -1f, 0f };
                for (int i = 0; i < xs.Length; i++)
                {
                    var tile = Box(r, $"Tile{i}", new Vector3(xs[i], 0.35f, -3f + i), new Vector3(1f, 0.3f, 1f), hidden);
                    tile.AddComponent<RoleVisibility>().visibleTo = PlayerRole.VR;
                }
            }, requiresVR: true, style: PieceStyle.Puzzle);

            // くらやみのみち: 屋根付きの通路の中は PC の画面が真っ暗。通路の床は 3 列 × 8 段のマス目のうち、
            // パターンごとに決まるジグザグの道筋だけにあり、ほかは穴（DarkCorridor）。
            // VR が黄を押している間だけ照らされる。屋根は PC にだけ見える（VR は上から中が見える）
            Piece(55, "DarkPath", "くらやみのみち", 4, k_D4, new Vector3(0, 1.6f, 0), new Vector3(3.6f, 3.2f, 10), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -4.5f), new Vector3(3, 0.5f, 1), s_M.path);
                Box(r, "End", new Vector3(0, 0.25f, 4.5f), new Vector3(3, 0.5f, 1), s_M.path);
                var cells = new List<GameObject>();
                for (int row = 0; row < 8; row++)
                    for (int c = 0; c < 3; c++)
                        cells.Add(Box(r, $"Floor{row}_{c}", new Vector3(-1f + c, 0.25f, -3.5f + row), new Vector3(1f, 0.5f, 1f), s_M.path));
                var corridor = r.gameObject.AddComponent<DarkCorridor>();
                corridor.columns = 3;
                corridor.tiles = cells.ToArray();
                Box(r, "WallL", new Vector3(-1.65f, 1.7f, 0), new Vector3(0.3f, 2.4f, 10), s_M.pathDark);
                Box(r, "WallR", new Vector3(1.65f, 1.7f, 0), new Vector3(0.3f, 2.4f, 10), s_M.pathDark);
                var roof = Box(r, "Roof", new Vector3(0, 3.05f, 0), new Vector3(3.6f, 0.3f, 10), s_M.pathDark);
                roof.AddComponent<RoleVisibility>().visibleTo = PlayerRole.PC;
                var light = AddColorPole(r, new Vector3(-1.2f, 0.5f, -4.7f), ColorId.Yellow, SwitchMode.Hold, 0f);
                var zone = r.gameObject.AddComponent<DarkZone>();
                zone.center = new Vector3(0, 1.7f, 0);
                zone.size = new Vector3(3.0f, 2.4f, 8.4f);
                zone.lit.source = light;
                var lamps = new List<GameObject>();
                for (int i = 0; i < 4; i++)
                {
                    var lamp = Empty(r, $"Light{i}", new Vector3(0, 2.6f, -3f + i * 2f));
                    var l = lamp.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.range = 4f;
                    l.intensity = 2f;
                    l.color = new Color(1f, 0.9f, 0.6f);
                    lamp.SetActive(false);
                    lamps.Add(lamp);
                }
                zone.lights = lamps.ToArray();
            }, requiresVR: true, style: PieceStyle.Puzzle);

            // うそのみち: 2 列 5 段の床。各段のどちらかが乗るとすぐ消えるにせもの。VR にだけ印が見える。
            // 床の上は低い天井（床から 1.9m。PC にだけ見える）で、高く跳べないので段を飛ばして進めない
            var markMat = Material("FakeMark", new Color(1f, 0.25f, 0.2f));
            Piece(56, "FakePath", "うそのみち", 5, k_D5, new Vector3(0, 1.3f, 0), new Vector3(2.4f, 2.6f, 9.4f), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -4.2f), new Vector3(2.4f, 0.5f, 1), s_M.path);
                Box(r, "End", new Vector3(0, 0.25f, 4.2f), new Vector3(2.4f, 0.5f, 1), s_M.path);
                var ceiling = Box(r, "Ceiling", new Vector3(0, 2.5f, 0), new Vector3(2.4f, 0.2f, 7.4f), s_M.pathDark);
                ceiling.AddComponent<RoleVisibility>().visibleTo = PlayerRole.PC;
                var tiles = new List<CrumblingBlock>();
                var marks = new List<GameObject>();
                for (int row = 0; row < 5; row++)
                {
                    for (int side = 0; side < 2; side++)
                    {
                        var tile = Box(r, $"Tile{row}_{side}", new Vector3(side == 0 ? -0.6f : 0.6f, 0.35f, -2.8f + row * 1.4f), new Vector3(1f, 0.3f, 1f), s_M.path);
                        var cb = tile.AddComponent<CrumblingBlock>();
                        cb.shake = 0f;
                        tiles.Add(cb);
                        var mark = Box(tile.transform, "Mark", new Vector3(0, 0.55f, 0), new Vector3(0.6f, 0.1f, 0.6f), markMat, collider: false);
                        mark.AddComponent<RoleVisibility>().visibleTo = PlayerRole.VR;
                        marks.Add(mark);
                    }
                }
                var fake = r.gameObject.AddComponent<FakeTiles>();
                fake.tiles = tiles.ToArray();
                fake.marks = marks.ToArray();
            }, requiresVR: true, style: PieceStyle.Both);

            // ---- ワープのあな（置き方はジップラインと同じ: VR が道のソケット 2 か所を選ぶ） ----
            WarpHole(57, "Warp", "ワープのあな", 3);

            // ---- 形をパターン番号から計算で作る道（ID 60〜） ----
            BuildGeneratedPieces();

            // ---- 追加オブジェクト（置いた道の上に付ける） ----
            // ロープ: 振り子。道の端に置き、隙間の上に垂らす。こいで勢いをつけ、ジャンプで飛び出す
            Attachment(50, "Rope", "ロープ", 2, new Vector3(0, 2.35f, 0.7f), new Vector3(2f, 4.7f, 1.6f),
                new[] { new Vector3(-0.9f, 0, 0), new Vector3(0.9f, 0, 0) }, r =>
            {
                Cylinder(r, "PostL", new Vector3(-0.9f, 2.35f, 0), 0.15f, 4.7f, s_M.rope);
                Cylinder(r, "PostR", new Vector3(0.9f, 2.35f, 0), 0.15f, 4.7f, s_M.rope);
                Box(r, "Beam", new Vector3(0, 4.6f, 0), new Vector3(1.95f, 0.15f, 0.15f), s_M.rope);
                Box(r, "Arm", new Vector3(0, 4.6f, 0.75f), new Vector3(0.15f, 0.15f, 1.6f), s_M.rope);
                var hang = Empty(r, "RopeVisual", new Vector3(0, 4.5f, 1.5f));
                Cylinder(hang.transform, "Line", new Vector3(0, -1.2f, 0), 0.07f, 2.4f, s_M.rope, collider: false);
                Box(hang.transform, "Knot", new Vector3(0, -2.4f, 0), new Vector3(0.2f, 0.2f, 0.2f), s_M.rope, collider: false);
                var rope = r.gameObject.AddComponent<PCSwingRope>();
                rope.pivot = new Vector3(0, 4.5f, 1.5f);
                rope.length = 2.4f;
                rope.visual = hang.transform;
            }, PieceStyle.Athletic);

            // ジップライン: 高い方でつかまると加速しながら滑り、端で勢いのまま放り出される（操作はできない）
            // 両端は門型（左右の柱と上の横木）。PC は柱の間を滑り抜けて、そのまま飛び出す
            // ジップライン: VR が道のソケット 2 か所にゲートを立ててケーブルを張る。Prefab はゲート 1 本
            ZiplineGate(51, "Zipline", "ジップライン", 3);

            // トランポリン: 落ちてきた高さの 1.3 倍まで跳ね返す（旧「バネ」。ID とアセットはそのまま名前だけ変える）
            RenameItem(52, "Spring", "Trampoline", "バネ", "トランポリン");
            Attachment(52, "Trampoline", "トランポリン", 1, new Vector3(0, 0.2f, 0), new Vector3(1.6f, 0.4f, 1.6f),
                new[] { new Vector3(-0.7f, 0, -0.7f), new Vector3(0.7f, 0, 0.7f) }, r =>
            {
                for (int i = 0; i < 4; i++)
                {
                    float x = (i % 2 == 0 ? -0.7f : 0.7f), z = (i < 2 ? -0.7f : 0.7f);
                    Cylinder(r, $"Leg{i}", new Vector3(x, 0.15f, z), 0.08f, 0.3f, s_M.pole, collider: false);
                }
                Box(r, "Frame", new Vector3(0, 0.3f, 0), new Vector3(1.6f, 0.06f, 1.6f), s_M.pole, collider: false);
                var mat = Box(r, "Mat", new Vector3(0, 0.3f, 0), new Vector3(1.4f, 0.1f, 1.4f), s_M.spring);
                var surface = mat.AddComponent<PCSurface>();
                surface.reboundMultiplier = 1.3f;
                surface.minReboundHeight = 1f;
                surface.maxReboundHeight = 12f;
            }, PieceStyle.Athletic);

            // はしご: 道の上に立てる。壁は無く前後どちらからでも登れ、登り切ると先端の上に立てる
            Attachment(24, "Ladder", "はしご", 2, new Vector3(0, 2, 0), new Vector3(1, 4, 0.2f),
                new[] { new Vector3(-0.45f, 0, 0), new Vector3(0.45f, 0, 0) }, r =>
            {
                Box(r, "RailL", new Vector3(-0.45f, 2, 0), new Vector3(0.08f, 4, 0.08f), s_M.rope, collider: false);
                Box(r, "RailR", new Vector3(0.45f, 2, 0), new Vector3(0.08f, 4, 0.08f), s_M.rope, collider: false);
                for (int i = 0; i < 10; i++)
                    Box(r, $"Rung{i}", new Vector3(0, 0.3f + i * 0.4f, 0), new Vector3(0.9f, 0.06f, 0.06f), s_M.rope, collider: false);
                // すり抜けないように、はしごの面だけ当たり判定を付ける（上に立てるのもこの上面）
                var body = r.gameObject.AddComponent<BoxCollider>();
                body.center = new Vector3(0, 2, 0);
                body.size = new Vector3(1, 4, 0.12f);
                var ladder = r.gameObject.AddComponent<PCLadder>();
                // PC の体の中心（足元 + 0.9m）がこの範囲にあれば登れる
                ladder.center = new Vector3(0, 2.65f, 0);
                ladder.size = new Vector3(1.6f, 5.3f, 2f);
                ladder.climbSpeed = 2.5f;
                ladder.freeStanding = true;
                ladder.topHeight = 4f;
                ladder.topHalfWidth = 0.3f;
            }, PieceStyle.Athletic);

            Attachment(53, "Handrail", "てすり", 1, new Vector3(0, 0.5f, 0), new Vector3(2, 1, 4),
                new[] { new Vector3(-0.95f, 0, -1.8f), new Vector3(0.95f, 0, -1.8f), new Vector3(-0.95f, 0, 1.8f), new Vector3(0.95f, 0, 1.8f) }, r =>
            {
                Box(r, "RailL", new Vector3(-0.95f, 0.5f, 0), new Vector3(0.1f, 1f, 4), s_M.rail);
                Box(r, "RailR", new Vector3(0.95f, 0.5f, 0), new Vector3(0.1f, 1f, 4), s_M.rail);
            }, PieceStyle.Assist);
        }

        /// <summary>半径 6m で 45° 曲がる道。sign = 1 で左、-1 で右へ曲がる。入口の中央が原点。</summary>
        static void Curve(Transform r, float sign)
        {
            const float radius = 6f;
            const int segments = 4;
            const float total = 45f;
            float step = total / segments;
            float length = 2f * radius * Mathf.Sin(step * 0.5f * Mathf.Deg2Rad) * 1.08f;
            for (int k = 0; k < segments; k++)
            {
                float a = (k + 0.5f) * step;
                float rad = a * Mathf.Deg2Rad;
                var seg = Box(r, $"Seg{k}", new Vector3(sign * (-radius + radius * Mathf.Cos(rad)), 0.25f, radius * Mathf.Sin(rad)),
                    new Vector3(2, 0.5f, length), k % 2 == 0 ? s_M.path : s_M.pathDark);
                seg.transform.localRotation = Quaternion.Euler(0, -sign * a, 0);
            }
        }

        /// <summary>その色「だけ」を押しているときに on になる信号。</summary>
        static LogicGate Exclusive(Transform r, string name, MonoBehaviour own, MonoBehaviour[] others)
        {
            var holder = Empty(r, name, Vector3.zero);
            var none = holder.AddComponent<LogicGate>();
            none.operation = LogicGate.Operation.Not; // 入力が全部 off のとき on
            none.inputs = others;
            var gate = holder.AddComponent<LogicGate>();
            gate.operation = LogicGate.Operation.And;
            gate.inputs = new[] { own, none };
            return gate;
        }

        /// <summary>
        /// ジップラインのゲート（左右の柱と、ケーブルを吊る横木）と定義。原点がソケット（足元）、+Z がケーブルの伸びる向き。
        /// 定義の型が古い（AttachmentDefinition の）ときは作り直す。長さ・傾きなどの調整値は作り直しても残す。
        /// </summary>
        static void ZiplineGate(int id, string assetName, string displayName, int difficulty)
        {
            var path = $"{ItemsDir}/{id:00}_{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (existing != null && existing is not ZiplineDefinition) AssetDatabase.DeleteAsset(path);
            var def = LoadOrCreate<ZiplineDefinition>(path, out bool created);
            def.anchors = new[] { Vector3.zero };
            def.cableMaterial = s_M.rope;
            const float cable = 3f; // ケーブルを吊る高さ。横木はそれより上（滑ってきた PC の頭が当たらないように）
            if (created) def.cableHeight = cable;
            float h = def.cableHeight;
            SavePiece(def, created, id, assetName, displayName, difficulty, k_Attach, new Vector3(0, (h + 0.6f) / 2f, 0), new Vector3(1.4f, h + 0.6f, 0.3f), r =>
            {
                Cylinder(r, "PostL", new Vector3(-0.6f, (h + 0.6f) / 2f, 0), 0.15f, h + 0.6f, s_M.pole);
                Cylinder(r, "PostR", new Vector3(0.6f, (h + 0.6f) / 2f, 0), 0.15f, h + 0.6f, s_M.pole);
                Box(r, "Bar", new Vector3(0, h + 0.525f, 0), new Vector3(1.35f, 0.15f, 0.15f), s_M.pole);
                Box(r, "Hanger", new Vector3(0, h + 0.225f, 0), new Vector3(0.05f, 0.45f, 0.05f), s_M.pole, collider: false);
            }, requiresVR: false, climbable: false, style: PieceStyle.Athletic, weight: 1f);
        }

        /// <summary>補給の箱（土台・ふた）。kind の種類を count 個、VR のインベントリに足す。</summary>
        static void AddChest(Transform r, string name, Vector3 basePos, SupplyKind kind, int group, string label, Material body, Material lidMat)
        {
            var chest = Box(r, name, basePos + new Vector3(0, 0.4f, 0), new Vector3(1f, 0.8f, 0.6f), body);
            var hinge = Empty(r, $"{name}Lid", basePos + new Vector3(0, 0.8f, 0.3f));
            Box(hinge.transform, "Lid", new Vector3(0, 0.05f, -0.3f), new Vector3(1.02f, 0.1f, 0.62f), lidMat, collider: false);
            var sc = chest.AddComponent<SupplyChest>();
            sc.kind = kind;
            sc.count = 2;
            sc.group = group;
            sc.label = label;
            sc.lid = hinge.transform;
        }

        /// <summary>ワープのあな（穴 1 つの見た目と定義）。長さなどの調整値は作り直しても残す。</summary>
        static void WarpHole(int id, string assetName, string displayName, int difficulty)
        {
            var path = $"{ItemsDir}/{id:00}_{assetName}.asset";
            var def = LoadOrCreate<WarpDefinition>(path, out bool created);
            def.anchors = new[] { Vector3.zero };
            def.cableMaterial = s_M.wind;
            if (created)
            {
                def.minLength = 3f;
                def.maxLength = 25f;
                def.minSlope = 0f;
                def.maxSlope = 89f;
                def.cableHeight = 0.3f; // 2 つ目を置くときのプレビューの線の高さ
            }
            var hole = Material("WarpHole", def.holeColor);
            var rim = Material("WarpRim", new Color(0.25f, 0.1f, 0.45f));
            SavePiece(def, created, id, assetName, displayName, difficulty, new Color(0.7f, 0.45f, 1f), new Vector3(0, 0.05f, 0), new Vector3(1.5f, 0.1f, 1.5f), r =>
            {
                Cylinder(r, "Rim", new Vector3(0, 0.03f, 0), 1.5f, 0.06f, rim, collider: false);
                Cylinder(r, "Hole", new Vector3(0, 0.05f, 0), 1.2f, 0.06f, hole, collider: false);
            }, requiresVR: false, climbable: false, style: PieceStyle.Athletic, weight: 1f);
        }

        /// <summary>作り直す前の Prefab に入っている調整値（無ければ fallback）。インスペクターで変えた値を残すのに使う。</summary>
        static TValue ExistingValue<TComp, TValue>(string assetName, System.Func<TComp, TValue> read, TValue fallback) where TComp : Component
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PiecesDir}/{assetName}.prefab");
            var c = prefab != null ? prefab.GetComponentInChildren<TComp>(true) : null;
            return c != null ? read(c) : fallback;
        }

        /// <summary>アイテムのアセットと Prefab の名前を変える（GUID と ID はそのまま）。表示名が古いままなら新しい名前にする。</summary>
        static void RenameItem(int id, string oldName, string newName, string oldDisplay, string newDisplay)
        {
            var oldDef = $"{ItemsDir}/{id:00}_{oldName}.asset";
            var newDef = $"{ItemsDir}/{id:00}_{newName}.asset";
            if (AssetDatabase.LoadAssetAtPath<ScriptableObject>(oldDef) != null && AssetDatabase.LoadAssetAtPath<ScriptableObject>(newDef) == null)
                AssetDatabase.MoveAsset(oldDef, newDef);
            var oldPrefab = $"{PiecesDir}/{oldName}.prefab";
            var newPrefab = $"{PiecesDir}/{newName}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(oldPrefab) != null && AssetDatabase.LoadAssetAtPath<GameObject>(newPrefab) == null)
                AssetDatabase.MoveAsset(oldPrefab, newPrefab);
            var def = AssetDatabase.LoadAssetAtPath<PathPieceDefinition>(newDef);
            if (def != null && def.displayName == oldDisplay)
            {
                def.displayName = newDisplay;
                EditorUtility.SetDirty(def);
            }
        }

        static void Attachment(int id, string assetName, string displayName, int difficulty, Vector3 boundsCenter, Vector3 boundsSize,
            Vector3[] anchors, PieceBody body, PieceStyle style)
        {
            var def = LoadOrCreate<AttachmentDefinition>($"{ItemsDir}/{id:00}_{assetName}.asset", out bool created);
            def.anchors = anchors;
            if (created) def.supportDistance = 0.4f;
            SavePiece(def, created, id, assetName, displayName, difficulty, k_Attach, boundsCenter, boundsSize, body,
                requiresVR: false, climbable: false, style: style, weight: 1f);
        }
    }
}
