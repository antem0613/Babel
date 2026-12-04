using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>PC プレイヤーが近づいて「使う」で押すボタン。</summary>
    public interface IInteractable
    {
        string Prompt { get; }
        bool CanInteract { get; }
        void Interact();
    }

    public class PCButton : PuzzleElement, IInteractable
    {
        public SwitchMode mode = SwitchMode.Toggle;
        [Min(0.1f)] public float duration = 5f;
        [Tooltip("{秒} はボタンの時間に置き換わる")]
        public string prompt = "ボタンを押す";

        public string Prompt => prompt.Replace("{秒}", duration.ToString("0.#"));
        public bool CanInteract => Store != null && Store.IsSpawned;

        public void Interact()
        {
            if (Store != null) Store.RequestInteract(this);
        }

        public override void AuthorityInteract()
        {
            if (mode == SwitchMode.Timed) AuthoritySetStored(true, duration);
            else AuthoritySetStored(!StoredState);
        }
    }
}
