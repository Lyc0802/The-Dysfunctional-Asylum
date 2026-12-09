using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Asylum.Enemies
{
    /// <summary>One occupancy session per pipe; two exterior sources share one looping clip.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(EnemyPatrolPoint)), DefaultExecutionOrder(100)]
    public class VentFootstepLoop : MonoBehaviour
    {
        public const string SettingsResource = "Audio/VentFootstepAudio";
        private static VentFootstepAudioSettings settings;
        private static int snapshotFrame = -1;
        private static readonly List<Actor> actors = new List<Actor>();
        private static readonly List<VentFootstepLoop> activeLoops = new List<VentFootstepLoop>();
        public static bool ContainsActor(Component actor)
        {
            foreach (var loop in activeLoops)
                if (loop != null && loop.gameObject.scene.GetPhysicsScene() == actor.gameObject.scene.GetPhysicsScene() &&
                    loop.ContainsInterior(actor.transform.position)) return true;
            return false;
        }
        public bool ContainsInterior(Vector3 position) => hasInterior && localInterior.Contains(
            fallbackInterior || pipe == null ? position : pipe.InverseTransformPoint(position));
        private void OnEnable() { if (!activeLoops.Contains(this)) activeLoops.Add(this); }
        private struct Actor
        {
            public Component owner;
            public Vector3 feet;
        }
        public static VentFootstepAudioSettings Settings => settings != null ? settings :
            settings = Resources.Load<VentFootstepAudioSettings>(SettingsResource);

        public int OccupantCount { get; private set; }
        public int SelectedClipIndex { get; private set; } = -1;
        public AudioSource EntranceSource { get; private set; }
        public AudioSource ExitSource { get; private set; }
        private EnemyPatrolPoint point;
        private Transform pipe;
        private Bounds localInterior;
        private bool hasInterior, fallbackInterior;
        private float nextCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { settings = null; snapshotFrame = -1; actors.Clear(); activeLoops.Clear(); }

        private void Start()
        {
            point = GetComponent<EnemyPatrolPoint>();
            if (!point.IsVent || point.entrancePortal == null || point.exitPortal == null) { enabled = false; return; }
            pipe = point.exitPortal.transform.parent;
            // MainScene pipes have independent static geometry. Exclude triggers and network traps.
            if (pipe != null && !point.entrancePortal.transform.IsChildOf(pipe))
                foreach (var box in pipe.GetComponentsInChildren<BoxCollider>())
                {
                    if (!box.enabled || box.isTrigger || box.GetComponentInParent<NetworkObject>() != null) continue;
                    for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 corner = box.center + Vector3.Scale(box.size * .5f, new Vector3(x, y, z));
                        Vector3 position = pipe.InverseTransformPoint(box.transform.TransformPoint(corner));
                        if (!hasInterior) { localInterior = new Bounds(position, Vector3.zero); hasInterior = true; }
                        else localInterior.Encapsulate(position);
                    }
                }
            if (!hasInterior && point.entrancePortal.destination != null)
            {
                // Standalone demo routes have no pipe shell. Bound their interior endpoints instead.
                pipe = null; fallbackInterior = true;
                localInterior = new Bounds(point.entrancePortal.destination.position, Vector3.zero);
                localInterior.Encapsulate(point.exitPortal.AIStandingPosition);
                foreach (var step in point.ventRoute)
                    if (step != null && step != point.exitPortal.destination) localInterior.Encapsulate(step.position);
                localInterior.Expand(new Vector3(2, 3, 2)); hasInterior = true;
            }
            EntranceSource = MakeSource("entrance"); ExitSource = MakeSource("exit");
        }

        private AudioSource MakeSource(string end)
        {
            var source = new GameObject("Vent " + point.id + " footsteps " + end).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false; source.loop = true; source.spatialBlend = 1;
            source.dopplerLevel = 0; source.rolloffMode = AudioRolloffMode.Linear;
            return source;
        }

        private static void SnapshotActors()
        {
            if (snapshotFrame == Time.frameCount) return;
            snapshotFrame = Time.frameCount; actors.Clear();
            foreach (var player in FindObjectsByType<PlayerInfo>(FindObjectsSortMode.None))
            {
                if (player.Object == null || !player.Object.IsValid || player.EnemyCaptured) continue;
                var target = player.GetComponent<EnemyTarget>();
                actors.Add(new Actor { owner = player, feet = target != null ? target.NavigationPosition : player.transform.position });
            }
            foreach (var brain in FindObjectsByType<EnemyPatrolBrain>(FindObjectsSortMode.None))
            {
                if (brain.Action == EnemyAction.Departed || brain.GetComponentInParent<PlayerInfo>() != null) continue;
                var agent = brain.GetComponent<NavMeshAgent>();
                actors.Add(new Actor { owner = brain, feet = brain.transform.position - Vector3.up * agent.baseOffset });
            }
            foreach (var target in EnemyTarget.Active)
            {
                if (target == null || !target.alive || target.GetComponentInParent<PlayerInfo>() != null || target.GetComponentInParent<EnemyPatrolBrain>() != null) continue;
                actors.Add(new Actor { owner = target, feet = target.NavigationPosition });
            }
        }

        private void LateUpdate()
        {
            if (point == null || EntranceSource == null || ExitSource == null || Time.time < nextCheck) return;
            nextCheck = Time.time + .1f;
            SnapshotActors(); OccupantCount = 0;
            if (point.entrancePortal == null || point.exitPortal == null || point.exitPortal.destination == null)
            { StopLoop(); return; }
            foreach (var actor in actors)
            {
                if (actor.owner == null || actor.owner.gameObject.scene.GetPhysicsScene() != gameObject.scene.GetPhysicsScene()) continue;
                if (ContainsInterior(actor.feet)) OccupantCount++;
            }
            EntranceSource.transform.position = point.entrancePortal.exteriorAudioPoint != null
                ? point.entrancePortal.exteriorAudioPoint.position : point.entrancePortal.transform.position;
            ExitSource.transform.position = point.exitPortal.exteriorAudioPoint != null
                ? point.exitPortal.exteriorAudioPoint.position : point.exitPortal.destination.position;
            if (OccupantCount == 0) { StopLoop(); return; }
            if (SelectedClipIndex >= 0) return;
            var config = Settings;
            if (config == null || config.clips == null) return;
            int valid = 0; foreach (var clip in config.clips) if (clip != null) valid++;
            if (valid == 0) return;
            int selected = Random.Range(0, valid);
            for (int i = 0; i < config.clips.Length; i++)
                if (config.clips[i] != null && selected-- == 0) { SelectedClipIndex = i; break; }
            double start = AudioSettings.dspTime + .05;
            foreach (var source in new[] { EntranceSource, ExitSource })
            {
                source.clip = config.clips[SelectedClipIndex]; source.volume = config.volume;
                source.minDistance = Mathf.Max(.01f, config.minDistance);
                source.maxDistance = Mathf.Max(source.minDistance + .01f, config.maxDistance);
                source.PlayScheduled(start);
            }
        }

        private void StopLoop()
        {
            SelectedClipIndex = -1;
            if (EntranceSource != null) { EntranceSource.Stop(); EntranceSource.clip = null; }
            if (ExitSource != null) { ExitSource.Stop(); ExitSource.clip = null; }
        }
        private void OnDisable() { activeLoops.Remove(this); OccupantCount = 0; nextCheck = 0; StopLoop(); }
    }
}
