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
        OutOfArea,
        Overlap,
        OverlapsPlayer,
        InvalidTarget,
        Protected,
        NotAllowed,
    }

    public static class PlacementResultText
    {
        public static string ToJapanese(this PlacementResult r) => r switch
        {
            PlacementResult.Ok => "OK",
            PlacementResult.NotPlaying => "今は置けません",
            PlacementResult.NoSuchItem => "そのアイテムは持っていません",
            PlacementResult.WrongItemKind => "このアイテムは使えません",
            PlacementResult.OutOfArea => "配置範囲の外です",
            PlacementResult.Overlap => "他の物と重なっています",
            PlacementResult.OverlapsPlayer => "PC プレイヤーと重なっています",
            PlacementResult.InvalidTarget => "壊せる道を狙ってください",
            PlacementResult.Protected => "PC プレイヤーが乗っている道は壊せません",
            PlacementResult.NotAllowed => "操作できません",
            _ => r.ToString(),
        };
    }

    /// <summary>
    /// 道を置けるかの判定。VR のプレビューと権限者の最終判定で同じものを使う。
    /// </summary>
    public static class PlacementRules
    {
        // 余白と PC の大きさは BabelTuning（Babel/Tuning ウィンドウ）で調整する
        static float TouchMargin => BabelTuning.Current.placementTouchMargin;
        static float PlayerRadius => BabelTuning.Current.playerRadius;
        static float PlayerHeight => BabelTuning.Current.playerHeight;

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

        public static PlacementResult Validate(PathPieceDefinition def, Vector3 position, Quaternion rotation, VRStation station)
        {
            if (def == null) return PlacementResult.NoSuchItem;

            var bounds = def.LocalBounds;
            if (station != null && !CornersInside(bounds, position, rotation, station))
                return PlacementResult.OutOfArea;

            if (OverlapsAnyPlayer(bounds, position, rotation, 0f))
                return PlacementResult.OverlapsPlayer;

            var center = position + rotation * bounds.center;
            var half = Vector3.Max(bounds.extents - Vector3.one * TouchMargin, Vector3.one * 0.01f);
            int n = Physics.OverlapBoxNonAlloc(center, half, s_Hits, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = s_Hits[i];
                if (c == null || IsIgnored(c)) continue;
                if (c is CharacterController) return PlacementResult.OverlapsPlayer;
                return PlacementResult.Overlap;
            }
            return PlacementResult.Ok;
        }

        static bool CornersInside(Bounds b, Vector3 position, Quaternion rotation, VRStation station)
        {
            var min = b.min;
            var max = b.max;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                if (!station.Contains(position + rotation * corner)) return false;
            }
            return true;
        }

        public static bool IsIgnored(Collider c) => c.isTrigger || c.GetComponentInParent<PlacementIgnore>() != null;

        /// <summary>PC プレイヤー（ローカル操作中のキャラクターと、ネットワーク上の PC アバター）が箱に入っているか。</summary>
        public static bool OverlapsAnyPlayer(Bounds localBounds, Vector3 position, Quaternion rotation, float extraMargin)
        {
            foreach (var p in PlayerPositions())
            {
                // 足元から頭までの 3 点で近似
                for (int k = 0; k < 3; k++)
                {
                    var point = p + Vector3.up * (PlayerHeight * k / 2f);
                    var local = Quaternion.Inverse(rotation) * (point - position) - localBounds.center;
                    var half = localBounds.extents + Vector3.one * (PlayerRadius + extraMargin);
                    if (Mathf.Abs(local.x) < half.x && Mathf.Abs(local.y) < half.y && Mathf.Abs(local.z) < half.z)
                        return true;
                }
            }
            return false;
        }

        static readonly List<Vector3> s_Positions = new();

        static List<Vector3> PlayerPositions()
        {
            s_Positions.Clear();
            if (PCPlayerController.Local != null) s_Positions.Add(PCPlayerController.Local.transform.position);
            foreach (var p in Object.FindObjectsByType<PCNetworkPlayer>(FindObjectsSortMode.None))
                if (p.IsSpawned && !p.IsOwner) s_Positions.Add(p.transform.position);
            return s_Positions;
        }
    }
}
