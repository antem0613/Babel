using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// ジップラインの実体（ゲート 1〜2 本と、つながっていればケーブル）を作る。ワープ（<see cref="WarpDefinition"/>）なら穴 1〜2 個と <see cref="PCWarp"/>。
    /// 置いたジップライン（<see cref="PlacedPieceRegistry"/>）とエディタでの見本（テストシーン）の両方で使う。
    /// </summary>
    public static class ZiplineVisual
    {
        /// <summary>
        /// a にゲートを立て、b があれば b にもゲートを立ててケーブルを張る。ゲートは互いの方を向く（b が無ければ facing の向き）。
        /// </summary>
        public static GameObject Build(Transform parent, ZiplineDefinition def, Vector3 a, Vector3? b, Vector3 facing, string name = "Zipline")
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = a;

            var dir = b.HasValue ? b.Value - a : facing;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            dir.Normalize();

            Gate(root.transform, def, a, Quaternion.LookRotation(dir), "GateA");
            if (!b.HasValue) return root;
            Gate(root.transform, def, b.Value, Quaternion.LookRotation(-dir), "GateB");

            // ワープは 2 つの穴を結ぶだけ（ケーブルは張らない）
            if (def is WarpDefinition warp)
            {
                var w = root.AddComponent<PCWarp>();
                w.a = root.transform.InverseTransformPoint(a);
                w.b = root.transform.InverseTransformPoint(b.Value);
                w.radius = warp.triggerRadius;
                return root;
            }

            var from = a + Vector3.up * def.cableHeight;
            var to = b.Value + Vector3.up * def.cableHeight;
            var line = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            line.name = "Cable";
            Object.DestroyImmediate(line.GetComponent<Collider>());
            line.transform.SetParent(root.transform, false);
            line.transform.position = (from + to) * 0.5f;
            line.transform.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
            line.transform.localScale = new Vector3(0.07f, Vector3.Distance(from, to) * 0.5f, 0.07f);
            if (def.cableMaterial != null) line.GetComponent<Renderer>().sharedMaterial = def.cableMaterial;

            var cable = root.AddComponent<PCCable>();
            cable.start = root.transform.InverseTransformPoint(from);
            cable.end = root.transform.InverseTransformPoint(to);
            cable.startSpeed = def.startSpeed;
            cable.acceleration = def.acceleration;
            cable.speed = def.maxSpeed;
            return root;
        }

        static void Gate(Transform root, ZiplineDefinition def, Vector3 position, Quaternion rotation, string name)
        {
            if (def.prefab == null) return;
            var gate = Object.Instantiate(def.prefab, position, rotation, root);
            gate.name = name;
        }
    }
}
