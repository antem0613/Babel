using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 道の中心線に沿って床を並べていく道具。入口（原点、+Z 向き、床の上面 y = 0.5）から、
    /// まっすぐ・曲がる・階段・坂を順に足していき、最後の位置と向きが出口になる。
    /// 床は厚さ 0.5 の板（上面が通る面）。
    /// </summary>
    public class PathSpine
    {
        public const float FloorTop = 0.5f;
        public const float Thickness = 0.5f;

        readonly PieceLayout m_Layout;
        public Vector3 position = new(0f, FloorTop, 0f);
        public float yaw;
        public float width;

        /// <summary>床 1 枚ごとの役割とまとまり（崩れる床などに使う）。null なら Floor・まとまり無し。</summary>
        public System.Func<(PartRole role, int group)> tileStyle;

        public PathSpine(PieceLayout layout, float width)
        {
            m_Layout = layout;
            this.width = width;
            m_Layout.metrics.minWidth = width;
        }

        public Quaternion Rotation => Quaternion.Euler(0f, yaw, 0f);
        public Vector3 Forward => Rotation * Vector3.forward;
        public Vector3 Right => Rotation * Vector3.right;

        (PartRole role, int group) Style(PartRole fallback) => tileStyle != null ? tileStyle() : (fallback, 0);

        /// <summary>まっすぐ進む。tile > 0 なら tile の長さごとに床を分ける。</summary>
        public void Straight(float length, PartRole role = PartRole.Floor, float tile = 0f)
        {
            if (length <= 0.01f) return;
            int n = tile > 0f ? Mathf.Max(1, Mathf.RoundToInt(length / tile)) : 1;
            float seg = length / n;
            for (int i = 0; i < n; i++)
            {
                var (r, g) = Style(role);
                var center = position + Forward * (seg * 0.5f) + Vector3.down * (Thickness * 0.5f);
                // 隣の床と隙間ができないよう、ほんの少し重ねる
                m_Layout.AddBox(r, center, new Vector3(width, Thickness, seg * 0.98f), Rotation, true, g);
                position += Forward * seg;
            }
            m_Layout.metrics.length += length;
        }

        /// <summary>
        /// 曲がる。angle は度で、正なら右、負なら左。radius は中心線の曲がりの半径（m）。床は 11.25° ごとの板で近似する。
        /// </summary>
        public void Turn(float angle, float radius, PartRole role = PartRole.Floor)
        {
            float sign = Mathf.Sign(angle);
            float total = Mathf.Abs(angle);
            int n = Mathf.Max(1, Mathf.CeilToInt(total / 11.25f));
            float step = total / n;
            float chord = 2f * radius * Mathf.Sin(step * 0.5f * Mathf.Deg2Rad);
            for (int i = 0; i < n; i++)
            {
                // 弧の 1 区間: 中心 c のまわりを step 度回る
                var center = position + Right * (sign * radius);
                var from = position - center;
                var rot = Quaternion.Euler(0f, sign * step, 0f);
                var to = rot * from;
                var next = center + to;
                var mid = (position + next) * 0.5f + Vector3.down * (Thickness * 0.5f);
                float midYaw = yaw + sign * step * 0.5f;
                var (r, g) = Style(role);
                m_Layout.AddBox(r, mid, new Vector3(width, Thickness, chord * 1.12f), Quaternion.Euler(0f, midYaw, 0f), true, g);
                position = next;
                yaw += sign * step;
            }
            m_Layout.metrics.length += radius * total * Mathf.Deg2Rad;
            m_Layout.metrics.turns++;
        }

        /// <summary>段差 0.25m の階段で rise 上る（踏み面 0.5m）。下りは rise を負に。</summary>
        public void Stairs(float rise, PartRole role = PartRole.Step)
        {
            int steps = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(rise) / 0.25f));
            float dy = rise / steps;
            for (int i = 0; i < steps; i++)
            {
                position += Vector3.up * dy;
                var center = position + Forward * 0.25f + Vector3.down * (Thickness * 0.5f);
                var r = i % 2 == 0 ? role : PartRole.FloorAlt;
                m_Layout.AddBox(r, center, new Vector3(width, Thickness, 0.5f), Rotation);
                position += Forward * 0.5f;
                m_Layout.transitions.Add(new Transition { gap = 0f, rise = Mathf.Abs(dy), headroom = float.PositiveInfinity });
            }
            m_Layout.metrics.length += steps * 0.5f;
            m_Layout.metrics.rise += rise;
        }

        /// <summary>傾き slope 度の坂で rise 上る。</summary>
        public void Ramp(float rise, float slope, PartRole role = PartRole.FloorAlt)
        {
            float run = Mathf.Abs(rise) / Mathf.Tan(slope * Mathf.Deg2Rad);
            float len = Mathf.Sqrt(run * run + rise * rise);
            var start = position;
            var end = position + Forward * run + Vector3.up * rise;
            float pitch = -Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            var rot = Rotation * Quaternion.Euler(pitch, 0f, 0f);
            var center = (start + end) * 0.5f + rot * Vector3.down * (Thickness * 0.5f);
            m_Layout.AddBox(role, center, new Vector3(width, Thickness, len), rot);
            position = end;
            m_Layout.metrics.length += run;
            m_Layout.metrics.rise += rise;
        }

        /// <summary>今の位置の床の上にジップラインのソケットを置く（back だけ戻った位置）。</summary>
        public void Socket(float back = 0f) => m_Layout.AddSocket(position - Forward * back, yaw);

        /// <summary>出口を確定する。</summary>
        public void Finish()
        {
            m_Layout.exitPosition = position;
            m_Layout.exitYaw = yaw;
        }
    }
}
