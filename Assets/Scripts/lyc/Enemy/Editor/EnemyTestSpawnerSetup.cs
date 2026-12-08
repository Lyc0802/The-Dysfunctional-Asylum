using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Asylum.Enemies.Editor
{
    public static class EnemyTestSpawnerSetup
    {
        [MenuItem("Tools/Asylum/Add Temporary Enemy Test Spawner")]
        public static void AddToCurrentScene()
        {
            var existing = Object.FindFirstObjectByType<EnemyTestSpawner>(FindObjectsInactive.Include);
            if (existing != null) { Selection.activeGameObject = existing.gameObject; return; }
            var root = new GameObject("Temporary Enemy Test Spawner");
            Undo.RegisterCreatedObjectUndo(root, "Add enemy test spawner");
            root.tag = "EditorOnly";
            var spawner = Undo.AddComponent<EnemyTestSpawner>(root);
            spawner.network = Object.FindFirstObjectByType<EnemyPatrolNetwork>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FreddyEnemyBuilder.PrefabPath);
            spawner.groups.Add(new EnemyTestSpawnGroup
            {
                enemyPrefab = prefab != null ? prefab.GetComponent<EnemyPatrolBrain>() : null,
                spawnPoint = spawner.network != null && spawner.network.points.Length > 0 ? spawner.network.points[0] : null
            });
            AddOptionalGroup(spawner, OtherEnemyAIBuilder.GlitchPath);
            AddOptionalGroup(spawner, OtherEnemyAIBuilder.CommanderPath);
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
        }
        public static void AddOptionalGroup(EnemyTestSpawner spawner, string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return;
            var brain = prefab.GetComponent<EnemyPatrolBrain>();
            foreach (var existing in spawner.groups) if (existing.enemyPrefab == brain) return;
            var group = new EnemyTestSpawnGroup
            {
                enemyPrefab = brain, count = 0,
                spawnPoint = spawner.network != null && spawner.network.points.Length > 0 ? spawner.network.points[0] : null
            };
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(brain), group.settings);
            spawner.groups.Add(group);
        }
    }
}
