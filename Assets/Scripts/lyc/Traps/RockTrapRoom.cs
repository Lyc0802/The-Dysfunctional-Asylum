using UnityEngine;
using Asylum.Enemies;
using UnityEngine.SceneManagement;

// Put on the Rock_trap root; both local and authority-side traps use this room.
[DisallowMultipleComponent]
public class RockTrapRoom : MonoBehaviour
{
    [Tooltip("Room affected when falling starts. 0 detects the room containing the fall trigger.")]
    [Range(0,10)] public int roomId;
    private bool triggering;

    public int TriggerRoomDeaths()
    {
        return TriggerRoomDeaths(transform.position);
    }

    public int TriggerRoomDeaths(Vector3 triggerPosition)
    {
        int affectedRoom = roomId > 0 ? roomId : EnemyRoomVolume.FindRoom(triggerPosition);
        if(affectedRoom<=0 || triggering) return 0;
        triggering=true;
        try
        {
        int affected=0;
        // Snapshot before respawning anyone: each victim is selected at trigger time,
        // even when a death callback moves other enemies or spawn is in this room.
        var enemies=Object.FindObjectsByType<EnemyPatrolBrain>(FindObjectsSortMode.None);
        var victims=new System.Collections.Generic.HashSet<EnemyDeathRespawn>();
        foreach(var enemy in enemies)
        {
            if(!enemy.CanRespawn || enemy.gameObject.scene.GetPhysicsScene()!=gameObject.scene.GetPhysicsScene() ||
                enemy.GetComponentInParent<PlayerInfo>()!=null) continue;
            if(EnemyRoomVolume.FindRoom(enemy.transform.position)==affectedRoom)
                victims.Add(enemy.GetComponent<EnemyDeathRespawn>());
        }
        foreach(var player in Object.FindObjectsByType<PlayerInfo>(FindObjectsSortMode.None))
        {
            if(player.gameObject.scene.GetPhysicsScene()!=gameObject.scene.GetPhysicsScene() ||
                EnemyRoomVolume.FindRoom(player.transform.position)!=affectedRoom) continue;
            var lifecycle=EnemyDeathRespawn.ForPlayer(player);
            if(lifecycle!=null) victims.Add(lifecycle);
        }
        foreach(var lifecycle in victims)
            if(lifecycle!=null && lifecycle.DieAndRespawn()) affected++;
        return affected;
        }
        finally { triggering=false; }
    }
}
