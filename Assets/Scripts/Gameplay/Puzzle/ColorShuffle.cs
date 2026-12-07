using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 色の付いたギミックの色の組み合わせを、置くたびに入れ替える。
    /// 4 色の並べ替えは道のパターン番号（補充のときに決まる）から決めるので、全クライアントでそろい、置くたびに変わる。
    /// パターン番号が渡されていない（シーンに直接置いた見本など）ときは、置いた道の uid から決める。
    /// 入れ替えるもの: <see cref="ColorReceiver"/> の反応する色、色の素材（実体・半透明・ごく薄い）、<see cref="SignalLamp"/> の点灯色。
    /// 並べ替えなので、「この色だけ」「2 色を同時に」などの関係はそのまま保たれる。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class ColorShuffle : MonoBehaviour, IVariantReceiver
    {
        [Tooltip("色ごとの素材（ColorId の順: 赤, 青, 黄, 緑）")]
        public Material[] solid = new Material[ColorIdExtensions.Count];
        public Material[] ghost = new Material[ColorIdExtensions.Count];
        public Material[] locked = new Material[ColorIdExtensions.Count];

        struct RendererMats
        {
            public Renderer renderer;
            public Material[] original;
        }

        readonly List<(ColorReceiver receiver, ColorId original)> m_Receivers = new();
        readonly List<(SignalLamp lamp, int original)> m_Lamps = new();
        readonly List<RendererMats> m_Renderers = new();
        int m_AppliedSeed = int.MinValue;
        PuzzleHost m_Host;
        bool m_Initialized;
        bool m_HasVariant;

        /// <summary>今の並べ替え（元の色 → 入れ替え後の色）。</summary>
        public ColorId[] Mapping { get; private set; } = { ColorId.Red, ColorId.Blue, ColorId.Yellow, ColorId.Green };

        void Awake() => Init();

        void Init()
        {
            if (m_Initialized) return;
            m_Initialized = true;
            m_Host = GetComponent<PuzzleHost>();
            foreach (var r in GetComponentsInChildren<ColorReceiver>(true)) m_Receivers.Add((r, r.color));
            foreach (var l in GetComponentsInChildren<SignalLamp>(true))
                m_Lamps.Add((l, IndexOfColor(l.onColor)));
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                m_Renderers.Add(new RendererMats { renderer = r, original = r.sharedMaterials });
        }

        void Start() => ApplyIfChanged();

        void Update() => ApplyIfChanged();

        /// <summary>パターン番号で色を決める（実体・プレビューを作るときに呼ばれる）。</summary>
        public void ApplyVariant(int variant)
        {
            Init();
            m_HasVariant = true;
            Apply(variant);
        }

        void ApplyIfChanged()
        {
            if (m_HasVariant) return;
            // uid は置いた直後に入るので、変わっていたら入れ替え直す
            int seed = m_Host != null ? m_Host.Uid : 0;
            if (seed != m_AppliedSeed) Apply(seed);
        }

        /// <summary>seed から 4 色の並べ替えを決めて当てはめる（テストからも呼ぶ）。</summary>
        public void Apply(int seed)
        {
            Init();
            m_AppliedSeed = seed;
            var map = new[] { ColorId.Red, ColorId.Blue, ColorId.Yellow, ColorId.Green };
            var rng = new PieceRng(unchecked(seed * 7349 + 101));
            for (int i = map.Length - 1; i > 0; i--)
            {
                int j = rng.Range(0, i + 1);
                (map[i], map[j]) = (map[j], map[i]);
            }
            Mapping = map;

            foreach (var (receiver, original) in m_Receivers)
                if (receiver != null) receiver.color = map[(int)original];
            foreach (var (lamp, original) in m_Lamps)
                if (lamp != null && original >= 0)
                {
                    lamp.onColor = map[original].ToColor();
                    lamp.Refresh();
                }
            foreach (var rm in m_Renderers)
            {
                if (rm.renderer == null) continue;
                var mats = (Material[])rm.original.Clone();
                bool changed = false;
                for (int k = 0; k < mats.Length; k++)
                {
                    var swapped = Swap(mats[k], map);
                    if (swapped == mats[k]) continue;
                    mats[k] = swapped;
                    changed = true;
                }
                if (changed || rm.renderer.sharedMaterials.Length != mats.Length) rm.renderer.sharedMaterials = mats;
                else if (!SameMaterials(rm.renderer.sharedMaterials, mats)) rm.renderer.sharedMaterials = mats;
            }
        }

        Material Swap(Material m, ColorId[] map)
        {
            if (m == null) return m;
            for (int c = 0; c < ColorIdExtensions.Count; c++)
            {
                if (c < solid.Length && m == solid[c] && solid[(int)map[c]] != null) return solid[(int)map[c]];
                if (c < ghost.Length && m == ghost[c] && ghost[(int)map[c]] != null) return ghost[(int)map[c]];
                if (c < locked.Length && m == locked[c] && locked[(int)map[c]] != null) return locked[(int)map[c]];
            }
            return m;
        }

        static bool SameMaterials(Material[] a, Material[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static int IndexOfColor(Color c)
        {
            for (int i = 0; i < ColorIdExtensions.Count; i++)
            {
                var k = ((ColorId)i).ToColor();
                if (Mathf.Abs(k.r - c.r) < 0.01f && Mathf.Abs(k.g - c.g) < 0.01f && Mathf.Abs(k.b - c.b) < 0.01f) return i;
            }
            return -1;
        }
    }
}
