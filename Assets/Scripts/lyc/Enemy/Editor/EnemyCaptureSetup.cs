using UnityEditor;
using UnityEngine;

namespace Asylum.Enemies.Editor
{
    public static class EnemyCaptureSetup
    {
        [MenuItem("Tools/Asylum/Update Enemy Capture Rules")]
        public static void Install()
        {
            const string freddyPath = "Assets/Prefabs/Enemies/FreddyEnemy.prefab";
            var root = PrefabUtility.LoadPrefabContents(freddyPath);
            try
            {
                var brain = root.GetComponent<EnemyPatrolBrain>();
                var previous = brain.captureAction;
                var capture = root.GetComponent<FreddyCaptureAction>();
                bool changed = capture == null || previous != capture;
                if (capture == null)
                {
                    capture = root.AddComponent<FreddyCaptureAction>();
                    capture.ActionId = previous != null ? previous.ActionId : "Attack";
                    if (previous is EnemyTimedAction timed)
                    {
                        capture.duration = timed.duration; capture.animator = timed.animator;
                        capture.animationTrigger = timed.animationTrigger;
                        capture.onEnter = timed.onEnter; capture.onExit = timed.onExit;
                    }
                }
                brain.captureAction = capture;
                if (previous != null && previous != capture) Object.DestroyImmediate(previous);
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, freddyPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            const string commanderPath = "Assets/Prefabs/Enemies/CommanderEnemy.prefab";
            root = PrefabUtility.LoadPrefabContents(commanderPath);
            try
            {
                var brain = root.GetComponent<EnemyPatrolBrain>();
                if (!brain.ignorePlayers)
                {
                    brain.ignorePlayers = true;
                    PrefabUtility.SaveAsPrefabAsset(root, commanderPath);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("ENEMY_CAPTURE_SETUP_PASS");
        }
    }
}
