using System.Globalization;
using System.Text;
using Babel.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace Babel.Testing
{
    /// <summary>
    /// 自動テスト・外部ツール用の操作口。エディタのブリッジ（"hook" コマンド）から呼ばれる。
    /// 引数はすべて文字列で、結果を文字列で返す。キー入力を介さずにゲームの処理を直接動かす。
    /// </summary>
    public static class TestHooks
    {
        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        static int I(string s) => int.Parse(s, CultureInfo.InvariantCulture);

        public static string Dump(string[] args)
        {
            var sb = new StringBuilder();
            var nm = NetworkManager.Singleton;
            sb.AppendLine($"role={RoleResolver.Current} listening={nm != null && nm.IsListening} host={nm != null && nm.IsHost} authority={GameAuthority.HasAuthority} clients={(nm != null && nm.IsServer ? nm.ConnectedClientsIds.Count : -1)}");
            var game = GameManager.Instance;
            if (game != null && game.IsSpawned)
                sb.AppendLine($"state={game.State} mode={game.Mode} cp={game.CurrentCheckpoint} section={game.Section} storyCps={game.StoryCheckpointCount} goalActive={game.IsGoalActive} maxHeight={game.MaxHeight:0.00} placedTotal={game.PlacedTotal} attempt={game.Attempt} elapsed={game.ElapsedSeconds:0.0} stuckIn={game.StuckRemaining:0.0}");
            else sb.AppendLine("game=not spawned");

            var inv = VRInventory.Instance;
            if (inv != null && inv.IsSpawned) sb.AppendLine($"inventory=[{string.Join(",", inv.ToList())}] cap={inv.Capacity}");

            var reg = PlacedPieceRegistry.Instance;
            if (reg != null && reg.IsSpawned)
            {
                sb.Append($"pieces={reg.Count}:");
                foreach (var kv in reg.Instances)
                    if (kv.Value != null) sb.Append($" #{kv.Key}(item {kv.Value.ItemId} @ {Fmt(kv.Value.transform.position)} sec {kv.Value.Section})");
                sb.AppendLine();
            }

            var hub = ColorSignalHub.Instance;
            if (hub != null && hub.IsSpawned) sb.AppendLine($"colorsHeld=0b{System.Convert.ToString(hub.HeldMask, 2).PadLeft(4, '0')}");

            var pc = PCPlayerController.Local;
            if (pc != null) sb.AppendLine($"pc pos={Fmt(pc.transform.position)} grounded={pc.IsGrounded} canMove={pc.canMove}");
            var emote = PCEmoteController.Local;
            if (emote != null) sb.AppendLine($"emote playing={emote.IsPlaying} index={emote.CurrentIndex}");
            var interactor = pc != null ? pc.GetComponent<PCInteractor>() : null;
            if (interactor != null) sb.AppendLine($"interactable={(interactor.Current != null ? interactor.Current.Prompt : "-")}");

            foreach (var p in Object.FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
                sb.AppendLine($"player owner={p.OwnerClientId} role={p.playerRole} pos={Fmt(p.transform.position)} local={p.IsLocalPlayer}");

            foreach (var host in PuzzleHost.All)
            {
                if (host == null) continue;
                sb.Append($"puzzle {host.name} uid={host.Uid}:");
                foreach (var e in host.Elements) sb.Append($" {e.GetType().Name}={(e.IsOn ? "ON" : "off")}");
                sb.AppendLine();
            }
            return sb.ToString();
        }

        static string Fmt(Vector3 v) => $"({v.x:0.00},{v.y:0.00},{v.z:0.00})";

        /// <summary>run &lt;シナリオ名|all&gt; — <see cref="ScenarioRunner"/> を実行。</summary>
        public static string Run(string[] args)
        {
            var r = ScenarioRunner.Instance;
            if (r == null) return "no ScenarioRunner in scene";
            return r.Run(args.Length > 0 ? args[0] : "all");
        }

        /// <summary>シナリオの実行状況。</summary>
        public static string Scenario(string[] args)
        {
            var r = ScenarioRunner.Instance;
            if (r == null) return "no ScenarioRunner in scene";
            return r.IsRunning ? "running" : r.LastSummary;
        }

        /// <summary>lobbytest host|join|joincode:XXXX — 本番シーンでロビーの通しを確かめる。</summary>
        public static string LobbyTest(string[] args) => LobbyTestDriver.Begin(args.Length > 0 ? args[0] : "host");

        public static string LobbyTestStatus(string[] args)
        {
            var d = LobbyTestDriver.Instance;
            if (d == null) return "not started";
            return d.IsRunning ? "running" : d.Summary;
        }

        public static string Emote(string[] args)
        {
            var e = PCEmoteController.Local;
            if (e == null) return "no local emote controller";
            return e.Request(I(args[0])) ? $"emote {args[0]} requested" : "rejected";
        }

        public static string Jump(string[] args)
        {
            var pc = PCPlayerController.Local;
            if (pc == null) return "no PC";
            pc.Jump();
            return "jump";
        }

        /// <summary>move x y — 移動入力を設定（0 0 で停止）。</summary>
        public static string Move(string[] args)
        {
            var pc = PCPlayerController.Local;
            if (pc == null) return "no PC";
            pc.SetMoveInput(new Vector2(F(args[0]), F(args[1])));
            return "move set";
        }

        /// <summary>face yaw — 向きを度で設定。</summary>
        public static string Face(string[] args)
        {
            var pc = PCPlayerController.Local;
            if (pc == null) return "no PC";
            pc.transform.rotation = Quaternion.Euler(0, F(args[0]), 0);
            return "faced";
        }

        public static string Teleport(string[] args)
        {
            var pc = PCPlayerController.Local;
            if (pc == null) return "no PC";
            pc.Teleport(new Vector3(F(args[0]), F(args[1]), F(args[2])), pc.transform.rotation);
            return "teleported";
        }

        public static string Interact(string[] args)
        {
            var pc = PCPlayerController.Local;
            var i = pc != null ? pc.GetComponent<PCInteractor>() : null;
            if (i == null) return "no interactor";
            if (i.Current == null) return "nothing to interact";
            i.TryInteract();
            return $"interacted: {i.Current.Prompt}";
        }

        /// <summary>look pitch — 首の角度（下向きが正）。</summary>
        public static string Look(string[] args)
        {
            var pc = PCPlayerController.Local;
            if (pc == null || pc.POV == null || pc.POV.neck == null) return "no POV";
            pc.POV.SetPitch(F(args[0]));
            return "pitch set";
        }

        public static string Debug(string[] args)
        {
            var game = GameManager.Instance;
            if (game == null) return "no game";
            if (!System.Enum.TryParse<DebugCommand>(args[0], out var cmd)) return "unknown command";
            game.SendDebugCommand(cmd);
            return $"sent {cmd}";
        }

        /// <summary>color Red 1 — 色ボタンを押す / 離す。</summary>
        public static string Color(string[] args)
        {
            var hub = ColorSignalHub.Instance;
            if (hub == null) return "no hub";
            if (!System.Enum.TryParse<ColorId>(args[0], out var c)) return "unknown color";
            bool held = args.Length < 2 || args[1] == "1";
            if (RoleResolver.IsVR) hub.SetHeld(c, held); else hub.DebugSetHeld(c, held);
            return $"{c} {(held ? "pressed" : "released")}";
        }

        /// <summary>place slot x y z rot — VR として配置を要求。</summary>
        public static string Place(string[] args)
        {
            var inv = VRInventory.Instance;
            if (inv == null) return "no inventory";
            int slot = I(args[0]);
            if (slot >= inv.Count) return "empty slot";
            var pos = new Vector3(F(args[1]), F(args[2]), F(args[3]));
            if (RoleResolver.IsVR) inv.RequestPlace(slot, inv[slot], pos, (byte)I(args[4]));
            else inv.DebugRequestPlace(slot, inv[slot], pos, (byte)I(args[4]));
            return $"place requested item {inv[slot]}";
        }

        /// <summary>validate slot x y z rot — 配置判定だけ行う（ローカル）。</summary>
        public static string Validate(string[] args)
        {
            var inv = VRInventory.Instance;
            var game = GameManager.Instance;
            if (inv == null || game == null) return "no game";
            int slot = I(args[0]);
            var def = game.Catalog.Get(inv[slot]) as PathPieceDefinition;
            var pos = PlacementRules.Snap(new Vector3(F(args[1]), F(args[2]), F(args[3])), game.Rules.gridSize);
            return PlacementRules.Validate(def, pos, PlacementRules.RotationFromStep((byte)I(args[4])), game.CurrentStation).ToString();
        }

        /// <summary>destroy slot uid — 破壊アイテムを使う。</summary>
        public static string Destroy(string[] args)
        {
            var inv = VRInventory.Instance;
            if (inv == null) return "no inventory";
            int slot = I(args[0]);
            inv.RequestDestroy(slot, inv[slot], I(args[1]));
            return "destroy requested";
        }

        public static string PlaceInFront(string[] args)
        {
            var pc = PCPlayerController.Local;
            var inv = VRInventory.Instance;
            if (pc == null || inv == null) return "no PC/inventory";
            var f = Vector3.ProjectOnPlane(pc.transform.forward, Vector3.up).normalized;
            var pos = pc.transform.position + f * (args.Length > 0 ? F(args[0]) : 3f);
            pos.y = pc.transform.position.y - 0.5f;
            inv.DebugPlaceFirst(pos, (byte)(Mathf.RoundToInt(pc.transform.eulerAngles.y / 90f) & 3));
            return "debug place requested";
        }
    }
}
