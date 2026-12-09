using Fusion;
using UnityEditor;
using UnityEngine;

namespace Asylum.Enemies.Editor
{
    public static class EnemyNetworkSetup
    {
        [MenuItem("Tools/Asylum/Upgrade Enemy Network Prefabs")]
        public static void Upgrade()
        {
            foreach (string name in new[] { "Freddy", "Glitch", "Commander" })
            {
                string path = "Assets/Prefabs/Enemies/" + name + "Enemy.prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (root.GetComponent<NetworkObject>() == null) root.AddComponent<NetworkObject>();
                    if (root.GetComponent<NetworkTransform>() == null) root.AddComponent<NetworkTransform>();
                    if (root.GetComponent<NetworkEnemy>() == null) root.AddComponent<NetworkEnemy>();
                    var animator = root.GetComponentInChildren<Animator>(true);
                    if (animator != null && animator.runtimeAnimatorController != null)
                    {
                        var sync = root.GetComponent<NetworkMecanimAnimator>();
                        if (sync == null) sync = root.AddComponent<NetworkMecanimAnimator>();
                        sync.Animator = animator;
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
        }
    }
}
