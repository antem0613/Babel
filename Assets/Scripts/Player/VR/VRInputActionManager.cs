using System.Collections.Generic;
using Unity.XR.CoreUtils.Bindings;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

public class VRInputActionManager : MonoBehaviour
{
    [Space]
    [Header("Interactors")]

    [SerializeField]
    [Tooltip("The interactor used for distant/ray manipulation. Use this or Near-Far Interactor, not both.")]
    XRRayInteractor rayInteractor;

    [SerializeField]
    [Tooltip("Near-Far Interactor used for distant/ray manipulation. Use this or Ray Interactor, not both.")]
    NearFarInteractor nearFarInteractor;

    [Space]
    [Header("Controller Actions")]

    [SerializeField]
    [Tooltip("The reference to the action of continuous turning the XR Origin with this controller.")]
    InputActionReference turn;

    [SerializeField]
    [Tooltip("The reference to the action of snap turning the XR Origin with this controller.")]
    InputActionReference snapTurn;

    [SerializeField]
    [Tooltip("The reference to the action of scrolling UI with this controller.")]
    InputActionReference UIScroll;

    [Space]
    [Header("Locomotion Settings")]

    [SerializeField]
    [Tooltip("If true, continuous turn will be enabled. If false, snap turn will be enabled. Note: If smooth motion is enabled and enable strafe is enabled on the continuous move provider, turn will be overriden in favor of strafe.")]
    bool smoothTurnEnabled;

    [Space]
    [Header("UI Settings")]

    [SerializeField]
    [Tooltip("If true, UI scrolling will be enabled. Locomotion will be disabled when pointing at UI to allow it to be scrolled.")]
    bool UIScrollingEnabled = true;

    [Space]
    [Header("Mediation Events")]

    [SerializeField]
    [Tooltip("Event fired when the active ray interactor changes between interaction and teleport.")]
    UnityEvent<IXRRayProvider> rayInteractorChanged;

    public bool isSmoothTurnEnabled
    {
        get => smoothTurnEnabled;
        set
        {
            smoothTurnEnabled = value;
            UpdateLocomotionActions();
        }
    }

    public bool uiScrollingEnabled
    {
        get => UIScrollingEnabled;
        set
        {
            UIScrollingEnabled = value;
            UpdateUIActions();
        }
    }

    bool startCalled;
    bool m_PostponedNearRegionLocomotion;
    bool m_HoveringScrollableUI;

    readonly HashSet<InputAction> m_LocomotionUsers = new HashSet<InputAction>();
    readonly BindingsGroup m_BindingsGroup = new BindingsGroup();

    void SetupInteractorEvents()
    {
        if (nearFarInteractor != null)
        {
            nearFarInteractor.uiHoverEntered.AddListener(OnUIHoverEntered);
            nearFarInteractor.uiHoverExited.AddListener(OnUIHoverExited);
            m_BindingsGroup.AddBinding(nearFarInteractor.selectionRegion.Subscribe(OnNearFarSelectionRegionChanged));
        }

        if (rayInteractor != null)
        {
            rayInteractor.selectEntered.AddListener(OnRaySelectEntered);
            rayInteractor.selectExited.AddListener(OnRaySelectExited);
            rayInteractor.uiHoverEntered.AddListener(OnUIHoverEntered);
            rayInteractor.uiHoverExited.AddListener(OnUIHoverExited);
        }

        var turnAction = GetInputAction(turn);
        if (turnAction != null)
        {
            turnAction.started += OnStartLocomotion;
            turnAction.canceled += OnStopLocomotion;
        }

        var snapTurnAction = GetInputAction(snapTurn);
        if (snapTurnAction != null)
        {
            snapTurnAction.started += OnStartLocomotion;
            snapTurnAction.canceled += OnStopLocomotion;
        }
    }

    void TeardownInteractorEvents()
    {
        m_BindingsGroup.Clear();

        if (nearFarInteractor != null)
        {
            nearFarInteractor.uiHoverEntered.RemoveListener(OnUIHoverEntered);
            nearFarInteractor.uiHoverExited.RemoveListener(OnUIHoverExited);
        }

        if (rayInteractor != null)
        {
            rayInteractor.selectEntered.RemoveListener(OnRaySelectEntered);
            rayInteractor.selectExited.RemoveListener(OnRaySelectExited);
            rayInteractor.uiHoverEntered.RemoveListener(OnUIHoverEntered);
            rayInteractor.uiHoverExited.RemoveListener(OnUIHoverExited);
        }

        var turnAction = GetInputAction(turn);
        if (turnAction != null)
        {
            turnAction.started -= OnStartLocomotion;
            turnAction.canceled -= OnStopLocomotion;
        }

        var snapTurnAction = GetInputAction(snapTurn);
        if (snapTurnAction != null)
        {
            snapTurnAction.started -= OnStartLocomotion;
            snapTurnAction.canceled -= OnStopLocomotion;
        }
    }

    void OnStartLocomotion(InputAction.CallbackContext context)
    {
        m_LocomotionUsers.Add(context.action);
    }

