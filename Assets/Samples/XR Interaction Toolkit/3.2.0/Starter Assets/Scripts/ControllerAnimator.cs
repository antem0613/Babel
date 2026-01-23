using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;

namespace UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets
{
    /// <summary>
    /// Component which reads input values and drives the thumbstick, trigger, and grip transforms
    /// to animate a controller model.
    /// </summary>
    public class ControllerAnimator : MonoBehaviour
    {
        [Header("Thumbstick")]
        [SerializeField]
        Transform m_ThumbstickTransform;
        [SerializeField]
        Vector2 m_StickRotationRange = new Vector2(30f, 30f);
        [SerializeField]
        XRInputValueReader<Vector2> m_StickInput = new XRInputValueReader<Vector2>("Thumbstick");
        [SerializeField]
        XRInputValueReader<float> m_StickClickInput = new XRInputValueReader<float>("Thumbstick Click");
        [SerializeField]
        MeshRenderer m_ThumbstickRenderer;
        [SerializeField]
        Material[] m_ThumbstickMaterials;

        [Header("Trigger")]
        [SerializeField]
        Transform m_TriggerTransform;
        [SerializeField]
        Vector2 m_TriggerXAxisRotationRange = new Vector2(0f, -15f);
        [SerializeField]
        XRInputValueReader<float> m_TriggerInput = new XRInputValueReader<float>("Trigger");
        [SerializeField]
        MeshRenderer m_TriggerRenderer;
        [SerializeField]
        Material[] m_TriggerMaterials;

        [Header("Grip")]
        [SerializeField]
        Transform m_GripTransform;
        [SerializeField]
        Vector2 m_GripRightRange = new Vector2(-0.0125f, -0.011f);
        [SerializeField]
        XRInputValueReader<float> m_GripInput = new XRInputValueReader<float>("Grip");
        [SerializeField]
        MeshRenderer m_GripRenderer;
        [SerializeField]
        Material[] m_GripMaterials;

        [SerializeField]
        Transform m_Button1Transform;
        [SerializeField]
        Vector2 m_Button1Range = new Vector2(0f, -15f);
        [SerializeField]
        XRInputValueReader<float> m_Button1Input = new XRInputValueReader<float>("Button1");
        [SerializeField]
        MeshRenderer m_Button1Renderer;
        [SerializeField]
        Material[] m_Button1Materials;

        [SerializeField]
        Transform m_Button2Transform;
        [SerializeField]
        Vector2 m_Button2Range = new Vector2(0f, -15f);
        [SerializeField]
        XRInputValueReader<float> m_Button2Input = new XRInputValueReader<float>("Button2");
        [SerializeField]
        MeshRenderer m_Button2Renderer;
        [SerializeField]
        Material[] m_Button2Materials;

        void OnEnable()
        {
            if (m_ThumbstickTransform == null || m_GripTransform == null || m_TriggerTransform == null)
            {
                enabled = false;
                Debug.LogWarning($"Controller Animator component missing references on {gameObject.name}", this);
                return;
            }

            m_StickInput?.EnableDirectActionIfModeUsed();
            m_StickClickInput?.EnableDirectActionIfModeUsed();
            m_TriggerInput?.EnableDirectActionIfModeUsed();
            m_GripInput?.EnableDirectActionIfModeUsed();
            m_Button1Input?.EnableDirectActionIfModeUsed();
            m_Button2Input?.EnableDirectActionIfModeUsed();
        }

        void OnDisable()
        {
            m_StickInput?.DisableDirectActionIfModeUsed();
            m_TriggerInput?.DisableDirectActionIfModeUsed();
            m_GripInput?.DisableDirectActionIfModeUsed();
            m_Button1Input?.DisableDirectActionIfModeUsed();
            m_Button2Input?.DisableDirectActionIfModeUsed();
        }

        void Update()
        {
            if (m_StickInput != null)
            {
                var stickVal = m_StickInput.ReadValue();
                m_ThumbstickTransform.localRotation = Quaternion.Euler(-stickVal.y * m_StickRotationRange.x, 0f, -stickVal.x * m_StickRotationRange.y);
            }

            if (m_StickClickInput != null)
            {
                var stickClickVal = m_StickClickInput.ReadValue();
                if(m_ThumbstickRenderer != null && m_ThumbstickMaterials.Length >= 2)
                {
                    m_ThumbstickRenderer.material = stickClickVal > 0.1f ? m_ThumbstickMaterials[1] : m_ThumbstickMaterials[0];
                }
            }

            if (m_TriggerInput != null)
            {
                var triggerVal = m_TriggerInput.ReadValue();
                m_TriggerTransform.localRotation = Quaternion.Euler(Mathf.Lerp(m_TriggerXAxisRotationRange.x, m_TriggerXAxisRotationRange.y, triggerVal), 0f, 0f);

                if(m_TriggerRenderer != null && m_TriggerMaterials.Length >= 2)
                {
                    m_TriggerRenderer.material = triggerVal > 0.1f ? m_TriggerMaterials[1] : m_TriggerMaterials[0];
                }
            }

            if (m_GripInput != null)
            {
                var gripVal = m_GripInput.ReadValue();
                var currentPos = m_GripTransform.localPosition;
                m_GripTransform.localPosition = new Vector3(Mathf.Lerp(m_GripRightRange.x, m_GripRightRange.y, gripVal), currentPos.y, currentPos.z);

                if(m_GripRenderer != null && m_GripMaterials.Length >= 2)
                {
                    m_GripRenderer.material = gripVal > 0.1f ? m_GripMaterials[1] : m_GripMaterials[0];
                }
            }

            if (m_Button1Input != null)
            {
                var button1Val = m_Button1Input.ReadValue();
                var currentPos = m_Button1Transform.localPosition;
                m_Button1Transform.localPosition = new Vector3(currentPos.x, Mathf.Lerp(m_Button1Range.x, m_Button1Range.y, button1Val), currentPos.z);

                if(m_Button1Renderer != null && m_Button1Materials.Length >= 2)
                {
                    m_Button1Renderer.material = button1Val > 0.1f ? m_Button1Materials[1] : m_Button1Materials[0];
                }
            }

            if (m_Button2Input != null)
            {
                var button2Val = m_Button2Input.ReadValue();
                var currentPos = m_Button2Transform.localPosition;
                m_Button2Transform.localPosition = new Vector3(currentPos.x, Mathf.Lerp(m_Button2Range.x, m_Button2Range.y, button2Val), currentPos.z);

                if(m_Button2Renderer != null && m_Button2Materials.Length >= 2)
                {
                    m_Button2Renderer.material = button2Val > 0.1f ? m_Button2Materials[1] : m_Button2Materials[0];
                }
            }
        }
    }
}
