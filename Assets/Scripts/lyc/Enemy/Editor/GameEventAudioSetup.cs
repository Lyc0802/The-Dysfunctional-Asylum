using UnityEditor;
using UnityEngine;

namespace Asylum.Enemies.Editor
{
    public static class GameEventAudioSetup
    {
        [MenuItem("Tools/Asylum/Set Up Game Event Audio")]
        public static void Install()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            const string path = "Assets/Resources/Audio/GameEventAudio.asset";
            if (AssetDatabase.LoadAssetAtPath<GameEventAudioSettings>(path) == null)
            {
                var config = ScriptableObject.CreateInstance<GameEventAudioSettings>();
                config.jumpscare = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/GameEvents/Mapbot_jumpscare.ogg");
                config.powerDown = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/GameEvents/powerdown.wav");
                if (config.jumpscare == null || config.powerDown == null)
                    throw new System.InvalidOperationException("Missing game event audio clips.");
                AssetDatabase.CreateAsset(config, path);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("GAME_EVENT_AUDIO_SETUP_PASS");
        }
    }
}
