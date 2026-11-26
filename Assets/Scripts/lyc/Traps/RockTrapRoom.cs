using UnityEngine;
using Asylum.Enemies;

// Put on the Rock_trap root; both local and authority-side traps use this room.
[DisallowMultipleComponent]
public class RockTrapRoom : MonoBehaviour
{
    [Tooltip("Room number affected when falling starts. 0 leaves room damage unconfigured.")]
    [Range(0,10)] public int roomId;
    private bool triggering;

    public int TriggerRoomDeaths()
    {
        if(roomId<=0 || triggering) return 0;
        triggering=true;
        try
        {
        int affected=0;
        // Snapshot before respawning anyone: each victim is selected at trigger time,
        // even when a death callback moves other enemies or spawn is in this room.
        var enemies=Object.FindObjectsByType<EnemyPatrolBrain>(FindObjectsSortMode.None);
        var victims=new System.Collections.Generic.List<EnemyPatrolBrain>();
        foreach(var enemy in enemies)
        {
            if(!enemy.CanRespawn || enemy.Action==EnemyAction.Vent || enemy.Action==EnemyAction.Departed) continue;
            if(EnemyRoomVolume.FindRoom(enemy.transform.position)==roomId) victims.Add(enemy);
        }
        foreach(var enemy in victims)
        {
            if(enemy==null) continue;
            var lifecycle=enemy.GetComponent<EnemyDeathRespawn>();
            if(lifecycle==null) lifecycle=enemy.gameObject.AddComponent<EnemyDeathRespawn>();
            if(lifecycle.DieAndRespawn()) affected++;
        }
        return affected;
        }
        finally { triggering=false; }
    }
}
