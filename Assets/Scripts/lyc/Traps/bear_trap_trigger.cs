using Unity.Collections;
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



    public void Trap_activate()
    {
        if (F) return;
        F = true;
        time_start = Time.time;
        if (TryGetComponent<AudioSource>(out var source)) source.Play();
    }


    public void OnCollisionEnter(Collision collision)
    {
        TryActivate(collision.gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        TryActivate(other.gameObject);
    }

    private void TryActivate(GameObject other)
    {
        if ((targetLayers.value & (1 << other.layer)) != 0) Trap_activate();
    }

    // Update is called once per frame
    void Update()
    {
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
