using UnityEngine;
using Asylum.Enemies;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

// Door_slide supplies its intended displacement before moving the Transform.
// Sweeping the box catches floor impacts even when a fast pull crosses the floor
// in one rendered frame (without depending on dynamic Rigidbody callbacks).
[RequireComponent(typeof(BoxCollider),typeof(AudioSource))]
[DisallowMultipleComponent]
public class DoorFloorImpact : MonoBehaviour
{
    public AudioClip impactClip;
    [Min(0f), Tooltip("Maximum gap in metres between the door and the floor for contact to kill an enemy.")]
    public float killFloorDistance = 0.3f;
    public AudioClip killClip;
    [Tooltip("Optional explicit floor; when empty, use Floor Layers and upward-facing surfaces.")]
    public Collider floorCollider;
    public LayerMask floorLayers=1;
    [Header("Speed to volume (world units/second)")]
    [Min(0)] public float minimumImpactSpeed=.05f;
    [Min(.01f)] public float fullVolumeSpeed=1;
    [Range(0,1)] public float minimumVolume=.1f;
    [Range(0,1)] public float maximumVolume=1;
    [Header("Contact")]
    [Min(.01f), Tooltip("Broad-phase padding for touching enemies, including CharacterController skin. Exact contact is checked per collider.")]
    public float enemyContactPadding = .1f;
    [Min(.001f)] public float contactSkin=.005f;
    [Min(.001f)] public float rearmLiftDistance=.03f;
    [Min(0)] public float soundCooldown=.15f;
    private BoxCollider box;
    private AudioSource audioSource;
    private bool grounded;
    private float lifted,nextSoundTime;
    private Collider[] contacts = new Collider[16];
    private Collider[] contactShapes;
    private RaycastHit[] floorHits = new RaycastHit[16];
    private readonly HashSet<EnemyDeathRespawn> touching = new HashSet<EnemyDeathRespawn>();
    private readonly HashSet<EnemyDeathRespawn> killed = new HashSet<EnemyDeathRespawn>();
    private static int playerSnapshotFrame = -1;
    private static PlayerInfo[] playerSnapshot = System.Array.Empty<PlayerInfo>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPlayerSnapshot()
    {
        playerSnapshotFrame = -1;
        playerSnapshot = System.Array.Empty<PlayerInfo>();
    }

    private void Awake()
    {
        box=GetComponent<BoxCollider>(); audioSource=GetComponent<AudioSource>();
        contactShapes=GetComponentsInChildren<Collider>(true);
        audioSource.playOnAwake=false;
    }
    public float VolumeForSpeed(float speed)
    {
        if(speed<Mathf.Max(0,minimumImpactSpeed)) return 0;
        float t=Mathf.InverseLerp(minimumImpactSpeed,Mathf.Max(minimumImpactSpeed+.001f,fullVolumeSpeed),speed);
        return Mathf.Lerp(Mathf.Min(minimumVolume,maximumVolume),Mathf.Max(minimumVolume,maximumVolume),t);
    }
    public Vector3 ResolveMovement(Vector3 desiredPosition,float deltaTime)
    {
        Vector3 position = ResolveMovement(desiredPosition, deltaTime, out float volume);
        if (volume > 0f) PlayImpact(volume);
        return position;
    }

    public void PlayImpact(float volume)
    {
        if (impactClip != null) audioSource.PlayOneShot(impactClip, volume);
    }

    public void PlayKillSound()
    {
        if (killClip != null) audioSource.PlayOneShot(killClip);
    }

