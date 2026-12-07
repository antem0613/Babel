using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Babel.Gameplay
{
    /// <summary>1 回のゲームの結果。自己ベストとして保存する。</summary>
    [Serializable]
    public class GameRecord
    {
        public double time;
        public float height;
        public int checkpoints;
        public int placed;
        public string date;
    }

    /// <summary>
    /// 自己ベストの保存と読み出し（Easy Save 3、端末ごと）。シーンとモードごとに 1 つ持つ。
    /// 通常モードはクリアタイムが短いほど、エンドレスは到達高さが高いほど良い記録。
    /// </summary>
    public static class PersonalRecords
    {
        const string k_File = "records.es3";

        /// <summary>直前に終わったゲームの記録と、それが新記録だったか。</summary>
        public static GameRecord Last { get; private set; }
        public static bool LastIsNew { get; private set; }

        static string Key(GameMode mode) => $"{SceneManager.GetActiveScene().name}/{mode}";

        // 画面表示で毎フレーム読むので、一度読んだものは覚えておく
        static readonly Dictionary<string, GameRecord> s_Cache = new();

        /// <summary>今のシーンのそのモードの自己ベスト。無ければ null。</summary>
        public static GameRecord Best(GameMode mode)
        {
            var key = Key(mode);
            if (s_Cache.TryGetValue(key, out var cached)) return cached;
            GameRecord best = null;
            try
            {
                if (ES3.KeyExists(key, k_File)) best = ES3.Load<GameRecord>(key, k_File);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PersonalRecords] 記録を読めませんでした: {e.Message}");
            }
            s_Cache[key] = best;
            return best;
        }

        /// <summary>ゲームが終わったら呼ぶ。自己ベストを超えていれば保存して true。</summary>
        public static bool Submit(GameMode mode, GameRecord record)
        {
            record.date = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            var best = Best(mode);
            bool isNew = best == null || IsBetter(mode, record, best);
            Last = record;
            LastIsNew = isNew;
            if (!isNew) return false;
            s_Cache[Key(mode)] = record;
            try
            {
                ES3.Save(Key(mode), record, k_File);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PersonalRecords] 記録を保存できませんでした: {e.Message}");
            }
            return true;
        }

        public static bool IsBetter(GameMode mode, GameRecord a, GameRecord b) => mode == GameMode.Normal
            ? a.time < b.time
            : a.height > b.height || (Mathf.Approximately(a.height, b.height) && a.checkpoints > b.checkpoints);

        /// <summary>テスト用。今のシーンのそのモードの記録を消す。</summary>
        public static void Clear(GameMode mode)
        {
            if (ES3.KeyExists(Key(mode), k_File)) ES3.DeleteKey(Key(mode), k_File);
            s_Cache.Remove(Key(mode));
            Last = null;
            LastIsNew = false;
        }

        /// <summary>結果画面に出す 1 行（例: 「自己ベスト 03:12」「新記録！」）。</summary>
        public static string ResultLine(GameMode mode)
        {
            if (Last != null && LastIsNew) return "<color=#ffd84a>★ 新記録！ ★</color>";
            var best = Best(mode);
            if (best == null) return "";
            return mode == GameMode.Normal
                ? $"自己ベスト {VRStatusDisplay.FormatTime(best.time)}"
                : $"自己ベスト 高さ {best.height:0} m / CP {best.checkpoints}";
        }
    }
}
