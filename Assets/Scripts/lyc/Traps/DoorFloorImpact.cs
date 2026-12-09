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
    [Min(.001f)] public float contactSkin=.005f;
    [Min(.001f)] public float rearmLiftDistance=.03f;
    [Min(0)] public float soundCooldown=.15f;
    private BoxCollider box;
    private AudioSource audioSource;
    private bool grounded;
    private float lifted,nextSoundTime;
    private Collider[] contacts = new Collider[16];
    private readonly HashSet<EnemyDeathRespawn> touching = new HashSet<EnemyDeathRespawn>();
    private readonly HashSet<EnemyDeathRespawn> killed = new HashSet<EnemyDeathRespawn>();

    private void Awake()
    {
        box=GetComponent<BoxCollider>(); audioSource=GetComponent<AudioSource>();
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
        Vector3 center = box.transform.TransformPoint(box.center);
        Vector3 half = WorldHalfExtents() + Vector3.one * Physics.defaultContactOffset;
        int count;
        while ((count = Physics.OverlapBoxNonAlloc(center, half, contacts, box.transform.rotation,
                   Physics.AllLayers, QueryTriggerInteraction.Collide)) == contacts.Length)
            System.Array.Resize(ref contacts, contacts.Length * 2);

        touching.Clear();
        for (int i = 0; i < count; i++)
        {
            if (contacts[i].gameObject.scene.GetPhysicsScene() != gameObject.scene.GetPhysicsScene()) continue;
            var enemy = EnemyDeathRespawn.FromCollider(contacts[i]);
            if (enemy != null) touching.Add(enemy);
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
        var hits = Physics.BoxCastAll(center, half, direction, box.transform.rotation, length, mask,
            QueryTriggerInteraction.Ignore);
        float distance = float.PositiveInfinity;
        foreach (var hit in hits)
        {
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
