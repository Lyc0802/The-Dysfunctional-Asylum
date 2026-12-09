using UnityEngine;

namespace Asylum.Enemies
{
    [CreateAssetMenu(menuName = "Asylum/Game Event Audio")]
    public class GameEventAudioSettings : ScriptableObject
    {
        public AudioClip jumpscare;
        [Range(0, 1)] public float jumpscareVolume = .8f;
        public AudioClip powerDown;
        [Range(0, 1)] public float powerDownVolume = .8f;
    }
}
