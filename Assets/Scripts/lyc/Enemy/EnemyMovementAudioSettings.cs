using UnityEngine;

namespace Asylum.Enemies
{
    [CreateAssetMenu(menuName = "Asylum/Enemy Movement Audio")]
    public class EnemyMovementAudioSettings : ScriptableObject
    {
        public AudioClip freddy;
        public AudioClip commander;
        public AudioClip glitchClose;
        public AudioClip glitchMid;
        public AudioClip glitchFar;
        [Range(0, 1)] public float volume = .8f;
        [Tooltip("Additional gain in dB for enemy footsteps and Glitch's distance bands. 0 preserves the original level.")]
        [Range(-20, 20)] public float gainDecibels = 5;
        [Min(.01f)] public float minDistance = 1;
        [Min(.1f)] public float ordinaryMaxDistance = 15;
        [Header("Glitch: exclusive distance bands (metres)")]
        [Min(.1f)] public float closeEnd = 3;
        [Min(.1f)] public float midEnd = 8;
        [Min(.1f)] public float farEnd = 18;

        public float CloseEnd => Mathf.Max(.1f, closeEnd);
        public float MidEnd => Mathf.Max(CloseEnd + .1f, midEnd);
        public float FarEnd => Mathf.Max(MidEnd + .1f, farEnd);

        public AudioClip ClipFor(PCPlayerCharacter character, float distance)
        {
            if (distance < 0 || float.IsNaN(distance)) return null;
            if (character == PCPlayerCharacter.Glitch)
            {
                if (distance < CloseEnd) return glitchClose;
                if (distance < MidEnd) return glitchMid;
                return distance < FarEnd ? glitchFar : null;
            }
            if (distance >= ordinaryMaxDistance) return null;
            return character == PCPlayerCharacter.Freddy ? freddy :
                character == PCPlayerCharacter.Commander ? commander : null;
        }

        private void OnValidate()
        {
            closeEnd = CloseEnd; midEnd = MidEnd; farEnd = FarEnd;
            ordinaryMaxDistance = Mathf.Max(.1f, ordinaryMaxDistance);
            minDistance = Mathf.Clamp(minDistance, .01f, Mathf.Min(ordinaryMaxDistance, FarEnd) - .01f);
        }
    }
}
