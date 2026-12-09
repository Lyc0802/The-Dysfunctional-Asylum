using UnityEngine;

namespace Asylum.Enemies
{
    [CreateAssetMenu(menuName = "Asylum/Vent Transition Audio")]
    public class VentTransitionAudioSettings : ScriptableObject
    {
        public AudioClip[] clips;
        [Range(0, 1)] public float worldVolume = .8f;
        [Range(0, 1)] public float travelerVolume = .8f;
        [Min(.01f)] public float minDistance = 1;
        [Min(.01f)] public float maxDistance = 15;
    }
}
