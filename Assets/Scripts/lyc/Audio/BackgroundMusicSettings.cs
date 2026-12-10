using UnityEngine;

namespace Asylum.Audio
{
    [CreateAssetMenu(menuName = "Asylum/Background Music")]
    public sealed class BackgroundMusicSettings : ScriptableObject
    {
        public const string ResourcePath = "Audio/BackgroundMusic";

        public string sceneName = "MainScene";
        public AudioClip lobby;
        public AudioClip lobbyWaiting;
        public AudioClip mainGame;
        [Range(0f, 1f)] public float lobbyVolume = .5f;
        [Range(0f, 1f)] public float lobbyWaitingVolume = .5f;
        [Range(0f, 1f)] public float mainGameVolume = .5f;

        [Tooltip("World-space waiting area, including the lobby's practice track. Independent of the round phase.")]
        public Bounds lobbyBounds = new Bounds(new Vector3(0f, 4f, -25f), new Vector3(26f, 18f, 76f));

        public bool IsInLobby(Vector3 position) => lobbyBounds.Contains(position);
    }
}
