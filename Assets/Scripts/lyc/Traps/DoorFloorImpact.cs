using UnityEngine;

// Door_slide supplies its intended displacement before moving the Transform.
// Sweeping the box catches floor impacts even when a fast pull crosses the floor
// in one rendered frame (without depending on dynamic Rigidbody callbacks).
[RequireComponent(typeof(BoxCollider),typeof(AudioSource))]
[DisallowMultipleComponent]
public class DoorFloorImpact : MonoBehaviour
{
    public AudioClip impactClip;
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
        Vector3 scale=box.transform.lossyScale;
        Vector3 half=Vector3.Scale(box.size*.5f,new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z)));
        half=new Vector3(Mathf.Max(.001f,half.x-skin),Mathf.Max(.001f,half.y-skin),Mathf.Max(.001f,half.z-skin));
        Vector3 center=box.transform.TransformPoint(box.center);
        int mask=floorCollider!=null ? 1<<floorCollider.gameObject.layer : floorLayers.value;
        var hits=Physics.BoxCastAll(center,half,movement/length,box.transform.rotation,length+skin,mask,QueryTriggerInteraction.Ignore);
        float distance=float.PositiveInfinity;
        foreach(var hit in hits)
        {
            if(hit.collider.transform.IsChildOf(transform)) continue;
            if(floorCollider!=null && hit.collider!=floorCollider) continue;
            if(Vector3.Dot(hit.normal,Vector3.up)<.5f) continue;
            distance=Mathf.Min(distance,hit.distance);
        }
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
