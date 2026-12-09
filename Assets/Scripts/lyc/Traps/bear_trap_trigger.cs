using Asylum.Enemies;
using UnityEngine;

public class bear_trap_trigger : MonoBehaviour
{
    public GameObject Trap_1;
    public GameObject Trap_2;

    private LayerMask targetLayers;
    private Quaternion initialRotation1, initialRotation2;
    private bool initialPoseCaptured;

    private void Awake()
    {
        targetLayers = LayerMask.GetMask("Player", "Enemy");
        CaptureInitialPose();
    }

    private bool CaptureInitialPose()
    {
        if (initialPoseCaptured) return true;
        if (Trap_1 == null || Trap_2 == null || Trap_1 == Trap_2) return false;
        initialRotation1 = Trap_1.transform.localRotation;
        initialRotation2 = Trap_2.transform.localRotation;
        return initialPoseCaptured = true;
    }

    public void ResetForRound()
    {
        F = false;
        time_start = 0;
        victim = null;
        capturedDeathCount = 0;
        if (CaptureInitialPose())
        {
            Trap_1.transform.localRotation = initialRotation1;
            Trap_2.transform.localRotation = initialRotation2;
        }
        if (TryGetComponent<AudioSource>(out var source)) source.Stop();
    }

    private bool F = false;
    private float time_start = 0f;
    private EnemyDeathRespawn victim;
    private int capturedDeathCount;



    public void Trap_activate()
    {
        if (F) return;
        Activate(EnemyDeathRespawn.FindTouchingEnemy(GetComponent<Collider>()));
    }

    private void Activate(EnemyDeathRespawn enemy)
    {
        CaptureInitialPose();
        victim = enemy;
        if (victim != null) capturedDeathCount = victim.DeathCount;
        F = true;
        time_start = Time.time;
        if (TryGetComponent<AudioSource>(out var source)) source.Play();
    }


    public void OnCollisionEnter(Collision collision)
    {
        TryActivate(collision.collider);
    }

    private void OnTriggerEnter(Collider other)
    {
        TryActivate(other);
    }

    private void TryActivate(Collider other)
    {
        if (F) return;
        if (other == null || !other.enabled || EnemyDeathRespawn.IsVRPlayerCollider(other)) return;
        var shape = GetComponent<Collider>();
        if (shape != null && !shape.bounds.Intersects(other.bounds)) return;
        var enemy = EnemyDeathRespawn.FromCollider(other);
        if (enemy != null || (targetLayers.value & (1 << other.gameObject.layer)) != 0) Activate(enemy);
    }

    // Update is called once per frame
    void Update()
    {
        if (victim != null && Time.time - time_start >= 0.5f)
        {
            var captured = victim;
            victim = null;
            if (captured.DeathCount == capturedDeathCount) captured.DieAndRespawn();
        }
        if(F && CaptureInitialPose())
        {
            float progress = Mathf.Clamp01((Time.time - time_start) / .5f);
            var closed = Quaternion.Euler(0f, 90f, 0f);
            Trap_1.transform.localRotation = Quaternion.Slerp(initialRotation1, closed, progress);
            Trap_2.transform.localRotation = Quaternion.Slerp(initialRotation2, closed, progress);
        }



    }
}
