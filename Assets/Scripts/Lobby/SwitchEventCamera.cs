using UnityEngine;
using UnityEngine.XR.Management;

public class SwitchEventCamera : MonoBehaviour
{
    [SerializeField] Camera vrCamera, pcCamera;
    [SerializeField] GameObject vrLocal;
    Canvas canvas;

    private void Awake()
    {
        canvas = GetComponent<Canvas>();
        
        if (RoleResolver.IsVR)
        {
            vrLocal.SetActive(true);
            pcCamera.gameObject.SetActive(false);
            canvas.worldCamera = vrCamera;
        }
        else
        {
            vrLocal.SetActive(false);
            pcCamera.gameObject.SetActive(true);
            canvas.worldCamera = pcCamera;
        }
    }
}
