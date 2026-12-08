using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Asylum.Enemies
{
    public class EnemyTarget : MonoBehaviour
    {
        public static readonly List<EnemyTarget> Active = new List<EnemyTarget>();
        public Transform sightPoint;
        [Tooltip("Optional feet/ground anchor used for navigation and capture distance.")]
        public Transform navigationPoint;
        public bool alive = true;
        public UnityEvent onCaptured = new UnityEvent();
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private bool hasSpawn;
        public bool CanBeCaptured
        {
            get
            {
                if (!isActiveAndEnabled || !alive) return false;
                var player = GetComponentInParent<PlayerInfo>();
                return player == null || player.Object == null || !player.Object.IsValid ||
                    player.HasStateAuthority && !player.EnemyCaptured;
            }
        }
        public Vector3 SightPosition => sightPoint != null ? sightPoint.position : transform.position + Vector3.up;
        public Vector3 NavigationPosition
        {
            get
            {
                if (navigationPoint != null) return navigationPoint.position;
                var controller = GetComponent<CharacterController>();
                if (controller != null && controller.enabled)
                    return controller.transform.TransformPoint(controller.center - Vector3.up * (controller.height * .5f));
                var body = GetComponent<Collider>();
                if (body != null && body.enabled && !body.isTrigger)
                {
                    var bounds = body.bounds;
                    return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                }
                return transform.position;
            }
        }
        public int CurrentRoom => EnemyRoomVolume.FindRoom(transform.position);
        private void OnEnable()
        {
            if (!hasSpawn) { spawnPosition = transform.position; spawnRotation = transform.rotation; hasSpawn = true; }
            if (!Active.Contains(this)) Active.Add(this);
        }
        private void OnDisable() => Active.Remove(this);
        public void Capture() { if (!CanBeCaptured) return; alive = false; onCaptured.Invoke(); }
        // Standalone test targets have no GameManager / network spawn point.
        public void RespawnLocal()
        {
            var player = GetComponentInParent<PlayerInfo>();
            if (player != null && player.Object != null && player.Object.IsValid) return;
            var controller = GetComponent<CharacterController>();
            bool wasEnabled = controller != null && controller.enabled;
            if (wasEnabled) controller.enabled = false;
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            if (wasEnabled) controller.enabled = true;
            var noise = GetComponent<PlayerMovementNoise>();
            if (noise != null) noise.ResetTracking();
            alive = true;
        }
    }
}
