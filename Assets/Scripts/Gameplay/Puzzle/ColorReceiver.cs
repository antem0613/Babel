using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>VR の色ボタンに反応する入力。Hold は押下状態をそのまま使い、Toggle/Timed は状態を保存する。</summary>
    public class ColorReceiver : PuzzleElement
    {
        public ColorId color = ColorId.Red;
        public SwitchMode mode = SwitchMode.Hold;
        [Min(0.1f)] public float duration = 5f;

        ColorSignalHub m_Hub;

        public override bool IsOn
        {
            get
            {
                if (mode == SwitchMode.Hold)
                    return ColorSignalHub.Instance != null && ColorSignalHub.Instance.IsSpawned && ColorSignalHub.Instance.IsHeld(color);
                return StoredState;
            }
        }

        void OnEnable() => TrySubscribe();

        void Update()
        {
            if (m_Hub == null) TrySubscribe();
        }

        void TrySubscribe()
        {
            if (m_Hub != null || ColorSignalHub.Instance == null) return;
            m_Hub = ColorSignalHub.Instance;
            m_Hub.AuthorityPressed += OnPressed;
        }

        void OnDisable()
        {
            if (m_Hub != null) m_Hub.AuthorityPressed -= OnPressed;
            m_Hub = null;
        }

        void OnPressed(ColorId pressed)
        {
            if (pressed != color) return;
            switch (mode)
            {
                case SwitchMode.Toggle:
                    AuthoritySetStored(!StoredState);
                    break;
                case SwitchMode.Timed:
                    AuthoritySetStored(true, duration);
                    break;
            }
        }
    }
}
