using System.Collections.Generic;
using Fusion;
using UnityEngine;

public struct WalkRoadResult : INetworkStruct
{
    public PlayerRef Player;
    public NetworkString<_32> Name;
    public float Seconds;
}

public class WalkRoadRecord : NetworkBehaviour
{
    public const int WalkRoadCapacity = 16;
    [Networked, Capacity(WalkRoadCapacity)] public NetworkArray<WalkRoadResult> WalkRoadResults => default;
    [Networked] public int WalkRoadResultCount { get; set; }
    [Networked] public int WalkRoadRevision { get; set; }
    [Networked] public WalkRoadResult LatestResult { get; set; }
    [Networked] public NetworkBool HasLatestResult { get; set; }
    [Networked] public int LatestResultRevision { get; set; }

    private readonly Dictionary<PlayerInfo, double> walkRoadStarts = new Dictionary<PlayerInfo, double>();

    private bool CanRecordWalkRoad(PlayerInfo player) => Object != null && Object.IsValid && HasStateAuthority &&
        player != null && player.Object != null && player.Object.IsValid && player.HasStateAuthority &&
        player.Runner == Runner && !player.isUsingMonitor && !player.EnemyCaptured;

    public void BeginWalkRoad(PlayerInfo player)
    {
        if (!CanRecordWalkRoad(player) || walkRoadStarts.ContainsKey(player)) return;
        // Do not restart the clock when another player collider enters the same gate.
        walkRoadStarts.Add(player, Runner.SimulationTime);
    }

    public void FinishWalkRoad(PlayerInfo player, float finishZOffset)
    {
        if (!CanRecordWalkRoad(player) || !walkRoadStarts.TryGetValue(player, out double started)) return;
        float seconds = (float)(Runner.SimulationTime - started);
        if (seconds <= 0f) return;
        // Consume before teleporting: multiple trigger callbacks cannot finish twice.
        walkRoadStarts.Remove(player);
        RecordWalkRoadResult(player, seconds);
        player.Teleport(player.transform.position + Vector3.forward * finishZOffset, player.transform.rotation);
    }

    private void RecordWalkRoadResult(PlayerInfo player, float seconds)
    {
        var results = new List<WalkRoadResult>(WalkRoadResultCount + 1);
        PlayerRef id = player.Object.InputAuthority;
        string name = string.IsNullOrWhiteSpace(player.playerName) ? "Player " + id : player.playerName;
        name = name.Replace('\n', ' ').Replace('\r', ' ');
        if (name.Length > 32) name = name.Substring(0, 32);
        var latest = new WalkRoadResult { Player = id, Name = name, Seconds = seconds };
        // Every valid finish updates this slot, even when it is slower than the personal best.
        LatestResult = latest;
        HasLatestResult = true;
        LatestResultRevision++;
        for (int i = 0; i < WalkRoadResultCount; i++)
        {
            var old = WalkRoadResults[i];
            if (old.Player == id)
            {
                if (old.Seconds <= seconds) return;
                continue;
            }
            results.Add(old);
        }
        results.Add(latest);
        results.Sort((a, b) =>
        {
            int order = a.Seconds.CompareTo(b.Seconds);
            return order != 0 ? order : a.Player.AsIndex.CompareTo(b.Player.AsIndex);
        });
        WalkRoadResultCount = Mathf.Min(results.Count, WalkRoadCapacity);
        for (int i = 0; i < WalkRoadResultCount; i++) WalkRoadResults.Set(i, results[i]);
        WalkRoadRevision++;
    }
}
