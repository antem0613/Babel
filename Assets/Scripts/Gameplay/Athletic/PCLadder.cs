using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// はしご。範囲の中で前へ進む入力をしている間、PC は重力を受けずに上へ登る。
    /// 壁に付いたはしご（ぬけあなの中など）は、登り切ったら上の足場へ出る。
    /// 単独で立つはしご（<see cref="freeStanding"/>）は前後両側から登れ、足が先端まで来たら、はしごの面の真上に立つ
    /// （面の当たり判定の上端に乗る）。まわりに足場が無くても上に立てる。
    /// </summary>
    public class PCLadder : MonoBehaviour
    {
        static readonly List<PCLadder> s_All = new();

        [Tooltip("登れる範囲（ローカル）。はしごの前後両側に、先端に立った PC の体の中心より高くまで取る")]
        public Vector3 center = new(0f, 2.65f, 0f);
        public Vector3 size = new(1.6f, 5.3f, 2f);
        [Tooltip("登る速さ（m/s）")]
        [Min(0.1f)] public float climbSpeed = 2.5f;
        [Tooltip("壁に立てかけない単独のはしご。前後両側（ローカル z = 0 の面の両側）から登れて、登り切ると先端の上に立つ")]
        public bool freeStanding;
        [Tooltip("単独のはしごで、先端に立つ高さ（ローカル、はしごの面の当たり判定の上端）")]
        public float topHeight = 4f;
        [Tooltip("先端に乗ったときに立つ位置の、はしごの中心からの横のずれの上限（m）")]
        [Min(0f)] public float topHalfWidth = 0.3f;

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        /// <summary>
        /// 進む向き（ワールド）がはしごの面へ向かっているか。前後どちらの側でも、面に向かって進むときだけ登る
        /// （先端から外へ歩いて降りるときに、また登り始めない）。
        /// </summary>
        public bool IsMovingToward(Vector3 position, Vector3 move)
        {
            move.y = 0f;
            if (move.sqrMagnitude < 1e-6f) return false;
            float z = transform.InverseTransformPoint(position).z;
            if (Mathf.Abs(z) < 0.05f) return true;
            var toward = transform.forward * -Mathf.Sign(z);
            toward.y = 0f;
            return Vector3.Dot(move.normalized, toward.normalized) > 0.3f;
        }

        /// <summary>足（feet、ワールド）が先端の高さまで来たか。</summary>
        public bool ReachedTop(Vector3 feet) => transform.InverseTransformPoint(feet).y >= topHeight - 0.02f;

        /// <summary>登り切ったときに立つ位置（はしごの面の真上）。</summary>
        public Vector3 TopPoint(Vector3 feet)
        {
            var local = transform.InverseTransformPoint(feet);
            return transform.TransformPoint(new Vector3(Mathf.Clamp(local.x, -topHalfWidth, topHalfWidth), topHeight + 0.02f, 0f));
        }

        public bool Contains(Vector3 worldPoint)
        {
            var local = transform.InverseTransformPoint(worldPoint) - center;
            var half = size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        /// <summary>point（PC の体の中心）が入っているはしご。無ければ null。</summary>
        public static PCLadder Find(Vector3 point)
        {
            foreach (var l in s_All)
                if (l != null && l.Contains(point)) return l;
            return null;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.6f, 1f, 0.4f, 0.5f);
            Gizmos.DrawWireCube(center, size);
        }
    }
}
