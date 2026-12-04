using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>補給で出すアイテムの種類。</summary>
    public enum SupplyKind
    {
        /// <summary>ふつうの補充と同じ抽選</summary>
        Any,
        /// <summary>登れる道だけ</summary>
        Climbable,
        /// <summary>登れない道（距離を稼ぐ道）だけ</summary>
        Flat,
        /// <summary>追加オブジェクト（ロープ・トランポリン・ジップライン等）だけ</summary>
        Attachment,
    }

    /// <summary>
    /// PC が「使う」と開き、VR のインベントリにアイテムを足す箱（PC が VR を助ける）。1 回だけ開ける。
    /// 同じ道の中に <see cref="group"/> が同じ箱が複数あれば、どれか 1 つしか開けない（えらぶばこ）。
    /// </summary>
    public class SupplyChest : PuzzleElement, IInteractable
    {
        public SupplyKind kind = SupplyKind.Any;
        [Tooltip("足す数")]
        [Min(1)] public int count = 2;
        [Tooltip("0 以外なら、同じ道の中で同じ番号の箱はどれか 1 つしか開けない")]
        public int group;
        public string label = "ほきゅうばこ";
        [Tooltip("開いたときに動かすふた（任意）")]
        public Transform lid;

        Quaternion m_LidClosed;
        bool m_Dimmed;
        bool m_LidCaptured;

        public string Prompt => $"{label}を開ける（VR のアイテム +{count}）";

        public bool CanInteract => Store != null && Store.IsSpawned && !IsOn && !GroupTaken();

        public void Interact()
        {
            if (Store != null) Store.RequestInteract(this);
        }

        bool GroupTaken()
        {
            if (group == 0 || Host == null) return false;
            foreach (var e in Host.Elements)
                if (e is SupplyChest other && other != this && other.group == group && other.IsOn) return true;
            return false;
        }

        public override void AuthorityInteract()
        {
            if (IsOn || GroupTaken()) return;
            var game = GameManager.Instance;
            if (game == null) return;
            AuthoritySetStored(true);
            game.AuthorityGrantItems(count, kind);
        }

        void Update()
        {
            if (lid == null) return;
            if (!m_LidCaptured) { m_LidClosed = lid.localRotation; m_LidCaptured = true; }
            var target = IsOn ? m_LidClosed * Quaternion.Euler(-110f, 0f, 0f) : m_LidClosed;
            lid.localRotation = Quaternion.RotateTowards(lid.localRotation, target, 360f * Time.deltaTime);
            // ほかの箱が開いて開けられなくなったら暗くする
            if (group == 0) return;
            bool dim = GroupTaken() && !IsOn;
            if (dim == m_Dimmed) return;
            m_Dimmed = dim;
            foreach (var r in lid.GetComponentsInChildren<Renderer>())
            {
                if (dim) PieceVisualFactory.SetColor(r, new Color(0.25f, 0.25f, 0.25f));
                else r.SetPropertyBlock(null);
            }
        }
    }
}