    void OnStopLocomotion(InputAction.CallbackContext context)
    {
        m_LocomotionUsers.Remove(context.action);

        if (m_LocomotionUsers.Count == 0 && m_HoveringScrollableUI)
        {
            DisableAllLocomotionActions();
            UpdateUIActions();
        }
    }

    void OnNearFarSelectionRegionChanged(NearFarInteractor.Region selectionRegion)
    {
        m_PostponedNearRegionLocomotion = false;

        if (selectionRegion == NearFarInteractor.Region.None)
        {
            UpdateLocomotionActions();
            return;
        }

        var manipulateAttachTransform = false;
        var attachController = nearFarInteractor.interactionAttachController as InteractionAttachController;
        if (attachController != null)
        {
            manipulateAttachTransform = attachController.useManipulationInput &&
                (attachController.manipulationInput.inputSourceMode == XRInputValueReader.InputSourceMode.InputActionReference && attachController.manipulationInput.inputActionReference != null) ||
                (attachController.manipulationInput.inputSourceMode != XRInputValueReader.InputSourceMode.InputActionReference && attachController.manipulationInput.inputSourceMode != XRInputValueReader.InputSourceMode.Unused);
        }

        if (selectionRegion == NearFarInteractor.Region.Far)
        {
            if (manipulateAttachTransform)
                DisableAllLocomotionActions();
        }
        else if (selectionRegion == NearFarInteractor.Region.Near)
        {
            var hasStickInput = manipulateAttachTransform && HasStickInput(attachController);
            if (hasStickInput)
            {
                m_PostponedNearRegionLocomotion = true;
                DisableAllLocomotionActions();
            }
            else
            {
                UpdateLocomotionActions();
            }
        }
    }

    void OnRaySelectEntered(SelectEnterEventArgs args)
    {
        if (rayInteractor.manipulateAttachTransform)
        {
            DisableAllLocomotionActions();
        }
    }

    void OnRaySelectExited(SelectExitEventArgs args)
    {
        if (rayInteractor.manipulateAttachTransform)
        {
            UpdateLocomotionActions();
        }
    }

    void OnUIHoverEntered(UIHoverEventArgs args)
    {
        m_HoveringScrollableUI = UIScrollingEnabled && args.deviceModel.isScrollable;
        UpdateUIActions();

        if (m_HoveringScrollableUI && m_LocomotionUsers.Count == 0)
        {
            DisableAllLocomotionActions();
        }
    }

    void OnUIHoverExited(UIHoverEventArgs args)
    {
        m_HoveringScrollableUI = false;
        UpdateUIActions();

        UpdateLocomotionActions();
    }

    protected void OnEnable()
    {
        if (rayInteractor != null && nearFarInteractor != null)
        {
            Debug.LogWarning("Both Ray Interactor and Near-Far Interactor are assigned. Only one should be assigned, not both. Clearing Ray Interactor.", this);
            rayInteractor = null;
        }

        if (startCalled)
        {
            UpdateLocomotionActions();
            UpdateUIActions();
        }

        SetupInteractorEvents();
    }

    protected void OnDisable()
    {
        TeardownInteractorEvents();
    }

    protected void Start()
    {
        startCalled = true;

        UpdateLocomotionActions();
        UpdateUIActions();
    }

    protected void Update()
    {
        if (m_PostponedNearRegionLocomotion)
        {
            var hasStickInput = false;
            if (nearFarInteractor != null &&
                nearFarInteractor.interactionAttachController is InteractionAttachController attachController
                && attachController != null)
            {
                hasStickInput = HasStickInput(attachController);
            }

            if (!hasStickInput)
            {
                m_PostponedNearRegionLocomotion = false;

                UpdateLocomotionActions();
            }
        }
    }

    void UpdateLocomotionActions()
    {
        SetEnabled(turn, smoothTurnEnabled);
        SetEnabled(snapTurn, !smoothTurnEnabled);
    }

    void DisableMoveAndTurnActions()
    {
        DisableAction(turn);
        DisableAction(snapTurn);
    }

    void DisableAllLocomotionActions()
    {
        DisableMoveAndTurnActions();
    }

    void UpdateUIActions()
    {
        SetEnabled(UIScroll, UIScrollingEnabled && m_HoveringScrollableUI && m_LocomotionUsers.Count == 0);
    }

    static bool HasStickInput(InteractionAttachController attachController)
    {
        const float sqrStickReleaseThreshold = 0.375f * 0.375f;

        return attachController.manipulationInput.TryReadValue(out var stickInput) &&
            stickInput.sqrMagnitude > sqrStickReleaseThreshold;
    }

    static void SetEnabled(InputActionReference actionReference, bool enabled)
    {
        if (enabled)
            EnableAction(actionReference);
        else
            DisableAction(actionReference);
    }

    static void EnableAction(InputActionReference actionReference)
    {
        var action = GetInputAction(actionReference);
        action?.Enable();
    }

    static void DisableAction(InputActionReference actionReference)
    {
        var action = GetInputAction(actionReference);
        action?.Disable();
    }

    static InputAction GetInputAction(InputActionReference actionReference)
    {
#pragma warning disable IDE0031
        return actionReference != null ? actionReference.action : null;
#pragma warning restore IDE0031
    }
}
