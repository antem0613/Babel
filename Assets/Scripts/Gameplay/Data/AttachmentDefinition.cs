using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 置いた道の上に追加で付けるもの（ロープ、ジップライン、バネ、手すり）。置き方は道と同じだが、
    /// <see cref="anchors"/> のすべての点の真下に支え（道や足場）がないと置けない。
    /// 抽選は道とは別枠（GameRules.attachmentChancePerRefill）。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Attachment", fileName = "Attachment")]
    public class AttachmentDefinition : PathPieceDefinition
    {
        [Tooltip("支えが要る点（ローカル座標、原点基準）。それぞれの真下 supportDistance 以内に支えが要る。")]
        public Vector3[] anchors = { Vector3.zero };

        [Tooltip("支えを探す距離（m）")]
        [Min(0.05f)] public float supportDistance = 0.4f;
    }
}
