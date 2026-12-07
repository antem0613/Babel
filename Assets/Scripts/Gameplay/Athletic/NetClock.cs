using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>全クライアントでそろう時刻（接続中はサーバー時刻）。決まった動きをする床の位置計算に使う。</summary>
    public static class NetClock
    {
        public static double Now
        {
            get
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                return nm != null && nm.IsListening ? nm.ServerTime.Time : Time.timeAsDouble;
            }
        }
    }
}
