using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 配置中に出す補助のマス目。置こうとしている道の底面の高さに、道の縁に合うグリッドの線を引く。
    /// 線は配置範囲の中だけに、道のまわり数マス分を描く。VR で細い線がちらつかないよう、幅のある板で描く。
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class PlacementGrid : MonoBehaviour
    {
        [Tooltip("道のまわりに何マス描くか")]
        [SerializeField] int m_Cells = 5;
        [Tooltip("線の太さ（m）")]
        [SerializeField] float m_LineWidth = 0.015f;
        [Tooltip("道の底面から少し浮かせる（m）。地面とのちらつき防止")]
        [SerializeField] float m_Lift = 0.01f;

        Mesh m_Mesh;
        MeshRenderer m_Renderer;
        Vector4 m_LastKey = new(float.NaN, 0, 0, 0);
        readonly List<Vector3> m_Vertices = new();
        readonly List<int> m_Triangles = new();

        public static PlacementGrid Create()
        {
            var go = new GameObject("Placement Grid");
            go.AddComponent<PlacementIgnore>();
            go.SetActive(false);
            var grid = go.AddComponent<PlacementGrid>();
            var visuals = VisualSettings.Current;
            go.GetComponent<MeshRenderer>().sharedMaterial = visuals.Transparent;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            PieceVisualFactory.SetColor(go.GetComponent<MeshRenderer>(), visuals.gridColor);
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
        /// <param name="viewerScale">見る人（VR プレイヤー）の大きさ。線の太さに掛けて、大きくなっても同じ太さに見せる</param>
        public void Show(Bounds piece, float gridSize, Bounds? area, float viewerScale = 1f)
        {
            if (gridSize <= 0f) { Hide(); return; }
            gameObject.SetActive(true);

            // 道は gridSize ずつ動くので、道の縁を通る線がそのままマス目になる
            float y = piece.min.y + m_Lift;
            float ox = Mathf.Repeat(piece.min.x, gridSize);
            float oz = Mathf.Repeat(piece.min.z, gridSize);
            var key = new Vector4(Round(piece.min.x), Round(piece.min.z), Round(y), Round(piece.size.x + piece.size.z * 1000f + viewerScale * 1e6f));
            if (key == m_LastKey) return;
            m_LastKey = key;

            float margin = m_Cells * gridSize;
            float x0 = piece.min.x - margin, x1 = piece.max.x + margin;
            float z0 = piece.min.z - margin, z1 = piece.max.z + margin;
            if (area.HasValue)
            {
                var a = area.Value;
                x0 = Mathf.Max(x0, a.min.x); x1 = Mathf.Min(x1, a.max.x);
                z0 = Mathf.Max(z0, a.min.z); z1 = Mathf.Min(z1, a.max.z);
            }

            m_Vertices.Clear();
            m_Triangles.Clear();
            if (x1 > x0 && z1 > z0)
            {
                float w = m_LineWidth * viewerScale * 0.5f;
                // z 方向に伸びる線（x が一定）
                for (float x = Mathf.Ceil((x0 - ox) / gridSize - 0.001f) * gridSize + ox; x <= x1 + 0.001f; x += gridSize)
                    AddQuad(new Vector3(x - w, y, z0), new Vector3(x - w, y, z1), new Vector3(x + w, y, z1), new Vector3(x + w, y, z0));
                // x 方向に伸びる線（z が一定）
                for (float z = Mathf.Ceil((z0 - oz) / gridSize - 0.001f) * gridSize + oz; z <= z1 + 0.001f; z += gridSize)
                    AddQuad(new Vector3(x0, y, z - w), new Vector3(x0, y, z + w), new Vector3(x1, y, z + w), new Vector3(x1, y, z - w));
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

        void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = m_Vertices.Count;
            m_Vertices.Add(a); m_Vertices.Add(b); m_Vertices.Add(c); m_Vertices.Add(d);
            // 上から見て時計回り（上を向く面）
            m_Triangles.Add(i); m_Triangles.Add(i + 1); m_Triangles.Add(i + 2);
            m_Triangles.Add(i); m_Triangles.Add(i + 2); m_Triangles.Add(i + 3);
        }

        static float Round(float v) => Mathf.Round(v * 1000f);
    }
}
