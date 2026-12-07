using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 形のデータ（<see cref="PieceLayout"/>）から実物を組み立てる。
    /// 当たり判定と見た目は必ず別のオブジェクトにする（"Collision" と "Visual"）。見た目は <see cref="PieceSkin"/> から決めるので、
    /// 見た目を差し替えても当たり判定は変わらない。visualOnly なら見た目だけ（ミニチュア・配置プレビュー用）。
    /// </summary>
    public static class PieceAssembler
    {
        static Mesh s_Cube, s_Cylinder;

        static Mesh PrimitiveMesh(PartShape shape)
        {
            if (shape == PartShape.Box && s_Cube != null) return s_Cube;
            if (shape == PartShape.Cylinder && s_Cylinder != null) return s_Cylinder;
            var tmp = GameObject.CreatePrimitive(shape == PartShape.Box ? PrimitiveType.Cube : PrimitiveType.Cylinder);
            var mesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);
            if (shape == PartShape.Box) s_Cube = mesh; else s_Cylinder = mesh;
            return mesh;
        }

        public static GameObject Build(PieceLayout layout, PieceSkin skin, Transform parent, bool visualOnly, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var visualRoot = new GameObject("Visual").transform;
            visualRoot.SetParent(root.transform, false);
            Transform collisionRoot = null;
            if (!visualOnly)
            {
                collisionRoot = new GameObject("Collision").transform;
                collisionRoot.SetParent(root.transform, false);
            }

            // まとめて仕掛けを付ける部品（崩れる床・回る板など）は、当たり判定と見た目を同じまとまりの下に置く。
            // まとまりの原点は仕掛けの中心（pivot）で、部品の位置はそこからの相対にする
            var groupRoots = new Dictionary<int, Transform>();
            Transform GroupRoot(int group)
            {
                if (groupRoots.TryGetValue(group, out var t)) return t;
                t = new GameObject($"Group{group}").transform;
                t.SetParent(root.transform, false);
                if (layout.groups.TryGetValue(group, out var gb)) t.SetLocalPositionAndRotation(gb.pivot, Quaternion.Euler(0f, gb.yaw, 0f));
                groupRoots[group] = t;
                return t;
            }
            Vector3 Pivot(int group) => group != 0 && layout.groups.TryGetValue(group, out var gb) ? gb.pivot : Vector3.zero;
            Quaternion InvYaw(int group) => group != 0 && layout.groups.TryGetValue(group, out var gb) ? Quaternion.Euler(0f, -gb.yaw, 0f) : Quaternion.identity;
            // 見た目だけを作るとき、この画面のロールに見せないまとまり（VR にだけ見える足場など）は作らない
            bool Hidden(int group) => visualOnly && group != 0 && layout.groups.TryGetValue(group, out var gb) && gb.roleOnly && gb.visibleTo != RoleResolver.Current;

            int index = 0;
            foreach (var p in layout.parts)
            {
                var holder = p.group != 0 ? GroupRoot(p.group) : null;
                var inv = InvYaw(p.group);
                var local = inv * (p.position - Pivot(p.group));
                var localRot = inv * p.rotation;
                if (p.collider && !visualOnly)
                {
                    var col = new GameObject($"{p.role}{index}");
                    col.transform.SetParent(holder != null ? holder : collisionRoot, false);
                    col.transform.SetLocalPositionAndRotation(local, localRot);
                    if (p.shape == PartShape.Box) col.AddComponent<BoxCollider>().size = p.size;
                    else
                    {
                        var cap = col.AddComponent<CapsuleCollider>();
                        cap.radius = p.size.x * 0.5f;
                        cap.height = p.size.y;
                    }
                }
                if (p.visual && !Hidden(p.group))
                {
                    var vp = p;
                    vp.position = local;
                    vp.rotation = localRot;
                    CreateVisual(vp, skin, holder != null ? holder : visualRoot, $"{p.role}{index}");
                }
                index++;
            }

            foreach (var a in layout.anchors)
            {
                if (a.kind == LayoutAnchor.Kind.ZiplineSocket)
                {
                    if (visualOnly) continue;
                    var s = new GameObject($"ZiplineSocket{a.position}");
                    s.transform.SetParent(root.transform, false);
                    s.transform.SetLocalPositionAndRotation(a.position, a.rotation);
                    s.AddComponent<ZiplineSocket>();
                }
                else if (skin != null)
                {
                    foreach (var d in skin.decorations)
                    {
                        if (d == null || d.prefab == null || d.anchorRole != a.role) continue;
                        var deco = Object.Instantiate(d.prefab, visualRoot);
                        deco.transform.SetLocalPositionAndRotation(a.position, a.rotation);
                        foreach (var c in deco.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    }
                }
            }

            if (!visualOnly)
            {
                var respawns = new Dictionary<Vector3, Transform>();
                foreach (var kv in layout.groups)
                {
                    if (!groupRoots.TryGetValue(kv.Key, out var g)) continue;
                    AddBehaviours(g.gameObject, kv.Value, root.transform, respawns);
                }
            }
            return root;
        }

        /// <summary>まとまりに仕掛けを付ける。</summary>
        static void AddBehaviours(GameObject g, GroupBehaviour b, Transform pieceRoot, Dictionary<Vector3, Transform> respawns)
        {
            if (b.crumble)
            {
                var cb = g.AddComponent<CrumblingBlock>();
                cb.delay = b.delay;
            }
            if (b.rotate || b.bob) g.AddComponent<PlatformMotion>();
            if (b.rotate)
            {
                var rp = g.AddComponent<RotatingPlatform>();
                rp.degreesPerSecond = b.degreesPerSecond;
                rp.phase = b.rotatePhase;
            }
            if (b.bob)
            {
                var mp = g.AddComponent<MovingPlatform>();
                mp.mode = MovingPlatform.Mode.PingPong;
                mp.travel = b.travel;
                mp.period = Mathf.Max(0.5f, b.period);
                mp.phase = b.bobPhase;
            }
            if (b.sweep)
            {
                var ls = g.AddComponent<LaserSweep>();
                ls.travel = b.sweepTravel;
                ls.period = Mathf.Max(0.2f, b.sweepPeriod);
                ls.phase = b.sweepPhase;
            }
            if (b.knockback)
            {
                var k = g.AddComponent<PCKnockback>();
                k.center = b.hitCenter;
                k.size = b.hitSize;
                k.alongMotion = b.hitAlongMotion;
                if (b.hitDirection != Vector3.zero) k.direction = b.hitDirection;
            }
            if (b.sensor)
            {
                // 戻す位置ごとに 1 つ（組み合わせの道では、センサーのある部品の入口へ戻す）
                if (!respawns.TryGetValue(b.respawnPoint, out var respawn))
                {
                    respawn = new GameObject(respawns.Count == 0 ? "Respawn" : $"Respawn{respawns.Count}").transform;
                    respawn.SetParent(pieceRoot, false);
                    respawn.SetLocalPositionAndRotation(b.respawnPoint, Quaternion.Euler(0f, b.respawnYaw, 0f));
                    respawns[b.respawnPoint] = respawn;
                }
                var s = g.AddComponent<PCSensor>();
                s.center = b.sensorCenter;
                s.size = b.sensorSize;
                s.respawn = respawn;
            }
            if (b.roleOnly) g.AddComponent<RoleVisibility>().visibleTo = b.visibleTo;
        }

        static void CreateVisual(LayoutPart p, PieceSkin skin, Transform parent, string name)
        {
            var entry = skin != null ? skin.Find(p.role) : null;
            GameObject v;
            if (entry != null && entry.prefab != null)
            {
                // 差し替えの見た目の部品（大きさ 1 の箱に合わせて作ったもの）を部品の大きさに引き伸ばす
                v = Object.Instantiate(entry.prefab, parent);
                foreach (var c in v.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            }
            else
            {
                v = new GameObject();
                v.transform.SetParent(parent, false);
                v.AddComponent<MeshFilter>().sharedMesh = PrimitiveMesh(p.shape);
                var r = v.AddComponent<MeshRenderer>();
                var mat = skin != null ? skin.MaterialFor(p.role) : null;
                if (mat != null) r.sharedMaterial = mat;
            }
            v.name = name;
            v.transform.SetLocalPositionAndRotation(p.position, p.rotation);
            // 円柱のメッシュは高さ 2 なので、y を半分にする
            v.transform.localScale = p.shape == PartShape.Cylinder ? new Vector3(p.size.x, p.size.y * 0.5f, p.size.z) : p.size;
        }
    }
}
