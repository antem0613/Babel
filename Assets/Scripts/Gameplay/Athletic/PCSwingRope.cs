using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 振り子のロープ。手が届く所で「使う」（E）とつかまり、ローカル +Z 方向（前後）に揺れる。
    /// 前後の入力でこいで振れ幅を大きくし、ジャンプ（または もう一度「使う」）で手を離すとその勢いで飛び出す。
    /// ロープの見た目は、つかまっている PC（自分の PC かネットワーク上の PC アバター）の手へ向ける。
    /// </summary>
    public class PCSwingRope : MonoBehaviour, IInteractable
    {
        static readonly List<PCSwingRope> s_All = new();

        [Tooltip("ロープを吊る点（ローカル）")]
        public Vector3 pivot = new(0f, 4.5f, 1.5f);
        [Tooltip("ロープの長さ（m）。吊る点から手まで")]
        [Min(0.5f)] public float length = 2.6f;
        [Tooltip("手からこの距離（m）以内にロープがあれば「使う」でつかまれる")]
        [Min(0.1f)] public float grabRadius = 1.6f;
        [Tooltip("前後の入力でこぐ強さ（rad/s²）")]
        [Min(0f)] public float pumpAcceleration = 2.5f;
        [Tooltip("揺れの減り方（大きいほど早く止まる）")]
        [Min(0f)] public float damping = 0.1f;
        [Tooltip("振れ幅の最大（度）")]
        [Range(10f, 89f)] public float maxAngle = 75f;
        [Tooltip("手を離したときに上へ足す速さ（m/s）")]
        [Min(0f)] public float releaseBoost = 3f;
        [Tooltip("ロープの見た目（吊る点に置き、-Y 方向に伸びるもの）")]
        public Transform visual;

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        public Vector3 WorldPivot => transform.TransformPoint(pivot);
        /// <summary>揺れる向き（水平）。</summary>
        public Vector3 SwingDirection
        {
            get
            {
                var f = transform.forward;
                f.y = 0f;
                return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
            }
        }

        /// <summary>角度 angle（rad、+ で前）のときの手の位置。</summary>
        public Vector3 HandAt(float angle) => WorldPivot + (SwingDirection * Mathf.Sin(angle) - Vector3.up * Mathf.Cos(angle)) * length;

        /// <summary>手からロープ（ぶら下がっている状態）までの距離。手が下の半分の高さにないときは届かない扱い。</summary>
        public float DistanceFrom(Vector3 hand)
        {
            var p = WorldPivot;
            var ab = Vector3.down * length;
            float t = Mathf.Clamp01(Vector3.Dot(hand - p, ab) / ab.sqrMagnitude);
            return t < 0.5f ? float.MaxValue : Vector3.Distance(hand, p + ab * t);
        }

        /// <summary>手が届くロープを探す（一番近いもの）。</summary>
        public static PCSwingRope FindNear(Vector3 hand)
        {
            PCSwingRope best = null;
            float bestDistance = float.MaxValue;
            foreach (var r in s_All)
            {
                if (r == null) continue;
                float d = r.DistanceFrom(hand);
                if (d > r.grabRadius || d >= bestDistance) continue;
                best = r;
                bestDistance = d;
            }
            return best;
        }

        // ---- 「使う」 ----

        static PCPlayerController LocalPC => PCPlayerController.Local;
        public string Prompt => LocalPC != null && LocalPC.CurrentSwing == this ? "ロープから手を離す" : "ロープにつかまる";
        public bool CanInteract => LocalPC != null && (LocalPC.CurrentSwing == this || DistanceFrom(LocalPC.HandPosition) <= grabRadius);
        public void Interact() => LocalPC?.UseSwing(this);

        void LateUpdate()
        {
            if (visual == null) return;
            var p = WorldPivot;
            var toHand = Vector3.down * length;
            var local = PCPlayerController.Local;
            if (local != null && local.IsSwinging) toHand = local.transform.position + Vector3.up * 1.9f - p;
            else
            {
                foreach (var feet in PlacementRules.PCFeetPositions())
                {
                    var d = feet + Vector3.up * 1.9f - p;
                    if (d.y < 0f && Mathf.Abs(d.magnitude - length) < 0.4f && Mathf.Abs(Vector3.Dot(d, transform.right)) < 0.5f)
                    {
                        toHand = d;
                        break;
                    }
                }
            }
            visual.position = p;
            visual.rotation = Quaternion.FromToRotation(Vector3.down, toHand.normalized);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            var p = WorldPivot;
            Gizmos.DrawLine(p, p - Vector3.up * length);
            Gizmos.DrawLine(p, HandAt(maxAngle * Mathf.Deg2Rad));
            Gizmos.DrawLine(p, HandAt(-maxAngle * Mathf.Deg2Rad));
        }
    }
}
