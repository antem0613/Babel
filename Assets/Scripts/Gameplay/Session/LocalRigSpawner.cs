using Unity.XR.CoreUtils;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// シーンに置いた PC リグと VR リグのうち、このクライアントのロールに合う方を有効にし、もう片方を消す。
    /// どちらのリグもシーンに置いてあるので、操作の数値は各リグのコンポーネントのインスペクターで調整する。
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class LocalRigSpawner : MonoBehaviour
    {
        [Tooltip("シーンに置いた PC リグ（非アクティブで置いておく）")]
        [SerializeField] GameObject m_PCRig;
        [Tooltip("シーンに置いた VR リグ（非アクティブで置いておく）")]
        [SerializeField] GameObject m_VRRig;
        [Tooltip("VR ロールで HMD が無いとき（エディタでのテスト）に出すシミュレーター")]
        [SerializeField] GameObject m_XRSimulatorPrefab;
        [SerializeField] bool m_SpawnSimulatorWithoutDevice = true;
        [SerializeField] CourseTrack m_Track;

        public GameObject ActiveRig { get; private set; }

        void Awake()
        {
            if (m_Track == null) m_Track = FindFirstObjectByType<CourseTrack>();

            bool vr = RoleResolver.IsVR;
            if (vr) SetupVR();
            else SetupPC();

            // 使わない方のリグは消す
            var unused = vr ? m_PCRig : m_VRRig;
            if (unused != null) Destroy(unused);
        }

        void SetupPC()
        {
            PCPlayerController controller = null;
            if (m_PCRig != null)
            {
                var pose = m_Track != null ? m_Track.SpawnPose : new Pose(m_PCRig.transform.position, m_PCRig.transform.rotation);
                m_PCRig.transform.SetPositionAndRotation(pose.position, pose.rotation);
                m_PCRig.SetActive(true);
                controller = m_PCRig.GetComponentInChildren<PCPlayerController>();
            }
            if (controller == null) controller = FindFirstObjectByType<PCPlayerController>(FindObjectsInactive.Exclude);
            if (controller == null)
            {
                Debug.LogError("[LocalRigSpawner] PC リグがありません。", this);
                return;
            }
            ActiveRig = controller.gameObject;

            // シーンのリグに付け忘れがあっても動くように（値は既定値になる）
            var go = controller.gameObject;
            Ensure<PCInteractor>(go);
            Ensure<PCRespawner>(go);
            Ensure<PCEmoteInput>(go);
            Ensure<PCEmoteWheel>(go);
            Ensure<PCHud>(go);
            Ensure<PCSettingsMenu>(go);

            // PC ロールなのに XR が動いている（HMD を繋いだ PC でテストしている）なら止める。
            // 止めないと PC のカメラが HMD の姿勢で動いてしまう
            RoleResolver.StopXRIfRunning();
            foreach (var cam in controller.GetComponentsInChildren<Camera>(true))
            {
                var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (data == null) data = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                data.allowXRRendering = false;
            }

            // ロビーから持ち込まれた XR Origin 等が残っていたら止める
            foreach (var origin in FindObjectsByType<XROrigin>(FindObjectsSortMode.None))
                origin.gameObject.SetActive(false);
        }

        void SetupVR()
        {
            XROrigin origin = null;
            if (m_VRRig != null)
            {
                // ロビーから持ち込まれた別の XR Origin があれば止める（シーンのリグを使う）
                foreach (var other in FindObjectsByType<XROrigin>(FindObjectsSortMode.None))
                    other.gameObject.SetActive(false);

                // コースの中心（らせんの軸）に立つ。高さと向きは VRCourseFollower が PC に合わせる
                if (m_Track != null) m_VRRig.transform.position = m_Track.Center;
                m_VRRig.SetActive(true);
                origin = m_VRRig.GetComponentInChildren<XROrigin>();
            }
            if (origin == null) origin = FindFirstObjectByType<XROrigin>(FindObjectsInactive.Exclude);
            if (origin == null)
            {
                Debug.LogError("[LocalRigSpawner] VR リグ（XR Origin）がありません。", this);
                return;
            }
            ActiveRig = origin.gameObject;

            if (!RoleResolver.IsXRDeviceActive && m_SpawnSimulatorWithoutDevice && m_XRSimulatorPrefab != null && !SimulatorPresent())
                Instantiate(m_XRSimulatorPrefab).name = m_XRSimulatorPrefab.name;

            var go = origin.gameObject;
            Ensure<VRPlayerScale>(go);
            Ensure<VRPathPlacer>(go);
            Ensure<VRInventoryView>(go);
            Ensure<VRColorButtons>(go);
            Ensure<VRCourseFollower>(go);
            Ensure<VRStatusDisplay>(go);
            Ensure<VRSettingsMenu>(go);

            // PC 用に置かれたカメラ等があれば止める
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (cam.GetComponentInParent<XROrigin>() == null && cam.CompareTag("MainCamera") && cam.targetTexture == null)
                    cam.gameObject.SetActive(false);
        }

        static bool SimulatorPresent()
        {
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                var n = mb.GetType().Name;
                if (n == "XRInteractionSimulator" || n == "XRDeviceSimulator") return true;
            }
            return false;
        }

        static T Ensure<T>(GameObject go) where T : Component
        {
            if (!go.TryGetComponent<T>(out var c)) c = go.AddComponent<T>();
            return c;
        }
    }
}
