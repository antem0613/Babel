using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Babel.Gameplay
{
    /// <summary>
    /// VR プレイヤーの腰回りに、インベントリを半円状のカプセルで並べる（複数段。奥の段ほど外側で少し高い）。
    /// ふだんは腰に小さくまとめておき、手を腰へ伸ばすと広がる。
    /// カプセルを掴む（グリップ）と <see cref="VRPathPlacer"/> の配置が始まり、離すと確定する。
    /// 掴んでいる間はカプセルの中身を隠し、手をカプセルに戻して（またはレイでカプセルを指して）離すと中身を戻す。
    /// </summary>
    public class VRInventoryView : MonoBehaviour
    {
        [Tooltip("手前の段の半径（m）")]
        [SerializeField] float m_Radius = 0.42f;
        [Tooltip("頭の高さに対する腰の高さの割合")]
        [SerializeField] float m_WaistRatio = 0.58f;
        [Tooltip("両端の角度（正面からの度数）")]
        [SerializeField] float m_ArcHalfAngle = 40f;
        [SerializeField] float m_CapsuleSize = 0.13f;

        [Header("段")]
        [Tooltip("段の数。手前の段から順に埋まる")]
        [Min(1)] [SerializeField] int m_Rows = 2;
        [Tooltip("1 段奥に行くごとに外側へずらす距離（m）")]
        [SerializeField] float m_RowSpacing = 0.14f;
        [Tooltip("1 段奥に行くごとに上げる高さ（m）")]
        [SerializeField] float m_RowRise = 0.08f;

        [Header("縮小と展開")]
        [Tooltip("縮小しているときの手前の段の半径（m）")]
        [SerializeField] float m_CollapsedRadius = 0.26f;
        [Tooltip("縮小しているときのカプセルの大きさ（展開時に対する割合）")]
        [Range(0.05f, 1f)] [SerializeField] float m_CollapsedScale = 0.35f;
        [Tooltip("広げたときのカプセルの位置のどれかに、手がこの距離（m）まで近づいたら展開する")]
        [SerializeField] float m_ExpandDistance = 0.22f;
        [Tooltip("手がどのカプセルの位置からもこの距離（m）より離れたら縮小する（展開より大きくして、境目でちらつかないようにする）")]
        [SerializeField] float m_CollapseDistance = 0.34f;
        [Tooltip("展開・縮小の速さ")]
        [SerializeField] float m_ExpandSpeed = 12f;
        [SerializeField] float m_MiniatureSize = 0.08f;
        [Tooltip("体の向きが頭の向きに追いつく速さ")]
        [SerializeField] float m_YawFollowSpeed = 4f;
        [Tooltip("掴んだカプセルにこの距離（m）まで手を戻して離すと、置かずにカプセルに戻す")]
        [SerializeField] float m_ReturnRadius = 0.2f;
        [Tooltip("レイでカプセルを指して離しても戻す。そのときのレイの長さ（m）")]
        [SerializeField] float m_ReturnRayDistance = 3f;

        class Slot
        {
            public GameObject root;
            public Renderer shell;
            public GameObject miniature;
            public int itemId = -1;
            public int variant;
            public XRSimpleInteractable interactable;
            public Collider collider;
        }

        readonly List<Slot> m_Slots = new();
        Transform m_Container;
        Transform m_Head;
        XROrigin m_Origin;
        VRPathPlacer m_Placer;
        float m_BodyYaw;
        bool m_YawInitialized;
        VRInventory m_BoundInventory;
        float m_Scale = 1f;
        int m_HeldSlot = -1;
        bool m_HandLeftCapsule;
        bool m_WantExpanded;
        float m_Expansion;
        Vector3 m_Center;
        Quaternion m_BodyRot = Quaternion.identity;
        NearFarInteractor[] m_Hands = new NearFarInteractor[0];
        float m_NextHandSearch;

        /// <summary>展開の度合い（0: 腰に縮小、1: 広げた状態）。</summary>
        public float Expansion => m_Expansion;
        public bool IsExpanded => m_WantExpanded;

        void Start()
        {
            m_Origin = GetComponentInParent<XROrigin>();
            if (m_Origin == null) m_Origin = FindFirstObjectByType<XROrigin>();
            m_Head = m_Origin != null && m_Origin.Camera != null ? m_Origin.Camera.transform : Camera.main != null ? Camera.main.transform : transform;
            if (!TryGetComponent(out m_Placer)) m_Placer = gameObject.AddComponent<VRPathPlacer>();

            m_Container = new GameObject("Inventory Capsules").transform;
            m_Container.SetParent(m_Origin != null ? m_Origin.transform : transform, false);
            m_Container.gameObject.AddComponent<PlacementIgnore>();
        }

        void OnDestroy()
        {
            if (m_BoundInventory != null) m_BoundInventory.Changed -= Refresh;
        }

        void Update()
        {
            var inventory = VRInventory.Instance;
            if (inventory != m_BoundInventory)
            {
                if (m_BoundInventory != null) m_BoundInventory.Changed -= Refresh;
                m_BoundInventory = inventory;
                if (inventory != null) inventory.Changed += Refresh;
                Refresh();
            }

            if (inventory != null && inventory.IsSpawned && m_Slots.Count != inventory.Capacity)
                Rebuild(inventory.Capacity);

            // プレイヤーの大きさが変わったら、ミニチュアを作り直して大きさを合わせる
            float scale = VRPlayerScale.Of(m_Container);
            if (!Mathf.Approximately(scale, m_Scale))
            {
                m_Scale = scale;
                foreach (var s in m_Slots) s.itemId = -1;
                Refresh();
            }

            Layout();
            UpdateHeldSlot();
        }

        /// <summary>
        /// 掴んでいるカプセルの中身を隠す。手がカプセルに戻ったら中身を見せ、離すとカプセルに戻ることを示す。
        /// </summary>
        void UpdateHeldSlot()
        {
            int active = m_Placer != null ? m_Placer.ActiveSlot : -1;
            if (active != m_HeldSlot) { m_HeldSlot = active; m_HandLeftCapsule = false; }
            bool returning = false;
            if (active >= 0 && active < m_Slots.Count)
            {
                var slot = m_Slots[active];
                // ジップラインの 2 本目を持っている間はカプセルを掴んでいないので、配置に使っている手で判定する
                var interactor = slot.interactable.firstInteractorSelecting ?? m_Placer.ActiveInteractor;
                returning = interactor != null && IsReturning(slot, interactor.transform.position);
                if (!returning) m_HandLeftCapsule = true;
            }
            if (m_Placer != null) m_Placer.SetReturning(returning);

            for (int i = 0; i < m_Slots.Count; i++)
            {
                var mini = m_Slots[i].miniature;
                if (mini == null) continue;
                // 掴んだ直後は手がカプセルの位置にあるが、中身はすぐ隠す。一度離れてから戻ったときだけ見せる
                bool show = i != active || (returning && m_HandLeftCapsule);
                if (mini.activeSelf != show) mini.SetActive(show);
            }
        }

        bool IsReturning(Slot slot, Vector3 handPosition) =>
            Vector3.Distance(handPosition, slot.root.transform.position) <= m_ReturnRadius * m_Scale ||
            m_Placer.IsAimingAt(slot.collider, m_ReturnRayDistance * m_Scale);

        void Rebuild(int capacity)
        {
            foreach (var s in m_Slots) if (s.root != null) Destroy(s.root);
            m_Slots.Clear();
            for (int i = 0; i < capacity; i++) m_Slots.Add(CreateSlot(i));
            Refresh();
        }

        Slot CreateSlot(int index)
        {
            var slot = new Slot();
            var go = new GameObject($"Slot {index}");
            go.SetActive(false); // コンポーネントをそろえてから Awake させる
            go.transform.SetParent(m_Container, false);

            var shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shell.name = "Shell";
            Destroy(shell.GetComponent<Collider>());
            shell.transform.SetParent(go.transform, false);
            shell.transform.localScale = Vector3.one * m_CapsuleSize;
            var visuals = VisualSettings.Current;
            PieceVisualFactory.ApplyMaterial(shell, visuals.Transparent, visuals.capsuleEmpty);

            var col = go.AddComponent<SphereCollider>();
            col.radius = m_CapsuleSize * 0.6f;

            var interactable = go.AddComponent<XRSimpleInteractable>();
            int captured = index;
            interactable.selectEntered.AddListener(args => OnGrab(captured, args));
            interactable.selectExited.AddListener(args => OnRelease(captured, args));

            go.SetActive(true);
            slot.root = go;
            slot.shell = shell.GetComponent<Renderer>();
            slot.interactable = interactable;
            slot.collider = col;
            return slot;
        }

        void Refresh()
        {
            var inventory = VRInventory.Instance;
            var game = GameManager.Instance;
            if (game == null || game.Catalog == null) return;
            var visuals = VisualSettings.Current;

            for (int i = 0; i < m_Slots.Count; i++)
            {
                var slot = m_Slots[i];
                bool has = inventory != null && inventory.IsSpawned && i < inventory.Count;
                int id = has ? inventory[i] : 0;
                int variant = has ? inventory.VariantAt(i) : 0;
                if (id == slot.itemId && variant == slot.variant) continue;
                slot.itemId = id;
                slot.variant = variant;

                if (slot.miniature != null) Destroy(slot.miniature);
                slot.miniature = null;

                var item = game.Catalog.Get(id);
                slot.interactable.enabled = item != null;
                if (item == null)
                {
                    PieceVisualFactory.SetColor(slot.shell, visuals.capsuleEmpty);
                    continue;
                }

                var c = item.capsuleColor;
                c.a = visuals.capsuleAlpha;
                PieceVisualFactory.SetColor(slot.shell, c);
                slot.miniature = CreateMiniature(item, variant, slot.root.transform);
            }
        }

        GameObject CreateMiniature(ItemDefinition item, int variant, Transform parent)
        {
            GameObject mini = null;
            // パターンの形・色のまま縮小する（専用のミニチュアがあればそれ）
            if (item is PathPieceDefinition path)
                mini = path.miniature != null ? PieceVisualFactory.CreateStripped(path.miniature, parent, "Miniature") : path.Create(variant, parent, true, "Miniature");

            if (mini == null)
            {
                // 破壊アイテムなど: 色付きの小さな立方体
                mini = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(mini.GetComponent<Collider>());
                mini.name = "Miniature";
                mini.transform.SetParent(parent, false);
                mini.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
                var visuals = VisualSettings.Current;
                PieceVisualFactory.ApplyMaterial(mini, visuals.Opaque, item.capsuleColor);
            }
            // カプセルは XR Origin の子なので一緒に大きくなる。FitInside はワールドの大きさで合わせるので倍率を掛ける
            // スロットは縮小表示で小さくなっていることがあるので、広げたときの大きさで合うようにその分も掛ける
            PieceVisualFactory.FitInside(mini, m_MiniatureSize * m_Scale * parent.localScale.x);
            return mini;
        }

        void Layout()
        {
            if (m_Head == null || m_Slots.Count == 0) return;

            float headYaw = m_Head.eulerAngles.y;
            if (!m_YawInitialized) { m_BodyYaw = headYaw; m_YawInitialized = true; }
            m_BodyYaw = Mathf.LerpAngle(m_BodyYaw, headYaw, 1f - Mathf.Exp(-m_YawFollowSpeed * Time.deltaTime));

            float floorY = m_Origin != null ? m_Origin.transform.position.y : 0f;
            float waistY = floorY + (m_Head.position.y - floorY) * m_WaistRatio;
            m_Center = new Vector3(m_Head.position.x, waistY, m_Head.position.z);
            m_BodyRot = Quaternion.Euler(0f, m_BodyYaw, 0f);

            UpdateExpansion();
            float scale = Mathf.Lerp(m_CollapsedScale, 1f, m_Expansion);

            for (int i = 0; i < m_Slots.Count; i++)
            {
                var slot = m_Slots[i];
                if (slot.root == null) continue;
                var position = SlotPosition(i, m_Expansion, out var dir);
                slot.root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(dir, Vector3.up));
                slot.root.transform.localScale = Vector3.one * scale;
            }

            // ミニチュアをゆっくり回して見やすくする
            foreach (var slot in m_Slots)
                if (slot.miniature != null) slot.miniature.transform.Rotate(0f, 30f * Time.deltaTime, 0f, Space.World);
        }

        /// <summary>
        /// スロットの位置。<paramref name="expansion"/> が 1 なら広げた状態、0 なら腰に縮小した状態。
        /// 手前の段から順に埋まり、奥の段は外側で少し高い。
        /// </summary>
        Vector3 SlotPosition(int index, float expansion, out Vector3 dir)
        {
            int n = m_Slots.Count;
            int rows = Mathf.Clamp(m_Rows, 1, Mathf.Max(1, n));
            int perRow = Mathf.CeilToInt(n / (float)rows);
            int row = index / perRow;
            int col = index % perRow;
            int inRow = Mathf.Min(perRow, n - row * perRow);

            float t = inRow == 1 ? 0.5f : (float)col / (inRow - 1);
            float angle = Mathf.Lerp(-m_ArcHalfAngle, m_ArcHalfAngle, t);
            dir = m_BodyRot * Quaternion.Euler(0f, angle, 0f) * Vector3.forward;

            float shrink = Mathf.Lerp(m_CollapsedScale, 1f, expansion);
            float radius = Mathf.Lerp(m_CollapsedRadius, m_Radius, expansion) + row * m_RowSpacing * shrink;
            float rise = row * m_RowRise * shrink;
            return m_Center + (dir * radius + Vector3.up * rise) * m_Scale;
        }

        /// <summary>
        /// 持ち替え先のスロット。dx は同じ段の中で左右（右が +1、端で反対側へ回る）、
        /// dy は段の変更（奥が +1、手前が -1。端では回らない）で、行き先の段では同じ列（無ければその段のいちばん右の物）。
        /// 物が入っているのはインベントリの数より前のスロットだけ。行き先が無ければ -1。
        /// </summary>
        public int NeighborSlot(int slot, int dx, int dy, int filled)
        {
            int n = m_Slots.Count;
            if (slot < 0 || slot >= n) return -1;
            int rows = Mathf.Clamp(m_Rows, 1, Mathf.Max(1, n));
            int perRow = Mathf.CeilToInt(n / (float)rows);
            int row = slot / perRow;
            int col = slot % perRow;

            int targetRow = row + dy;
            if (targetRow < 0 || targetRow >= rows) return -1;
            int start = targetRow * perRow;
            int count = Mathf.Min(Mathf.Min(start + perRow, n), filled) - start; // その段の物の数
            if (count <= 0) return -1;
            if (dy != 0) return start + Mathf.Min(col, count - 1);
            if (count <= 1) return -1;
            return start + ((col + dx) % count + count) % count;
        }

        /// <summary>広げたときのスロットの位置（テストで手を伸ばす先）。</summary>
        public Vector3 ExpandedSlotPosition(int index) => SlotPosition(index, 1f, out _);

        /// <summary>手が腰（広げたときのカプセルの位置）へ伸びたら展開し、離れたら縮小する。</summary>
        void UpdateExpansion()
        {
            if (Time.time >= m_NextHandSearch || m_Hands.Length == 0)
            {
                // シミュレーターや実機のコントローラーは、あとから有効になることがある
                if (m_Origin != null) m_Hands = m_Origin.GetComponentsInChildren<NearFarInteractor>();
                m_NextHandSearch = Time.time + 1f;
            }

            float nearest = float.PositiveInfinity;
            foreach (var hand in m_Hands)
            {
                if (hand == null || !hand.isActiveAndEnabled) continue;
                var p = hand.transform.position;
                for (int i = 0; i < m_Slots.Count; i++)
                    nearest = Mathf.Min(nearest, Vector3.Distance(p, SlotPosition(i, 1f, out _)));
            }

            if (float.IsPositiveInfinity(nearest)) m_WantExpanded = true; // 手が無いときは広げたままにする
            else if (nearest <= m_ExpandDistance * m_Scale) m_WantExpanded = true;
            else if (nearest > m_CollapseDistance * m_Scale) m_WantExpanded = false;

            float k = 1f - Mathf.Exp(-m_ExpandSpeed * Time.deltaTime);
            m_Expansion = Mathf.Lerp(m_Expansion, m_WantExpanded ? 1f : 0f, k);
            if (Mathf.Abs(m_Expansion - (m_WantExpanded ? 1f : 0f)) < 0.001f) m_Expansion = m_WantExpanded ? 1f : 0f;
        }

        void OnGrab(int index, SelectEnterEventArgs args)
        {
            // ジップラインの 2 本目を持っている間は、カプセルを握っても掴まない（握って離すと確定・取り消し）
            if (m_Placer.IsHoldingZiplineEnd) return;
            if (index >= m_Slots.Count) return;
            var id = m_Slots[index].itemId;
            if (id <= 0) return;
            m_Placer.Begin(index, id, args.interactorObject);
        }

        void OnRelease(int index, SelectExitEventArgs args)
        {
            if (index >= m_Slots.Count || m_Placer.GrabbedSlot != index) return;
            // 離した瞬間の位置で判定し直す（直前のフレームの判定に頼らない）。持ち替えていたら、いま持っている物のカプセルに戻すか
            int active = m_Placer.ActiveSlot;
            if (active >= 0 && active < m_Slots.Count)
                m_Placer.SetReturning(IsReturning(m_Slots[active], args.interactorObject.transform.position));
            m_Placer.Release(index, args.isCanceled);
        }
    }
}
