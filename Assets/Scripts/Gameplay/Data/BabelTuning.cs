using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// プレイヤー操作や表示まわりの調整値。モードごとの値は <see cref="GameModeConfig"/>、
    /// アイテムごとの値は各 <see cref="ItemDefinition"/> にある。
    ///
    /// <para>実体は Resources/BabelTuning.asset。どのシーン（ロビー・ゲーム・テスト）からも参照でき、
    /// 値は使うたびに読むので再生中に変えてもすぐ反映される。編集は「Babel/Tuning」ウィンドウから。</para>
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Tuning", fileName = "BabelTuning")]
    public class BabelTuning : ScriptableObject
    {
        public const string k_ResourcePath = "BabelTuning";

        [Header("PC: 移動")]
        [Tooltip("歩く速さ (m/s)")]
        [Min(0f)] public float moveSpeed = 3f;
        [Tooltip("ジャンプの初速 (m/s)。高さ ≒ 初速² / (2 × 重力)")]
        [Min(0f)] public float jumpSpeed = 7f;
        [Tooltip("重力 (m/s²)")]
        [Min(0.1f)] public float gravity = 15f;
        [Tooltip("落下速度の上限 (m/s)")]
        [Min(0.1f)] public float maxFallSpeed = 10f;
        [Tooltip("接地中に下へ押し付ける速さ (m/s)。小さすぎると坂で浮く")]
        [Min(0f)] public float groundStickSpeed = 2f;
        [Tooltip("空中ジャンプの回数（2 段ジャンプなら 1）")]
        [Range(0, 3)] public int airJumps = 1;
        [Tooltip("接地判定が切れても地上ジャンプとみなす猶予 (秒)")]
        [Range(0f, 0.5f)] public float coyoteTime = 0.12f;

        [Header("PC: 視点")]
        [Tooltip("マウス感度")]
        [Min(0f)] public float mouseSensitivity = 0.12f;
        [Tooltip("ゲームパッド右スティックの視点速度")]
        [Min(0f)] public float stickLookSpeed = 6f;
        [Tooltip("見上げ / 見下ろしの限界角 (度)")]
        [Range(10f, 89f)] public float pitchLimit = 60f;
        [Range(40f, 110f)] public float fieldOfView = 70f;

        [Header("PC: 操作・復帰")]
        [Tooltip("「使う」が届く距離 (m)")]
        [Min(0.5f)] public float interactRange = 2.5f;
        [Tooltip("スポーンの高さからこれ以上下に落ちたら必ず復帰 (m)")]
        [Min(1f)] public float killDepthBelowSpawn = 40f;

        [Header("PC: エモート")]
        [Tooltip("エモート中のカメラ位置（体からの相対）")]
        public Vector3 emoteCameraOffset = new Vector3(0f, 0.6f, -2.6f);
        [Tooltip("カメラが寄る / 戻る速さ")]
        [Min(0.1f)] public float emoteCameraLerp = 8f;
        [Tooltip("連打防止の最短間隔 (秒)")]
        [Min(0f)] public float emoteCooldown = 0.3f;
        [Tooltip("移動キーでエモートを止める")]
        public bool emoteCancelOnMove = true;

        [Header("VR: 配置操作")]
        [Tooltip("プレビューを出す最短 / 最長 / 最初の距離 (m)")]
        [Min(0.2f)] public float placeMinDistance = 1f;
        [Min(1f)] public float placeMaxDistance = 25f;
        [Min(0.2f)] public float placeDefaultDistance = 6f;
        [Tooltip("スティック上下で距離を変える速さ (m/s)")]
        [Min(0f)] public float placeDistanceSpeed = 6f;
        [Tooltip("レイが地形に当たる最大距離 (m)")]
        [Min(1f)] public float placeMaxRayDistance = 40f;
        [Tooltip("スティックを倒したとみなす量（回転）")]
        [Range(0.3f, 0.95f)] public float stickRotateThreshold = 0.7f;

        [Header("VR: 腰のインベントリ")]
        [Tooltip("体の中心からカプセルまでの距離 (m)")]
        [Min(0.1f)] public float inventoryRadius = 0.42f;
        [Tooltip("頭の高さに対する腰の高さの割合")]
        [Range(0.2f, 1f)] public float inventoryWaistRatio = 0.58f;
        [Tooltip("両端の角度（正面からの度数）。90 で真横まで")]
        [Range(10f, 180f)] public float inventoryArcHalfAngle = 80f;
        [Min(0.02f)] public float capsuleSize = 0.13f;
        [Min(0.01f)] public float miniatureSize = 0.08f;
        [Tooltip("体の向きが頭の向きに追いつく速さ")]
        [Min(0.1f)] public float inventoryYawFollow = 4f;

        [Header("VR: 表示")]
        [Min(0.3f)] public float statusDistance = 1.1f;
        public float statusDown = 0.45f;
        [Min(0.1f)] public float statusFollowSpeed = 3f;
        [Min(0.05f)] public float statusFontSize = 0.32f;

        [Header("お知らせ")]
        [Tooltip("お知らせを出しておく秒数（PC / VR 共通）")]
        [Min(0.5f)] public float messageSeconds = 4f;

        [Header("配置判定")]
        [Tooltip("接していても重なりとみなさない余白 (m)")]
        [Range(0f, 0.3f)] public float placementTouchMargin = 0.05f;
        [Tooltip("PC プレイヤーを近似するカプセルの半径・高さ (m)")]
        [Min(0.1f)] public float playerRadius = 0.45f;
        [Min(0.5f)] public float playerHeight = 1.9f;

        [Header("せり上がる床: 見た目と猶予")]
        public Color risingFloorColor = new Color(1f, 0.35f, 0.1f, 0.55f);
        [Min(10f)] public float risingFloorVisualSize = 300f;
        [Tooltip("開始・リトライ直後に当たり判定をしない秒数")]
        [Min(0f)] public float risingFloorGrace = 2f;
        [Tooltip("HUD の色を変える距離（注意 / 危険, m）")]
        public float risingFloorWarnDistance = 10f;
        public float risingFloorDangerDistance = 5f;

        static BabelTuning s_Current;

        /// <summary>Resources から読む。無ければ既定値（エディタで生成前でも動くように）。</summary>
        public static BabelTuning Current
        {
            get
            {
                if (s_Current != null) return s_Current;
                s_Current = Resources.Load<BabelTuning>(k_ResourcePath);
                if (s_Current == null)
                {
                    s_Current = CreateInstance<BabelTuning>();
                    s_Current.hideFlags = HideFlags.DontSave;
                }
                return s_Current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Current = null;
    }
}
