using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 部品の役割。見た目（素材・差し替えの部品・装飾）は <see cref="PieceSkin"/> がこの役割ごとに決める。
    /// 形と遊び方は役割だけで決まり、見た目を変えても当たり判定や仕掛けは変わらない。
    /// </summary>
    public enum PartRole
    {
        Floor,
        FloorAlt,
        Step,
        Crumble,
        Edge,
        Pole,
        Button,
        Hazard,
        Decoration,
    }

    public enum PartShape { Box, Cylinder }

    /// <summary>形のデータの 1 部品（箱か円柱）。位置・向きは道のローカル座標。</summary>
    public struct LayoutPart
    {
        public PartRole role;
        public PartShape shape;
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 size;
        /// <summary>当たり判定を持つか。</summary>
        public bool collider;
        /// <summary>見た目を持つか（当たり判定だけの見えない壁などは false）。</summary>
        public bool visual;
        /// <summary>0 以外なら同じ番号の部品をまとめる（崩れる床など、仕掛けをまとめて付ける単位）。</summary>
        public int group;
    }

    /// <summary>
    /// まとめた部品（同じ group 番号の部品）に付ける仕掛け。複数を組み合わせられる（回りながら当たると弾く、など）。
    /// まとまりの原点は <see cref="pivot"/>（回る・上下する中心）。
    /// </summary>
    public struct GroupBehaviour
    {
        public Vector3 pivot;
        /// <summary>まとまりの向き（縦軸のまわりの角度, 度）。組み合わせの道で部品を回して置くときに使う。</summary>
        public float yaw;

        // 崩れる
        public bool crumble;
        public float delay;

        // 縦軸のまわりを回る（角度はネットワーク時刻から計算）
        public bool rotate;
        public float degreesPerSecond;
        public float rotatePhase;

        // 上下（往復）する
        public bool bob;
        public Vector3 travel;
        public float period;
        public float bobPhase;

        // 始点から終点へ一定の速さで動き、終点に着いたら始点に戻って繰り返す（迫ってくるレーザー）
        public bool sweep;
        public Vector3 sweepTravel;
        public float sweepPeriod;
        public float sweepPhase;

        // 当たった PC を弾く（判定の箱はまとまりのローカル座標）
        public bool knockback;
        public Vector3 hitCenter;
        public Vector3 hitSize;
        public bool hitAlongMotion;
        public Vector3 hitDirection;

        // 触れた PC を道のスタートへ戻すセンサー（判定の箱はまとまりのローカル座標、戻す位置は道のローカル座標）
        public bool sensor;
        public Vector3 sensorCenter;
        public Vector3 sensorSize;
        public Vector3 respawnPoint;
        public float respawnYaw;

        // このロールの画面にだけ見せる（null なら全員）
        public bool roleOnly;
        public PlayerRole visibleTo;
    }

    /// <summary>道の上の目印（ジップラインのソケット、装飾を置く場所など）。</summary>
    public struct LayoutAnchor
    {
        public enum Kind { ZiplineSocket, Decoration }
        public Kind kind;
        public PartRole role;
        public Vector3 position;
        public Quaternion rotation;
    }

    /// <summary>組み合わせの道を作った部品 1 つ（どの道のどのパターンを、どこにどの向きで置いたか）。</summary>
    public struct LayoutModule
    {
        public int itemId;
        public int variant;
        /// <summary>部品の入口（床の上面の位置）。</summary>
        public Vector3 entry;
        public float yaw;
        public Bounds bounds;
    }

    /// <summary>入口から出口へ進むときの「次の足場へ移る」1 か所（渡れるかの確認に使う）。</summary>
    public struct Transition
    {
        /// <summary>水平の隙間（m）。0 ならつながっている。</summary>
        public float gap;
        /// <summary>高さの差（m、上りが正）。</summary>
        public float rise;
        /// <summary>天井までの高さ（m）。無ければ +∞。</summary>
        public float headroom;
    }

    /// <summary>形から計算した数値。</summary>
    public struct PieceMetrics
    {
        /// <summary>中心線の長さ（m）。</summary>
        public float length;
        /// <summary>入口から出口までに上る高さ（m）。</summary>
        public float rise;
        public float maxGap;
        public float maxStep;
        public float minWidth;
        public int turns;
        public bool needsRun;
        public bool needsCrouch;
        public bool needsJump;
    }

    /// <summary>
    /// 道 1 つのパターンの形のデータ。パターン番号から計算で作り、外形・難易度・渡れるかはここから求める。
    /// 実物・配置プレビュー・ミニチュアは <see cref="PieceAssembler"/> でこれから組み立てる。
    /// 入口は原点で +Z 向き（床の上面は y = 0.5）。
    /// </summary>
    public class PieceLayout
    {
        public readonly List<LayoutPart> parts = new();
        public readonly Dictionary<int, GroupBehaviour> groups = new();
        public readonly List<LayoutAnchor> anchors = new();
        public readonly List<Transition> transitions = new();
        /// <summary>組み合わせの道なら、つないだ部品（入口から順）。</summary>
        public readonly List<LayoutModule> modules = new();

        public Vector3 exitPosition;
        public float exitYaw;
        public PieceMetrics metrics;
        /// <summary>操作の難しさ（0〜5）。</summary>
        public float execution;
        /// <summary>連携の難しさ（0〜5）。</summary>
        public float coop;
        /// <summary>形の特徴（テスト・表示用。"straight", "turn", "rise" など）。</summary>
        public readonly HashSet<string> tags = new();
        /// <summary>渡れるか（作れなかった・渡れない形なら false）。</summary>
        public bool valid = true;
        public string invalidReason;

        public Bounds bounds;

        /// <summary>難易度（1〜5）。操作と連携の難しい方。</summary>
        public int Difficulty => Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(execution, coop) - 1e-3f), 1, 5);

        /// <summary>登れる道か（入口から出口までに 1m 以上上る）。</summary>
        public bool Climbable => metrics.rise >= 1f;

        public void AddBox(PartRole role, Vector3 center, Vector3 size, Quaternion rotation, bool collider = true, int group = 0)
        {
            parts.Add(new LayoutPart { role = role, shape = PartShape.Box, position = center, rotation = rotation, size = size, collider = collider, visual = true, group = group });
        }

        public void AddCylinder(PartRole role, Vector3 center, float diameter, float height, bool collider = true, int group = 0)
        {
            parts.Add(new LayoutPart { role = role, shape = PartShape.Cylinder, position = center, rotation = Quaternion.identity, size = new Vector3(diameter, height, diameter), collider = collider, visual = true, group = group });
        }

        /// <summary>外形にだけ含める見えない箱（回る板が届く範囲など。当たり判定も見た目も無い）。</summary>
        public void AddBoundsOnly(Vector3 center, Vector3 size)
        {
            parts.Add(new LayoutPart { role = PartRole.Decoration, shape = PartShape.Box, position = center, rotation = Quaternion.identity, size = size, collider = false, visual = false });
        }

        int m_NextGroup = 1;

        /// <summary>新しいまとまりを作り、その番号を返す。</summary>
        public int NewGroup(GroupBehaviour behaviour)
        {
            int g = m_NextGroup++;
            groups[g] = behaviour;
            return g;
        }

        public void AddSocket(Vector3 position, float yaw)
        {
            anchors.Add(new LayoutAnchor { kind = LayoutAnchor.Kind.ZiplineSocket, position = position, rotation = Quaternion.Euler(0f, yaw, 0f) });
        }

        /// <summary>部品の外形から bounds を計算する。</summary>
        public void ComputeBounds()
        {
            bool first = true;
            var b = new Bounds();
            foreach (var p in parts)
            {
                var half = p.size * 0.5f;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
                    var w = p.position + p.rotation * corner;
                    if (first) { b = new Bounds(w, Vector3.zero); first = false; }
                    else b.Encapsulate(w);
                }
            }
            bounds = b;
        }

        public void Invalidate(string reason)
        {
            valid = false;
            invalidReason = reason;
        }
    }
}
