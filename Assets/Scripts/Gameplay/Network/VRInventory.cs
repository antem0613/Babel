using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// VR プレイヤーの所持アイテム（種類とパターン番号のリスト）。書き込みは権限者だけで、VR からは配置・破壊を「要求」する。
    /// 置く要求は「枠と種類」だけを送り、パターン番号は権限者がその枠の値を使う（通信の形を変えずに済むように）。
    /// </summary>
    public class VRInventory : NetworkBehaviour
    {
        public static VRInventory Instance { get; private set; }

        readonly NetworkList<InventoryItem> m_Items = new(null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>チェックポイント通過時点の中身。通常モードのリトライで戻す。</summary>
        readonly NetworkList<InventoryItem> m_Snapshot = new(null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>中身が変わったとき（全クライアント）。</summary>
        public event Action Changed;

        /// <summary>このクライアントが送った配置・破壊の要求の結果（要求したクライアントだけ）。</summary>
        public event Action<PlacementResult> RequestAnswered;

        public int Count => IsSpawned ? m_Items.Count : 0;
        /// <summary>slot の道の種類。</summary>
        public int this[int slot] => m_Items[slot].itemId;
        /// <summary>slot のパターン番号。</summary>
        public int VariantAt(int slot) => m_Items[slot].variant;
        public InventoryItem ItemAt(int slot) => m_Items[slot];

        GameManager Game => GameManager.Instance;
        public int Capacity => Game != null && Game.Rules != null ? Game.Rules.inventoryCapacity : 8;

        void Awake()
        {
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            m_Items.OnListChanged += OnItemsChanged;
        }

        public override void OnNetworkDespawn()
        {
            m_Items.OnListChanged -= OnItemsChanged;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        void OnItemsChanged(NetworkListEvent<InventoryItem> e) => Changed?.Invoke();

        public List<InventoryItem> ToList()
        {
            var list = new List<InventoryItem>(Count);
            for (int i = 0; i < Count; i++) list.Add(m_Items[i]);
            return list;
        }

        // ---- 要求（VR → 権限者） ----

        const byte k_SkipRoleCheck = 1;
        const byte k_SkipValidationUseFirst = 2;

        public void RequestPlace(int slot, int itemId, Vector3 position, byte rotationStep)
        {
            if (!IsSpawned) return;
            PlaceRpc(slot, itemId, position, rotationStep, 0);
        }

        /// <summary>テスト用。VR 以外からでも置ける（配置ルールの判定はする）。</summary>
        public void DebugRequestPlace(int slot, int itemId, Vector3 position, byte rotationStep)
        {
            if (!IsSpawned || !DebugFlags.Enabled) return;
            PlaceRpc(slot, itemId, position, rotationStep, k_SkipRoleCheck);
        }

        public void RequestDestroy(int slot, int itemId, int targetUid)
        {
            if (!IsSpawned) return;
            DestroyRpc(slot, itemId, targetUid);
        }

        /// <summary>
        /// ジップラインを置く。a のソケットにゲートを立て、b（uid 0 ならゲートだけ）とケーブルでつなぐ。
        /// </summary>
        public void RequestPlaceZipline(int slot, int itemId, SocketRef a, SocketRef b)
        {
            if (!IsSpawned) return;
            PlaceZiplineRpc(slot, itemId, a.uid, a.index, b.uid, b.IsValid ? b.index : 0, false);
        }

        /// <summary>テスト用。VR 以外からでもジップラインを置ける（判定はする）。</summary>
        public void DebugRequestPlaceZipline(int slot, int itemId, SocketRef a, SocketRef b)
        {
            if (!IsSpawned || !DebugFlags.Enabled) return;
            PlaceZiplineRpc(slot, itemId, a.uid, a.index, b.uid, b.IsValid ? b.index : 0, true);
        }

        [Rpc(SendTo.Owner)]
        void PlaceZiplineRpc(int slot, int itemId, int aUid, int aIndex, int bUid, int bIndex, bool debug, RpcParams rpcParams = default)
        {
            var sender = rpcParams.Receive.SenderClientId;
            var result = AuthorityPlaceZipline(sender, slot, itemId, aUid, aIndex, bUid, bIndex, debug);
            AnswerRpc(result, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        PlacementResult AuthorityPlaceZipline(ulong sender, int slot, int itemId, int aUid, int aIndex, int bUid, int bIndex, bool debug)
        {
            var game = Game;
            if (game == null || game.State != GameState.Playing || game.IsPartnerAway) return PlacementResult.NotPlaying;
            if (debug ? !DebugFlags.Enabled : !GameAuthority.SenderIs(sender, PlayerRole.VR)) return PlacementResult.NotAllowed;
            if (slot < 0 || slot >= m_Items.Count || m_Items[slot].itemId != itemId) return PlacementResult.NoSuchItem;
            if (game.Catalog.Get(itemId) is not ZiplineDefinition def) return PlacementResult.WrongItemKind;

            var result = ZiplineRules.Validate(def, aUid, aIndex, bUid, bIndex);
            if (result != PlacementResult.Ok) return result;
            ZiplineRules.TryGetSocket(aUid, aIndex, out var a);
            SocketRef b = default;
            if (bUid != 0) ZiplineRules.TryGetSocket(bUid, bIndex, out b);

            m_Items.RemoveAt(slot);
            PlacedPieceRegistry.Instance.AuthorityAddZipline(itemId, a, b, game.Section);
            game.AuthorityOnInventoryUsed();
            return PlacementResult.Ok;
        }

        /// <summary>テスト用。ロール・範囲の検証を省いて、先頭のアイテムを指定位置に置く。</summary>
        public void DebugPlaceFirst(Vector3 position, byte rotationStep)
        {
            if (!IsSpawned || !DebugFlags.Enabled) return;
            PlaceRpc(-1, 0, position, rotationStep, k_SkipRoleCheck | k_SkipValidationUseFirst);
        }

        [Rpc(SendTo.Owner)]
        void PlaceRpc(int slot, int itemId, Vector3 position, byte rotationStep, byte flags, RpcParams rpcParams = default)
        {
            var sender = rpcParams.Receive.SenderClientId;
            var result = AuthorityPlace(sender, slot, itemId, position, rotationStep, flags);
            AnswerRpc(result, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.Owner)]
        void DestroyRpc(int slot, int itemId, int targetUid, RpcParams rpcParams = default)
        {
            var sender = rpcParams.Receive.SenderClientId;
            var result = AuthorityDestroy(sender, slot, itemId, targetUid);
            AnswerRpc(result, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void AnswerRpc(PlacementResult result, RpcParams rpcParams)
        {
            RequestAnswered?.Invoke(result);
        }

        PlacementResult AuthorityPlace(ulong sender, int slot, int itemId, Vector3 position, byte rotationStep, byte flags)
        {
            var game = Game;
            if (game == null || game.State != GameState.Playing || game.IsPartnerAway) return PlacementResult.NotPlaying;
            if (flags != 0 && !DebugFlags.Enabled) return PlacementResult.NotAllowed;

            bool skipValidation = (flags & k_SkipValidationUseFirst) != 0;
            if (skipValidation)
            {
                slot = FindFirstPath(game.Catalog);
                if (slot < 0) return PlacementResult.NoSuchItem;
                itemId = m_Items[slot].itemId;
            }
            if ((flags & k_SkipRoleCheck) == 0 && !GameAuthority.SenderIs(sender, PlayerRole.VR))
            {
                return PlacementResult.NotAllowed;
            }

            if (slot < 0 || slot >= m_Items.Count || m_Items[slot].itemId != itemId) return PlacementResult.NoSuchItem;
            var def = game.Catalog.Get(itemId) as PathPieceDefinition;
            if (def == null || def is ZiplineDefinition) return PlacementResult.WrongItemKind;
            int variant = m_Items[slot].variant;

            position = PlacementRules.Snap(position, game.Rules.gridSize);
            var rotation = PlacementRules.RotationFromStep(rotationStep);
            if (!skipValidation)
            {
                var result = PlacementRules.Validate(def, variant, position, rotation);
                if (result != PlacementResult.Ok) return result;
            }

            m_Items.RemoveAt(slot);
            PlacedPieceRegistry.Instance.AuthorityAdd(itemId, variant, position, rotationStep, game.Section);
            game.AuthorityOnInventoryUsed();
            return PlacementResult.Ok;
        }

        PlacementResult AuthorityDestroy(ulong sender, int slot, int itemId, int targetUid)
        {
            var game = Game;
            if (game == null || game.State != GameState.Playing || game.IsPartnerAway) return PlacementResult.NotPlaying;
            if (!DebugFlags.Enabled && !GameAuthority.SenderIs(sender, PlayerRole.VR)) return PlacementResult.NotAllowed;
            if (slot < 0 || slot >= m_Items.Count || m_Items[slot].itemId != itemId) return PlacementResult.NoSuchItem;
            if (game.Catalog.Get(itemId) is not DestroyerDefinition) return PlacementResult.WrongItemKind;

            var registry = PlacedPieceRegistry.Instance;
            if (registry == null || !registry.TryGet(targetUid, out var piece)) return PlacementResult.InvalidTarget;

            var def = game.Catalog.Get<PathPieceDefinition>(piece.itemId);
            var bounds = def != null ? def.GetBounds(piece.variant) : new Bounds(Vector3.zero, Vector3.one * 2f);
            // 上に乗っている PC を落とさないよう、少し上まで含めて判定する
            bounds.Encapsulate(bounds.max + Vector3.up * 0.5f);
            if (PlacementRules.OverlapsAnyPlayer(bounds, piece.position, piece.Rotation, 0.05f))
                return PlacementResult.Protected;

            m_Items.RemoveAt(slot);
            registry.AuthorityRemove(targetUid);
            game.AuthorityOnInventoryUsed();
            return PlacementResult.Ok;
        }

        int FindFirstPath(ItemCatalog catalog)
        {
            for (int i = 0; i < m_Items.Count; i++)
                if (catalog.Get(m_Items[i].itemId) is PathPieceDefinition and not AttachmentDefinition) return i;
            return -1;
        }

        // ---- 権限者用 ----

        /// <summary>上限まで追加する。追加できた数を返す。</summary>
        public int AuthorityAdd(IEnumerable<InventoryItem> items)
        {
            if (!IsOwner) return 0;
            int added = 0;
            foreach (var item in items)
            {
                if (m_Items.Count >= Capacity) break;
                m_Items.Add(item);
                added++;
            }
            return added;
        }

        /// <summary>種類だけを指定して追加する（デバッグ・テスト用）。パターンを持つ道はパターン番号をその場で決める。</summary>
        public int AuthorityAdd(IEnumerable<int> itemIds)
        {
            var catalog = Game != null ? Game.Catalog : null;
            var list = new List<InventoryItem>();
            foreach (var id in itemIds)
            {
                int variant = 0;
                if (catalog != null && catalog.Get(id) is PathPieceDefinition def && def.UsesVariant)
                    variant = UnityEngine.Random.Range(1, int.MaxValue);
                list.Add(new InventoryItem(id, variant));
            }
            return AuthorityAdd(list);
        }

        public void AuthorityClear()
        {
            if (!IsOwner) return;
            m_Items.Clear();
            m_Snapshot.Clear();
        }

        public void AuthorityTakeSnapshot()
        {
            if (!IsOwner) return;
            m_Snapshot.Clear();
            for (int i = 0; i < m_Items.Count; i++) m_Snapshot.Add(m_Items[i]);
        }

        public void AuthorityRestoreSnapshot()
        {
            if (!IsOwner) return;
            m_Items.Clear();
            for (int i = 0; i < m_Snapshot.Count; i++) m_Items.Add(m_Snapshot[i]);
        }
    }
}
