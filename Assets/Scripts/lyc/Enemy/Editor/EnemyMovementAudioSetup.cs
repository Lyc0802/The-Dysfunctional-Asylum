using UnityEditor;
using UnityEngine;

namespace Asylum.Enemies.Editor
{
    public static class EnemyMovementAudioSetup
    {
        [MenuItem("Tools/Asylum/Set Up Enemy Movement Audio")]
        public static void Install()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            const string path = "Assets/Resources/Audio/EnemyMovementAudio.asset";
            var settings = AssetDatabase.LoadAssetAtPath<EnemyMovementAudioSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<EnemyMovementAudioSettings>();
                settings.freddy = Clip("freddy/freddy_walk");
                settings.commander = Clip("commander/better_wheel_chair");
                settings.glitchClose = Clip("glitch/close");
                settings.glitchMid = Clip("glitch/mid");
                settings.glitchFar = Clip("glitch/far");
                AssetDatabase.CreateAsset(settings, path);
            }
            foreach (var name in new[] { "Freddy", "Glitch", "Commander" })
                Configure("Assets/Prefabs/Enemies/" + name + "Enemy.prefab",
                    (PCPlayerCharacter)System.Enum.Parse(typeof(PCPlayerCharacter), name), settings);
            Configure("Assets/Prefabs/Network/MultiModePlayer.prefab", PCPlayerCharacter.Unknown, settings);
            AssetDatabase.SaveAssets();
            Debug.Log("ENEMY_MOVEMENT_AUDIO_SETUP_PASS");
        }
        private static AudioClip Clip(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/enemy_footsteps/" + name + ".ogg");
            if (clip == null) throw new System.InvalidOperationException("Missing footstep clip: " + name);
            return clip;
        }
        private static void Configure(string path, PCPlayerCharacter character, EnemyMovementAudioSettings settings)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var audio = root.GetComponent<EnemyMovementAudio>();
                if (audio == null) audio = root.AddComponent<EnemyMovementAudio>();
                audio.character = character; audio.settings = settings;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
