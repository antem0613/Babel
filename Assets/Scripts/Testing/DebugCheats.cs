using Babel.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Babel.Testing
{
    /// <summary>
    /// テスト用のキー操作と情報表示。<see cref="DebugFlags.Enabled"/> のときだけ動く。
    ///
    /// F1 強制開始 / F2 アイテムを目の前に置く / F3 補充 / F4 ギブアップ / F5 次のチェックポイントへ
    /// F6 最初から / F7 インベントリを空に / F8 表示切替 / F9 破壊アイテムを渡す
    /// Z X C V（押している間）= 色ボタン 赤 青 黄 緑（1 人でパズルを試すとき）
    /// </summary>
    public class DebugCheats : MonoBehaviour
    {
        [SerializeField] bool m_ShowOverlay = true;
        [SerializeField] float m_PlaceDistance = 3f;

        static readonly (Key key, ColorId color)[] k_ColorKeys =
        {
            (Key.Z, ColorId.Red), (Key.X, ColorId.Blue), (Key.C, ColorId.Yellow), (Key.V, ColorId.Green),
        };

        readonly bool[] m_ColorHeld = new bool[4];
        GUIStyle m_Style;

        void Update()
        {
            if (!DebugFlags.Enabled || Keyboard.current == null) return;
            var kb = Keyboard.current;
            var game = GameManager.Instance;

            if (kb.f8Key.wasPressedThisFrame) m_ShowOverlay = !m_ShowOverlay;
            if (game == null || !game.IsSpawned) return;

            if (kb.f1Key.wasPressedThisFrame) game.SendDebugCommand(DebugCommand.ForceStart);
            if (kb.f2Key.wasPressedThisFrame) PlaceInFront();
            if (kb.f3Key.wasPressedThisFrame) game.SendDebugCommand(DebugCommand.Refill);
            if (kb.f4Key.wasPressedThisFrame) game.SendDebugCommand(DebugCommand.GiveUp);
            if (kb.f5Key.wasPressedThisFrame) game.SendDebugCommand(DebugCommand.NextCheckpoint);
            if (kb.f6Key.wasPressedThisFrame) game.SendDebugCommand(DebugCommand.Restart);
            if (kb.f7Key.wasPressedThisFrame) game.SendDebugCommand(DebugCommand.ClearInventory);
            if (kb.f9Key.wasPressedThisFrame) game.SendDebugCommand(DebugCommand.GiveDestroyer);
            if (kb.f11Key.wasPressedThisFrame) game.SendDebugCommand(DebugCommand.RaiseFloor);
            if (kb.f12Key.wasPressedThisFrame) GiveNextNewItem(game, kb.shiftKey.isPressed ? -1 : 1);

            var hub = ColorSignalHub.Instance;
            if (hub != null)
            {
                foreach (var (key, color) in k_ColorKeys)
                {
                    bool held = kb[key].isPressed;
                    if (held == m_ColorHeld[(int)color]) continue;
                    m_ColorHeld[(int)color] = held;
                    hub.DebugSetHeld(color, held);
                }
            }
        }

        int m_GiveIndex = -1;

        /// <summary>F12 / Shift+F12: 追加した道（ID 18〜）と追加オブジェクトを 1 つずつ VR に渡す（VR で置いて試す用）。</summary>
        void GiveNextNewItem(GameManager game, int step)
        {
            var ids = new System.Collections.Generic.List<int>();
            foreach (var item in game.Catalog.items)
                if (item is PathPieceDefinition p && p.id >= 18) ids.Add(p.id);
            if (ids.Count == 0) return;
            ids.Sort();
            m_GiveIndex = (m_GiveIndex + step + ids.Count) % ids.Count;
            game.SendDebugGive(ids[m_GiveIndex]);
        }

        void PlaceInFront()
        {
            var inventory = VRInventory.Instance;
            if (inventory == null) return;

            Transform viewer = PCPlayerController.Local != null ? PCPlayerController.Local.transform
                : Camera.main != null ? Camera.main.transform : null;
            if (viewer == null) return;

            var forward = Vector3.ProjectOnPlane(viewer.forward, Vector3.up).normalized;
            var pos = viewer.position + forward * m_PlaceDistance;
            // 足元の高さに合わせる（PC の足元より少し下）
            if (PCPlayerController.Local != null) pos.y = PCPlayerController.Local.transform.position.y - 0.5f;
            byte rot = (byte)(Mathf.RoundToInt(viewer.eulerAngles.y / 90f) & 3);
            inventory.DebugPlaceFirst(pos, rot);
        }

        void OnGUI()
        {
            if (!DebugFlags.Enabled || !m_ShowOverlay) return;
            m_Style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 13, richText = true };

            var nm = NetworkManager.Singleton;
            var boot = TestSessionBootstrap.Instance;
            string net = nm == null ? "NetworkManager なし"
                : nm.IsHost ? $"Host（接続 {nm.ConnectedClientsIds.Count}）"
                : nm.IsConnectedClient ? "Client" : (boot != null ? boot.ConnectionStatus : "未接続");
            var game = GameManager.Instance;
            string auth = GameAuthority.HasAuthority ? "権限者" : "非権限者";
            string state = game != null && game.IsSpawned ? $"{game.State} / CP {game.CurrentCheckpoint} / 区間 {game.Section} / {game.Mode}" : "-";

            string text =
                $"<b>TEST</b>  ロール <b>{RoleResolver.Current}</b>  {net}  {auth}\n" +
                $"状態 {state}\n" +
                "F1 開始  F2 目の前に配置  F3 補充  F4 ギブアップ  F5 次のCP  F6 最初から  F7 空にする  F8 表示  F9 破壊アイテム  F11 床を足元へ  F12 新しい道を渡す（Shift で戻る）\n" +
                "F10 自動検証  Z X C V = 色ボタン 赤 青 黄 緑（押している間）";
            GUI.Box(new Rect(Screen.width - 560, 12, 548, 82), text, m_Style);
        }
    }
}
