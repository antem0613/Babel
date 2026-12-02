using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 配置中に出す補助のマス目。道の縁を通るグリッドの線を、
    /// ・道の底面の高さの水平な面
    /// ・道の奥側（見ている人から遠い側）に立てた 2 枚の縦の面（高さの目盛り）
    /// に引く。線は配置範囲の中だけに、道のまわり数マス分を描く。VR で細い線がちらつかないよう、幅のある板で描く。
    /// 道のプレビューは <see cref="VisualSettings.TransparentFront"/> で先に描くので、線はプレビューの後ろに隠れる。
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class PlacementGrid : MonoBehaviour
    {
        [Tooltip("道のまわりに何マス描くか")]
        [SerializeField] int m_Cells = 5;
        [Tooltip("縦の面を道の上下に何マス描くか（配置範囲があればその高さまで）")]
        [SerializeField] int m_HeightCells = 6;
        [Tooltip("線の太さ（m）")]
        [SerializeField] float m_LineWidth = 0.008f;
        [Tooltip("面を道から少し離す（m）。道の面とのちらつき防止")]
        [SerializeField] float m_Lift = 0.01f;

        Mesh m_Mesh;
        MeshRenderer m_Renderer;
        int m_LastKey;
        readonly List<Vector3> m_Vertices = new();
        readonly List<int> m_Triangles = new();

        public static PlacementGrid Create()
        {
            var go = new GameObject("Placement Grid");
            go.AddComponent<PlacementIgnore>();
            go.SetActive(false);
            var grid = go.AddComponent<PlacementGrid>();
            var visuals = VisualSettings.Current;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = visuals.GridLines;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            PieceVisualFactory.SetColor(r, visuals.gridColor);
            return grid;
        }

        void Awake()
        {
            m_Renderer = GetComponent<MeshRenderer>();
            m_Mesh = new Mesh { name = "Placement Grid" };
            m_Mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = m_Mesh;
        }

        void OnDestroy()
        {
            if (m_Mesh != null) Destroy(m_Mesh);
        }

        /// <summary>道の見た目の範囲（ワールド）に合わせて線を引く。area があればその中だけ。</summary>
        /// <param name="viewer">見ている人の位置。縦の面はこれから見て道の奥側に立てる</param>
        /// <param name="viewerScale">見る人（VR プレイヤー）の大きさ。線の太さに掛けて、大きくなっても同じ太さに見せる</param>
        public void Show(Bounds piece, float gridSize, Bounds? area, Vector3 viewer, float viewerScale = 1f)
        {
            if (gridSize <= 0f) { Hide(); return; }
            gameObject.SetActive(true);

            // 奥側: 見ている人と反対側の縁
            bool farMaxX = viewer.x < piece.center.x;
            bool farMaxZ = viewer.z < piece.center.z;

            var key = System.HashCode.Combine(Round(piece.min), Round(piece.max), farMaxX, farMaxZ, Mathf.RoundToInt(viewerScale * 100f), gridSize);
            if (key == m_LastKey && m_Vertices.Count > 0) return;
            m_LastKey = key;

            float margin = m_Cells * gridSize;
            float x0 = piece.min.x - margin, x1 = piece.max.x + margin;
            float z0 = piece.min.z - margin, z1 = piece.max.z + margin;
            float y0 = piece.min.y - m_HeightCells * gridSize, y1 = piece.max.y + m_HeightCells * gridSize;
            if (area.HasValue)
            {
                var a = area.Value;
                x0 = Mathf.Max(x0, a.min.x); x1 = Mathf.Min(x1, a.max.x);
                z0 = Mathf.Max(z0, a.min.z); z1 = Mathf.Min(z1, a.max.z);
                y0 = Mathf.Max(y0, a.min.y); y1 = Mathf.Min(y1, a.max.y);
            }

            m_Vertices.Clear();
            m_Triangles.Clear();
            float w = m_LineWidth * viewerScale * 0.5f;
            float lift = m_Lift * viewerScale;

            // 道は gridSize ずつ動くので、道の縁を通る線がそのままマス目になる
            var xs = Lines(piece.min.x, gridSize, x0, x1);
            var zs = Lines(piece.min.z, gridSize, z0, z1);
            var ys = Lines(piece.min.y, gridSize, y0, y1);

            if (x1 > x0 && z1 > z0)
            {
                // 水平な面（道の底面）
                float y = piece.min.y + lift;
                foreach (var x in xs) AddLine(new Vector3(x, y, z0), new Vector3(x, y, z1), Vector3.right * w);
                foreach (var z in zs) AddLine(new Vector3(x0, y, z), new Vector3(x1, y, z), Vector3.forward * w);
            }
            if (y1 > y0)
            {
                // 縦の面 1: x 方向に広がる（z が一定、道の奥の縁）
                if (x1 > x0)
                {
                    float z = farMaxZ ? piece.max.z + lift : piece.min.z - lift;
                    foreach (var x in xs) AddLine(new Vector3(x, y0, z), new Vector3(x, y1, z), Vector3.right * w);
                    foreach (var y in ys) AddLine(new Vector3(x0, y, z), new Vector3(x1, y, z), Vector3.up * w);
                }
                // 縦の面 2: z 方向に広がる（x が一定、道の奥の縁）
                if (z1 > z0)
                {
                    float x = farMaxX ? piece.max.x + lift : piece.min.x - lift;
                    foreach (var z in zs) AddLine(new Vector3(x, y0, z), new Vector3(x, y1, z), Vector3.forward * w);
                    foreach (var y in ys) AddLine(new Vector3(x, y, z0), new Vector3(x, y, z1), Vector3.up * w);
                }
            }

            m_Mesh.Clear();
            m_Mesh.SetVertices(m_Vertices);
            m_Mesh.SetTriangles(m_Triangles, 0);
            m_Mesh.RecalculateBounds();
            m_Renderer.enabled = m_Vertices.Count > 0;
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        /// <summary>through を通り gridSize おきに並ぶ線のうち、[from, to] にあるもの。</summary>
        static List<float> Lines(float through, float gridSize, float from, float to)
        {
            var list = new List<float>();
            if (to < from) return list;
            float offset = Mathf.Repeat(through, gridSize);
            for (float v = Mathf.Ceil((from - offset) / gridSize - 0.001f) * gridSize + offset; v <= to + 0.001f; v += gridSize)
                list.Add(v);
            return list;
        }

        /// <summary>a から b への線を、halfWidth の向きに幅を持たせた板として足す（両面描画のマテリアルで描く）。</summary>
        void AddLine(Vector3 a, Vector3 b, Vector3 halfWidth)
        {
            int i = m_Vertices.Count;
            m_Vertices.Add(a - halfWidth); m_Vertices.Add(b - halfWidth); m_Vertices.Add(b + halfWidth); m_Vertices.Add(a + halfWidth);
            m_Triangles.Add(i); m_Triangles.Add(i + 1); m_Triangles.Add(i + 2);
            m_Triangles.Add(i); m_Triangles.Add(i + 2); m_Triangles.Add(i + 3);
        }

        static Vector3Int Round(Vector3 v) => Vector3Int.RoundToInt(v * 1000f);
    }
}
