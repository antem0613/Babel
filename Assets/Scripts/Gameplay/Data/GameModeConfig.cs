using UnityEngine;

namespace Babel.Gameplay
{
    public enum GameMode
    {
        Story,
        Endless,
    }

    /// <summary>モードごとの数値。設計書の「仮の値」はここの初期値。</summary>
    [CreateAssetMenu(menuName = "Babel/Game Mode Config", fileName = "GameModeConfig")]
    public class GameModeConfig : ScriptableObject
    {
        public GameMode mode = GameMode.Story;

        [Header("Inventory")]
        [Min(1)] public int inventoryCapacity = 5;
        [Min(0)] public int initialFill = 5;
        [Min(0)] public int refillPerCheckpoint = 3;

        [Header("Story")]
        [Tooltip("クリアに必要なチェックポイント数。コースに置かれた数より大きい場合はコース側の数になる。")]
        [Min(0)] public int checkpointsToClear = 4;

        [Header("Game Over")]
        [Tooltip("インベントリが空で、PC の到達高さがこの秒数更新されなければゲームオーバー。")]
        [Min(1f)] public float stuckTimeout = 30f;
        [Tooltip("ゲームオーバー表示からリトライ（ストーリー）/ 結果表示（エンドレス）までの秒数。")]
        [Min(0f)] public float gameOverDelay = 3f;

        [Header("Endless")]
        [Tooltip("事前配置を使い切ったあと、次のチェックポイントをどれだけ上に作るか (m)")]
        public float endlessRise = 15f;
        [Tooltip("次のチェックポイントまでの水平距離 (m)")]
        public float endlessHorizontal = 12f;

        [Header("Placement")]
        public float gridSize = 0.5f;

        [Header("PC")]
        [Tooltip("最後に接地した高さからこれ以上落ちたら復帰 (m)")]
        public float fallRespawnDistance = 30f;
    }
}
