using System;
using System.Collections.Generic;
using Asylum.Enemies;
using Fusion;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
public class VentSnare : MonoBehaviour
{
    [SerializeField] private GameObject visual;
    [SerializeField] private bool startOpen;
    public UnityEvent onOpened = new UnityEvent();
    public UnityEvent onClosed = new UnityEvent();
    public UnityEvent<EnemyDeathRespawn> onEnemyKilled = new UnityEvent<EnemyDeathRespawn>();
    public bool StartOpen => startOpen;
    public bool IsOpen => open && isActiveAndEnabled;
    private bool open, processing;
    private BoxCollider trigger;
    private static readonly HashSet<VentSnare> active = new HashSet<VentSnare>();
    private static RaycastHit[] hits = new RaycastHit[16];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry() => active.Clear();
    private void Awake() { trigger = GetComponent<BoxCollider>(); open = startOpen; }
    private void OnEnable() => ApplyState();
    private void OnDisable()
    {
        active.Remove(this);
        if (trigger != null) trigger.enabled = false;
        if (visual != null) visual.SetActive(false);
    }
    private void OnValidate()
    {
        trigger = GetComponent<BoxCollider>();
        if (!Application.isPlaying) open = startOpen;
        ApplyState();
    }
    public void ConfigureVisual(GameObject value) { visual = value; ApplyState(); }
    [ContextMenu("Open Snare")]
    public void Open() => SetOpen(true);
    [ContextMenu("Close Snare")]
    public void Close() => SetOpen(false);
    [ContextMenu("Toggle Snare")]
    public void Toggle() => SetOpen(!open);

    public void SetOpen(bool value)
    {
        if (open == value) return;
        open = value;
        if (!Application.isPlaying) startOpen = value;
        ApplyState();
        if (Application.isPlaying) { if (value) onOpened.Invoke(); else onClosed.Invoke(); }
    }
    private void ApplyState()
    {
        if (trigger == null) trigger = GetComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.enabled = IsOpen;
        if (visual != null && visual != gameObject) visual.SetActive(IsOpen);
        if (Application.isPlaying && IsOpen)
        {
            active.Add(this);
            Physics.SyncTransforms();
        }
        else active.Remove(this);
    }

    private void OnTriggerEnter(Collider other) => Contact(other);
    private void OnTriggerStay(Collider other) => Contact(other);
    private void Contact(Collider other)
    {
        if (!Ready || other == null || !other.enabled) return;
        var death = EnemyDeathRespawn.FromCollider(other);
        // Reject queued physics contacts after an enemy has already teleported back to spawn.
        if (death != null && Physics.ComputePenetration(trigger, trigger.transform.position, trigger.transform.rotation,
            other, other.transform.position, other.transform.rotation, out _, out _)) Kill(death);
    }
    private bool Ready => IsOpen && trigger != null && trigger.enabled && trigger.isTrigger;
    private static bool CanKill(EnemyPatrolBrain brain)
    {
        if (brain == null || !brain.CanRespawn) return false;
        var network = brain.GetComponentInParent<NetworkObject>();
        return network == null || !network.IsValid || network.HasStateAuthority;
    }
    private bool Kill(EnemyPatrolBrain brain) => Kill(brain != null ? brain.GetComponent<EnemyDeathRespawn>() : null);
    private bool Kill(EnemyDeathRespawn death)
    {
        if (!Ready || processing || death == null || !death.CanRespawn ||
            death.gameObject.scene.GetPhysicsScene() != gameObject.scene.GetPhysicsScene()) return false;
        processing = true;
        try
        {
            int before = death.DeathCount;
            bool respawned = death.DieAndRespawn();
            bool killed = respawned || death.DeathCount != before;
            if (killed) onEnemyKilled.Invoke(death);
            return killed;
        }
        finally { processing = false; }
    }

    // Called only for real in-pipe movement, never across portal teleports.
    public static bool InterceptVentMovement(EnemyPatrolBrain brain, Vector3 from, Vector3 to)
    {
        if (active.Count == 0 || !CanKill(brain)) return false;
        var capsule = brain.GetComponent<CapsuleCollider>();
        if (capsule == null || !capsule.enabled) return false;
        var scene = brain.gameObject.scene.GetPhysicsScene();
        Vector3 offset = from - brain.transform.position;
        foreach (var snare in active)
        {
            if (snare == null || !snare.Ready || snare.gameObject.scene.GetPhysicsScene() != scene) continue;
            if (Physics.ComputePenetration(capsule, capsule.transform.position + offset, capsule.transform.rotation,
                snare.trigger, snare.trigger.transform.position, snare.trigger.transform.rotation, out _, out _))
                return snare.Kill(brain);
        }
        Vector3 movement = to - from;
        float distance = movement.magnitude;
        if (distance < .00001f) return false;
        Vector3 scale = capsule.transform.lossyScale;
        scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        int axisIndex = capsule.direction;
        Vector3 axis = axisIndex == 0 ? Vector3.right : axisIndex == 1 ? Vector3.up : Vector3.forward;
        float lengthScale = axisIndex == 0 ? scale.x : axisIndex == 1 ? scale.y : scale.z;
        float radiusScale = axisIndex == 0 ? Mathf.Max(scale.y, scale.z) : axisIndex == 1 ? Mathf.Max(scale.x, scale.z) : Mathf.Max(scale.x, scale.y);
        float radius = capsule.radius * radiusScale;
        if (radius <= 0) return false;
        Vector3 halfSegment = capsule.transform.TransformDirection(axis).normalized * Mathf.Max(0, capsule.height * lengthScale * .5f - radius);
        Vector3 center = capsule.transform.TransformPoint(capsule.center) + offset;
        int count;
        do
        {
            count = scene.CapsuleCast(center - halfSegment, center + halfSegment, radius, movement / distance,
                hits, distance, Physics.AllLayers, QueryTriggerInteraction.Collide);
            if (count < hits.Length) break;
            Array.Resize(ref hits, hits.Length * 2);
        } while (true);
        VentSnare closest = null;
        float best = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var collider = hits[i].collider;
            if (collider == null || !collider.TryGetComponent<VentSnare>(out var snare) || !snare.Ready || hits[i].distance >= best) continue;
            best = hits[i].distance; closest = snare;
        }
        if (closest == null) return false;
        brain.transform.position = from + movement / distance * best;
        return closest.Kill(brain);
    }

    private void OnDrawGizmosSelected()
    {
        var box = GetComponent<BoxCollider>();
        if (box == null) return;
        Gizmos.color = IsOpen ? Color.red : new Color(1, .5f, .2f, .6f);
        Gizmos.matrix = transform.localToWorldMatrix; Gizmos.DrawWireCube(box.center, box.size);
    }
}
