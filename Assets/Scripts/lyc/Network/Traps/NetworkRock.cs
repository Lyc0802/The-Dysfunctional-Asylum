using UnityEngine;
using Fusion;
public class NetworkRock : NetworkBehaviour
{
    [SerializeField] private AudioSource audioSource;

    private void OnCollisionEnter(Collider other)
    {
        if (!HasStateAuthority) return;
        RPC_PlayAudio();
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_PlayAudio()
    {
        audioSource.Play();
    }
}
