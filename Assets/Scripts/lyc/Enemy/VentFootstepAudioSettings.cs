using UnityEngine;

namespace Asylum.Enemies
{
    [CreateAssetMenu(menuName = "Asylum/Vent Footstep Audio")]
    public class VentFootstepAudioSettings : ScriptableObject
    {
        public AudioClip[] clips;
        [Range(0, 1)] public float volume = .8f;
        [Min(.01f)] public float minDistance = 1;
        [Min(.01f)] public float maxDistance = 15;
    }
}
