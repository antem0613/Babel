using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// ジップライン。手が届く所で「使う」（E）とつかまり、低い方の端へ加速しながら滑る。
    /// 操作はできず、端に着くと滑っていた勢いのまま放り出される（ジャンプで途中で離すこともできる）。
    /// </summary>
    public class PCCable : MonoBehaviour, IInteractable
    {
        static readonly List<PCCable> s_All = new();

        [Tooltip("ケーブルの両端（ローカル）")]
        public Vector3 start = new(0f, 3.5f, -4f);
        public Vector3 end = new(0f, 2f, 4f);
        [Tooltip("手からこの距離（m）以内にケーブルがあれば「使う」でつかまれる。高い方の端の下に立って届くくらい")]
        [Min(0.1f)] public float grabRadius = 2.6f;
        [Tooltip("つかまった直後の速さ（m/s）")]
        [Min(0f)] public float startSpeed = 3f;
        [Tooltip("加速（m/s²）")]
        [Min(0f)] public float acceleration = 6f;
        [Tooltip("最高速（m/s）")]
        [Min(0.1f)] public float speed = 10f;
        [Tooltip("低い方の端のこの距離（m）手前で手を離す（端の柱にぶつからないように）")]
        [Min(0f)] public float releaseBeforeEnd = 0.6f;

        public static IReadOnlyList<PCCable> All => s_All;

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        public Vector3 WorldStart => transform.TransformPoint(start);
        public Vector3 WorldEnd => transform.TransformPoint(end);
        public float Length => Vector3.Distance(WorldStart, WorldEnd);

        public Vector3 PointAt(float t) => Vector3.Lerp(WorldStart, WorldEnd, Mathf.Clamp01(t));

        /// <summary>滑っていく向き（高い方から低い方へ。t が増える向きなら +1）。</summary>
        public float ZipDirection => WorldEnd.y <= WorldStart.y ? 1f : -1f;

        /// <summary>hand に一番近いケーブル上の位置（0〜1）と距離。</summary>
        public float Closest(Vector3 hand, out float distance)
        {
            var a = WorldStart;
            var ab = WorldEnd - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(hand - a, ab) / ab.sqrMagnitude) : 0f;
            distance = Vector3.Distance(hand, a + ab * t);
            return t;
        }

        /// <summary>手が届くケーブルを探す。</summary>
        public static PCCable FindNear(Vector3 hand, out float t)
        {
            PCCable best = null;
            float bestDistance = float.MaxValue;
            t = 0f;
            foreach (var c in s_All)
            {
                if (c == null) continue;
                float ct = c.Closest(hand, out float d);
                if (d > c.grabRadius || d >= bestDistance) continue;
                // 低い方の端ぎりぎりではつかまらない（すぐ離れてしまうため）
                if ((c.ZipDirection > 0 ? 1f - ct : ct) < 0.05f) continue;
                best = c;
                bestDistance = d;
                t = ct;
            }
            return best;
        }

        // ---- 「使う」 ----

        static PCPlayerController LocalPC => PCPlayerController.Local;
        public string Prompt => LocalPC != null && LocalPC.CurrentCable == this ? "ジップラインから手を離す" : "ジップラインにつかまる";
        public bool CanInteract => LocalPC != null && (LocalPC.CurrentCable == this || FindNear(LocalPC.HandPosition, out _) == this);
        public void Interact() => LocalPC?.UseCable(this);

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(WorldStart, WorldEnd);
        }
    }
}
