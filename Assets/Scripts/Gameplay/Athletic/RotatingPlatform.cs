using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 一定の速さで縦軸のまわりを回る床。道のルートに付け、回す部分を <see cref="rotor"/> に指定する
    /// （速さを道の Prefab のルートで調整できるように）。角度はネットワーク時刻から計算するので各クライアントでそろう。
    /// 上に乗った PC を運ぶため、回す部分には <see cref="PlatformMotion"/> を付ける。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class RotatingPlatform : MonoBehaviour
    {
        [Tooltip("回る速さ（度/秒）。負なら逆回り")]
        public float degreesPerSecond = 30f;
        [Tooltip("回転のずらし（度）")]
        public float phase;
        [Tooltip("回す部分。未設定ならこのオブジェクト")]
        public Transform rotor;

        Quaternion m_Base;

        Transform Target => rotor != null ? rotor : transform;

        void Awake() => m_Base = Target.localRotation;

        void Update()
        {
            float angle = (float)((NetClock.Now * degreesPerSecond + phase) % 360.0);
            Target.localRotation = m_Base * Quaternion.Euler(0f, angle, 0f);
        }
    }
}
