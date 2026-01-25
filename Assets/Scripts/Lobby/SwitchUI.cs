using UnityEngine;
using UnityEngine.XR.Management;

public class SwitchUI : MonoBehaviour
{
    [SerializeField] GameObject vrUI, pcUI;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Awake()
    {
        if (XRGeneralSettings.Instance.Manager.activeLoader != null)
        {
            pcUI.SetActive(false);
        }
        else
        {
            vrUI.SetActive(false);
        }
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
