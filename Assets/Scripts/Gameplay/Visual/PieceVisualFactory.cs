using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>道の Prefab から「見た目だけ」の複製（ミニチュア、配置プレビュー）を作る。</summary>
    public static class PieceVisualFactory
    {
        static readonly List<Component> s_Components = new();
        static MaterialPropertyBlock s_Block;

        /// <summary>
        /// 当たり判定やスクリプトを取り除いた複製を作る。非アクティブな親の下で生成するので、
        /// パズル部品の Awake 等は一度も走らない。
        /// </summary>
        public static GameObject CreateStripped(GameObject prefab, Transform parent, string name, System.Action<GameObject> beforeStrip = null)
        {
            var holder = new GameObject("_strip");
            holder.SetActive(false);
            var copy = Object.Instantiate(prefab, holder.transform);
            copy.name = name;
            // スクリプトを外す前に、パターン番号やロールごとの見え方を見た目へ反映しておく
            beforeStrip?.Invoke(copy);

            copy.GetComponentsInChildren(true, s_Components);
            // 依存関係のあるコンポーネントがあるので、後ろ（子・追加順の後）から消す
            for (int i = s_Components.Count - 1; i >= 0; i--)
            {
                var c = s_Components[i];
                if (c == null || c is Transform || c is MeshFilter || c is MeshRenderer || c is SkinnedMeshRenderer) continue;
                Object.DestroyImmediate(c);
            }
            // 1 回では依存で消せなかったものがあれば再試行
            copy.GetComponentsInChildren(true, s_Components);
            foreach (var c in s_Components)
            {
                if (c == null || c is Transform || c is MeshFilter || c is MeshRenderer || c is SkinnedMeshRenderer) continue;
                Object.DestroyImmediate(c);
            }

            copy.transform.SetParent(parent, false);
            Object.Destroy(holder);
            copy.SetActive(true);
            // 非アクティブにしていた子（色ブロックの off 状態など）もプレビューでは見せる
            foreach (Transform t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
            return copy;
        }

        /// <summary>全レンダラーのマテリアルを差し替えて色を付ける。</summary>
        public static void ApplyMaterial(GameObject root, Material material, Color color)
        {
            s_Block ??= new MaterialPropertyBlock();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                r.sharedMaterials = mats;
                SetColor(r, color);
            }
        }

        public static void SetColor(GameObject root, Color color)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) SetColor(r, color);
        }

        public static void SetColor(Renderer r, Color color)
        {
            s_Block ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(s_Block);
            s_Block.SetColor("_BaseColor", color);
            s_Block.SetColor("_Color", color);
            r.SetPropertyBlock(s_Block);
        }

        /// <summary>レンダラー全体の外形（ワールド）。</summary>
        public static Bounds RendererBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        /// <summary>size の立方体に収まるよう縮小し、中心を親の原点に合わせる。</summary>
        public static void FitInside(GameObject go, float size)
        {
            go.transform.localScale = Vector3.one;
            go.transform.localPosition = Vector3.zero;
            var b = RendererBounds(go);
            float max = Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (max <= 0.0001f) return;
            float s = size / max;
            go.transform.localScale = Vector3.one * s;
            var b2 = RendererBounds(go);
            go.transform.position += go.transform.parent.position - b2.center;
        }
    }
}
