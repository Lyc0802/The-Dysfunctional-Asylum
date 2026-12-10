using UnityEngine;
using UnityEngine.SceneManagement;

namespace Asylum.Audio
{
    /// <summary>Local music follows the player's area; the round phase selects the lobby's waiting track.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerBackgroundMusic : MonoBehaviour
    {
        private PlayerInfo player;
        private BackgroundMusicSettings settings;
        private AudioSource source;

        private void Awake()
        {
            player = GetComponent<PlayerInfo>();
            settings = Resources.Load<BackgroundMusicSettings>(BackgroundMusicSettings.ResourcePath);
        }

        private void Update()
        {
            // Fusion properties must not be read before Spawned or after Despawned.
            if (player == null || player.Object == null || !player.Object.IsValid || !player.HasInputAuthority ||
                settings == null || !SceneManager.GetSceneByName(settings.sceneName).isLoaded)
            {
                StopMusic();
                return;
            }

            var game = GameManager.Instance;
            bool roundStarted = game != null && game.Object != null && game.Object.IsValid && game.Runner == player.Runner &&
                (game.State == GameState.Preparation || game.State == GameState.InGame);
            PlayForPosition(player.transform.position, roundStarted);
        }

        private void PlayForPosition(Vector3 position, bool roundStarted)
        {
            bool lobby = settings.IsInLobby(position);
            bool waiting = lobby && roundStarted;
            AudioClip clip = !lobby ? settings.mainGame : waiting ? settings.lobbyWaiting : settings.lobby;
            if (clip == null) { StopMusic(); return; }

            if (source == null)
            {
                var music = new GameObject("Background Music 2D");
                music.transform.SetParent(transform, false);
                source = music.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0f;
                source.spatialize = false;
                source.dopplerLevel = 0f;
                source.bypassReverbZones = true;
            }

            source.volume = !lobby ? settings.mainGameVolume : waiting ? settings.lobbyWaitingVolume : settings.lobbyVolume;
            // Keep playing when the selected track is unchanged (e.g. preparation -> match).
            if (source.clip == clip) return;
            source.Stop();
            source.clip = clip;
            source.Play();
        }

        private void StopMusic()
        {
            if (source == null) return;
            source.Stop();
            source.clip = null;
        }

        private void OnDisable() => StopMusic();
    }
}
