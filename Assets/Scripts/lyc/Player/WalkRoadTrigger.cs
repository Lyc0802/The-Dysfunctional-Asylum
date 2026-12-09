using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class WalkRoadTrigger : MonoBehaviour
{
    [SerializeField] private WalkRoadRecord record;
    [SerializeField] private bool isFinish;
    [SerializeField] private float finishZOffset = 60f;

    private void OnTriggerEnter(Collider other)
    {
        var player = other.GetComponentInParent<PlayerInfo>();
        if (record == null || player == null) return;
        if (isFinish) record.FinishWalkRoad(player, finishZOffset);
        else record.BeginWalkRoad(player);
    }
}
