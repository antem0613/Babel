using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// うそのみち: 2 列に並んだ床の、各段のどちらか 1 枚が「にせもの」（乗るとすぐ消える）。
    /// どれがにせものかは道のパターン番号から決める（無ければ置いた道の uid）。全クライアントでそろい、置くたびに変わる。
    /// にせものには VR にだけ見える印（<see cref="RoleVisibility"/>）を付ける。PC には区別がつかない。
    /// </summary>
    public class FakeTiles : MonoBehaviour, IVariantReceiver
    {
        [Tooltip("段ごとの左右の床（左, 右, 左, 右 ... の順）")]
        public CrumblingBlock[] tiles = new CrumblingBlock[0];
        [Tooltip("床ごとの「にせもの」の印（tiles と同じ順）")]
        public GameObject[] marks = new GameObject[0];
        [Tooltip("本物の床が崩れるまでの秒数（実質崩れない）")]
        public float realDelay = 9999f;
        [Tooltip("にせものが崩れるまでの秒数")]
        public float fakeDelay = 0.15f;

        int m_AppliedSeed = int.MinValue;
        bool m_HasVariant;

        public void ApplyVariant(int variant)
        {
            m_HasVariant = true;
            Apply(variant);
        }

        /// <summary>i 番目の床がにせものか。</summary>
        public bool IsFake(int i) => tiles.Length > i && tiles[i] != null && tiles[i].delay < 1f;

        void Start()
        {
            if (!m_HasVariant) Apply(UidSeed());
        }

        void Update()
        {
            // パターン番号が無いときは uid から（uid は置いた直後に入るので、変わっていたら作り直す）
            if (m_HasVariant) return;
            int seed = UidSeed();
            if (seed != m_AppliedSeed) Apply(seed);
        }

        int UidSeed()
        {
            var host = GetComponent<PuzzleHost>();
            return host != null ? host.Uid : 0;
        }

        void Apply(int seed)
        {
            m_AppliedSeed = seed;
            var rng = new PieceRng(unchecked(seed * 92821 + 17));
            for (int row = 0; row * 2 + 1 < tiles.Length; row++)
            {
                int fake = rng.Range(0, 2);
                for (int side = 0; side < 2; side++)
                {
                    int i = row * 2 + side;
                    bool isFake = side == fake;
                    if (tiles[i] != null)
                    {
                        tiles[i].delay = isFake ? fakeDelay : realDelay;
                        tiles[i].respawn = 3f;
                    }
                    if (i < marks.Length && marks[i] != null)
                    {
                        marks[i].SetActive(isFake);
                        // 見た目だけの複製（プレビュー）ではすべての子が出されるので、本物の印は描かないようにもしておく
                        foreach (var r in marks[i].GetComponentsInChildren<Renderer>(true)) if (!isFake) r.enabled = false;
                    }
                }
            }
        }
    }
}
