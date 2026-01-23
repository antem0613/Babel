using System;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(VRNetworkPlayer))]
public class VRAvatarVisuals : MonoBehaviour
{
    /// <summary>
    /// Head Renderers to change rendering mode for local players.
    /// </summary>
    [Header("Renderer References"), SerializeField, Tooltip("Head Renderers to change rendering mode for local players.")]
    protected Renderer[] m_HeadRends;

    /// <summary>
    /// Head Renderer to control the blend shape for mouth movement. Also updates shirt color based on <see cref="playerColor"/>.
    /// </summary>
    [SerializeField, Tooltip("Head Renderer to drive mouth movement blendshape and player shirt color.")]
    protected SkinnedMeshRenderer m_headRend;

    /// <summary>
    /// Reference to the attached XRINetworkPlayerAvatar component.
    /// </summary>
    protected VRNetworkPlayer m_NetworkPlayer;

    public virtual void Awake()
    {
        if (!TryGetComponent(out m_NetworkPlayer))
        {
            UtilTools.LogError("XRAvatarVisuals requires a XRINetworkPlayerAvatar component to be attached to the same GameObject. Disabling this component now.");
            enabled = false;
            return;
        }

        m_NetworkPlayer.onSpawnedLocal += PlayerSpawnedLocal;
    }

    public virtual void OnDestroy()
    {
        m_NetworkPlayer.onSpawnedLocal -= PlayerSpawnedLocal;
    }

    public virtual void Update()
    {
        UpdateMouth();
    }

    public virtual void UpdateMouth()
    {
        if (m_headRend != null)
            m_headRend.SetBlendShapeWeight(0, 100 - (m_NetworkPlayer.playerVoiceAmp * 100));
    }

    public virtual void PlayerSpawnedLocal()
    {
        int layer = LayerMask.NameToLayer("Mirror");
        foreach (var r in m_HeadRends)
        {
            r.gameObject.layer = layer;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
    }
}
