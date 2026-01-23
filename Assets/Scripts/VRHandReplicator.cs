using System.Collections.Generic;
using Unity.Netcode;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Inputs;

/// <summary>
/// This class will synchronize the hand poses over the network.
/// It will also allow for the user to control the fidelity of the hand poses and how much data is being sent over the network.
/// This class is going to have major changes in the near future based on the Hand Pose work being done.
/// </summary>
public class VRHandReplicator : NetworkBehaviour
{
    /// <summary>
    /// Controls the level of fidelity and how much data is being sent over the network.
    /// 0 is highest level of fidelity and the most bandwidth, 2 is the lowest and the least bandwidth.
    /// </summary>
    [Header("Hands and Fingers"), Tooltip("0 is highest, 2 is lowest")]
    [Range(0, 2), SerializeField] int m_FidelityLevel;
    [SerializeField, Tooltip("Determines minimum value threshold for updating finger rotations")] float m_MinUpdateDelta = .1f;
    [SerializeField] XRMultiplayer.JointBasedHand[] m_HandCurler;

    [SerializeField] bool m_UpdateHandsLocally;

    [Header("Controller Inputs")]
    [SerializeField] InputActionProperty[] m_GripInputProperties;
    [SerializeField] InputActionProperty[] m_TriggerInputProperties;
    [SerializeField] InputActionProperty[] m_ThumbTouchProperties;

    NetworkList<Vector3> m_FingerRotationsLeft;
    NetworkList<Vector3> m_FingerRotationsRight;

    NetworkList<float> m_FingerCurlLeft;
    NetworkList<float> m_FingerCurlRight;

    NetworkVariable<bool> m_IsInitialized = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    Pose[] m_handTrackedStartPose = new Pose[2];

    [Header("Offsets")]
    [SerializeField] Vector3[] m_HandControllerOffsets;
    [SerializeField] Vector3[] m_HandControllerEulerOffsets;