    public bool KillTouchingEnemies()
    {
        if (box == null || !box.enabled) return false;
        // Door_self and its physical handles move by Transform. Queries must see this pose,
        // including enemy CharacterControllers that moved since the last physics step.
        Physics.SyncTransforms();
        if (contactShapes == null) contactShapes=GetComponentsInChildren<Collider>(true);
        var world = gameObject.scene.GetPhysicsScene();
        if (playerSnapshotFrame != Time.frameCount)
        {
            playerSnapshotFrame = Time.frameCount;
            playerSnapshot = FindObjectsByType<PlayerInfo>(FindObjectsSortMode.None);
        }
        touching.Clear();
        foreach (var shape in contactShapes)
        {
            // Grab detection volumes are triggers, not solid parts of the door.
            if (shape == null || !shape.enabled || shape.isTrigger || !shape.gameObject.activeInHierarchy) continue;
            Vector3 center = shape.bounds.center, half = shape.bounds.extents;
            Quaternion rotation = Quaternion.identity;
            if (shape is BoxCollider part)
            {
                center = part.transform.TransformPoint(part.center);
                Vector3 scale = part.transform.lossyScale;
                half = Vector3.Scale(part.size * .5f, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                rotation = part.transform.rotation;
            }
            half += Vector3.one * Mathf.Max(.01f, Mathf.Max(enemyContactPadding, shape.contactOffset + Physics.defaultContactOffset));
            int count;
            while ((count = world.OverlapBox(center, half, contacts, rotation,
                       Physics.AllLayers, QueryTriggerInteraction.Collide)) == contacts.Length)
                System.Array.Resize(ref contacts, contacts.Length * 2);
            for (int i = 0; i < count; i++)
            {
                var other = contacts[i];
                if (other == null || other.transform.IsChildOf(transform)) continue;
                var enemy = EnemyDeathRespawn.FromCollider(other);
                if (enemy != null && IsTouching(shape, other)) touching.Add(enemy);
            }
            // Controller movement includes a skin margin that an overlap query can miss.
            // Test the authored capsule directly rather than enlarging the lethal area.
            foreach (var player in playerSnapshot)
            {
                if (player == null || player.gameObject.scene.GetPhysicsScene() != world ||
                    !player.TryGetComponent<CharacterController>(out var controller) || !controller.enabled) continue;
                var enemy = EnemyDeathRespawn.ForPlayer(player);
                if (enemy != null && ControllerTouches(shape, controller)) touching.Add(enemy);
            }
        }
        killed.IntersectWith(touching);
        if (touching.Count == 0) return false;
        float skin = Mathf.Max(.001f, contactSkin);
        if (float.IsPositiveInfinity(FloorHitDistance(Vector3.down, Mathf.Max(0f, killFloorDistance) + skin, skin)))
        {
            killed.Clear();
            return false;
        }
        bool anyKilled = false;
        foreach (var enemy in touching)
        {
            if (enemy != null && !killed.Contains(enemy) && enemy.DieAndRespawn())
            {
                killed.Add(enemy);
                anyKilled = true;
            }
        }
        return anyKilled;
    }

    private bool IsTouching(Collider shape, Collider other)
    {
        if (other is CharacterController controller) return ControllerTouches(shape, controller);
        float margin = shape.contactOffset + other.contactOffset + Mathf.Max(.001f, contactSkin);
        var actorPoint = other.ClosestPoint(shape.bounds.center);
        var doorPoint = shape.ClosestPoint(actorPoint);
        actorPoint = other.ClosestPoint(doorPoint);
        return (actorPoint-doorPoint).sqrMagnitude <= margin*margin;
    }

    private bool ControllerTouches(Collider shape, CharacterController controller)
    {
        Vector3 scale = controller.transform.lossyScale;
        float widthScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float radius = controller.radius * widthScale;
        float segment = Mathf.Max(0, controller.height * Mathf.Abs(scale.y) * .5f - radius);
        Vector3 center = controller.transform.TransformPoint(controller.center);
        Vector3 axis = controller.transform.up;
        Vector3 onShape = shape.ClosestPoint(center), onAxis = center;
        for (int i = 0; i < 3; i++)
        {
            float along = Mathf.Clamp(Vector3.Dot(onShape-center, axis), -segment, segment);
            onAxis = center + axis * along;
            onShape = shape.ClosestPoint(onAxis);
        }
        float margin = controller.skinWidth * widthScale + shape.contactOffset + Mathf.Max(.001f, contactSkin);
        return (onShape-onAxis).sqrMagnitude <= (radius+margin)*(radius+margin);
    }

    private Vector3 WorldHalfExtents()
    {
        Vector3 scale = box.transform.lossyScale;
        return Vector3.Scale(box.size * .5f, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
    }

    private float FloorHitDistance(Vector3 direction, float length, float skin)
    {
        Vector3 half = Vector3.Max(Vector3.one * .001f, WorldHalfExtents() - Vector3.one * skin);
        Vector3 center = box.transform.TransformPoint(box.center);
        int mask = floorCollider != null ? 1 << floorCollider.gameObject.layer : floorLayers.value;
        int count;
        var world = gameObject.scene.GetPhysicsScene();
        while ((count = world.BoxCast(center, half, direction, floorHits, box.transform.rotation, length, mask,
                   QueryTriggerInteraction.Ignore)) == floorHits.Length)
            System.Array.Resize(ref floorHits, floorHits.Length * 2);
        float distance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = floorHits[i];
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (floorCollider != null && hit.collider != floorCollider) continue;
            if (floorCollider == null && (hit.collider.GetComponentInParent<EnemyPatrolBrain>() != null ||
                hit.collider.GetComponentInParent<PlayerInfo>() != null)) continue;
            if (Vector3.Dot(hit.normal, Vector3.up) < .5f) continue;
            distance = Mathf.Min(distance, hit.distance);
        }
        return distance;
    }

    public Vector3 ResolveMovement(Vector3 desiredPosition,float deltaTime,out float impactVolume)
    {
        impactVolume = 0f;
        Vector3 movement=desiredPosition-transform.position;
        if(box==null || !box.enabled || deltaTime<=0) return desiredPosition;
        if(Vector3.Dot(movement,Vector3.up)>=0)
        {
            lifted+=Mathf.Max(0,movement.y);
            if(lifted>=Mathf.Max(.001f,rearmLiftDistance)) grounded=false;
            return desiredPosition;
        }
        float length=movement.magnitude;
        if(length<.000001f) return desiredPosition;
        float skin=Mathf.Max(.001f,contactSkin);
        float distance = FloorHitDistance(movement / length, length + skin, skin);
        if(float.IsPositiveInfinity(distance)) return desiredPosition;
        // Account for the slightly shrunken cast shape; stop the real box on the floor.
        float allowed=Mathf.Clamp(distance-skin,0,length);
        if(!grounded)
        {
            float speed=-Vector3.Dot(movement,Vector3.up)/deltaTime;
            float volume=VolumeForSpeed(speed);
            if(volume>0 && impactClip!=null && Time.time>=nextSoundTime)
            {
                impactVolume = volume;
                nextSoundTime=Time.time+Mathf.Max(0,soundCooldown);
            }
        }
        grounded=true; lifted=0;
        return transform.position+movement.normalized*allowed;
    }
    private void OnDisable() { grounded=false; lifted=0; }
}
