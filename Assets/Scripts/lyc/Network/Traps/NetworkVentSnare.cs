using Fusion;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(VentSnare))]
public class NetworkVentSnare : NetworkBehaviour
{
    [Networked] public NetworkBool IsOpen { get; private set; }
    private VentSnare snare;
    private void Awake() => snare = GetComponent<VentSnare>();
    public override void Spawned()
    {
        if (HasStateAuthority) IsOpen = snare.StartOpen;
        snare.SetOpen(IsOpen);
    }
    public override void Render() => snare.SetOpen(IsOpen);
    public override void Despawned(NetworkRunner runner, bool hasState) => snare.Close();
    [ContextMenu("Open Snare")]
    public void Open() => SetOpen(true);
    [ContextMenu("Close Snare")]
    public void Close() => SetOpen(false);
    [ContextMenu("Toggle Snare")]
    public void Toggle()
    {
        if (snare == null) snare = GetComponent<VentSnare>();
        if (Object == null || !Object.IsValid) { snare.Toggle(); return; }
        if (HasStateAuthority) Apply(!IsOpen);
        else RPC_Toggle();
    }
    public void SetOpen(bool value)
    {
        if (snare == null) snare = GetComponent<VentSnare>();
        if (Object == null || !Object.IsValid) { snare.SetOpen(value); return; }
        if (HasStateAuthority) Apply(value);
        else RPC_SetOpen(value);
    }
    private void Apply(bool value) { IsOpen = value; snare.SetOpen(value); }
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_SetOpen(NetworkBool value) => Apply(value);
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_Toggle() => Apply(!IsOpen);
}
