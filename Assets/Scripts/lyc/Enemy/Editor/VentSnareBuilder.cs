using System;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Asylum.Enemies.Editor
{
    public static class VentSnareBuilder
    {
        public const string LocalPath = "Assets/Prefabs/Traps/vent_snare.prefab";
        public const string NetworkPath = "Assets/Prefabs/Network/Traps/vent_snare - Network.prefab";
        [MenuItem("Tools/Asylum/Create Vent Snare Prefabs")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Traps")) AssetDatabase.CreateFolder("Assets/Prefabs", "Traps");
            Create(LocalPath, false); Create(NetworkPath, true); AssetDatabase.SaveAssets();
        }
        [MenuItem("Tools/Asylum/Install Vent Snares in MainScene")]
        public static void InstallToMainScene()
        {
            Build();
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkPath);
            foreach (var point in UnityEngine.Object.FindObjectsByType<EnemyPatrolPoint>(FindObjectsSortMode.None).Where(p => p.IsVent && p.UsesPortals))
            {
                var parent = point.exitPortal.transform.parent;
                var interior = VentFireBuilder.ReadPipeInteriors(parent)[0];
                Vector3 start = point.entrancePortal.destination.position;
                Vector3 end = point.ventRoute.Length > 0 ? point.ventRoute[0].position : point.exitPortal.AIStandingPosition;
                Vector3 forward = end - start;
                forward.y = 0;
                if (forward.sqrMagnitude < .001f) throw new InvalidOperationException("Vent has no corridor segment: " + point.id);
                var snare = parent.GetComponentInChildren<VentSnare>(true);
                var instance = snare != null ? snare.gameObject : (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                instance.name = "vent_snare";
                Vector3 localForward = parent.InverseTransformDirection(forward).normalized;
                Vector3 position = parent.InverseTransformPoint((start + end) * .5f);
                position.y = interior.min.y;
                instance.transform.localPosition = position;
                instance.transform.localRotation = Quaternion.LookRotation(localForward, Vector3.up);
                instance.transform.localScale = Vector3.one;
                var box = instance.GetComponent<BoxCollider>();
                float width = Mathf.Abs(localForward.x) > Mathf.Abs(localForward.z) ? interior.size.z : interior.size.x;
                box.size = new Vector3(Mathf.Max(.1f, width - .1f), Mathf.Max(.1f, interior.size.y - .1f), .12f);
                box.center = Vector3.up * (box.size.y * .5f + .05f);
                var visual = instance.transform.Find("Block");
                if (visual == null) throw new InvalidOperationException("Missing snare block: " + parent.name);
                visual.localPosition = box.center; visual.localScale = box.size;
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(box);
                PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
            }
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        }
        private static void Create(string path, bool networked)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
            var root = new GameObject("vent_snare");
            try
            {
                var box = root.AddComponent<BoxCollider>(); box.isTrigger = true;
                box.center = Vector3.up * 1.4f; box.size = new Vector3(1.8f, 2.8f, .12f);
                var snare = root.AddComponent<VentSnare>();
                var visual = GameObject.CreatePrimitive(PrimitiveType.Cube); visual.name = "Block";
                visual.transform.SetParent(root.transform, false); visual.transform.localPosition = box.center; visual.transform.localScale = box.size;
                UnityEngine.Object.DestroyImmediate(visual.GetComponent<BoxCollider>());
                var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/texture/Metal023_4K-JPG/Rust Material.mat");
                if (material == null) throw new InvalidOperationException("Missing existing trap material");
                visual.GetComponent<MeshRenderer>().sharedMaterial = material;
                snare.ConfigureVisual(visual);
                if (networked) { root.AddComponent<NetworkObject>(); root.AddComponent<NetworkVentSnare>(); }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
