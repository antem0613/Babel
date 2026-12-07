using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 道の上のジップラインを立てられる場所。道の Prefab の子に置く（位置がゲートの足元、+Z がゲートの既定の向き）。
    /// 道の中での番号は子の並び順（全クライアントで同じ Prefab なので一致する）。
    /// </summary>
    public class ZiplineSocket : MonoBehaviour
    {
        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, 0.25f);
            Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 1f);
        }
    }
}