    public XRInputModalityManager.InputMode trackingType { get => m_TrackingType.Value; }
    readonly NetworkVariable<XRInputModalityManager.InputMode> m_TrackingType = new(XRInputModalityManager.InputMode.None, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    XRInputModalityManager m_XRModalityManager;
    XROrigin m_XROrigin;

    Transform m_LeftHandTransformReference;
    Transform m_RightHandTransformReference;

    Transform m_LeftControllerTransformReference;
    Transform m_RightControllerTransformReference;

    /// <summary>
    /// Internal references to the Local Player Transforms.
    /// </summary>
    protected Transform m_LeftHandOrigin, m_RightHandOrigin;

    private void Awake()
    {
        m_FingerRotationsLeft = new NetworkList<Vector3>(new List<Vector3>(), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        m_FingerRotationsRight = new NetworkList<Vector3>(new List<Vector3>(), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        m_FingerCurlLeft = new NetworkList<float>(new List<float>(), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        m_FingerCurlRight = new NetworkList<float>(new List<float>(), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        for (int i = 0; i < m_HandCurler.Length; i++)
        {
            m_handTrackedStartPose[i].position = m_HandCurler[i].transform.localPosition;
            m_handTrackedStartPose[i].rotation = m_HandCurler[i].transform.localRotation;
        }
    }

    public override void OnDestroy()
    {
        base.OnDestroy();
        if (IsOwner)
        {
            m_XRModalityManager.trackedHandModeStarted.RemoveListener(SwapToHands);
            m_XRModalityManager.motionControllerModeStarted.RemoveListener(SwapToControllers);
        }
    }

    private void Update()
    {
        if (!m_IsInitialized.Value || !NetworkManager.IsConnectedClient || NetworkManager.ShutdownInProgress) return;

        SyncControllerTracking();
     
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsOwner)
        {
            m_XROrigin = FindFirstObjectByType<XROrigin>();
            if (m_XROrigin.TryGetComponent(out m_XRModalityManager))
            {
                SetupLocalHands();
            }

            SetupLocalFingerReferences();
        }
        else
        {
            ChangeControllerType(XRInputModalityManager.InputMode.MotionController);
        }
    }

    void SetupLocalHands()
    {
        if (m_XRModalityManager.leftController != null)
            m_LeftControllerTransformReference = m_XRModalityManager.leftController.transform;
        if (m_XRModalityManager.rightController != null)
            m_RightControllerTransformReference = m_XRModalityManager.rightController.transform;

        m_LeftHandTransformReference = m_LeftControllerTransformReference;
        m_RightHandTransformReference = m_RightControllerTransformReference;
        SetTrackingType(XRInputModalityManager.InputMode.MotionController);
    }

    void SetupLocalFingerReferences()
    {
        XRInputModalityManager modalityMangager = FindFirstObjectByType<XRInputModalityManager>();

        // Set Default values for finger rotations
        for (int i = 0; i < 3; i++)
        {
            m_FingerCurlLeft.Add(0.0f);
            m_FingerCurlRight.Add(0.0f);
        }

        m_IsInitialized.Value = true;
        ChangeControllerType(XRInputModalityManager.InputMode.MotionController);
    }

    public void ChangeControllerType(XRInputModalityManager.InputMode inputMode)
    {
        if (inputMode == XRInputModalityManager.InputMode.MotionController)
        {
            SetFidelity(2);
            SetHandsToControllerOffset();
        }
        else
        {
            SetFidelity(m_FidelityLevel);
            ResetHandsToStart();
        }
    }

    void SetFidelity(int fidelity)
    {
        fidelity = Mathf.Clamp(fidelity, 0, 2);

        m_HandCurler[0].fidelityLevel = fidelity;
        m_HandCurler[1].fidelityLevel = fidelity;

        m_HandCurler[0].useCurl = fidelity > 0;
        m_HandCurler[1].useCurl = fidelity > 0;
    }

    void GetNetworkCurlLimited()
    {
        for (int i = 0; i < 3; i++)
        {
            m_HandCurler[0].SetCurl(i, m_FingerCurlLeft[i]);
        }

        for (int i = 0; i < 3; i++)
        {
            m_HandCurler[1].SetCurl(i, m_FingerCurlRight[i]);
        }
    }

    void SyncControllerTracking()
    {
        //TODO: Sync Controller Input and map to hand poses
        if (IsOwner)
        {
            SetNetworkControllerFingerSync();
            if (m_UpdateHandsLocally)
            {
                GetNetworkedControllerFingerSync();
            }
        }
        else
        {
            GetNetworkedControllerFingerSync();
        }
    }

    void SetNetworkControllerFingerSync()
    {
        SetLocalNetworkFingerCurl(0, 0, m_ThumbTouchProperties[0].action?.ReadValue<float>() ?? 0.0f);
        SetLocalNetworkFingerCurl(0, 1, m_TriggerInputProperties[0].action?.ReadValue<float>() ?? 0.0f);
        SetLocalNetworkFingerCurl(0, 2, m_GripInputProperties[0].action?.ReadValue<float>() ?? 0.0f);

        SetLocalNetworkFingerCurl(1, 0, m_ThumbTouchProperties[1].action?.ReadValue<float>() ?? 0.0f);
        SetLocalNetworkFingerCurl(1, 1, m_TriggerInputProperties[1].action?.ReadValue<float>() ?? 0.0f);
        SetLocalNetworkFingerCurl(1, 2, m_GripInputProperties[1].action?.ReadValue<float>() ?? 0.0f);
    }

    void SetLocalNetworkFingerCurl(int hand, int finger, float value)
    {
        if (hand == 0)
        {
            if (Mathf.Abs(m_FingerCurlLeft[finger] - value) > m_MinUpdateDelta)
                m_FingerCurlLeft[finger] = value;
        }
        else
        {
            if (Mathf.Abs(m_FingerCurlRight[finger] - value) > m_MinUpdateDelta)
                m_FingerCurlRight[finger] = value;
        }
    }

    void GetNetworkedControllerFingerSync()
    {
        GetNetworkCurlLimited();
    }

    void SwapToHands()
    {
        SetTrackingType(XRInputModalityManager.InputMode.TrackedHand);
    }

    void SwapToControllers()
    {
        SetTrackingType(XRInputModalityManager.InputMode.MotionController);
    }

    public void SetTrackingType(XRInputModalityManager.InputMode trackingType)
    {
        m_LeftHandOrigin = m_LeftControllerTransformReference;
        m_RightHandOrigin = m_RightControllerTransformReference;

        VRNetworkPlayer.LocalPlayer.SetHandOrigins(m_LeftHandOrigin, m_RightHandOrigin);
    }

    void ResetHandsToStart()
    {
        for (int i = 0; i < m_HandCurler.Length; i++)
        {
            m_HandCurler[i].transform.localPosition = m_handTrackedStartPose[i].position;
            m_HandCurler[i].transform.localRotation = m_handTrackedStartPose[i].rotation;
        }
    }

    void SetHandsToControllerOffset()
    {
        for (int i = 0; i < m_HandCurler.Length; i++)
        {
            m_HandCurler[i].transform.localPosition = m_HandControllerOffsets[i];
            m_HandCurler[i].transform.localRotation = Quaternion.Euler(m_HandControllerEulerOffsets[i]);
        }
    }
}