using System;
using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 道の見た目の対応表。部品の役割（<see cref="PartRole"/>）ごとに素材と、差し替える見た目の部品、装飾を決める。
    /// 形と遊び方（当たり判定・仕掛け）はここに依存しないので、見た目だけを入れ替えられる。
    /// 今は初期値として、これまでのプリミティブと素材をそのまま使う。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Piece Skin", fileName = "PieceSkin")]
    public class PieceSkin : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public PartRole role;
            [Tooltip("プリミティブ（箱・円柱）に使う素材")]
            public Material material;
            [Tooltip("差し替える見た目の部品（任意）。大きさ 1 の箱に合わせて作り、部品の大きさに引き伸ばして使う")]
            public GameObject prefab;
        }

        [Serializable]
        public class Decoration
        {
            [Tooltip("この役割の目印に置く")]
            public PartRole anchorRole;
            public GameObject prefab;
        }

        public List<Entry> entries = new();
        public List<Decoration> decorations = new();
        [Tooltip("対応が無い役割に使う素材")]
        public Material fallback;

        public Entry Find(PartRole role)
        {
            foreach (var e in entries) if (e != null && e.role == role) return e;
            return null;
        }

        public Material MaterialFor(PartRole role)
        {
            var e = Find(role);
            return e != null && e.material != null ? e.material : fallback;
        }
    }
}
