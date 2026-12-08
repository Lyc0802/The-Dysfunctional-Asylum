using Fusion;
using UnityEngine;
using UnityEngine.AI;

namespace Asylum.Enemies
{
    [RequireComponent(typeof(BoxCollider))]
    public class VentTeleportPoint : MonoBehaviour
    {
        public Transform destination;
        [Tooltip("Layers of actor roots allowed to use this point.")]
        public LayerMask allowedLayers = ~0;

        public bool Allows(GameObject actor) => isActiveAndEnabled && destination != null &&
            (allowedLayers.value & (1 << actor.layer)) != 0;

        private void Reset() => GetComponent<BoxCollider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            // Patrol AI performs both transfers as part of its Vent state.
            if (other.GetComponentInParent<EnemyPatrolBrain>() != null) return;
            var player = other.GetComponentInParent<PlayerInfo>();
            if (player != null)
            {
                if (Allows(player.gameObject) && player.Object != null && player.HasStateAuthority)
                    player.Teleport(destination.position, destination.rotation);
                return;
            }

            var networkObject = other.GetComponentInParent<NetworkObject>();
            var body = other.attachedRigidbody;
            var controller = other.GetComponentInParent<CharacterController>();
            var nav = other.GetComponentInParent<NavMeshAgent>();
            Transform actor = networkObject != null ? networkObject.transform :
                nav != null ? nav.transform : controller != null ? controller.transform :
                body != null ? body.transform : other.transform;
            if (!Allows(actor.gameObject) || actor.IsChildOf(transform)) return;
            if (networkObject != null && (!networkObject.IsValid || !networkObject.HasStateAuthority)) return;

            if (nav != null && nav.isActiveAndEnabled)
            {
                if (nav.Warp(destination.position)) actor.rotation = destination.rotation;
                return;
            }
            if (controller != null && controller.enabled)
            {
                controller.enabled = false;
                actor.SetPositionAndRotation(destination.position, destination.rotation);
                controller.enabled = true;
            }
            else if (body != null && body.transform == actor)
            {
                body.position = destination.position;
                body.rotation = destination.rotation;
            }
            else actor.SetPositionAndRotation(destination.position, destination.rotation);
        }
    }
}
