using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Babel.Gameplay
{
    /// <summary>
    /// VR プレイヤーの腰回りに、インベントリを半円状のカプセルで並べる。
    /// カプセルを掴む（グリップ）と <see cref="VRPathPlacer"/> の配置が始まり、トリガーで確定する。
    /// </summary>
    public class VRInventoryView : MonoBehaviour
    {
        // 並べ方・大きさは BabelTuning（Babel/Tuning ウィンドウ）で調整する
        static BabelTuning T => BabelTuning.Current;

        class Slot
        {
            public GameObject root;
            public Renderer shell;
            public GameObject miniature;
            public int itemId = -1;
            public XRSimpleInteractable interactable;
        }

        readonly List<Slot> m_Slots = new();
        Transform m_Container;
        Transform m_Head;
        XROrigin m_Origin;
        VRPathPlacer m_Placer;
        float m_BodyYaw;
        bool m_YawInitialized;
        VRInventory m_BoundInventory;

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

            if (inventory != null && inventory.IsSpawned && (m_Slots.Count != inventory.Capacity || !Mathf.Approximately(m_BuiltCapsuleSize, T.capsuleSize) || !Mathf.Approximately(m_BuiltMiniatureSize, T.miniatureSize)))
                Rebuild(inventory.Capacity);

            Layout();
        }

        float m_BuiltCapsuleSize, m_BuiltMiniatureSize;

        void Rebuild(int capacity)
        {
            m_BuiltCapsuleSize = T.capsuleSize;
            m_BuiltMiniatureSize = T.miniatureSize;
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

            var shell = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            shell.name = "Shell";
            Destroy(shell.GetComponent<Collider>());
            shell.transform.SetParent(go.transform, false);
            shell.transform.localScale = new Vector3(T.capsuleSize, T.capsuleSize * 0.75f, T.capsuleSize);
            var visuals = BabelVisualSettings.Current;
            PieceVisualFactory.ApplyMaterial(shell, visuals.Transparent, visuals.capsuleEmpty);

            var col = go.AddComponent<SphereCollider>();
            col.radius = T.capsuleSize * 0.6f;

            var interactable = go.AddComponent<XRSimpleInteractable>();
            int captured = index;
            interactable.selectEntered.AddListener(args => OnGrab(captured, args));
            interactable.selectExited.AddListener(args => OnRelease(captured));
            interactable.activated.AddListener(args => OnTrigger(captured));

            go.SetActive(true);
            slot.root = go;
            slot.shell = shell.GetComponent<Renderer>();
            slot.interactable = interactable;
            return slot;
        }

        void Refresh()
        {
            var inventory = VRInventory.Instance;
            var game = BabelGameManager.Instance;
            if (game == null || game.Catalog == null) return;
            var visuals = BabelVisualSettings.Current;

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
                var visuals = BabelVisualSettings.Current;
                PieceVisualFactory.ApplyMaterial(mini, visuals.Opaque, item.capsuleColor);
            }
            PieceVisualFactory.FitInside(mini, T.miniatureSize);
            return mini;
        }

        void Layout()
        {
            if (m_Head == null || m_Slots.Count == 0) return;

            float headYaw = m_Head.eulerAngles.y;
            if (!m_YawInitialized) { m_BodyYaw = headYaw; m_YawInitialized = true; }
            m_BodyYaw = Mathf.LerpAngle(m_BodyYaw, headYaw, 1f - Mathf.Exp(-T.inventoryYawFollow * Time.deltaTime));

            float floorY = m_Origin != null ? m_Origin.transform.position.y : 0f;
            float waistY = floorY + (m_Head.position.y - floorY) * T.inventoryWaistRatio;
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
                float angle = Mathf.Lerp(-T.inventoryArcHalfAngle, T.inventoryArcHalfAngle, t);
                var dir = bodyRot * Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                slot.root.transform.SetPositionAndRotation(center + dir * T.inventoryRadius, Quaternion.LookRotation(dir, Vector3.up));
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

        void OnRelease(int index) => m_Placer.Release(index);

        void OnTrigger(int index)
        {
            if (m_Placer.ActiveSlot == index) m_Placer.Confirm();
        }
    }
}
