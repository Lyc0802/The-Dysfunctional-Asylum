using Fusion;
using System.Collections.Generic;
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
        [Min(0)] public float stationarySeconds = 1;
        [Tooltip("角色根位置的抖動容許距離（公尺）。累積位移超過此值會重新計時；轉頭不影響。")]
        [Min(0)] public float stationaryPositionTolerance = .02f;
        [Tooltip("選填：AI 在此傳送點停留的腳底位置。留空使用傳送點本身。")]
        public Transform aiStandingPoint;
        [Tooltip("選填：主地圖上的 3D 發聲位置。留空會依巡路點的入口／出口關係自動決定。")]
        public Transform exteriorAudioPoint;
        public Vector3 AIStandingPosition => aiStandingPoint != null ? aiStandingPoint.position : transform.position;
        public Vector3 ExteriorAudioPosition
        {
            get
            {
                if (exteriorAudioPoint != null) return exteriorAudioPoint.position;
                foreach (var point in FindObjectsByType<EnemyPatrolPoint>(FindObjectsSortMode.None))
                {
                    if (point.gameObject.scene != gameObject.scene || !point.IsVent) continue;
                    if (point.entrancePortal == this) return transform.position;
                    if (point.exitPortal == this && destination != null) return destination.position;
                }
                return transform.position;
            }
        }

        // Called only after a successful transfer; AI uses the same entry point after its own warp.
        public void PlayTransitionAudio(PlayerInfo player = null, bool localTraveler = false, NetworkEnemy enemy = null)
        {
            Vector3 position = ExteriorAudioPosition;
            if (player != null && player.Object != null && player.Object.IsValid)
                player.PlayVentTransitionAudio(position);
            else if (enemy != null && enemy.IsNetworked)
                enemy.PlayVentTransitionAudio(position);
            else
                VentTransitionAudio.Play(VentTransitionAudio.ChooseClipIndex(), position, localTraveler);
        }

        private sealed class Occupant
        {
            public Transform actor;
            public PlayerInfo player;
            public NetworkObject network;
            public Rigidbody body;
            public CharacterController controller;
            public NavMeshAgent nav;
            public EnemyTarget target;
            public Collider shape;
            public Vector3 anchor;
            public float stillSince;
            public readonly HashSet<Collider> contacts = new HashSet<Collider>();
        }
        private BoxCollider trigger;
        private readonly Dictionary<Transform, Occupant> occupants = new Dictionary<Transform, Occupant>();
        private readonly List<Occupant> processing = new List<Occupant>();

        public bool Allows(GameObject actor) => actor != null && isActiveAndEnabled && destination != null &&
            (allowedLayers.value & (1 << actor.layer)) != 0 && GetComponent<BoxCollider>().enabled && GetComponent<BoxCollider>().isTrigger;

        private void Reset() => GetComponent<BoxCollider>().isTrigger = true;
        private void Awake() => trigger = GetComponent<BoxCollider>();
        private void OnDisable() => occupants.Clear();
        private void OnTriggerEnter(Collider other) => Track(other);
        private void OnTriggerStay(Collider other) => Track(other);

        private void Track(Collider other)
        {
            if (!isActiveAndEnabled) return;
            // Patrol AI performs both transfers as part of its Vent state.
            if (other.GetComponentInParent<EnemyPatrolBrain>() != null) return;
            var player = other.GetComponentInParent<PlayerInfo>();
            var networkObject = other.GetComponentInParent<NetworkObject>();
            var body = other.attachedRigidbody;
            var controller = other.GetComponentInParent<CharacterController>();
            var nav = other.GetComponentInParent<NavMeshAgent>();
            Transform actor = player != null ? player.transform : networkObject != null ? networkObject.transform :
                nav != null ? nav.transform : controller != null ? controller.transform :
                body != null ? body.transform : other.transform;
            if (!Allows(actor.gameObject) || actor.IsChildOf(transform)) return;
            if (!occupants.TryGetValue(actor, out var entry))
            {
                entry = new Occupant { actor = actor, player = player, network = networkObject,
                    body = body, controller = controller, nav = nav, target = actor.GetComponent<EnemyTarget>(), shape = actor.GetComponent<Collider>(),
                    anchor = actor.position, stillSince = Time.time };
                occupants.Add(actor, entry);
            }
            entry.contacts.Add(other);
        }

        private void OnTriggerExit(Collider other)
        {
            Occupant empty = null;
            foreach (var entry in occupants.Values)
            {
                if (!entry.contacts.Remove(other)) continue;
                if (entry.contacts.Count == 0) empty = entry;
                break;
            }
            if (empty != null) occupants.Remove(empty.actor);
        }

        private bool StandingInside(Occupant entry)
        {
            Vector3 feet = entry.actor.position;
            if (entry.target != null) feet = entry.target.NavigationPosition;
            else if (entry.controller != null && entry.controller.enabled)
                feet = entry.controller.transform.TransformPoint(entry.controller.center - Vector3.up * entry.controller.height * .5f);
            else if (entry.nav != null) feet -= Vector3.up * entry.nav.baseOffset;
            else if (entry.shape != null && entry.shape.enabled && !entry.shape.isTrigger)
                feet = new Vector3(entry.shape.bounds.center.x, entry.shape.bounds.min.y, entry.shape.bounds.center.z);
            else
            {
                foreach (var contact in entry.contacts)
                    if (contact != null && !contact.isTrigger) { feet = new Vector3(contact.bounds.center.x, contact.bounds.min.y, contact.bounds.center.z); break; }
            }
            Vector3 local = trigger.transform.InverseTransformPoint(feet) - trigger.center;
            Vector3 half = trigger.size * .5f;
            float verticalMargin = Mathf.Abs(trigger.transform.InverseTransformVector(Vector3.up * .03f).y);
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.z) <= half.z && Mathf.Abs(local.y) <= half.y + verticalMargin;
        }

        private static bool MissingContact(Collider contact) => contact == null || !contact.enabled || !contact.gameObject.activeInHierarchy;

        private void Update()
        {
            if (trigger == null || !trigger.enabled || !trigger.isTrigger) { occupants.Clear(); return; }
            processing.Clear(); processing.AddRange(occupants.Values);
            for (int i = 0; i < processing.Count; i++)
            {
                var entry = processing[i];
                entry.contacts.RemoveWhere(MissingContact);
                if (entry.actor == null || !entry.actor.gameObject.activeInHierarchy || entry.contacts.Count == 0)
                { occupants.Remove(entry.actor); continue; }
                bool authority = entry.player != null
                    ? entry.player.Object != null && entry.player.Object.IsValid && entry.player.HasStateAuthority
                    : entry.network == null || entry.network.IsValid && entry.network.HasStateAuthority;
                float tolerance = Mathf.Max(0, stationaryPositionTolerance);
                if (!Allows(entry.actor.gameObject) || !authority || !StandingInside(entry) ||
                    (entry.actor.position - entry.anchor).sqrMagnitude > tolerance * tolerance)
                { entry.anchor = entry.actor.position; entry.stillSince = Time.time; continue; }
                if (Time.time - entry.stillSince < Mathf.Max(0, stationarySeconds)) continue;
                // Remove before teleporting: controller disable/enable may produce trigger callbacks.
                occupants.Remove(entry.actor);
                Teleport(entry);
            }
        }

        private void Teleport(Occupant entry)
        {
            if (entry.player != null)
            {
                entry.player.Teleport(destination.position, destination.rotation);
                PlayTransitionAudio(entry.player);
                return;
            }
            if (entry.nav != null && entry.nav.isActiveAndEnabled)
            {
                if (entry.nav.Warp(destination.position))
                {
                    entry.actor.rotation = destination.rotation;
                    PlayTransitionAudio(localTraveler: entry.target != null);
                }
                return;
            }
            if (entry.controller != null && entry.controller.enabled)
            {
                entry.controller.enabled = false;
                entry.actor.SetPositionAndRotation(destination.position, destination.rotation);
                entry.controller.enabled = true;
            }
            else if (entry.body != null && entry.body.transform == entry.actor)
            {
                entry.body.position = destination.position;
                entry.body.rotation = destination.rotation;
            }
            else entry.actor.SetPositionAndRotation(destination.position, destination.rotation);
            PlayTransitionAudio(localTraveler: entry.target != null);
        }
    }
}
