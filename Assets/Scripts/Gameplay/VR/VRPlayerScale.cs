using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

namespace Babel.Gameplay
{
    /// <summary>
    /// VR プレイヤーを PC プレイヤーより大きくする。XR Origin ごと拡大するので、目の高さも手の届く範囲も
    /// <see cref="GameRules.vrPlayerScale"/> 倍になる（世界が小さく見える）。移動の速さも同じ倍率にする。
    /// 倍率はゲームのシーンの GameManager から引き、待機画面などゲームの外では等倍。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class VRPlayerScale : MonoBehaviour
    {
        /// <summary>いまの VR プレイヤーの倍率。ゲームの外では 1。</summary>
        public static float Current
        {
            get
            {
                var game = GameManager.Instance;
                return game != null && game.Rules != null ? Mathf.Max(0.01f, game.Rules.vrPlayerScale) : 1f;
            }
        }

        /// <summary>この XR Origin の今の倍率（見た目や距離を合わせる用）。</summary>
        public static float Of(Transform t)
        {
            var origin = t != null ? t.GetComponentInParent<XROrigin>() : null;
            return origin != null ? origin.transform.lossyScale.y : 1f;
        }

        XROrigin m_Origin;
        ContinuousMoveProvider[] m_MoveProviders;
        float[] m_BaseMoveSpeeds;
        float m_Applied = float.NaN;

        void Start()
        {
            m_Origin = GetComponentInParent<XROrigin>();
            if (m_Origin == null) m_Origin = FindFirstObjectByType<XROrigin>();
            if (m_Origin == null) return;
            m_MoveProviders = m_Origin.GetComponentsInChildren<ContinuousMoveProvider>(true);
            m_BaseMoveSpeeds = new float[m_MoveProviders.Length];
            for (int i = 0; i < m_MoveProviders.Length; i++) m_BaseMoveSpeeds[i] = m_MoveProviders[i].moveSpeed;
        }

        void Update()
        {
            if (m_Origin == null) return;
            float scale = Current;
            if (Mathf.Approximately(scale, m_Applied)) return;
            m_Applied = scale;

            // 足元（XR Origin の位置）はそのままで大きくなる
            m_Origin.transform.localScale = Vector3.one * scale;
            for (int i = 0; i < m_MoveProviders.Length; i++)
                if (m_MoveProviders[i] != null) m_MoveProviders[i].moveSpeed = m_BaseMoveSpeeds[i] * scale;
        }
    }
}
