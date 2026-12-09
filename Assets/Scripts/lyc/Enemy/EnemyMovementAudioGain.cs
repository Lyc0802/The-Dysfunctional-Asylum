using UnityEngine;

namespace Asylum.Enemies
{
    /// <summary>Applies gain before spatial attenuation, beyond AudioSource.volume's 0..1 range.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
    public sealed class EnemyMovementAudioGain : MonoBehaviour
    {
        private volatile float linearGain = 1;

        public void SetDecibels(float decibels)
        {
            linearGain = Mathf.Pow(10, Mathf.Clamp(decibels, -20, 20) / 20);
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            // Runs on the audio thread: no Unity API calls or allocations here.
            float gain = linearGain;
            for (int i = 0; i < data.Length; i++) data[i] *= gain;
        }
    }
}
