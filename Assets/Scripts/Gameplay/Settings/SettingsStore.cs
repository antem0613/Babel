using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 設定の保存先（Easy Save のファイル settings.es3）。記録（records.es3）と同じく Easy Save を使う。
    /// 読み書きはメモリ上のキャッシュに対して行い、変わったものは少し遅らせてまとめてファイルに書く
    /// （スライダーを動かしている間、毎フレーム書かないため）。終了時・アプリが裏に回ったときにも書く。
    /// </summary>
    public static class SettingsStore
    {
        public const string k_File = "settings.es3";
        const float k_FlushDelay = 0.5f;

        static ES3Settings s_Cache;
        static bool s_Dirty;
        static float s_FlushAt;
        static Flusher s_Flusher;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Cache = null;
            s_Dirty = false;
            s_Flusher = null;
        }

        static ES3Settings Cache
        {
            get
            {
                if (s_Cache == null)
                {
                    // キャッシュに無いまま読むと空のファイルとして扱われるので、最初にファイルを読み込んでおく
                    try { if (ES3.FileExists(k_File)) ES3.CacheFile(k_File); }
                    catch (System.Exception e) { Debug.LogWarning($"[SettingsStore] 設定のファイルを読めませんでした: {e.Message}"); }
                    s_Cache = new ES3Settings(k_File, ES3.Location.Cache);
                }
                return s_Cache;
            }
        }

        public static bool Has(string key) => ES3.KeyExists(key, Cache);

        public static T Load<T>(string key, T defaultValue)
        {
            try { return ES3.Load(key, defaultValue, Cache); }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[SettingsStore] {key} を読めませんでした: {e.Message}");
                return defaultValue;
            }
        }

        public static void Save<T>(string key, T value)
        {
            ES3.Save(key, value, Cache);
            MarkDirty();
        }

        public static void Delete(string key)
        {
            if (!Has(key)) return;
            ES3.DeleteKey(key, Cache);
            MarkDirty();
        }

        /// <summary>まだ書いていない変更を、すぐファイルに書く。</summary>
        public static void Flush()
        {
            if (!s_Dirty) return;
            s_Dirty = false;
            try { ES3.StoreCachedFile(Cache); }
            catch (System.Exception e) { Debug.LogWarning($"[SettingsStore] 設定を保存できませんでした: {e.Message}"); }
        }

        static void MarkDirty()
        {
            s_Dirty = true;
            s_FlushAt = Time.unscaledTime + k_FlushDelay;
            if (s_Flusher == null && Application.isPlaying)
            {
                var go = new GameObject(nameof(SettingsStore)) { hideFlags = HideFlags.HideInHierarchy };
                Object.DontDestroyOnLoad(go);
                s_Flusher = go.AddComponent<Flusher>();
            }
        }

        class Flusher : MonoBehaviour
        {
            void Update()
            {
                if (s_Dirty && Time.unscaledTime >= s_FlushAt) Flush();
            }

            void OnApplicationPause(bool paused)
            {
                if (paused) Flush();
            }

            void OnApplicationFocus(bool focused)
            {
                if (!focused) Flush();
            }

            void OnApplicationQuit() => Flush();
            void OnDestroy() => Flush();
        }
    }
}
