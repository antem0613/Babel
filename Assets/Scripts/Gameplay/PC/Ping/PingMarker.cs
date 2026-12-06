using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 立てたピン 1 本の見た目。<see cref="PCPingController"/> が作る。
    /// 当たった面には輪を置き、その上に縦の光の柱と、上下にゆれる菱形を出す（何にも当たらなかったときは菱形だけ）。
    /// 遠くでも見えるよう、見ている人のカメラからの距離に合わせて大きくし、最後は薄くなって消える。
    /// 当たり判定は持たない（次のピンのレイを止めないように）。
    /// </summary>
    public class PingMarker : MonoBehaviour
    {
        Renderer[] m_Renderers;
        MaterialPropertyBlock m_Block;
        Transform m_Visual, m_Diamond;
        Color m_Color;
        bool m_OnSurface;
        float m_Born, m_Lifetime, m_FadeSeconds, m_ReferenceDistance, m_MaxScale;

        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int k_Color = Shader.PropertyToID("_Color");

        /// <summary>残りの秒数。</summary>
        public float Remaining => m_Lifetime - (Time.time - m_Born);

        public static PingMarker Create(Vector3 point, Vector3 normal, bool onSurface, Material material, Color color,
            float lifetime, float fadeSeconds, float referenceDistance, float maxScale)
        {
            var go = new GameObject("Ping");
            go.transform.position = point;
            var marker = go.AddComponent<PingMarker>();
            marker.m_OnSurface = onSurface;
            marker.Build(normal, onSurface, material);
            marker.m_Color = color;
            marker.m_Born = Time.time;
            marker.m_Lifetime = Mathf.Max(0.1f, lifetime);
            marker.m_FadeSeconds = Mathf.Clamp(fadeSeconds, 0f, marker.m_Lifetime);
            marker.m_ReferenceDistance = Mathf.Max(0.1f, referenceDistance);
            marker.m_MaxScale = Mathf.Max(1f, maxScale);
            marker.Tick();
            return marker;
        }

        /// <summary>見た目を差し替えたいときの Prefab を使う。Prefab の Renderer に色と透明度を入れる。</summary>
        public static PingMarker CreateFromPrefab(GameObject prefab, Vector3 point, Vector3 normal, Color color,
            float lifetime, float fadeSeconds, float referenceDistance, float maxScale)
        {
            var go = Instantiate(prefab, point, Quaternion.FromToRotation(Vector3.up, normal));
            go.name = "Ping";
            var marker = go.AddComponent<PingMarker>();
            marker.m_Visual = go.transform;
            marker.m_Renderers = go.GetComponentsInChildren<Renderer>(true);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            marker.m_Color = color;
            marker.m_Born = Time.time;
            marker.m_Lifetime = Mathf.Max(0.1f, lifetime);
            marker.m_FadeSeconds = Mathf.Clamp(fadeSeconds, 0f, marker.m_Lifetime);
            marker.m_ReferenceDistance = Mathf.Max(0.1f, referenceDistance);
            marker.m_MaxScale = Mathf.Max(1f, maxScale);
            marker.Tick();
            return marker;
        }

        void Build(Vector3 normal, bool onSurface, Material material)
        {
            // 大きさを変える入れ物。輪だけ面の向きに合わせ、柱と菱形は常に真上へ
            m_Visual = new GameObject("Visual").transform;
            m_Visual.SetParent(transform, false);

            if (onSurface)
            {
                var ring = Part(PrimitiveType.Cylinder, m_Visual, material);
                ring.localScale = new Vector3(0.5f, 0.01f, 0.5f);
                ring.rotation = Quaternion.FromToRotation(Vector3.up, normal);
                ring.position = transform.position + normal * 0.02f;

                var beam = Part(PrimitiveType.Cylinder, m_Visual, material);
                beam.localScale = new Vector3(0.04f, 0.6f, 0.04f);
                beam.localPosition = new Vector3(0f, 0.6f, 0f);
            }

            m_Diamond = Part(PrimitiveType.Cube, m_Visual, material);
            m_Diamond.localScale = new Vector3(0.3f, 0.3f, 0.3f);
            m_Diamond.localRotation = Quaternion.Euler(45f, 0f, 45f);
            m_Diamond.localPosition = new Vector3(0f, onSurface ? 1.35f : 0f, 0f);

            m_Renderers = m_Visual.GetComponentsInChildren<Renderer>(true);
        }

        static Transform Part(PrimitiveType type, Transform parent, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<Renderer>();
            if (material != null) r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        void LateUpdate()
        {
            if (Remaining <= 0f)
            {
                Destroy(gameObject);
                return;
            }
            Tick();
        }

        void Tick()
        {
            float age = Time.time - m_Born;

            // 出たときに少しはねる → 見ている人からの距離で大きさをそろえる
            float pop = age < 0.2f ? Mathf.Lerp(0.3f, 1.15f, age / 0.2f) : age < 0.35f ? Mathf.Lerp(1.15f, 1f, (age - 0.2f) / 0.15f) : 1f;
            var cam = ViewerCamera();
            float distScale = cam != null ? Mathf.Clamp(Vector3.Distance(cam.transform.position, transform.position) / m_ReferenceDistance, 1f, m_MaxScale) : 1f;
            if (m_Visual != null) m_Visual.localScale = Vector3.one * (pop * distScale);

            if (m_Diamond != null)
            {
                m_Diamond.localRotation = Quaternion.Euler(45f, age * 90f, 45f);
                var p = m_Diamond.localPosition;
                p.y = (m_OnSurface ? 1.35f : 0f) + Mathf.Sin(age * 3f) * 0.08f;
                m_Diamond.localPosition = p;
            }

            float remaining = Remaining;
            float alpha = m_FadeSeconds > 0f && remaining < m_FadeSeconds ? remaining / m_FadeSeconds : 1f;
            m_Block ??= new MaterialPropertyBlock();
            var c = m_Color;
            c.a *= alpha;
            foreach (var r in m_Renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(m_Block);
                m_Block.SetColor(k_BaseColor, c);
                m_Block.SetColor(k_Color, c);
                r.SetPropertyBlock(m_Block);
            }
        }

        /// <summary>この画面で見ているカメラ（PC はリグのカメラ、VR はメインカメラ）。</summary>
        static Camera ViewerCamera()
        {
            var pc = PCPlayerController.Local;
            if (pc != null && pc.TargetCamera != null && pc.TargetCamera.isActiveAndEnabled) return pc.TargetCamera;
            return Camera.main;
        }
    }
}
