using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// PC プレイヤーのピン。PC Network Player に付ける。
    /// 所有者が <see cref="PCControls.Ping"/>（既定はマウスの中ボタン / パッドの RB）を押すと、カメラの中央からレイを出し、
    /// 何かに当たればその点、当たらなければレイの届く限界の点にピンを立てる。ピンは全員（VR 側も）に出て、時間で消える。
    /// 自分の体（PC リグと PC アバター）と、トリガーには当たらない。
    /// </summary>
    public class PCPingController : NetworkBehaviour
    {
        [Header("レイ")]
        [Tooltip("レイの届く距離 (m)。何にも当たらなければこの距離の点に立てる")]
        [SerializeField] float m_MaxDistance = 50f;
        [Tooltip("レイが当たるレイヤー")]
        [SerializeField] LayerMask m_RayMask = Physics.DefaultRaycastLayers;
        [Tooltip("連打防止の最短間隔 (秒)")]
        [SerializeField] float m_Cooldown = 0.3f;

        [Header("ピン")]
        [Tooltip("消えるまでの秒数")]
        [SerializeField] float m_Lifetime = 6f;
        [Tooltip("消える前に薄くなっていく秒数")]
        [SerializeField] float m_FadeSeconds = 1f;
        [Tooltip("1 人が同時に立てておける数。超えたら古いものから消す")]
        [SerializeField, Min(1)] int m_MaxPins = 3;
        [SerializeField] Color m_Color = new(1f, 0.82f, 0.2f, 0.9f);
        [Tooltip("ピンの材質（色はコードで入れる。URP の Unlit・半透明を想定）")]
        [SerializeField] Material m_Material;
        [Tooltip("見た目を差し替えるときの Prefab（空なら組み込みの見た目）。上が +Y、原点が当たった点")]
        [SerializeField] GameObject m_MarkerPrefab;
        [Tooltip("この距離より遠いと、遠さに合わせて大きくする (m)")]
        [SerializeField] float m_ReferenceDistance = 6f;
        [Tooltip("遠いときに大きくする上限（倍）")]
        [SerializeField] float m_MaxScale = 12f;

        readonly Queue<PingMarker> m_Pins = new();
        readonly RaycastHit[] m_Hits = new RaycastHit[16];
        float m_NextAllowed;

        /// <summary>このクライアントの PC アバターのピン（PC ロールでなければ null）。</summary>
        public static PCPingController Local { get; private set; }

        /// <summary>ピンが立ったとき（全クライアント）。引数は位置と、何かに当たったか。</summary>
        public event System.Action<Vector3, bool> PinPlaced;

        public float MaxDistance => m_MaxDistance;
        public float Lifetime => m_Lifetime;
        /// <summary>今出ているこのプレイヤーのピン（テスト用）。</summary>
        public IReadOnlyCollection<PingMarker> Pins
        {
            get
            {
                Prune();
                return m_Pins;
            }
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner) Local = this;
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this) Local = null;
            foreach (var p in m_Pins)
                if (p != null) Destroy(p.gameObject);
            m_Pins.Clear();
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner) return;
            if (PCInputRouter.ActionsBlocked || PCEmoteWheel.IsOpen) return;
            if (PCControls.Ping.WasPressedThisFrame()) RequestFromCamera();
        }

        /// <summary>カメラの中央からレイを出してピンを立てる（所有者が呼ぶ）。</summary>
        public bool RequestFromCamera()
        {
            var pc = PCPlayerController.Local;
            var cam = pc != null ? pc.TargetCamera : null;
            if (cam == null) return false;
            return Request(new Ray(cam.transform.position, cam.transform.forward));
        }

        /// <summary><paramref name="ray"/> の先にピンを立てる（所有者が呼ぶ）。</summary>
        public bool Request(Ray ray)
        {
            if (!IsSpawned || !IsOwner) return false;
            if (Time.time < m_NextAllowed) return false;
            m_NextAllowed = Time.time + m_Cooldown;
            bool hit = FindTarget(ray, out var point, out var normal);
            PlacePinRpc(point, normal, hit);
            return true;
        }

        /// <summary>
        /// レイの先の点。自分の体とトリガー以外の何かに当たればその点と面の向き（true）、
        /// 当たらなければ届く限界の点（false）。
        /// </summary>
        public bool FindTarget(Ray ray, out Vector3 point, out Vector3 normal)
        {
            int count = Physics.RaycastNonAlloc(ray, m_Hits, m_MaxDistance, m_RayMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            int bestIndex = -1;
            var rig = PCPlayerController.Local != null ? PCPlayerController.Local.transform : null;
            for (int i = 0; i < count; i++)
            {
                var t = m_Hits[i].collider.transform;
                if (t.IsChildOf(transform) || (rig != null && t.IsChildOf(rig))) continue;
                if (m_Hits[i].distance < best)
                {
                    best = m_Hits[i].distance;
                    bestIndex = i;
                }
            }
            if (bestIndex >= 0)
            {
                point = m_Hits[bestIndex].point;
                normal = m_Hits[bestIndex].normal;
                return true;
            }
            point = ray.origin + ray.direction.normalized * m_MaxDistance;
            normal = Vector3.up;
            return false;
        }

        [Rpc(SendTo.Everyone)]
        void PlacePinRpc(Vector3 point, Vector3 normal, bool onSurface) => PlaceLocal(point, normal, onSurface);

        /// <summary>ネットワークを介さずにピンを出す（テストやプレビュー用）。</summary>
        public PingMarker PlaceLocal(Vector3 point, Vector3 normal, bool onSurface)
        {
            Prune();
            while (m_Pins.Count >= m_MaxPins)
            {
                var old = m_Pins.Dequeue();
                if (old != null) Destroy(old.gameObject);
            }
            var marker = m_MarkerPrefab != null
                ? PingMarker.CreateFromPrefab(m_MarkerPrefab, point, normal, m_Color, m_Lifetime, m_FadeSeconds, m_ReferenceDistance, m_MaxScale)
                : PingMarker.Create(point, normal, onSurface, m_Material, m_Color, m_Lifetime, m_FadeSeconds, m_ReferenceDistance, m_MaxScale);
            m_Pins.Enqueue(marker);
            PinPlaced?.Invoke(point, onSurface);
            return marker;
        }

        /// <summary>時間で消えたものを列から外す。</summary>
        void Prune()
        {
            if (m_Pins.Count == 0) return;
            int n = m_Pins.Count;
            for (int i = 0; i < n; i++)
            {
                var p = m_Pins.Dequeue();
                if (p != null) m_Pins.Enqueue(p);
            }
        }
    }
}
