using UnityEngine;

namespace Babel.Gameplay
{
    public enum SoundCategory
    {
        /// <summary>効果音</summary>
        Effects,
        /// <summary>BGM</summary>
        Music,
    }

    /// <summary>
    /// AudioSource の音量に、設定画面の「効果音」か「BGM」の音量を掛ける。音を鳴らすオブジェクトに一緒に付ける。
    /// AudioSource のインスペクターの音量がそのまま基準になる（設定が 100% のときの音量）。
    /// 全体の音量は <see cref="AudioListener.volume"/> に入っているので、ここでは掛けない。
    /// コードで PlayOneShot するときは <see cref="Scale"/> を掛ける。
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class SoundVolume : MonoBehaviour
    {
        [SerializeField] SoundCategory m_Category = SoundCategory.Effects;

        AudioSource m_Source;
        float m_BaseVolume;

        public SoundCategory Category
        {
            get => m_Category;
            set { m_Category = value; Apply(); }
        }

        /// <summary>この種類の音にかける倍率（0〜1）。</summary>
        public static float Scale(SoundCategory category) => category == SoundCategory.Music
            ? GameSettings.MusicVolume.Value
            : GameSettings.EffectsVolume.Value;

        void Awake()
        {
            m_Source = GetComponent<AudioSource>();
            m_BaseVolume = m_Source.volume;
        }

        void OnEnable()
        {
            GameSettings.Changed += Apply;
            Apply();
        }

        void OnDisable() => GameSettings.Changed -= Apply;

        /// <summary>基準の音量（設定が 100% のときの音量）を変える。AudioSource.volume を直接変えずにこちらを使う。</summary>
        public void SetBaseVolume(float volume)
        {
            m_BaseVolume = volume;
            Apply();
        }

        void Apply()
        {
            if (m_Source != null) m_Source.volume = m_BaseVolume * Scale(m_Category);
        }
    }
}
