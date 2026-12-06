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
    /// 操作（どちらの手で掴んでも同じ）: グリップ = 掴む / 離す = 確定 / 右スティック左右 = 90° 回転 /
    /// 右スティック前後 = 掴んでいる物を手のレイの向きに遠ざける・近づける（いちばん近くて手元、
    /// いちばん遠くて VR プレイヤーの中心から <see cref="m_MaxReach"/> まで） /
    /// 左スティック左右 = 腰のカプセルの同じ段の左右の物に持ち替える / 左スティック前後 = 奥・手前の段の物に持ち替える。
    /// 持ち替えはジップラインの 2 本目を持っている間と、行き先に物が無いときはできない。
    /// 持ち替えても、離すときは最初に掴んだカプセルの掴みで判定する
    ///
    /// ジップラインは 2 段階で置く: カプセルを掴んで道のソケットにかざして離すと 1 本目のゲートの場所が決まり、
    /// そのまま 2 本目のゲートがケーブルでつながった状態で手に付いてくる（掴み直さない）。
    /// つなげるソケットにかざしてグリップを握って離すと、両方のゲートとケーブルが置かれる。
    /// 1 本目の場所から長さ・傾きの制限内につなげるソケットが無ければ、その場でゲートだけを置く。
    /// 2 本目を持っている間にカプセルへ手を戻して握って離すと取り消し（アイテムは減らない）。
    /// </summary>
    public class VRPathPlacer : MonoBehaviour
    {
        enum Mode { None, Place, Destroy, ZipA, ZipB }

        [Tooltip("破壊アイテムのレイの長さの上限（m、等倍のとき）")]
        [SerializeField] float m_MaxRayDistance = 40f;

        [Tooltip("掴んでいる物を右スティック前後で動かす速さ（m/秒、等倍のとき）")]
        [SerializeField] float m_PushSpeed = 1.5f;
        [Tooltip("掴んでいる物を遠ざけられる、VR プレイヤー（頭）の真下の軸からの水平距離の上限（m、等倍のとき）")]
        [SerializeField] float m_MaxReach = 1.2f;

        Mode m_Mode;
        int m_Slot = -1;
        int m_GrabbedSlot = -1; // 実際に掴んでいるカプセル（持ち替えても変わらない）
        bool m_SwitchLatched;
        int m_ItemId;
        int m_Variant;
        ItemDefinition m_Item;
        IXRInteractor m_Interactor;
        byte m_RotationStep;
        bool m_StickLatched;
        bool m_Returning;
        float m_Push; // 手からレイの向きに離した距離（等倍の m）

        GameObject m_Ghost;
        GameObject m_TargetMarker;
        PlacementGrid m_Grid;
        Vector3 m_GhostPosition;
        PlacementResult m_LastResult = PlacementResult.Ok;
        PlacedPieceInstance m_Target;

        // ジップライン: 1 つ目のゲートの場所（決めたがまだ送っていない）
        int m_PendingSlot = -1;
        int m_PendingItem;
        SocketRef m_PendingA;
        GameObject m_PendingGhost;
        SocketRef m_ZipTarget;
        bool m_ZipHasTarget;
        GameObject m_ZipLine;

        InputAction m_LeftStick, m_RightStick;
        readonly List<Behaviour> m_DisabledLocomotion = new();
        static readonly RaycastHit[] s_Hits = new RaycastHit[32];

        public bool IsActive => m_Mode != Mode.None;
        public int ActiveSlot => m_Slot;
        /// <summary>手で掴んでいるカプセルの番号。持ち替えると <see cref="ActiveSlot"/> と違うことがある。</summary>
        public int GrabbedSlot => m_GrabbedSlot;
        public PlacementResult LastResult => m_LastResult;
        public string CurrentItemName => m_Item != null ? m_Item.displayName : "";
        /// <summary>相手に見せる今のプレビュー。道を掴んでいて、プレビューを出しているときだけ中身がある。</summary>
        public PlacementPreviewState PreviewState =>
            (m_Mode == Mode.Place || IsZipline) && m_Ghost != null && m_Ghost.activeSelf
                ? new PlacementPreviewState { itemId = m_ItemId, variant = m_Variant, position = m_GhostPosition, rotationStep = m_RotationStep, valid = m_LastResult == PlacementResult.Ok }
                : PlacementPreviewState.None;

        bool IsZipline => m_Mode == Mode.ZipA || m_Mode == Mode.ZipB;

        /// <summary>ジップラインの 1 つ目のゲートの場所を決めて、2 つ目を待っているか。</summary>
        public bool HasPendingZipline => m_PendingSlot >= 0;
        public SocketRef PendingZiplineSocket => m_PendingA;

        /// <summary>ジップラインの吸い付いているソケット（無ければ false）。</summary>
        public bool TryGetZiplineTarget(out SocketRef socket)
        {
            socket = m_ZipTarget;
            return IsZipline && m_ZipHasTarget;
        }

        /// <summary>VR の画面に出す操作の案内（ジップラインのときだけ。ほかは null）。</summary>
        public string Hint => m_Mode switch
        {
            Mode.ZipA => $"{CurrentItemName}: 道のソケットにかざして離すと、1 つ目の場所が決まる",
            Mode.ZipB => $"{CurrentItemName}の 2 つ目: つなげるソケット（範囲内）にかざして、グリップを握って離す / カプセルで握って離すと取り消し",
            _ => null,
        };

        /// <summary>
        /// ジップラインの 2 本目を持っている（カプセルは掴んでいないが、手に付いている）。
        /// この間のカプセルの掴む・離すは無視し、グリップを握って離したら確定する。
        /// </summary>
        public bool IsHoldingZiplineEnd => m_Mode == Mode.ZipB;

        /// <summary>配置に使っている手。</summary>
        public IXRInteractor ActiveInteractor => m_Interactor;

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
            if (game == null || game.Catalog == null || game.Catalog.Get(itemId) == null) return;

            Cancel();
            m_Interactor = interactor;
            m_GrabbedSlot = slot;
            m_StickLatched = true; // 掴んだ瞬間のスティック入力で回らないように
            m_SwitchLatched = true;
            m_Push = 0f;
            if (!Setup(slot, itemId))
            {
                Cancel();
                return;
            }
            SetLocomotionEnabled(false);
        }

        /// <summary>スロットの物を持った状態（プレビュー等）を作る。掴んだときと持ち替えたときに使う。</summary>
        bool Setup(int slot, int itemId)
        {
            var game = GameManager.Instance;
            var item = game != null && game.Catalog != null ? game.Catalog.Get(itemId) : null;
            if (item == null) return false;

            m_Slot = slot;
            m_ItemId = itemId;
            var inv = VRInventory.Instance;
            m_Variant = inv != null && slot >= 0 && slot < inv.Count && inv[slot] == itemId ? inv.VariantAt(slot) : 0;
            m_Item = item;
            var visuals = VisualSettings.Current;

            if (item is ZiplineDefinition zip)
            {
                ClearPendingZipline();
                m_Mode = Mode.ZipA;
                m_Ghost = zip.prefab != null ? PieceVisualFactory.CreateStripped(zip.prefab, null, $"Ghost {zip.displayName}") : new GameObject("Ghost Zipline");
                m_Ghost.AddComponent<PlacementIgnore>();
                PieceVisualFactory.ApplyMaterial(m_Ghost, visuals.TransparentFront, visuals.ghostValid);
            }
            else if (item is PathPieceDefinition path)
            {
                m_Ghost = path.Create(m_Variant, null, true, $"Ghost {path.displayName}");
                if (m_Ghost == null) return false;
                m_Mode = Mode.Place;
                m_Ghost.AddComponent<PlacementIgnore>();
                // マス目より手前に描く（マス目の線がプレビューの上に出ない）
                PieceVisualFactory.ApplyMaterial(m_Ghost, visuals.TransparentFront, visuals.ghostValid);
                if (m_Grid == null) m_Grid = PlacementGrid.Create();
            }
            else if (item is DestroyerDefinition)
            {
                m_Mode = Mode.Destroy;
                m_TargetMarker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                m_TargetMarker.name = "Destroy Target";
                Destroy(m_TargetMarker.GetComponent<Collider>());
                m_TargetMarker.AddComponent<PlacementIgnore>();
                PieceVisualFactory.ApplyMaterial(m_TargetMarker, visuals.Transparent, visuals.destroyTarget);
                m_TargetMarker.SetActive(false);
            }
            else return false;
            return true;
        }

        /// <summary>持ち替えできるか（ジップラインの続きを置いている途中でなく、ほかに物がある）。</summary>
        public bool CanSwitch
        {
            get
            {
                var inv = VRInventory.Instance;
                return m_Mode != Mode.None && m_Mode != Mode.ZipB && m_PendingSlot < 0 && inv != null && inv.Count > 1;
            }
        }

        /// <summary>
        /// 腰のカプセルの並びで隣の物に持ち替える。dx = 同じ段の左右（右が +1）、dy = 段の変更（奥が +1）。
        /// 向き・距離はそのまま。行き先が無ければ何もしない。
        /// </summary>
        public bool Switch(int dx, int dy)
        {
            if (!CanSwitch) return false;
            if (m_View == null && !TryGetComponent(out m_View)) return false;
            var inv = VRInventory.Instance;
            int index = m_View.NeighborSlot(m_Slot, dx, dy, inv.Count);
            if (index < 0 || index == m_Slot) return false;
            int id = inv[index];
            if (id <= 0 || GameManager.Instance.Catalog.Get(id) == null) return false;
            ClearHeldVisuals();
            if (!Setup(index, id))
            {
                Cancel();
                return false;
            }
            Haptic(0.15f, 0.04f);
            return true;
        }

        VRInventoryView m_View;

        /// <summary>手がカプセルに戻っているか。戻っている間はプレビューを隠し、離すとカプセルに戻す。</summary>
        public void SetReturning(bool returning) => m_Returning = returning && m_Mode != Mode.None;

        /// <summary>カプセルを離した。カプセルに戻すか、取り消されたのでなければ確定する。</summary>
        /// <param name="canceled">掴みが操作以外の理由で終わった（コントローラーを見失った等）</param>
        public void Release(int slot, bool canceled)
        {
            // 2 本目を持っている間は、カプセルの掴む・離すではなくグリップの入力で確定する（Update で見る）
            if (m_Mode == Mode.ZipB) return;
            if (slot != m_GrabbedSlot || m_Mode == Mode.None) return;
            if (canceled) { Cancel(); return; }
            if (m_Returning)
            {
                Haptic(0.15f, 0.04f);
                // ジップラインの 2 つ目の途中で戻したら、1 つ目の場所も取り消す
                if (m_Mode == Mode.ZipB) ClearPendingZipline();
                Cancel();
                return;
            }
            Confirm();
            // ジップラインの 1 本目を決めたら、そのまま 2 本目を持った状態へ
            if (m_PendingSlot >= 0 && m_Mode == Mode.ZipA)
            {
                BeginZiplineEnd();
                return;
            }
            Cancel();
        }

        /// <summary>1 本目のゲートの場所を決めたあと、2 本目のゲートをケーブルでつないだまま手に持たせる。</summary>
        void BeginZiplineEnd()
        {
            m_Mode = Mode.ZipB;
            m_Returning = false;
            m_GripArmed = false;
            var visuals = VisualSettings.Current;
            m_ZipLine = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            m_ZipLine.name = "Ghost Zipline Cable";
            Destroy(m_ZipLine.GetComponent<Collider>());
            m_ZipLine.AddComponent<PlacementIgnore>();
            PieceVisualFactory.ApplyMaterial(m_ZipLine, visuals.TransparentFront, visuals.ghostValid);
        }

        bool m_GripArmed;

        /// <summary>2 本目を持っている間のグリップ: 握って離したら確定（カプセルの上なら取り消し）。</summary>
        void UpdateZiplineGrip()
        {
            bool down = m_Interactor is XRBaseInputInteractor input && input.selectInput != null && input.selectInput.ReadIsPerformed();
            if (down) { m_GripArmed = true; return; }
            if (!m_GripArmed) return;
            m_GripArmed = false;
            if (m_Returning)
            {
                Haptic(0.15f, 0.04f);
                ClearPendingZipline();
                Cancel();
                return;
            }
            var inventory = VRInventory.Instance;
            if (inventory == null) return;
            if (!m_ZipHasTarget)
            {
                Feedback?.Invoke("つなげるソケット（長さ・傾きが範囲内）にかざしてください");
                Haptic(0.6f, 0.15f);
                return;
            }
            inventory.RequestPlaceZipline(m_Slot, m_ItemId, m_PendingA, m_ZipTarget);
            ClearPendingZipline();
            Haptic(0.3f, 0.08f);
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
            m_GrabbedSlot = -1;
            m_Item = null;
            m_Interactor = null;
            m_Returning = false;
            m_Push = 0f;
            ClearHeldVisuals();
            SetLocomotionEnabled(true);
        }

        /// <summary>持っている物のプレビュー・狙いの表示を消す。</summary>
        void ClearHeldVisuals()
        {
            m_Target = null;
            if (m_Ghost != null) Destroy(m_Ghost);
            if (m_ZipLine != null) Destroy(m_ZipLine);
            m_ZipHasTarget = false;
            if (m_TargetMarker != null) Destroy(m_TargetMarker);
            if (m_Grid != null) m_Grid.Hide();
            m_Ghost = null;
            m_ZipLine = null;
            m_TargetMarker = null;
        }

        void ClearPendingZipline()
        {
            m_PendingSlot = -1;
            m_PendingItem = 0;
            m_PendingA = default;
            if (m_PendingGhost != null) Destroy(m_PendingGhost);
            m_PendingGhost = null;
        }

        bool PendingStillFree() =>
            m_PendingSlot >= 0 && ZiplineRules.TryGetSocket(m_PendingA.uid, m_PendingA.index, out _) && !ZiplineRules.IsUsed(m_PendingA.uid, m_PendingA.index);

        void ConfirmZipline(VRInventory inventory)
        {
            var zip = (ZiplineDefinition)m_Item;
            if (!m_ZipHasTarget)
            {
                Feedback?.Invoke(m_Mode == Mode.ZipA ? PlacementResult.NoSocket.ToJapanese() : "つなげるソケット（長さ・傾きが範囲内）にかざしてください");
                Haptic(0.6f, 0.15f);
                return;
            }
            if (m_Mode == Mode.ZipA)
            {
                if (ZiplineRules.Candidates(m_ZipTarget, zip).Count == 0)
                {
                    // つなげる先が無い: ゲートだけを置く（このソケットはもう使えない）
                    inventory.RequestPlaceZipline(m_Slot, m_ItemId, m_ZipTarget, default);
                    Feedback?.Invoke($"つなげる場所が無いので、{zip.displayName}の片方だけ置きました");
                    Haptic(0.3f, 0.08f);
                    return;
                }
                m_PendingSlot = m_Slot;
                m_PendingItem = m_ItemId;
                m_PendingA = m_ZipTarget;
                var visuals = VisualSettings.Current;
                if (m_PendingGhost != null) Destroy(m_PendingGhost);
                m_PendingGhost = zip.prefab != null ? PieceVisualFactory.CreateStripped(zip.prefab, null, "Pending Zipline Gate") : new GameObject("Pending Zipline Gate");
                m_PendingGhost.AddComponent<PlacementIgnore>();
                PieceVisualFactory.ApplyMaterial(m_PendingGhost, visuals.TransparentFront, visuals.ghostValid);
                m_PendingGhost.transform.position = m_PendingA.position;
                Feedback?.Invoke($"{zip.displayName}の 2 つ目をつなげるソケットにかざして、グリップを握って離してください");
                Haptic(0.2f, 0.06f);
                return;
            }
            inventory.RequestPlaceZipline(m_Slot, m_ItemId, m_PendingA, m_ZipTarget);
            ClearPendingZipline();
            Haptic(0.3f, 0.08f);
        }

        void UpdateZip(Vector3 hand)
        {
            var zip = (ZiplineDefinition)m_Item;
            var game = GameManager.Instance;
            var pool = m_Mode == Mode.ZipA ? ZiplineRules.FreeSockets() : ZiplineRules.Candidates(m_PendingA, zip);
            m_ZipHasTarget = game != null && game.State == GameState.Playing && ZiplineRules.TryFindNearest(hand, zip.socketSnapRadius, pool, out m_ZipTarget);
            m_LastResult = m_ZipHasTarget ? PlacementResult.Ok : m_Mode == Mode.ZipA ? PlacementResult.NoSocket : PlacementResult.ZiplineOutOfRange;
            m_GhostPosition = m_ZipHasTarget ? m_ZipTarget.position : hand;

            var facing = m_Mode == Mode.ZipB ? m_PendingA.position - m_GhostPosition : Vector3.forward;
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
            m_Ghost.transform.SetPositionAndRotation(m_GhostPosition, Quaternion.LookRotation(facing));
            var visuals = VisualSettings.Current;
            var color = m_ZipHasTarget ? visuals.ghostValid : visuals.ghostInvalid;
            PieceVisualFactory.SetColor(m_Ghost, color);

            if (m_ZipLine != null)
            {
                var from = m_PendingA.position + Vector3.up * zip.cableHeight;
                var to = m_GhostPosition + Vector3.up * zip.cableHeight;
                m_ZipLine.transform.position = (from + to) * 0.5f;
                m_ZipLine.transform.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
                m_ZipLine.transform.localScale = new Vector3(0.1f, Vector3.Distance(from, to) * 0.5f, 0.1f);
                PieceVisualFactory.SetColor(m_ZipLine, color);
            }
        }

        /// <summary>確定する。置けない・壊せないときは理由を知らせる。</summary>
        void Confirm()
        {
            var inventory = VRInventory.Instance;
            if (inventory == null) return;

            if (IsZipline)
            {
                ConfirmZipline(inventory);
                return;
            }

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
            // 1 つ目のゲートを決めたあとに、そのカプセルが無くなった・ソケットが使えなくなったら取り消す
            if (m_PendingSlot >= 0)
            {
                var inv = VRInventory.Instance;
                if (inv == null || m_PendingSlot >= inv.Count || inv[m_PendingSlot] != m_PendingItem || !PendingStillFree())
                {
                    ClearPendingZipline();
                    if (m_Mode == Mode.ZipB) Cancel();
                }
            }
            if (m_Mode == Mode.None) return;

            // 掴んでいたスロットの中身が変わった（他の要求で消費された等）なら終わる
            var inventory = VRInventory.Instance;
            if (inventory == null || m_Slot >= inventory.Count || inventory[m_Slot] != m_ItemId || inventory.VariantAt(m_Slot) != m_Variant || m_Interactor == null)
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
                if (m_ZipLine != null) m_ZipLine.SetActive(false);
                m_Target = null;
                if (m_Mode == Mode.ZipB) UpdateZiplineGrip();
                return;
            }
            if (m_ZipLine != null) m_ZipLine.SetActive(true);

            if (m_Mode == Mode.Place) UpdatePlace(HeldPosition(origin, direction));
            else if (IsZipline) UpdateZip(HeldPosition(origin, direction));
            else UpdateDestroy(origin, direction);
            if (m_Mode == Mode.ZipB) UpdateZiplineGrip();
        }

        /// <summary>掴んでいる手（インタラクター）の位置。</summary>
        Vector3 HandPosition() => m_Interactor != null && m_Interactor.transform != null ? m_Interactor.transform.position : transform.position;

        /// <summary>
        /// 掴んでいる物の位置。手からレイの向きに <see cref="m_Push"/> だけ離す。
        /// VR プレイヤーの中心から水平に <see cref="m_MaxReach"/> を超える分は、押しても進まない。
        /// </summary>
        Vector3 HeldPosition(Vector3 rayOrigin, Vector3 direction)
        {
            var hand = HandPosition();
            float scale = Scale;
            float limit = MaxPush(hand, direction, m_MaxReach * scale) / scale;
            m_Push = Mathf.Clamp(m_Push, 0f, Mathf.Max(0f, limit));
            return hand + direction * (m_Push * scale);
        }

        /// <summary>手からレイの向きに進めて、頭の真下の軸からの水平距離が reach に収まる最大の距離（ワールドの m）。</summary>
        float MaxPush(Vector3 hand, Vector3 direction, float reach)
        {
            var head = Head();
            if (head == null) return reach;
            var p = new Vector2(hand.x - head.position.x, hand.z - head.position.z);
            var d = new Vector2(direction.x, direction.z);
            float a = d.sqrMagnitude;
            float c = p.sqrMagnitude - reach * reach;
            if (c >= 0f) return 0f; // 手がすでに範囲の外: 手元から動かさない
            // 真上・真下を向いているときは水平に進まないので、上限の長さだけ進める
            if (a < 1e-4f) return reach;
            float b = Vector2.Dot(p, d);
            return (-b + Mathf.Sqrt(b * b - a * c)) / a;
        }

        Transform Head()
        {
            var origin = GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
            if (origin != null && origin.Camera != null) return origin.Camera.transform;
            return Camera.main != null ? Camera.main.transform : null;
        }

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
            // 右スティック: 左右で回転、前後で遠ざける・近づける。左スティック: 持ち替え（どちらの手で掴んでいても同じ）
            var stick = m_RightStick.ReadValue<Vector2>();

            if (Mathf.Abs(stick.x) > 0.7f && Mathf.Abs(stick.x) > Mathf.Abs(stick.y))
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

            // 右スティック前後: 掴んでいる物を遠ざける・近づける（左右に倒しているときは回転なので動かさない）
            if ((m_Mode == Mode.Place || IsZipline) && Mathf.Abs(stick.y) > 0.2f && Mathf.Abs(stick.y) > Mathf.Abs(stick.x))
                m_Push += stick.y * m_PushSpeed * Time.deltaTime; // 上限は HeldPosition で切る

            // 左スティック: 左右で同じ段の隣、前後で奥・手前の段の物に持ち替える。倒した向きの大きい方で決め、戻すまで 1 回だけ
            var left = m_LeftStick.ReadValue<Vector2>();
            if (left.magnitude > 0.7f)
            {
                if (!m_SwitchLatched)
                {
                    m_SwitchLatched = true;
                    if (Mathf.Abs(left.x) >= Mathf.Abs(left.y)) Switch(left.x > 0f ? 1 : -1, 0);
                    else Switch(0, left.y > 0f ? 1 : -1);
                }
            }
            else if (left.magnitude < 0.3f)
            {
                m_SwitchLatched = false;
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
            var b = def.GetBounds(m_Variant);
            var bottomCenter = rotation * new Vector3(b.center.x, b.min.y, b.center.z);
            m_GhostPosition = PlacementRules.Snap(hand - bottomCenter, grid);
            m_Ghost.transform.SetPositionAndRotation(m_GhostPosition, rotation);

            m_LastResult = game == null || game.State != GameState.Playing
                ? PlacementResult.NotPlaying
                : PlacementRules.Validate(def, m_Variant, m_GhostPosition, rotation);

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
