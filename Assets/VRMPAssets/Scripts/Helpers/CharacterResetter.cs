using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace XRMultiplayer
{
    public class CharacterResetter : MonoBehaviour
    {
        [SerializeField] Vector2 minMaxHeight = new Vector2(-2.5f, 25.0f);
        [SerializeField] float resetDistance = 75.0f;
        [SerializeField] Vector3 offlinePosition = new Vector3(0, .5f, -12.0f);
        [SerializeField] Vector3 onlinePosition = new Vector3(0, .15f, 0);
        Vector3 resetPosition;
        private void Start()
        {
            XRINetworkGameManager.Connected.Subscribe(UpdateResetPosition);

            resetPosition = offlinePosition;
            ResetPlayer();
        }

        void UpdateResetPosition(bool connected)
        {
            if (connected)
            {
                resetPosition = onlinePosition;
            }
            else
            {
                resetPosition = offlinePosition;
                ResetPlayer();
            }
        }

        // Update is called once per frame
        void Update()
        {
            if (transform.position.y < minMaxHeight.x)
            {
                ResetPlayer();
            }
            else if (transform.position.y > minMaxHeight.y)
            {
                ResetPlayer();
            }
            if (Mathf.Abs(transform.position.x) > resetDistance || Mathf.Abs(transform.position.z) > resetDistance)
            {
                ResetPlayer();
            }
        }

        public void ResetPlayer()
        {
            ResetPlayer(resetPosition);
        }

        void ResetPlayer(Vector3 destination)
        {
            TeleportRequest teleportRequest = new()
            {
                destinationPosition = destination,
                destinationRotation = Quaternion.identity
            };
        }

        [ContextMenu("Set Player To Online Position")]
        void SetPlayerToOnlinePosition()
        {
            ResetPlayer(onlinePosition);
        }

        [ContextMenu("Set Player To Offline Position")]
        void SetPlayerToOfflinePosition()
        {
            ResetPlayer(offlinePosition);
        }
    }
}
