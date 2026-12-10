using UnityEditor;
using UnityEngine;

namespace Asylum.Audio.Editor
{
    public static class BackgroundMusicSetup
    {
        [MenuItem("Tools/Asylum/Set Up Background Music")]
        public static void Install()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            AudioClip lobby = Import("Assets/SFX/BGM/lobby_bgm.mp3");
            AudioClip waiting = Import("Assets/SFX/BGM/lobby_waiting.mp3");
            AudioClip main = Import("Assets/SFX/BGM/main_game_bgm.mp3");
            const string path = "Assets/Resources/Audio/BackgroundMusic.asset";
            var settings = AssetDatabase.LoadAssetAtPath<BackgroundMusicSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<BackgroundMusicSettings>();
                AssetDatabase.CreateAsset(settings, path);
            }
            settings.lobby = lobby;
            settings.lobbyWaiting = waiting;
            settings.mainGame = main;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log("BACKGROUND_MUSIC_SETUP_PASS");
        }

        private static AudioClip Import(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) throw new System.InvalidOperationException("Missing BGM: " + path);
            var samples = importer.defaultSampleSettings;
            samples.loadType = AudioClipLoadType.Streaming;
            samples.compressionFormat = AudioCompressionFormat.Vorbis;
            samples.quality = .7f;
            samples.preloadAudioData = false;
            importer.defaultSampleSettings = samples;
            importer.forceToMono = false;
            importer.loadInBackground = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
    }
}
