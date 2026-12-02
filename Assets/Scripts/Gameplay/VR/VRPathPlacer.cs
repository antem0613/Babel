using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace Babel.Gameplay
{
    /// <summary>
    /// VR の配置操作。カプセルを掴んでいる間、掴んでいる手の位置に道のプレビューを出し（底面が手の高さ）、
    /// グリップを離すと確定する。破壊アイテムを掴んでいるときは、手のレイで狙った道を赤く示し、離すと壊す。
    /// 手をカプセルに戻して（またはレイでカプセルを指して）離すと、何もせずカプセルに戻す。
    ///
    /// 操作: グリップ = 掴む / 離す = 確定 / スティック左右 = 90° 回転
    /// </summary>
    public class VRPathPlacer : MonoBehaviour
    {
        enum Mode { None, Place, Destroy }

        [Tooltip("破壊アイテムのレイの長さの上限（m、等倍のとき）")]
        [SerializeField] float m_MaxRayDistance = 40f;

        Mode m_Mode;
        int m_Slot = -1;
        int m_ItemId;
        ItemDefinition m_Item;
        IXRInteractor m_Interactor;
        byte m_RotationStep;
        bool m_StickLatched;
        bool m_Returning;

        GameObject m_Ghost;
        GameObject m_TargetMarker;
        PlacementGrid m_Grid;
        Vector3 m_GhostPosition;
        PlacementResult m_LastResult = PlacementResult.Ok;
        PlacedPieceInstance m_Target;

        InputAction m_LeftStick, m_RightStick;
        readonly List<Behaviour> m_DisabledLocomotion = new();
        static readonly RaycastHit[] s_Hits = new RaycastHit[32];

        public bool IsActive => m_Mode != Mode.None;
        public int ActiveSlot => m_Slot;
        public PlacementResult LastResult => m_LastResult;
        public string CurrentItemName => m_Item != null ? m_Item.displayName : "";
        /// <summary>相手に見せる今のプレビュー。道を掴んでいて、プレビューを出しているときだけ中身がある。</summary>
        public PlacementPreviewState PreviewState =>
            m_Mode == Mode.Place && m_Ghost != null && m_Ghost.activeSelf
                ? new PlacementPreviewState { itemId = m_ItemId, position = m_GhostPosition, rotationStep = m_RotationStep, valid = m_LastResult == PlacementResult.Ok }
                : PlacementPreviewState.None;

        /// <summary>いま離すとカプセルに戻るか（プレビューを隠している）。</summary>
        public bool IsReturning => m_Returning;

        /// <summary>プレイヤーの大きさ。距離はすべて等倍のときの値なので、これを掛けて使う。</summary>
        float Scale => VRPlayerScale.Of(transform);

        /// <summary>ローカルで分かる理由（範囲外など）を通知する。</summary>
        public event System.Action<string> Feedback;

        void Awake()
        {
            m_LeftStick = new InputAction("PlacerLeftStick", InputActionType.Value, "<XRController>{LeftHand}/{Primary2DAxis}");
            m_RightStick = new InputAction("PlacerRightStick", InputActionType.Value, "<XRController>{RightHand}/{Primary2DAxis}");
        }

        void OnEnable()
        {
            m_LeftStick.Enable();
            m_RightStick.Enable();
        }

        void OnDisable()
        {
            m_LeftStick.Disable();
            m_RightStick.Disable();
            Cancel();
        }

        void OnDestroy()
        {
            if (m_Grid != null) Destroy(m_Grid.gameObject);
            m_LeftStick.Dispose();
            m_RightStick.Dispose();
        }

        /// <summary>カプセルを掴んだ。</summary>
        public void Begin(int slot, int itemId, IXRInteractor interactor)
        {
            var game = GameManager.Instance;
            if (game == null || game.Catalog == null) return;
            var item = game.Catalog.Get(itemId);
            if (item == null) return;

            Cancel();
            m_Slot = slot;
            m_ItemId = itemId;
            m_Item = item;
            m_Interactor = interactor;
            m_StickLatched = true; // 掴んだ瞬間のスティック入力で回らないように

            if (item is PathPieceDefinition path && path.prefab != null)
            {
                m_Mode = Mode.Place;
                var visuals = VisualSettings.Current;
                m_Ghost = PieceVisualFactory.CreateStripped(path.prefab, null, $"Ghost {path.displayName}");
                m_Ghost.AddComponent<PlacementIgnore>();
                // マス目より手前に描く（マス目の線がプレビューの上に出ない）
                PieceVisualFactory.ApplyMaterial(m_Ghost, visuals.TransparentFront, visuals.ghostValid);
                if (m_Grid == null) m_Grid = PlacementGrid.Create();
            }
            else if (item is DestroyerDefinition)
            {
                m_Mode = Mode.Destroy;
                var visuals = VisualSettings.Current;
                m_TargetMarker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                m_TargetMarker.name = "Destroy Target";
                Destroy(m_TargetMarker.GetComponent<Collider>());
                m_TargetMarker.AddComponent<PlacementIgnore>();
                PieceVisualFactory.ApplyMaterial(m_TargetMarker, visuals.Transparent, visuals.destroyTarget);
                m_TargetMarker.SetActive(false);
            }
            else
            {
                m_Mode = Mode.None;
                return;
            }

            SetLocomotionEnabled(false);
        }

        /// <summary>手がカプセルに戻っているか。戻っている間はプレビューを隠し、離すとカプセルに戻す。</summary>
        public void SetReturning(bool returning) => m_Returning = returning && m_Mode != Mode.None;

        /// <summary>カプセルを離した。カプセルに戻すか、取り消されたのでなければ確定する。</summary>
        /// <param name="canceled">掴みが操作以外の理由で終わった（コントローラーを見失った等）</param>
        public void Release(int slot, bool canceled)
        {
            if (slot != m_Slot || m_Mode == Mode.None) return;
            if (canceled) { Cancel(); return; }
            if (m_Returning)
            {
                Haptic(0.15f, 0.04f);
                Cancel();
                return;
            }
            Confirm();
            Cancel();
        }

        /// <summary>レイがコライダーを指しているか。</summary>
        public bool IsAimingAt(Collider collider, float maxDistance)
        {
            if (collider == null || m_Mode == Mode.None) return false;
            GetRay(out var origin, out var direction);
            return collider.Raycast(new Ray(origin, direction), out _, maxDistance);
        }

        public void Cancel()
        {
            m_Mode = Mode.None;
            m_Slot = -1;
            m_Item = null;
            m_Interactor = null;
            m_Target = null;
            m_Returning = false;
            if (m_Ghost != null) Destroy(m_Ghost);
            if (m_TargetMarker != null) Destroy(m_TargetMarker);
            if (m_Grid != null) m_Grid.Hide();
            m_Ghost = null;
            m_TargetMarker = null;
            SetLocomotionEnabled(true);
        }

        /// <summary>確定する。置けない・壊せないときは理由を知らせる。</summary>
        void Confirm()
        {
            var inventory = VRInventory.Instance;
            if (inventory == null) return;

            if (m_Mode == Mode.Place)
            {
                if (m_LastResult != PlacementResult.Ok)
                {
                    Feedback?.Invoke(m_LastResult.ToJapanese());
                    Haptic(0.6f, 0.15f);
                    return;
                }
                inventory.RequestPlace(m_Slot, m_ItemId, m_GhostPosition, m_RotationStep);
                Haptic(0.3f, 0.08f);
            }
            else if (m_Mode == Mode.Destroy)
            {
                if (m_Target == null)
                {
                    Feedback?.Invoke(PlacementResult.InvalidTarget.ToJapanese());
                    Haptic(0.6f, 0.15f);
                    return;
                }
                inventory.RequestDestroy(m_Slot, m_ItemId, m_Target.Uid);
                Haptic(0.5f, 0.12f);
            }
        }

        void Update()
        {
            if (m_Mode == Mode.None) return;

            // 掴んでいたスロットの中身が変わった（他の要求で消費された等）なら終わる
            var inventory = VRInventory.Instance;
            if (inventory == null || m_Slot >= inventory.Count || inventory[m_Slot] != m_ItemId || m_Interactor == null)
            {
                Cancel();
                return;
            }

            GetRay(out var origin, out var direction);
            ReadStick();

            if (m_Ghost != null) m_Ghost.SetActive(!m_Returning);
            if (m_Returning && m_Grid != null) m_Grid.Hide();
            if (m_Returning)
            {
                if (m_TargetMarker != null) m_TargetMarker.SetActive(false);
                m_Target = null;
                return;
            }

            if (m_Mode == Mode.Place) UpdatePlace(HandPosition());
            else UpdateDestroy(origin, direction);
        }

        /// <summary>掴んでいる手（インタラクター）の位置。</summary>
        Vector3 HandPosition() => m_Interactor != null && m_Interactor.transform != null ? m_Interactor.transform.position : transform.position;

        void GetRay(out Vector3 origin, out Vector3 direction)
        {
            Transform t = null;
            if (m_Interactor is IXRRayProvider rayProvider) t = rayProvider.GetOrCreateRayOrigin();
            if (t == null && m_Interactor is Component c) t = c.transform;
            origin = t != null ? t.position : transform.position;
            direction = t != null ? t.forward : transform.forward;
        }

        void ReadStick()
        {
            Vector2 stick = Vector2.zero;
            var handedness = m_Interactor != null ? m_Interactor.handedness : InteractorHandedness.Right;
            stick = handedness == InteractorHandedness.Left ? m_LeftStick.ReadValue<Vector2>() : m_RightStick.ReadValue<Vector2>();

            if (Mathf.Abs(stick.x) > 0.7f)
            {
                if (!m_StickLatched)
                {
                    m_RotationStep = (byte)((m_RotationStep + (stick.x > 0 ? 1 : 3)) % 4);
                    m_StickLatched = true;
                    Haptic(0.15f, 0.04f);
                }
            }
            else if (Mathf.Abs(stick.x) < 0.3f)
            {
                m_StickLatched = false;
            }

        }

        bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, out RaycastHit best)
        {
            int n = Physics.RaycastNonAlloc(origin, direction, s_Hits, maxDistance, ~0, QueryTriggerInteraction.Ignore);
            best = default;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = s_Hits[i];
                if (h.collider == null || PlacementRules.IsIgnored(h.collider) || h.collider is CharacterController) continue;
                if (h.collider.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) continue;
                if (h.distance < bestDistance)
                {
                    bestDistance = h.distance;
                    best = h;
                }
            }
            return bestDistance < float.MaxValue;
        }

        void UpdatePlace(Vector3 hand)
        {
            var game = GameManager.Instance;
            var def = (PathPieceDefinition)m_Item;
            float grid = game != null && game.Rules != null ? game.Rules.gridSize : 0.5f;
            var rotation = PlacementRules.RotationFromStep(m_RotationStep);

            // 道の底面の中心が手の位置に来るように置く（手の上に載せて持っている感じ）
            var b = def.LocalBounds;
            var bottomCenter = rotation * new Vector3(b.center.x, b.min.y, b.center.z);
            m_GhostPosition = PlacementRules.Snap(hand - bottomCenter, grid);
            m_Ghost.transform.SetPositionAndRotation(m_GhostPosition, rotation);

            m_LastResult = game == null || game.State != GameState.Playing
                ? PlacementResult.NotPlaying
                : PlacementRules.Validate(def, m_GhostPosition, rotation);

            var visuals = VisualSettings.Current;
            PieceVisualFactory.SetColor(m_Ghost, m_LastResult == PlacementResult.Ok ? visuals.ghostValid : visuals.ghostInvalid);

            if (m_Grid != null)
            {
                // 配置範囲の外でも出す（範囲の外にいることが分かるように。置けるかどうかはプレビューの色で示す）
                var viewer = Camera.main != null ? Camera.main.transform.position : hand;
                m_Grid.Show(PieceVisualFactory.RendererBounds(m_Ghost), grid, viewer, Scale);
            }
        }

        void UpdateDestroy(Vector3 origin, Vector3 direction)
        {
            float range = (m_Item is DestroyerDefinition d ? d.maxRange : m_MaxRayDistance) * Scale;
            m_Target = Raycast(origin, direction, range, out var hit) ? PlacedPieceInstance.FromCollider(hit.collider) : null;

            if (m_Target == null)
            {
                m_TargetMarker.SetActive(false);
                return;
            }

            var b = m_Target.LocalBounds;
            m_TargetMarker.SetActive(true);
            m_TargetMarker.transform.SetPositionAndRotation(m_Target.transform.TransformPoint(b.center), m_Target.transform.rotation);
            m_TargetMarker.transform.localScale = b.size + Vector3.one * 0.1f;
        }

        void SetLocomotionEnabled(bool enabled)
        {
            if (!enabled)
            {
                m_DisabledLocomotion.Clear();
                var root = GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
                var scope = root != null ? root.gameObject : gameObject;
                // 回転・移動をスティックに割り当てているので、配置中は止める
                foreach (var b in scope.GetComponentsInChildren<SnapTurnProvider>()) Disable(b);
                foreach (var b in scope.GetComponentsInChildren<ContinuousTurnProvider>()) Disable(b);
                foreach (var b in scope.GetComponentsInChildren<ContinuousMoveProvider>()) Disable(b);
            }
            else
            {
                foreach (var b in m_DisabledLocomotion) if (b != null) b.enabled = true;
                m_DisabledLocomotion.Clear();
            }
        }

        void Disable(Behaviour b)
        {
            if (!b.enabled) return;
            b.enabled = false;
            m_DisabledLocomotion.Add(b);
        }

        void Haptic(float amplitude, float duration)
        {
            if (m_Interactor is XRBaseInputInteractor input)
                input.SendHapticImpulse(amplitude, duration);
        }
    }
}
