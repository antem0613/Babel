using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    public enum PlacementResult : byte
    {
        Ok,
        NotPlaying,
        NoSuchItem,
        WrongItemKind,
        Overlap,
        OverlapsPlayer,
        InvalidTarget,
        Protected,
        NotAllowed,
        NoSupport,
        NoSocket,
        SocketUsed,
        ZiplineOutOfRange,
        ZiplineCanConnect,
        OutOfHeightRange,
    }

    public static class PlacementResultText
    {
        public static string ToJapanese(this PlacementResult r) => r switch
        {
            PlacementResult.Ok => "OK",
            PlacementResult.NotPlaying => "今は置けません",
            PlacementResult.NoSuchItem => "そのアイテムは持っていません",
            PlacementResult.WrongItemKind => "このアイテムは使えません",
            PlacementResult.Overlap => "他の物と重なっています",
            PlacementResult.OverlapsPlayer => "PC プレイヤーと重なっています",
            PlacementResult.InvalidTarget => "壊せる道を狙ってください",
            PlacementResult.Protected => "PC プレイヤーが乗っている道は壊せません",
            PlacementResult.NotAllowed => "操作できません",
            PlacementResult.NoSupport => "置いた道や足場の上に付けてください",
            PlacementResult.NoSocket => "ジップラインは道のソケットに立ててください",
            PlacementResult.SocketUsed => "そのソケットはもう使われています",
            PlacementResult.ZiplineOutOfRange => "長さか傾きが範囲の外です",
            PlacementResult.ZiplineCanConnect => "つなげられる場所があります",
            PlacementResult.OutOfHeightRange => "今のチェックポイントと次のチェックポイントの間の高さに置いてください",
            _ => r.ToString(),
        };
    }

    /// <summary>
    /// 道を置けるかの判定。VR のプレビューと権限者の最終判定で同じものを使う。
    /// </summary>
    public static class PlacementRules
    {
        // 余白と PC の大きさはシーンの GameManager（ルール）で調整する
        static readonly GameRules s_Defaults = new();
        static GameRules Rules => GameManager.Instance != null ? GameManager.Instance.Rules : s_Defaults;

        static readonly Collider[] s_Hits = new Collider[32];

        public static Vector3 Snap(Vector3 position, float grid)
        {
            if (grid <= 0f) return position;
            return new Vector3(
                Mathf.Round(position.x / grid) * grid,
                Mathf.Round(position.y / grid) * grid,
                Mathf.Round(position.z / grid) * grid);
        }

        public static Quaternion RotationFromStep(byte step) => Quaternion.Euler(0f, 90f * (step % 4), 0f);

        /// <summary>道を置けるか。どこにでも置け、他の物や PC プレイヤーと重なるときだけ断る。</summary>
        public static PlacementResult Validate(PathPieceDefinition def, Vector3 position, Quaternion rotation) =>
            Validate(def, 0, position, rotation);

        /// <summary>パターン番号 variant の形で置けるか。</summary>
        public static PlacementResult Validate(PathPieceDefinition def, int variant, Vector3 position, Quaternion rotation)
        {
            if (def == null) return PlacementResult.NoSuchItem;

            var bounds = def.GetBounds(variant);

            // 回転は Y 軸まわりだけなので、高さの範囲は位置と箱の上下で決まる
            if (TryGetHeightRange(out float low, out float high) &&
                (position.y + bounds.max.y < low || position.y + bounds.min.y > high))
                return PlacementResult.OutOfHeightRange;

            if (OverlapsAnyPlayer(bounds, position, rotation, 0f))
                return PlacementResult.OverlapsPlayer;

            var center = position + rotation * bounds.center;
            var half = Vector3.Max(bounds.extents - Vector3.one * Rules.placementTouchMargin, Vector3.one * 0.01f);
            int n = Physics.OverlapBoxNonAlloc(center, half, s_Hits, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = s_Hits[i];
                if (c == null || IsIgnored(c)) continue;
                if (c is CharacterController) return PlacementResult.OverlapsPlayer;
                return PlacementResult.Overlap;
            }
            if (def is AttachmentDefinition attachment && !HasSupport(attachment, position, rotation))
                return PlacementResult.NoSupport;
            return PlacementResult.Ok;
        }

        /// <summary>
        /// 道を置ける高さの範囲。下は今の復帰先（通過した最後のチェックポイント、まだなら PC のスポーン）、
        /// 上は次の目標（次のチェックポイント、ゴールが有効ならゴール）。次が無ければ上は無制限。
        /// 道の箱がこの範囲に少しでも掛かっていれば置ける。ゲーム中でなければ false（制限しない）。
        /// </summary>
        public static bool TryGetHeightRange(out float low, out float high)
        {
            low = float.NegativeInfinity;
            high = float.PositiveInfinity;
            var game = GameManager.Instance;
            var track = game != null ? game.Track : null;
            if (game == null || !game.IsSpawned || track == null) return false;

            int current = game.CurrentCheckpoint;
            low = track.RespawnPoint(current, game.Rules).y;
            Checkpoint next = game.IsGoalActive ? track.goal : track.GetCheckpoint(current + 1, game.Rules);
            if (next != null) high = (next.respawnPoint != null ? next.respawnPoint : next.transform).position.y;
            return true;
        }

        static readonly RaycastHit[] s_RayHits = new RaycastHit[16];

        /// <summary>追加オブジェクトのすべての支え点の真下に、道や足場（追加オブジェクト以外の固い物）があるか。</summary>
        public static bool HasSupport(AttachmentDefinition def, Vector3 position, Quaternion rotation)
        {
            const float lift = 0.2f;
            foreach (var anchor in def.anchors)
            {
                var origin = position + rotation * anchor + Vector3.up * lift;
                int n = Physics.RaycastNonAlloc(origin, Vector3.down, s_RayHits, lift + def.supportDistance, ~0, QueryTriggerInteraction.Ignore);
                bool supported = false;
                for (int i = 0; i < n && !supported; i++)
                {
                    var c = s_RayHits[i].collider;
                    if (c == null || IsIgnored(c) || c is CharacterController) continue;
                    var placed = PlacedPieceInstance.FromCollider(c);
                    if (placed != null && placed.Definition is AttachmentDefinition) continue;
                    supported = true;
                }
                if (!supported) return false;
            }
            return true;
        }

        public static bool IsIgnored(Collider c) => c.isTrigger || c.GetComponentInParent<PlacementIgnore>() != null;

        /// <summary>PC プレイヤー（ローカル操作中のキャラクターと、ネットワーク上の PC アバター）が箱に入っているか。</summary>
        public static bool OverlapsAnyPlayer(Bounds localBounds, Vector3 position, Quaternion rotation, float extraMargin)
        {
            foreach (var p in PCFeetPositions())
            {
                // 足元から頭までの 3 点で近似
                for (int k = 0; k < 3; k++)
                {
                    var point = p + Vector3.up * (Rules.playerHeight * k / 2f);
                    var local = Quaternion.Inverse(rotation) * (point - position) - localBounds.center;
                    var half = localBounds.extents + Vector3.one * (Rules.playerRadius + extraMargin);
                    if (Mathf.Abs(local.x) < half.x && Mathf.Abs(local.y) < half.y && Mathf.Abs(local.z) < half.z)
                        return true;
                }
            }
            return false;
        }

        static readonly List<Vector3> s_Positions = new();

        /// <summary>PC プレイヤーの足元（ローカル操作中のキャラクターと、ネットワーク上の PC アバター）。返すリストは使い回し。</summary>
        public static List<Vector3> PCFeetPositions()
        {
            s_Positions.Clear();
            if (PCPlayerController.Local != null) s_Positions.Add(PCPlayerController.Local.transform.position);
            foreach (var p in Object.FindObjectsByType<PCNetworkPlayer>(FindObjectsSortMode.None))
                if (p.IsSpawned && !p.IsOwner) s_Positions.Add(p.transform.position);
            return s_Positions;
        }
    }
}
