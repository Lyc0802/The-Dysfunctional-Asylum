using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Asylum.Enemies
{
    /// <summary>Local presentation: one source per enemy, selected for this peer's listener.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(150)]
    public class EnemyMovementAudio : MonoBehaviour
    {
        public PCPlayerCharacter character;
        public EnemyMovementAudioSettings settings;
        [Min(.001f)] public float minimumSpeed = .05f;
        public AudioSource Source { get; private set; }
        private EnemyPatrolBrain brain;
        private NavMeshAgent agent;
        private PlayerInfo player;
        private AudioListener listener;
        private EnemyMovementAudioGain gain;
        private Vector3 previousPosition;
        private float nextListenerCheck;

        private void Awake()
        {
            brain = GetComponent<EnemyPatrolBrain>(); agent = GetComponent<NavMeshAgent>();
            player = GetComponent<PlayerInfo>();
            if (settings == null) settings = Resources.Load<EnemyMovementAudioSettings>("Audio/EnemyMovementAudio");
            Source = new GameObject("Enemy movement audio").AddComponent<AudioSource>();
            Source.transform.SetParent(transform, false);
            Source.transform.localPosition = Vector3.up * .5f;
            Source.playOnAwake = false; Source.loop = true; Source.spatialBlend = 1;
            Source.dopplerLevel = 0; Source.rolloffMode = AudioRolloffMode.Linear;
            gain = Source.gameObject.AddComponent<EnemyMovementAudioGain>();
        }

        private void OnEnable() { previousPosition = transform.position; nextListenerCheck = 0; }

        private void LateUpdate()
        {
            Vector3 delta = transform.position - previousPosition;
            previousPosition = transform.position;
            if (settings == null || Time.deltaTime <= 0 || Time.timeScale == 0)
            { StopSound(); return; }
            // Teleports / respawns do not count as walking. Ignore vertical settling and idle bobbing.
            bool teleported = delta.magnitude > Mathf.Max(.5f, Time.deltaTime * 20);
            delta.y = 0;
            bool moving = !teleported && delta.sqrMagnitude > minimumSpeed * minimumSpeed * Time.deltaTime * Time.deltaTime;
            bool canPlay = true;
            var selectedCharacter = character;
            if (brain != null)
            {
                var view = brain.NetworkView;
                bool proxy = view != null && view.IsRemoteProxy;
                if (brain.Action == EnemyAction.Vent || brain.Action == EnemyAction.Departed ||
                    (!proxy && !brain.isActiveAndEnabled)) canPlay = false;
                else if (proxy) moving = !teleported && view.Moving;
                else moving &= agent != null && agent.enabled && agent.isOnNavMesh &&
                    agent.velocity.sqrMagnitude > minimumSpeed * minimumSpeed;
            }
            if (player != null)
            {
                if (player.Object == null || !player.Object.IsValid || player.Device != DeviceType.PC || player.EnemyCaptured)
                    canPlay = false;
                else
                {
                    selectedCharacter = player.character;
                    if (VentFootstepLoop.ContainsActor(this)) canPlay = false;
                }
            }
            // Glitch is an ambient emitter; other enemies still require actual movement.
            if (!canPlay || (!moving && selectedCharacter != PCPlayerCharacter.Glitch)) { StopSound(); return; }
            if (listener == null || !listener.isActiveAndEnabled || Time.unscaledTime >= nextListenerCheck)
            {
                listener = null; nextListenerCheck = Time.unscaledTime + 1;
                foreach (var candidate in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                    if (candidate.isActiveAndEnabled && candidate.gameObject.scene.GetPhysicsScene() == gameObject.scene.GetPhysicsScene())
                    { listener = candidate; break; }
            }
            if (listener == null) { StopSound(); return; }
            float distance = Vector3.Distance(Source.transform.position, listener.transform.position);
            var clip = settings.ClipFor(selectedCharacter, distance);
            if (clip == null) { StopSound(); return; }
            Source.volume = settings.volume;
            gain.SetDecibels(settings.gainDecibels);
            Source.maxDistance = selectedCharacter == PCPlayerCharacter.Glitch ? settings.FarEnd : settings.ordinaryMaxDistance;
            Source.minDistance = Mathf.Clamp(settings.minDistance, .01f, Source.maxDistance - .01f);
            // Stop the old band before replacing it: no crossfade or parallel source overlap.
            if (Source.clip != clip) { Source.Stop(); Source.clip = clip; }
            if (!Source.isPlaying) Source.Play();
        }

        private void StopSound()
        {
            if (Source == null) return;
            Source.Stop(); Source.clip = null;
        }
        private void OnDisable() => StopSound();
        private void OnDestroy() { if (Source != null) Destroy(Source.gameObject); }
    }
}
