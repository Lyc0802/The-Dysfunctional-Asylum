using Asylum.Enemies;
using UnityEngine;

public class bear_trap_trigger : MonoBehaviour
{
    public GameObject Trap_1;
    public GameObject Trap_2;

    private LayerMask targetLayers;

    private void Awake()
    {
        targetLayers = LayerMask.GetMask("Player", "Enemy");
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
        if(F==true && Time.time-time_start<=0.5)
        {
            Trap_1.transform.localRotation = Quaternion.Euler(0f, 90*Time.time-time_start/0.5f, 0f);
            Trap_2.transform.localRotation = Quaternion.Euler(0f, 90 * Time.time - time_start / 0.5f, 0f);

        }
        else if(F==true&&Time.time-time_start>0.5)
        {
            Trap_1.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            Trap_2.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        }



    }
}
