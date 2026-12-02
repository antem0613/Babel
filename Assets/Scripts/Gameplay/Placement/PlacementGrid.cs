using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 配置中に出す補助のマス目。道の縁を通るグリッドを、
    /// ・道の底面の高さの水平な面
    /// ・道の奥側（見ている人から遠い側）に立てた 2 枚の縦の面（高さの目盛り）
    /// に描く。各面は 1 枚の板で、線は Babel/PlacementGrid シェーダーがワールド座標から計算する
    /// （交点が濃くならない・道から離れるほど薄くなり端で消える）。範囲は配置範囲の中だけ。
    /// 道のプレビューは <see cref="VisualSettings.TransparentFront"/> で先に描くので、線はプレビューの後ろに隠れる。
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class PlacementGrid : MonoBehaviour
    {
        [Tooltip("道のまわりに何マス描くか（この距離で消える）")]
        [SerializeField] int m_Cells = 5;
        [Tooltip("どこから薄くし始めるか（描く範囲に対する割合）")]
        [SerializeField, Range(0f, 1f)] float m_FadeStartRatio = 0.25f;
        [Tooltip("線の太さ（m）")]
        [SerializeField] float m_LineWidth = 0.008f;
        [Tooltip("面を道から少し離す（m）。道の面とのちらつき防止")]
        [SerializeField] float m_Lift = 0.01f;

        static readonly int k_Color = Shader.PropertyToID("_Color");
        static readonly int k_GridSize = Shader.PropertyToID("_GridSize");
        static readonly int k_LineWidth = Shader.PropertyToID("_LineWidth");
        static readonly int k_Origin = Shader.PropertyToID("_Origin");
        static readonly int k_PieceMin = Shader.PropertyToID("_PieceMin");
        static readonly int k_PieceMax = Shader.PropertyToID("_PieceMax");
        static readonly int k_FadeStart = Shader.PropertyToID("_FadeStart");
        static readonly int k_FadeEnd = Shader.PropertyToID("_FadeEnd");

        Mesh m_Mesh;
        MeshRenderer m_Renderer;
        MaterialPropertyBlock m_Block;
        int m_LastKey;
        readonly Vector3[] m_Vertices = new Vector3[12];
        readonly Vector3[] m_Normals = new Vector3[12];
        static readonly int[] k_Triangles = { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7, 8, 9, 10, 8, 10, 11 };

        public static PlacementGrid Create()
        {
            var go = new GameObject("Placement Grid");
            go.AddComponent<PlacementIgnore>();
            go.SetActive(false);
            var grid = go.AddComponent<PlacementGrid>();
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = VisualSettings.Current.Grid;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (r.sharedMaterial == null) Debug.LogWarning("[PlacementGrid] マス目のマテリアルがありません（GameManager の Visuals > Grid）");
            return grid;
        }

        void Awake()
        {
            m_Renderer = GetComponent<MeshRenderer>();
            m_Block = new MaterialPropertyBlock();
            m_Mesh = new Mesh { name = "Placement Grid" };
            m_Mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = m_Mesh;
        }

        void OnDestroy()
        {
            if (m_Mesh != null) Destroy(m_Mesh);
        }

        /// <summary>道の見た目の範囲（ワールド）に合わせて描く。area があればその中だけ。</summary>
        /// <param name="viewer">見ている人の位置。縦の面はこれから見て道の奥側に立てる</param>
        /// <param name="viewerScale">見る人（VR プレイヤー）の大きさ。線の太さに掛けて、大きくなっても同じ太さに見せる</param>
        public void Show(Bounds piece, float gridSize, Bounds? area, Vector3 viewer, float viewerScale = 1f)
        {
            if (gridSize <= 0f) { Hide(); return; }
            gameObject.SetActive(true);

            // 奥側: 見ている人と反対側の縁
            bool farMaxX = viewer.x < piece.center.x;
            bool farMaxZ = viewer.z < piece.center.z;
            float margin = m_Cells * gridSize;
            float lift = m_Lift * viewerScale;

            var key = System.HashCode.Combine(Round(piece.min), Round(piece.max), farMaxX, farMaxZ, Mathf.RoundToInt(viewerScale * 100f), gridSize, area.HasValue ? Round(area.Value.center) : default);
            if (key != m_LastKey)
            {
                m_LastKey = key;
                float x0 = piece.min.x - margin, x1 = piece.max.x + margin;
                float z0 = piece.min.z - margin, z1 = piece.max.z + margin;
                float y0 = piece.min.y - margin, y1 = piece.max.y + margin;
                if (area.HasValue)
                {
                    var a = area.Value;
                    x0 = Mathf.Max(x0, a.min.x); x1 = Mathf.Min(x1, a.max.x);
                    z0 = Mathf.Max(z0, a.min.z); z1 = Mathf.Min(z1, a.max.z);
                    y0 = Mathf.Max(y0, a.min.y); y1 = Mathf.Min(y1, a.max.y);
                }
                x1 = Mathf.Max(x0, x1); z1 = Mathf.Max(z0, z1); y1 = Mathf.Max(y0, y1);

                // 水平な面（道の底面）
                float y = piece.min.y + lift;
                SetQuad(0, new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), Vector3.up);
                // 縦の面 1: x 方向に広がる（z が一定、道の奥の縁）
                float z = farMaxZ ? piece.max.z + lift : piece.min.z - lift;
                SetQuad(4, new Vector3(x0, y0, z), new Vector3(x0, y1, z), new Vector3(x1, y1, z), new Vector3(x1, y0, z), Vector3.forward);
                // 縦の面 2: z 方向に広がる（x が一定、道の奥の縁）
                float x = farMaxX ? piece.max.x + lift : piece.min.x - lift;
                SetQuad(8, new Vector3(x, y0, z0), new Vector3(x, y1, z0), new Vector3(x, y1, z1), new Vector3(x, y0, z1), Vector3.right);

                m_Mesh.Clear();
                m_Mesh.vertices = m_Vertices;
                m_Mesh.normals = m_Normals;
                m_Mesh.triangles = k_Triangles;
                m_Mesh.RecalculateBounds();
            }

            // 線の位置・薄くする範囲はシェーダーに渡す。道は gridSize ずつ動くので、道の縁を通る線がそのままマス目になる
            m_Renderer.GetPropertyBlock(m_Block);
            m_Block.SetColor(k_Color, VisualSettings.Current.gridColor);
            m_Block.SetFloat(k_GridSize, gridSize);
            m_Block.SetFloat(k_LineWidth, m_LineWidth * viewerScale);
            m_Block.SetVector(k_Origin, piece.min);
            // 縦の面は道の縁から lift だけ離れているので、その分だけ道の範囲を広げてから距離を測る
            m_Block.SetVector(k_PieceMin, piece.min - Vector3.one * (lift * 2f));
            m_Block.SetVector(k_PieceMax, piece.max + Vector3.one * (lift * 2f));
            m_Block.SetFloat(k_FadeStart, margin * m_FadeStartRatio);
            m_Block.SetFloat(k_FadeEnd, margin);
            m_Renderer.SetPropertyBlock(m_Block);
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        void SetQuad(int i, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            m_Vertices[i] = a; m_Vertices[i + 1] = b; m_Vertices[i + 2] = c; m_Vertices[i + 3] = d;
            for (int k = 0; k < 4; k++) m_Normals[i + k] = normal;
        }

        static Vector3Int Round(Vector3 v) => Vector3Int.RoundToInt(v * 1000f);
    }
}
