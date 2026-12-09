using UnityEngine;

namespace Asylum.Enemies
{
    /// <summary>One transition, one clip. Each peer renders either the exterior sound or its own 2D cue.</summary>
    public static class VentTransitionAudio
    {
        public const string SettingsResource = "Audio/VentTransitionAudio";
        private static VentTransitionAudioSettings settings;
        public static VentTransitionAudioSettings Settings => settings != null ? settings :
            settings = Resources.Load<VentTransitionAudioSettings>(SettingsResource);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => settings = null;

        public static int ChooseClipIndex()
        {
            var config = Settings;
            if (config == null || config.clips == null) return -1;
            int valid = 0;
            foreach (var clip in config.clips) if (clip != null) valid++;
            if (valid == 0) return -1;
            int selected = Random.Range(0, valid);
            for (int i = 0; i < config.clips.Length; i++)
                if (config.clips[i] != null && selected-- == 0) return i;
            return -1;
        }

        public static AudioSource Play(int clipIndex, Vector3 exteriorPosition, bool localTraveler)
        {
            var config = Settings;
            if (config == null || config.clips == null || clipIndex < 0 || clipIndex >= config.clips.Length || config.clips[clipIndex] == null)
                return null;
            var sound = new GameObject(localTraveler ? "Vent transition 2D" : "Vent transition 3D");
            sound.transform.position = exteriorPosition;
            var source = sound.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = config.clips[clipIndex];
            source.loop = false;
            source.spatialBlend = localTraveler ? 0 : 1;
            source.volume = localTraveler ? config.travelerVolume : config.worldVolume;
            source.dopplerLevel = 0;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = Mathf.Max(.01f, config.minDistance);
            source.maxDistance = Mathf.Max(source.minDistance + .01f, config.maxDistance);
            source.bypassReverbZones = localTraveler;
            source.Play();
            Object.Destroy(sound, source.clip.length + .1f);
            return source;
        }
    }
}
