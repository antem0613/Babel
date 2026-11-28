using Unity.XR.CoreUtils;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// ゲームシーンで、このクライアントのロールに合ったローカルリグ（PC キャラクター / XR Origin）を用意し、
    /// ゲームプレイ用のコンポーネントを付ける。既に別シーンから持ち込まれたリグがあればそれを使う。
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class LocalRigSpawner : MonoBehaviour
    {
        [SerializeField] GameObject m_PCRigPrefab;
        [SerializeField] GameObject m_VRRigPrefab;
        [Tooltip("VR ロールで HMD が無いとき（エディタでのテスト）に出すシミュレーター")]
        [SerializeField] GameObject m_XRSimulatorPrefab;
        [SerializeField] bool m_SpawnSimulatorWithoutDevice = true;
        [SerializeField] CourseTrack m_Track;

        public GameObject SpawnedRig { get; private set; }

        void Awake()
        {
            if (m_Track == null) m_Track = FindFirstObjectByType<CourseTrack>();

            if (RoleResolver.IsVR) SetupVR();
            else SetupPC();
        }

        void SetupPC()
        {
            var controller = FindFirstObjectByType<PCPlayerController>(FindObjectsInactive.Exclude);
            if (controller == null && m_PCRigPrefab != null)
            {
                var pose = m_Track != null ? m_Track.SpawnPose : new Pose(Vector3.up, Quaternion.identity);
                SpawnedRig = Instantiate(m_PCRigPrefab, pose.position, pose.rotation);
                SpawnedRig.name = m_PCRigPrefab.name;
                controller = SpawnedRig.GetComponent<PCPlayerController>();
            }
            if (controller == null)
            {
                Debug.LogError("[LocalRigSpawner] PC リグがありません。", this);
                return;
            }

            // PC ロールなのに XR が動いている（HMD を繋いだ PC でテストしている）なら止める。
            // 止めないと PC のカメラが HMD の姿勢で動いてしまう
            RoleResolver.StopXRIfRunning();
            foreach (var cam in controller.GetComponentsInChildren<Camera>(true))
            {
                var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (data == null) data = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                data.allowXRRendering = false;
            }

            var go = controller.gameObject;
            Ensure<PCInteractor>(go);
            Ensure<PCRespawner>(go);
            Ensure<PCEmoteInput>(go);
            Ensure<PCHud>(go);

            DisableStrayXRCameras();
        }

        void SetupVR()
        {
            var origin = FindFirstObjectByType<XROrigin>(FindObjectsInactive.Exclude);
            if (origin == null && m_VRRigPrefab != null)
            {
                var station = m_Track != null && m_Track.stations.Count > 0 ? m_Track.stations[0] : null;
                var pose = station != null ? station.StandPose : new Pose(Vector3.zero, Quaternion.identity);
                SpawnedRig = Instantiate(m_VRRigPrefab, pose.position, pose.rotation);
                SpawnedRig.name = m_VRRigPrefab.name;
                origin = SpawnedRig.GetComponentInChildren<XROrigin>();
            }
            if (origin == null)
            {
                Debug.LogError("[LocalRigSpawner] XR Origin がありません。", this);
                return;
            }

            if (!RoleResolver.IsXRDeviceActive && m_SpawnSimulatorWithoutDevice && m_XRSimulatorPrefab != null && !SimulatorPresent())
                Instantiate(m_XRSimulatorPrefab).name = m_XRSimulatorPrefab.name;

            var go = origin.gameObject;
            Ensure<VRPathPlacer>(go);
            Ensure<VRInventoryView>(go);
            Ensure<VRColorButtons>(go);
            Ensure<VRStationFollower>(go);
            Ensure<VRStatusDisplay>(go);

            // PC 用に置かれたカメラ等があれば止める
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (cam.GetComponentInParent<XROrigin>() == null && cam.CompareTag("MainCamera") && cam.targetTexture == null)
                    cam.gameObject.SetActive(false);
        }

        void DisableStrayXRCameras()
        {
            // PC ロールなのに XR Origin が残っていたら（ロビーから持ち込まれた等）止める
            foreach (var origin in FindObjectsByType<XROrigin>(FindObjectsSortMode.None))
                origin.gameObject.SetActive(false);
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
