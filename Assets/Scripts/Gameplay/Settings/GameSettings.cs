using System;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// プレイヤーが設定画面で変える値。Easy Save のファイル（<see cref="SettingsStore"/>）に保存する。
    /// PC と VR で別の項目はキーを分けてあるので、同じ PC で両方のロールを試しても混ざらない。
    /// 既定値は、元になるコンポーネント（カメラの視野角、スナップターンの角度）の値を起動時に入れて使う。
    /// </summary>
    public static class GameSettings
    {
        /// <summary>どれかの値が変わったとき。</summary>
        public static event Action Changed;

        // 共通
        public static readonly FloatSetting MasterVolume = new("masterVolume", 1f);
        public static readonly FloatSetting VoiceInputVolume = new("voiceInputVolume", 0.5f);
        public static readonly FloatSetting VoiceOutputVolume = new("voiceOutputVolume", 0.5f);
        public static readonly FloatSetting EffectsVolume = new("effectsVolume", 1f);
        public static readonly FloatSetting MusicVolume = new("musicVolume", 1f);
        /// <summary>ボイスチャットを、キーを押している間だけ話す（false なら常に話す）。</summary>
        public static readonly BoolSetting PushToTalk = new("pushToTalk", false);

        // VR
        public static readonly FloatSetting SnapTurnAngle = new("vr.snapTurnAngle", 45f);
        public static readonly FloatSetting HeightOffset = new("vr.heightOffset", 0f);
        /// <summary>スティックで回すとき、なめらかに回す（false ならスナップターン）。</summary>
        public static readonly BoolSetting SmoothTurn = new("vr.smoothTurn", false);
        /// <summary>なめらかに回すときの速さ（度/秒）。</summary>
        public static readonly FloatSetting SmoothTurnSpeed = new("vr.smoothTurnSpeed", 60f);

        // PC
        public static readonly FloatSetting MouseSensitivity = new("pc.mouseSensitivity", 1f);
        public static readonly FloatSetting PadSensitivity = new("pc.padSensitivity", 1f);
        public static readonly BoolSetting InvertY = new("pc.invertY", false);
        public static readonly FloatSetting FieldOfView = new("pc.fieldOfView", 70f);
        /// <summary>走るキーを、押すたびに切り替える（false なら押している間だけ）。</summary>
        public static readonly BoolSetting RunToggle = new("pc.runToggle", false);
        /// <summary>しゃがむキーを、押すたびに切り替える（false なら押している間だけ）。</summary>
        public static readonly BoolSetting CrouchToggle = new("pc.crouchToggle", false);

        internal static void RaiseChanged()
        {
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Changed = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplyGlobal()
        {
            // 全体の音量はどのシーンでも効くように、ここで AudioListener に入れる
            AudioListener.volume = MasterVolume.Value;
            Changed += () => AudioListener.volume = MasterVolume.Value;
        }
    }

    public sealed class FloatSetting
    {
        readonly string m_Key;

        /// <summary>保存された値が無いときの値。起動時に元のコンポーネントの値で上書きしてよい。</summary>
        public float Default;

        public FloatSetting(string key, float defaultValue)
        {
            m_Key = key;
            Default = defaultValue;
        }

        float? m_Saved;
        bool m_Loaded;

        /// <summary>毎フレーム読んでもよい（保存した値は覚えておく）。</summary>
        public float Value
        {
            get
            {
                if (!m_Loaded)
                {
                    m_Saved = SettingsStore.Has(m_Key) ? SettingsStore.Load(m_Key, Default) : null;
                    m_Loaded = true;
                }
                return m_Saved ?? Default;
            }
            set
            {
                if (m_Loaded && m_Saved.HasValue && Mathf.Approximately(m_Saved.Value, value)) return;
                SettingsStore.Save(m_Key, value);
                m_Saved = value;
                m_Loaded = true;
                GameSettings.RaiseChanged();
            }
        }

        public void Reset()
        {
            if (!SettingsStore.Has(m_Key)) return;
            SettingsStore.Delete(m_Key);
            m_Saved = null;
            m_Loaded = true;
            GameSettings.RaiseChanged();
        }
    }

    public sealed class BoolSetting
    {
        readonly string m_Key;
        public bool Default;

        public BoolSetting(string key, bool defaultValue)
        {
            m_Key = key;
            Default = defaultValue;
        }

        bool? m_Saved;
        bool m_Loaded;

        /// <summary>毎フレーム読んでもよい（保存した値は覚えておく）。</summary>
        public bool Value
        {
            get
            {
                if (!m_Loaded)
                {
                    m_Saved = SettingsStore.Has(m_Key) ? SettingsStore.Load(m_Key, Default) : null;
                    m_Loaded = true;
                }
                return m_Saved ?? Default;
            }
            set
            {
                if (m_Loaded && m_Saved == value) return;
                SettingsStore.Save(m_Key, value);
                m_Saved = value;
                m_Loaded = true;
                GameSettings.RaiseChanged();
            }
        }

        public void Reset()
        {
            if (!SettingsStore.Has(m_Key)) return;
            SettingsStore.Delete(m_Key);
            m_Saved = null;
            m_Loaded = true;
            GameSettings.RaiseChanged();
        }
    }
}
