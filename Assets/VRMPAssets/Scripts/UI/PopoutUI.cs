using UnityEngine;

namespace XRMultiplayer
{
    public class PopoutUI : MonoBehaviour
    {
        [SerializeField] bool m_HideOnStart = false;
        [SerializeField] float m_DistanceFromFace = .25f;
        [SerializeField] float m_YOffset;
        Transform mainCamTransform;

        private void Start()
        {
            if (m_HideOnStart)
                gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (mainCamTransform == null)
            {
                mainCamTransform = Camera.main.transform;
            }

            transform.position = mainCamTransform.position;

            Vector3 rot = mainCamTransform.eulerAngles;
            rot.x = 0;
            rot.z = 0;
            transform.rotation = Quaternion.Euler(rot);

            transform.position += transform.forward * m_DistanceFromFace;
            transform.position += Vector3.up * -m_YOffset;
        }
    }
}
