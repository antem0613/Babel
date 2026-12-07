using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>道の難しさの種類。</summary>
    public enum PieceStyle
    {
        /// <summary>ただの地形</summary>
        Terrain,
        /// <summary>PC の操作のうまさが要る</summary>
        Athletic,
        /// <summary>PC と VR の協力（ボタン・色）が要る</summary>
        Puzzle,
        /// <summary>両方</summary>
        Both,
        /// <summary>落ちにくくする等の助け</summary>
        Assist,
    }

    public static class PieceStyleText
    {
        public static string ToJapanese(this PieceStyle s) => s switch
        {
            PieceStyle.Terrain => "地形",
            PieceStyle.Athletic => "アスレチック",
            PieceStyle.Puzzle => "パズル",
            PieceStyle.Both => "アスレチック＋パズル",
            PieceStyle.Assist => "助け",
            _ => s.ToString(),
        };
    }

    /// <summary>
    /// 道オブジェクトの定義。<see cref="prefab"/> はネットワーク Prefab ではなく、
    /// 配置リストの同期を受けて各クライアントがローカルに生成する見た目＋当たり判定。
    /// パズル部品（<see cref="PuzzleElement"/>）は prefab の中に置く。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Path Piece", fileName = "PathPiece")]
    public class PathPieceDefinition : ItemDefinition
    {
        public override ItemKind Kind => ItemKind.PathPiece;

        [Tooltip("配置される実体。ルートの原点が設置位置（底面中央を推奨）。")]
        public GameObject prefab;

        [Tooltip("カプセルに入れる縮小モデル。未設定なら prefab を縮小して使う。")]
        public GameObject miniature;

        [Range(1, 5)] public int difficulty = 1;

        [Tooltip("これを置くと上へ登れるか。抽選で「登れる道」の割合（GameRules.climbableShare）をそろえるのに使う。")]
        public bool climbable;

        [Tooltip("何で難しいか。表示と調整用。")]
        public PieceStyle style = PieceStyle.Terrain;

        [Tooltip("VR の色ボタンが必要なパズルを含むか。表示用。")]
        public bool requiresVR;

        [Tooltip("配置判定用の外形（ローカル座標、原点基準）。")]
        public Vector3 boundsCenter = new Vector3(0f, 0.25f, 0f);
        public Vector3 boundsSize = new Vector3(2f, 0.5f, 4f);

        public Bounds LocalBounds => new Bounds(boundsCenter, boundsSize);

        [Tooltip("パターン番号で中身が変わる（色の入れ替え、にせものの配置など）。補充のときにパターン番号を決める")]
        public bool randomizeVariant;

        // ---- パターン番号ごとの形・見た目（固定の道は prefab をそのまま使い、番号は色などの入れ替えにだけ使う） ----

        /// <summary>パターン番号を持つ道か（補充のときに番号を決めるか）。</summary>
        public virtual bool UsesVariant => randomizeVariant;

        /// <summary>パターン番号 variant のときの配置判定用の外形（ローカル）。</summary>
        public virtual Bounds GetBounds(int variant) => LocalBounds;

        /// <summary>パターン番号 variant のときに登れる道か。</summary>
        public virtual bool IsClimbable(int variant) => climbable;

        /// <summary>パターン番号 variant のときの難易度。</summary>
        public virtual int DifficultyOf(int variant)
        {
            // 調整値がパターンで変わる道は、難しい組み合わせなら 1 上がる
            var tuning = prefab != null ? prefab.GetComponent<VariantTuning>() : null;
            return tuning != null && variant != 0 ? Mathf.Clamp(difficulty + tuning.DifficultyOffset(variant), 1, 5) : difficulty;
        }

        /// <summary>抽選で「登れる道」として出せるか / 「登れない道」として出せるか。</summary>
        public virtual bool CanBeClimbable => climbable;
        public virtual bool CanBeFlat => !climbable;

        /// <summary>出せる難易度の最小（抽選の解禁に使う）。</summary>
        public virtual int MinDifficulty => difficulty;

        /// <summary>
        /// 条件に合うパターン番号を選ぶ。climbable は登れる道にしたいか（null ならどちらでも）、maxDifficulty はその高さで許される難易度。
        /// 合うものが無ければ false。
        /// </summary>
        public virtual bool TryPickVariant(PieceRng rng, bool? climbable, int maxDifficulty, out int variant)
        {
            variant = UsesVariant ? rng.NextVariant() : 0;
            if (climbable.HasValue && climbable.Value != this.climbable) return false;
            return DifficultyOf(variant) <= maxDifficulty;
        }

        /// <summary>
        /// 実体を作る。visualOnly なら当たり判定とスクリプトの無い見た目だけ（ミニチュア・配置プレビュー用）。
        /// パターン番号は <see cref="IVariantReceiver"/> を持つ部品（色の入れ替えなど）に渡す。
        /// </summary>
        public virtual GameObject Create(int variant, Transform parent, bool visualOnly, string name)
        {
            if (prefab == null) return null;
            if (visualOnly)
                return PieceVisualFactory.CreateStripped(prefab, parent, name, copy =>
                {
                    ApplyVariant(copy, variant);
                    // ロールごとの見え方（PC にだけ見える半透明の床など）も、この画面のロールで反映しておく
                    foreach (var v in copy.GetComponentsInChildren<RoleVisibility>(true)) v.Apply(RoleResolver.Current);
                });
            var go = Object.Instantiate(prefab, parent);
            go.name = name;
            ApplyVariant(go, variant);
            return go;
        }

        /// <summary>go の中の <see cref="IVariantReceiver"/> にパターン番号を渡す。</summary>
        public static void ApplyVariant(GameObject go, int variant)
        {
            var marker = go.GetComponent<PieceVariant>();
            if (marker == null) marker = go.AddComponent<PieceVariant>();
            marker.variant = variant;
            foreach (var r in go.GetComponentsInChildren<IVariantReceiver>(true)) r.ApplyVariant(variant);
        }
    }
}
