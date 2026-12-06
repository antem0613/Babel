using UnityEngine;
using UnityEngine.InputSystem;

namespace Babel.Gameplay
{
    /// <summary>
    /// 画面中央の先にある <see cref="IInteractable"/> を探し、「使う」(既定は E / ゲームパッド West。設定画面で変えられる) で使う。
    /// 狙っているものが無ければ、手の届く所にあるロープ・ジップライン（つかまっていればそれ）を使う。
    /// </summary>
    public class PCInteractor : MonoBehaviour
    {
        [SerializeField] float m_Range = 2.5f;

        PCPlayerController m_Controller;
        static readonly RaycastHit[] s_Hits = new RaycastHit[8];

        public IInteractable Current { get; private set; }

        void Awake()
        {
            TryGetComponent(out m_Controller);
        }

        void OnEnable() => PCControls.Interact.performed += OnInteract;
        void OnDisable() => PCControls.Interact.performed -= OnInteract;

        void OnInteract(InputAction.CallbackContext ctx)
        {
            if (!PCInputRouter.ActionsBlocked) TryInteract();
        }

        void Update()
        {
            Current = null;
            var cam = m_Controller != null ? m_Controller.TargetCamera : Camera.main;
            if (cam == null) return;

            var ray = new Ray(cam.transform.position, cam.transform.forward);
            int n = Physics.RaycastNonAlloc(ray, s_Hits, m_Range, ~0, QueryTriggerInteraction.Collide);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = s_Hits[i];
                if (h.collider == null || h.collider.gameObject == gameObject) continue;
                var interactable = h.collider.GetComponentInParent<IInteractable>();
                if (interactable == null || !interactable.CanInteract || h.distance >= best) continue;
                best = h.distance;
                Current = interactable;
            }
            if (Current == null && m_Controller != null) Current = NearbyGrab();
        }

        IInteractable NearbyGrab()
        {
            if (m_Controller.CurrentSwing != null) return m_Controller.CurrentSwing;
            if (m_Controller.CurrentCable != null) return m_Controller.CurrentCable;
            var hand = m_Controller.HandPosition;
            var rope = PCSwingRope.FindNear(hand);
            if (rope != null) return rope;
            return PCCable.FindNear(hand, out _);
        }

        public void TryInteract()
        {
            if (m_Controller != null && !m_Controller.canMove) return;
            Current?.Interact();
        }
    }
}
