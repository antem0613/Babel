using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>on/off を持つもの（部品、論理ゲート）。出力側の部品はこれを参照して動く。</summary>
    public interface ISignal
    {
        bool IsOn { get; }
    }

    /// <summary>
    /// 状態を <see cref="PuzzleStateStore"/> に持つ入力部品の基底。
    /// 状態を書き換えるのは権限者側だけで、各 Authority* メソッドは権限者でのみ呼ばれる。
    /// </summary>
    public abstract class PuzzleElement : MonoBehaviour, ISignal
    {
        public PuzzleHost Host { get; private set; }
        public int Index { get; private set; } = -1;

        internal void Bind(PuzzleHost host, int index)
        {
            Host = host;
            Index = index;
        }

        protected PuzzleStateStore Store => PuzzleStateStore.Instance;

        protected bool HasStoreAuthority => Store != null && Store.IsSpawned && Store.IsOwner;

        protected bool StoredState => Store != null && Host != null && Store.Get(Host.Uid, Index);

        public virtual bool IsOn => StoredState;

        protected void AuthoritySetStored(bool on, float duration = 0f)
        {
            if (!HasStoreAuthority || Host == null) return;
            double offAt = on && duration > 0f ? Store.NetworkManager.ServerTime.Time + duration : 0;
            Store.AuthoritySet(Host.Uid, Index, on, offAt);
        }

        /// <summary>保存した状態を off に戻す（権限者のみ。ほかの部品からのやり直し用）。</summary>
        public void AuthorityForceOff() => AuthoritySetStored(false);

        /// <summary>PC の「使う」。</summary>
        public virtual void AuthorityInteract() { }

        /// <summary>感圧板の乗り降り。</summary>
        public virtual void AuthorityPlate(bool pressed) { }
    }

    /// <summary>入力部品の切り替え方。</summary>
    public enum SwitchMode
    {
        /// <summary>押している間だけ on（色ボタンのみ）</summary>
        Hold,
        /// <summary>押すたびに切り替え</summary>
        Toggle,
        /// <summary>押すと一定時間 on</summary>
        Timed,
    }
}
