using UnityEngine;

namespace Asylum.Enemies
{
    /// <summary>Local 2D cues. The caller determines which peer receives an event.</summary>
    public static class GameEventAudio
    {
        private static GameEventAudioSettings settings;
        public static GameEventAudioSettings Settings => settings != null ? settings :
            settings = Resources.Load<GameEventAudioSettings>("Audio/GameEventAudio");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => settings = null;

        public static AudioSource PlayJumpscare() => Settings != null ?
            Play("Jumpscare 2D", Settings.jumpscare, Settings.jumpscareVolume) : null;
        public static AudioSource PlayPowerDown() => Settings != null ?
            Play("Power down 2D", Settings.powerDown, Settings.powerDownVolume) : null;

        private static AudioSource Play(string name, AudioClip clip, float volume)
        {
            if (clip == null) return null;
            var sound = new GameObject(name);
            var source = sound.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = false; source.spatialBlend = 0;
            source.spatialize = false; source.bypassReverbZones = true; source.dopplerLevel = 0;
            source.clip = clip; source.volume = volume;
            source.Play();
            Object.Destroy(sound, clip.length + .1f);
            return source;
        }
    }
}
