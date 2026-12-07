using System;
using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    public enum GameMode
    {
        /// <summary>決まった数のチェックポイントを通ってゴールする</summary>
        Normal,
        /// <summary>チェックポイントが続く限り登る</summary>
        Endless,
    }

    /// <summary>
    /// 1 回のゲームのルールと数値。シーンの GameManager（Game Systems）のインスペクターで調整する。
    /// シーンごとに持つので、本番（GameScene）とテスト用シーンで別の値にできる。
    /// </summary>
    [Serializable]
    public class GameRules
    {
        [Serializable]
        public struct DifficultyUnlock
        {
            [Tooltip("PC の最高到達高さ (m) がこれ以上なら")]
            public float minHeight;
            [Tooltip("この難易度までがプールに入る")]
            [Range(1, 5)] public int maxDifficulty;
        }

        public GameMode mode = GameMode.Normal;

        [Header("Inventory")]
        [Min(1)] public int inventoryCapacity = 8;
        [Min(0)] public int initialFill = 6;
        [Min(0)] public int refillPerCheckpoint = 5;

        [Header("Item Pool")]
        [Tooltip("高さごとの解禁表。minHeight の昇順で並べる。")]
        public List<DifficultyUnlock> unlocks = new()
        {
            new DifficultyUnlock { minHeight = 0f, maxDifficulty = 1 },
            new DifficultyUnlock { minHeight = 15f, maxDifficulty = 2 },
            new DifficultyUnlock { minHeight = 30f, maxDifficulty = 3 },
            new DifficultyUnlock { minHeight = 50f, maxDifficulty = 4 },
            new DifficultyUnlock { minHeight = 75f, maxDifficulty = 5 },
        };
        [Tooltip("最新に解禁された難易度の重み倍率。上に行くほど難しい道が出やすくなる。")]
        [Min(1f)] public float latestDifficultyWeightMultiplier = 2f;
        [Tooltip("補充 1 回ごとに、そのうち 1 個が破壊アイテムになる確率")]
        [Range(0f, 1f)] public float destroyerChancePerRefill = 0.15f;
        [Tooltip("抽選する道のうち「登れる道」になる割合。登れる道・登れない道の中では各道の重みで選ぶ。")]
        [Range(0f, 1f)] public float climbableShare = 0.4f;
        [Tooltip("補充 1 回ごとに、そのうち 1 個が追加オブジェクト（ロープ・バネ等）になる確率")]
        [Range(0f, 1f)] public float attachmentChancePerRefill = 0.3f;

        [Header("Normal")]
        [Tooltip("クリアに必要なチェックポイント数。コースに置かれた数より大きい場合はコース側の数になる。")]
        [Min(0)] public int checkpointsToClear = 4;

        [Header("Game Over")]
        [Tooltip("インベントリが空で、PC の到達高さがこの秒数更新されなければゲームオーバー。")]
        [Min(1f)] public float stuckTimeout = 30f;
        [Tooltip("ゲームオーバー表示からリトライ（通常）/ 結果表示（エンドレス）までの秒数。")]
        [Min(0f)] public float gameOverDelay = 3f;

        [Header("Course (spiral around the VR player)")]
        [Tooltip("らせんの半径＝腕を伸ばしたときの長さ（等倍の m）。VR プレイヤーの倍率を掛けた値がワールドでの半径になる")]
        [Min(0.1f)] public float armReach = 0.7f;
        [Tooltip("らせんが 1 周で登る高さ＝目線の高さ（等倍の m）。VR プレイヤーの倍率を掛ける")]
        [Min(0.1f)] public float eyeHeight = 1.5f;
        [Tooltip("チェックポイントの間隔（らせんを回る角度、度）の最小と最大。ゲームごとにこの範囲でランダムに決まる")]
        public Vector2 checkpointAngleRange = new(80f, 160f);
        [Tooltip("チェックポイントの中心からの距離（らせんの半径に対する割合）の最小と最大。この範囲でランダム")]
        public Vector2 checkpointRadiusRange = new(0.75f, 1f);

        /// <summary>ワールドでのらせんの半径（m）。</summary>
        public float SpiralRadius => armReach * vrPlayerScale;
        /// <summary>ワールドでのらせんの 1 周あたりの高さ（m）。</summary>
        public float SpiralRisePerTurn => eyeHeight * vrPlayerScale;

        [Header("Rising Floor (time limit)")]
        [Tooltip("下からせり上がる平面を使うか")]
        public bool risingFloorEnabled = true;
        [Tooltip("PC の最高到達高さ（スポーン基準, m）がこれを超えたら上昇を始める")]
        public float risingStartHeight = 15f;
        [Tooltip("上昇速度 (m/s)")]
        public float risingSpeed = 0.1f;
        [Tooltip("開始・リトライ以降に PC が届いた一番高い位置から、これ以上は離れない (m)")]
        public float risingMaxLag = 15f;
        [Tooltip("上昇開始時の平面の位置（最高到達高さからの下方距離, m）")]
        public float risingStartDepth = 15f;
        [Tooltip("通常モードのリトライ時、復帰位置からこれだけ下まで平面を戻す (m)")]
        public float risingRetryMargin = 6f;

        [Header("Old Pieces")]
        [Tooltip("せり上がる床より、上端がこれ以上下に沈んだ道を消す (m)")]
        public float pieceSwallowMargin = 1f;
        [Tooltip("今の区間より、これを超えて前の区間に置いた道は、床が届かなくても消す（0 以下で無効）。どちらの場合も、今のチェックポイントより下（belowCheckpointRespawnDepth）の道だけが対象")]
        public int keepPieceSections = 2;

        [Header("Placement")]
        public float gridSize = 0.5f;
        [Tooltip("接していても重なりとみなさない余白 (m)")]
        [Range(0f, 0.3f)] public float placementTouchMargin = 0.05f;
        [Tooltip("配置判定で PC プレイヤーを近似するカプセルの半径・高さ (m)")]
        [Min(0.1f)] public float playerRadius = 0.45f;
        [Min(0.5f)] public float playerHeight = 1.9f;

        [Header("VR")]
        [Tooltip("VR プレイヤーの大きさ（PC プレイヤーに対する倍率）。目の高さ・手の届く範囲・アバターがこの倍率になる")]
        [Min(0.1f)] public float vrPlayerScale = 10f;

        [Header("PC")]
        [Tooltip("最後に接地した高さからこれ以上落ちたら復帰 (m)")]
        public float fallRespawnDistance = 30f;
        [Tooltip("今のチェックポイントの高さからこれ以上下で、今の区間の道以外（下の階層の古い道や地面）に立ったら復帰 (m)。0 以下で無効")]
        public float belowCheckpointRespawnDepth = 4f;

        public static GameRules Normal() => new GameRules { mode = GameMode.Normal };

        public static GameRules Endless() => new GameRules { mode = GameMode.Endless };

        /// <summary>機能テスト用: 詰みにならない・床も上がらない。</summary>
        public static GameRules Sandbox() => new GameRules
        {
            mode = GameMode.Normal,
            stuckTimeout = 99999f,
            checkpointsToClear = 99,
            risingFloorEnabled = false,
        };

        public int MaxDifficultyAt(float height)
        {
            int max = 1;
            foreach (var u in unlocks)
                if (height >= u.minHeight) max = Mathf.Max(max, u.maxDifficulty);
            return max;
        }
    }
}
