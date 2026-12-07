using System;
using Unity.Netcode;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>VR プレイヤーが掴んでいる道のプレビューの状態（ネットワークで送る）。itemId が 0 なら何も持っていない。</summary>
    public struct PlacementPreviewState : INetworkSerializeByMemcpy, IEquatable<PlacementPreviewState>
    {
        public int itemId;
        public int variant;
        public Vector3 position;
        public byte rotationStep;
        public bool valid;

        public static PlacementPreviewState None => default;

        public bool Equals(PlacementPreviewState o) =>
            itemId == o.itemId && variant == o.variant && position == o.position && rotationStep == o.rotationStep && valid == o.valid;

        public override bool Equals(object obj) => obj is PlacementPreviewState o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(itemId, variant, position, rotationStep, valid);
    }

    /// <summary>
    /// 相手（VR プレイヤー）が掴んでいる道のプレビューを、こちらの画面に出す。マス目は出さない。
    /// 色は VR 側と同じく、置けるなら <see cref="VisualSettings.ghostValid"/>、置けないなら <see cref="VisualSettings.ghostInvalid"/>。
    /// </summary>
    public class RemotePlacementPreview : MonoBehaviour
    {
        GameObject m_Ghost;
        int m_ItemId;
        int m_Variant;

        /// <summary>今出しているプレビュー（テスト用）。</summary>
        public GameObject Ghost => m_Ghost;

        public void Show(PlacementPreviewState state)
        {
            var game = GameManager.Instance;
            var def = state.itemId > 0 && game != null && game.Catalog != null ? game.Catalog.Get(state.itemId) as PathPieceDefinition : null;
            if (def == null) { Clear(); return; }

            var visuals = VisualSettings.Current;
            if (m_Ghost == null || m_ItemId != state.itemId || m_Variant != state.variant)
            {
                Clear();
                m_Ghost = def.Create(state.variant, null, true, $"Remote Ghost {def.displayName}");
                if (m_Ghost == null) return;
                m_Ghost.AddComponent<PlacementIgnore>();
                PieceVisualFactory.ApplyMaterial(m_Ghost, visuals.TransparentFront, visuals.ghostValid);
                m_ItemId = state.itemId;
                m_Variant = state.variant;
            }
            m_Ghost.transform.SetPositionAndRotation(state.position, PlacementRules.RotationFromStep(state.rotationStep));
            PieceVisualFactory.SetColor(m_Ghost, state.valid ? visuals.ghostValid : visuals.ghostInvalid);
        }

        public void Clear()
        {
            if (m_Ghost != null) Destroy(m_Ghost);
            m_Ghost = null;
            m_ItemId = 0;
            m_Variant = 0;
        }

        void OnDestroy() => Clear();
    }
}
