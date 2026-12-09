using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Asylum.Enemies.Editor
{
    public static class OtherEnemyAIBuilder
    {
        public const string GlitchPath = "Assets/Prefabs/Enemies/GlitchEnemy.prefab";
        public const string CommanderPath = "Assets/Prefabs/Enemies/CommanderEnemy.prefab";

        [MenuItem("Tools/Asylum/Create Glitch and Commander AI Prefabs")]
        public static void Build()
        {
            BuildOne("Glitch", "Assets/Scenes/okk_test/prefab/glitch.prefab", GlitchPath);
            BuildOne("Commander", "Assets/Scenes/okk_test/prefab/commander.prefab", CommanderPath);
            UpgradeGlitch();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Asylum/Update Glitch AI to Current Character Settings")]
        public static void UpgradeGlitch()
        {
            var root = PrefabUtility.LoadPrefabContents(GlitchPath);
            try
            {
                var brain = root.GetComponent<EnemyPatrolBrain>();
                if (brain == null) throw new InvalidOperationException("Glitch AI brain is missing.");
                // Replace only the visual child; retain patrol settings, eyes and the existing physics rig.
                var previousModel = root.transform.Find("Glitch model");
                if (previousModel != null) UnityEngine.Object.DestroyImmediate(previousModel.gameObject);
                GlitchModelUtility.Create(root.transform);
                var previousAttack = brain.captureAction;
                var attack = root.GetComponent<GlitchCaptureAction>();
                if (attack == null) attack = root.AddComponent<GlitchCaptureAction>();
                attack.ActionId = "Attack";
                brain.captureAction = attack;
                if (previousAttack != null && previousAttack != attack)
                    UnityEngine.Object.DestroyImmediate(previousAttack);
                PrefabUtility.SaveAsPrefabAsset(root, GlitchPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            AssetDatabase.SaveAssets();
        }

        private static void BuildOne(string kind, string sourcePath, string outputPath)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(outputPath) != null)
                throw new InvalidOperationException("Already exists; preserve Inspector edits: " + outputPath);
            var root = new GameObject(kind + "Enemy");
            try
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
                if (source == null) throw new InvalidOperationException("Missing source " + sourcePath);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
                model.SetActive(false);
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                model.name = kind + " model";
                model.transform.SetParent(root.transform, false);
                foreach (var canvas in model.GetComponentsInChildren<Canvas>(true)) if (canvas != null) UnityEngine.Object.DestroyImmediate(canvas.gameObject);
                foreach (var camera in model.GetComponentsInChildren<Camera>(true)) if (camera != null) UnityEngine.Object.DestroyImmediate(camera.gameObject);
                // Keep the existing visual representation, remove player controls/UI/physics from the AI model.
                var scripts = model.GetComponentsInChildren<MonoBehaviour>(true).ToList();
                while (scripts.Count > 0)
                {
                    bool removed = false;
                    for (int i = scripts.Count - 1; i >= 0; i--)
                    {
                        var candidate = scripts[i];
                        bool required = false;
                        foreach (var dependent in scripts)
                        {
                            if (dependent == candidate || dependent.gameObject != candidate.gameObject) continue;
                            foreach (RequireComponent dependency in dependent.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                                if (new[] { dependency.m_Type0, dependency.m_Type1, dependency.m_Type2 }.Any(t => t != null && t.IsAssignableFrom(candidate.GetType())))
                                    required = true;
                        }
                        if (required) continue;
                        UnityEngine.Object.DestroyImmediate(candidate);
                        scripts.RemoveAt(i); removed = true;
                    }
                    if (!removed) throw new InvalidOperationException("Cyclic player component dependencies: " + kind);
                }
                foreach (var component in model.GetComponentsInChildren<Component>(true))
                    if (component != null && !(component is Transform) && !(component is Renderer) && !(component is MeshFilter) && !(component is Animator))
                        UnityEngine.Object.DestroyImmediate(component);
                model.SetActive(true);
                var renderers = model.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) throw new InvalidOperationException("No model renderers " + kind);
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                model.transform.localScale *= 1.8f / Mathf.Max(.01f, bounds.size.y);
                bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.applyRootMotion = false;
                foreach (var node in root.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 2;
                var body = root.AddComponent<Rigidbody>(); body.isKinematic = true; body.useGravity = false;
                var capsule = root.AddComponent<CapsuleCollider>(); capsule.height = 1.8f; capsule.radius = .35f; capsule.center = Vector3.up * .9f;
                var agent = root.AddComponent<NavMeshAgent>(); agent.height = 1.8f; agent.radius = .35f; agent.acceleration = 12; agent.angularSpeed = 240;
                var brain = root.AddComponent<EnemyPatrolBrain>(); brain.walkSpeed = kind == "Commander" ? 2.5f : 3;
                brain.ignorePlayers = kind == "Commander";
                var eye = new GameObject("Eyes"); eye.layer = 2; eye.transform.SetParent(root.transform, false); eye.transform.localPosition = Vector3.up * 1.55f;
                brain.eye = eye.transform;
                var attack = root.AddComponent<EnemyTimedAction>(); attack.ActionId = "Attack"; attack.duration = 1;
                brain.captureAction = attack;
                if (kind == "Glitch")
                {
                    var skill = root.AddComponent<GlitchBackstabAction>(); skill.ActionId = "Backstab"; brain.arrivalAction = skill;
                    root.AddComponent<GlitchEnemyVisibility>();
                }
                else
                {
                    var skill = root.AddComponent<CommanderRallyAction>(); skill.ActionId = "Rally"; brain.arrivalAction = skill;
                }
                PrefabUtility.SaveAsPrefabAsset(root, outputPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
