using System;
using System.Globalization;
using Unity.Collections;
using Unity.Netcode;
using Unity.Services.Vivox;
using Unity.XR.CoreUtils;
using Unity.XR.CoreUtils.Bindings.Variables;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs;

public class VRNetworkPlayer : NetworkPlayer
{
    /// <summary>
    /// Singleton Reference for the Local Player.
    /// </summary>
    public static VRNetworkPlayer LocalPlayer;

    [Header("Avatar Transform References"), Tooltip("Assign to local avatar transform.")]
    /// <summary>
    /// Non-Local player transforms.
    /// </summary>
    public Transform head;

    /// <summary>
    /// Non-Local player transforms.
    /// </summary>
    public Transform leftHand;

    /// <summary>
    /// Non-Local player transforms.
    /// </summary>
    public Transform rightHand;

    /// <summary>
    /// Player Name Tag.
    /// </summary>
    [Header("Player Name Tag"), SerializeField, Tooltip("Player Name Tag.")] protected bool m_UpdateObjectName = true;


    // /// <summary>
    // /// Head Renderers to change rendering mode for local players.
    // /// </summary>
    // [SerializeField, Tooltip("Head Renderers to change rendering mode for local players.")] protected Renderer[] m_HeadRends;

    /// <summary>
    /// Hand Objects to be disabled for the local player.
    /// </summary>
    [Header("Networked Hands"), SerializeField, Tooltip("Hand Objects to be disabled for the local player.")] protected GameObject[] m_handsObjects;

    /// <summary>
    /// Internal references to the Local Player Transforms.
    /// </summary>
    protected Transform m_LeftHandOrigin, m_RightHandOrigin, m_HeadOrigin;

    /// <summary>
    /// Reference to the local player XR Origin
    /// </summary>
    protected XROrigin m_XROrigin;

    /// <summary>
    /// Previous position of the head.
    /// </summary>
    protected Vector3 m_PrevHeadPos;

    /// <summary>掴んでいる道のプレビュー。持ち主が書き、相手の画面に <see cref="Babel.Gameplay.RemotePlacementPreview"/> で出す。</summary>
    readonly NetworkVariable<Babel.Gameplay.PlacementPreviewState> m_PlacementPreview =
        new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    Babel.Gameplay.VRPathPlacer m_Placer;
    Babel.Gameplay.RemotePlacementPreview m_RemotePreview;

    /// <summary>相手の画面に出しているプレビュー（テスト用）。</summary>
    public Babel.Gameplay.RemotePlacementPreview RemotePreview => m_RemotePreview;
    public Babel.Gameplay.PlacementPreviewState PlacementPreview => m_PlacementPreview.Value;

    ///<inheritdoc/>
    protected override void LateUpdate()
    {
        base.LateUpdate();

        // 相手から見たアバターの大きさ。倍率は各クライアントが自分のゲームの設定から引く（ゲームの外では等倍）
        float scale = Babel.Gameplay.VRPlayerScale.Current;
        if (!Mathf.Approximately(transform.localScale.x, scale)) transform.localScale = Vector3.one * scale;

        // シーンが変わると XR Origin も入れ替わる（待機画面とゲームで別のリグ）。
        // 古いリグに追従したままだと、相手からはアバターが前のシーンの位置に取り残されて見える
        if (IsOwner && (m_XROrigin == null || !m_XROrigin.gameObject.activeInHierarchy))
            BindToActiveOrigin();

        SyncPlacementPreview();

        if (m_HeadOrigin != null)
            head.SetPositionAndRotation(m_HeadOrigin.position, m_HeadOrigin.rotation);

        if (m_LeftHandOrigin != null)
            leftHand.SetPositionAndRotation(m_LeftHandOrigin.position, m_LeftHandOrigin.rotation);

        if (m_RightHandOrigin != null)
            rightHand.SetPositionAndRotation(m_RightHandOrigin.position, m_RightHandOrigin.rotation);
    }

    ///<inheritdoc/>
    public override void OnNetworkSpawn()
    {
        if (IsLocalPlayer)
        {
            // Set Local Player.
            LocalPlayer = this;
            if (NetworkGameManager.Instance != null)
                NetworkGameManager.Instance.OnLocalClientStarted(NetworkObject.OwnerClientId);

            // Setup Platform Type
            m_PlatformType.Value = (int)VRDeviceUnderstanding.CurrentPlatform;
            Debug.Log($"XRINetworkPlayer: Platform type set to {m_PlatformType.Value}");

            if (!BindToActiveOrigin())
                UtilTools.Log("No XR Rig Available", 1);
            HideFromOwnCamera();

            SetupLocalPlayer();
        }
        CompleteSetup();
    }

    /// <summary>
    /// 持ち主: 自分の配置プレビューを送る。相手: 受け取ったプレビューを出す。
    /// </summary>
    void SyncPlacementPreview()
    {
        if (!IsSpawned) return;
        if (IsOwner)
        {
            if (m_Placer == null && m_XROrigin != null) m_Placer = m_XROrigin.GetComponentInChildren<Babel.Gameplay.VRPathPlacer>();
            var state = m_Placer != null ? m_Placer.PreviewState : Babel.Gameplay.PlacementPreviewState.None;
            if (!state.Equals(m_PlacementPreview.Value)) m_PlacementPreview.Value = state;
        }
        else
        {
            if (m_RemotePreview == null) m_RemotePreview = gameObject.AddComponent<Babel.Gameplay.RemotePlacementPreview>();
            m_RemotePreview.Show(m_PlacementPreview.Value);
        }
    }

    /// <summary>自分のアバターを置くレイヤー。自分の VR カメラはこれを映さない（相手のカメラには映る）。</summary>
    const string k_HiddenFromOwnerLayer = "Mirror";

    /// <summary>
    /// 自分のアバター（頭・手）を、自分のカメラに映らないレイヤーへ移す。
    /// 頭は VRAvatarVisuals が移していたが、手は残っていて自分のコントローラーに重なって見えていた。
    /// </summary>
    void HideFromOwnCamera()
    {
        int hidden = LayerMask.NameToLayer(k_HiddenFromOwnerLayer);
        if (hidden < 0) return;
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            r.gameObject.layer = hidden;
    }

    /// <summary>
    /// 有効な XR Origin を探し、頭と手の追従先をそのリグのカメラとコントローラーにする。見つかれば true。
    /// </summary>
    bool BindToActiveOrigin()
    {
        var origin = FindFirstObjectByType<XROrigin>(FindObjectsInactive.Exclude);
        if (origin == null) return false;
        m_XROrigin = origin;
        m_Placer = null;
        m_HeadOrigin = origin.Camera != null ? origin.Camera.transform : null;
        // 自分のアバターは自分のカメラに映さない（シーンごとにリグが替わるので毎回）
        int hidden = LayerMask.NameToLayer(k_HiddenFromOwnerLayer);
        if (origin.Camera != null && hidden >= 0) origin.Camera.cullingMask &= ~(1 << hidden);
        var modality = origin.GetComponentInChildren<XRInputModalityManager>(true);
        if (modality != null)
            SetHandOrigins(modality.leftController != null ? modality.leftController.transform : null,
                modality.rightController != null ? modality.rightController.transform : null);
        return true;
    }

    /// <summary>
    /// Called from <see cref="XRHandPoseReplicator"/> when swapping between hand tracking and controllers.
    /// </summary>
    /// <param name="left">Transform for Left Hand.</param>
    /// <param name="right">Transform for Right Hand.</param>
    public void SetHandOrigins(Transform left, Transform right)
    {
        m_LeftHandOrigin = left;
        m_RightHandOrigin = right;
    }
}
