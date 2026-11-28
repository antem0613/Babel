using System;
using Unity.Netcode;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// VR の色ボタンの押下状態を全員に配る。押している間の状態は <see cref="HeldMask"/>、
    /// 押した瞬間のイベントは権限者側でだけ <see cref="AuthorityPressed"/> として発火する（トグル系パズル用）。
    /// </summary>
    public class ColorSignalHub : NetworkBehaviour
    {
        public static ColorSignalHub Instance { get; private set; }

        readonly NetworkVariable<byte> m_HeldMask = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>権限者側でのみ発火。押された色。</summary>
        public event Action<ColorId> AuthorityPressed;

        /// <summary>全クライアントで発火。押下状態が変わったとき。</summary>
        public event Action<byte> HeldMaskChanged;

        public byte HeldMask => m_HeldMask.Value;

        public bool IsHeld(ColorId color) => (m_HeldMask.Value & color.Bit()) != 0;

        void Awake()
        {
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            m_HeldMask.OnValueChanged += OnMaskChanged;
        }

        public override void OnNetworkDespawn()
        {
            m_HeldMask.OnValueChanged -= OnMaskChanged;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        void OnMaskChanged(byte previous, byte current) => HeldMaskChanged?.Invoke(current);

        /// <summary>VR プレイヤーから呼ぶ。</summary>
        public void SetHeld(ColorId color, bool held)
        {
            if (!IsSpawned) return;
            SetColorHeldRpc(color, held, false);
        }

        /// <summary>テスト用。ロール検証を飛ばして色ボタンを押す。</summary>
        public void DebugSetHeld(ColorId color, bool held)
        {
            if (!IsSpawned || !DebugFlags.Enabled) return;
            SetColorHeldRpc(color, held, true);
        }

        [Rpc(SendTo.Owner)]
        void SetColorHeldRpc(ColorId color, bool held, bool debug, RpcParams rpcParams = default)
        {
            if (debug ? !DebugFlags.Enabled : !GameAuthority.SenderIs(rpcParams.Receive.SenderClientId, PlayerRole.VR))
                return;

            byte mask = m_HeldMask.Value;
            bool wasHeld = (mask & color.Bit()) != 0;
            if (held) mask |= color.Bit();
            else mask &= (byte)~color.Bit();
            m_HeldMask.Value = mask;

            if (held && !wasHeld) AuthorityPressed?.Invoke(color);
        }

        /// <summary>権限者用。VR が切断したときなどに押しっぱなしを解除する。</summary>
        public void AuthorityReleaseAll()
        {
            if (IsOwner) m_HeldMask.Value = 0;
        }
    }
}
