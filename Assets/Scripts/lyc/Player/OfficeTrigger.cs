using Fusion;
using UnityEngine;
using Asylum.Enemies;

public class OfficeTrigger : MonoBehaviour
{
    private void Awake()
    {
        // The original office collider accepted only Player and explicitly excluded AI's Ignore Raycast layer.
        var shape = GetComponent<Collider>();
        if (shape == null) return;
        int enemies = LayerMask.GetMask("Enemy", "Ignore Raycast");
        shape.includeLayers |= enemies;
        shape.excludeLayers &= ~enemies;
    }
    private void OnTriggerEnter(Collider other)
    {
        var enemy = other.GetComponentInParent<EnemyPatrolBrain>();
        if (enemy != null) { TryWinForEnemy(enemy); return; }
        var player = other.GetComponentInParent<PlayerInfo>();
        var game = GameManager.Instance;
        if (player == null || player.Device != DeviceType.PC || player.Object == null || !player.Object.IsValid ||
            !player.HasStateAuthority || !CanFinish(game) || player.Runner != game.Runner) return;
        game.EndGame(WinningTeam.PC);
    }

    private static bool CanFinish(GameManager game) => game != null && game.Object != null && game.Object.IsValid &&
        game.HasStateAuthority && game.State == GameState.InGame;

    public static bool TryWinForEnemy(EnemyPatrolBrain enemy)
    {
        var game = GameManager.Instance;
        if (enemy == null || !enemy.isActiveAndEnabled || !CanFinish(game)) return false;
        var network = enemy.NetworkView;
        if (network == null || !network.IsNetworked || !network.HasStateAuthority || network.Runner != game.Runner) return false;
        game.EndGame(WinningTeam.PC);
        return true;
    }
}
