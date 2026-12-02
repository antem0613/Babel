using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Babel.Gameplay
{
    /// <summary>
    /// VR プレイヤーの腰回りに、インベントリを半円状のカプセルで並べる。
    /// カプセルを掴む（グリップ）と <see cref="VRPathPlacer"/> の配置が始まり、離すと確定する。
    /// 掴んでいる間はカプセルの中身を隠し、手をカプセルに戻して（またはレイでカプセルを指して）離すと中身を戻す。
    /// </summary>
    public class VRInventoryView : MonoBehaviour
    {
        [SerializeField] float m_Radius = 0.42f;
        [Tooltip("頭の高さに対する腰の高さの割合")]
        [SerializeField] float m_WaistRatio = 0.58f;
        [Tooltip("両端の角度（正面からの度数）")]
        [SerializeField] float m_ArcHalfAngle = 80f;
        [SerializeField] float m_CapsuleSize = 0.13f;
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
                var interactor = slot.interactable.firstInteractorSelecting;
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
                int id = inventory != null && inventory.IsSpawned && i < inventory.Count ? inventory[i] : 0;
                if (id == slot.itemId) continue;
                slot.itemId = id;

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
                slot.miniature = CreateMiniature(item, slot.root.transform);
            }
        }

        GameObject CreateMiniature(ItemDefinition item, Transform parent)
        {
            GameObject source = null;
            if (item is PathPieceDefinition path) source = path.miniature != null ? path.miniature : path.prefab;

            GameObject mini;
            if (source != null)
            {
                mini = PieceVisualFactory.CreateStripped(source, parent, "Miniature");
            }
            else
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
            PieceVisualFactory.FitInside(mini, m_MiniatureSize * m_Scale);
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
            var center = new Vector3(m_Head.position.x, waistY, m_Head.position.z);
            var bodyRot = Quaternion.Euler(0f, m_BodyYaw, 0f);

            int n = m_Slots.Count;
            for (int i = 0; i < n; i++)
            {
                var slot = m_Slots[i];
                if (slot.root == null) continue;
                // 掴んでいる間はその場に残す
                if (m_Placer != null && m_Placer.ActiveSlot == i) continue;

                float t = n == 1 ? 0.5f : (float)i / (n - 1);
                float angle = Mathf.Lerp(-m_ArcHalfAngle, m_ArcHalfAngle, t);
                var dir = bodyRot * Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                slot.root.transform.SetPositionAndRotation(center + dir * m_Radius * m_Scale, Quaternion.LookRotation(dir, Vector3.up));
            }

            // ミニチュアをゆっくり回して見やすくする
            foreach (var slot in m_Slots)
                if (slot.miniature != null) slot.miniature.transform.Rotate(0f, 30f * Time.deltaTime, 0f, Space.World);
        }

        void OnGrab(int index, SelectEnterEventArgs args)
        {
            if (index >= m_Slots.Count) return;
            var id = m_Slots[index].itemId;
            if (id <= 0) return;
            m_Placer.Begin(index, id, args.interactorObject);
        }

        void OnRelease(int index, SelectExitEventArgs args)
        {
            if (index >= m_Slots.Count || m_Placer.ActiveSlot != index) return;
            // 離した瞬間の位置で判定し直す（直前のフレームの判定に頼らない）
            m_Placer.SetReturning(IsReturning(m_Slots[index], args.interactorObject.transform.position));
            m_Placer.Release(index, args.isCanceled);
        }
    }
}
