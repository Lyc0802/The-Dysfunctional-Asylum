using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Asylum.Enemies.Editor
{
    public static class VentFireBuilder
    {
        public const string LocalPath = "Assets/Prefabs/Traps/vent_fire.prefab";
        public const string NetworkPath = "Assets/Prefabs/Network/Traps/vent_fire - Network.prefab";
        private const string MaterialPath = "Assets/Prefabs/Traps/VentFireParticles.mat";
        [MenuItem("Tools/Asylum/Create Vent Fire Prefabs")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Traps")) AssetDatabase.CreateFolder("Assets/Prefabs", "Traps");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                var shader = Shader.Find("Asylum/Vent Fire Particles");
                if (shader == null) throw new InvalidOperationException("Vent fire particle shader missing");
                material = new Material(shader); AssetDatabase.CreateAsset(material, MaterialPath);
            }
            Create(LocalPath, material, false); Create(NetworkPath, material, true); AssetDatabase.SaveAssets();
        }
        private static void Create(string path, Material material, bool networked)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
            var root = new GameObject("vent_fire");
            try
            {
                var fire = root.AddComponent<VentFire>();
                var volume = CreateRegion(root.transform, "Pipe Interior", new Bounds(Vector3.up * 1.5f, new Vector3(2, 3, 20)), material);
                fire.Configure(new[] { volume }, new[] { volume.GetComponent<ParticleSystem>() });
                if (networked) { root.AddComponent<NetworkObject>(); root.AddComponent<NetworkVentFire>(); }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
        private static BoxCollider CreateRegion(Transform parent, string name, Bounds bounds, Material material)
        {
            var region = new GameObject(name); region.transform.SetParent(parent, false); region.transform.localPosition = bounds.center;
            var box = region.AddComponent<BoxCollider>(); box.size = bounds.size; box.isTrigger = true; box.enabled = false;
            var effect = region.AddComponent<ParticleSystem>(); effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = effect.main; main.playOnAwake = false; main.loop = false; main.duration = VentFire.BurnSeconds;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.45f, .75f); main.startSpeed = 0;
            main.startSize3D = true; main.startSizeX = new ParticleSystem.MinMaxCurve(.18f, .4f); main.startSizeY = new ParticleSystem.MinMaxCurve(.65f, 1.2f); main.startSizeZ = 1;
            main.startRotation = new ParticleSystem.MinMaxCurve(-.12f, .12f); main.maxParticles = 900;
            main.simulationSpace = ParticleSystemSimulationSpace.Local; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var shape = effect.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = bounds.size;
            float volume = bounds.size.x * bounds.size.y * bounds.size.z;
            var emission = effect.emission; emission.rateOverTime = Mathf.Clamp(volume * 6, 60, 600);
            emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)Mathf.Clamp(Mathf.CeilToInt(volume * 2), 20, 200)) });
            var velocity = effect.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(0, 0); velocity.y = new ParticleSystem.MinMaxCurve(.6f, 1.2f); velocity.z = new ParticleSystem.MinMaxCurve(0, 0);
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(new Color(1, .85f, .25f), 0), new GradientColorKey(new Color(1, .3f, .025f), .55f), new GradientColorKey(new Color(.8f, .04f, .005f), 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(.85f, .7f), new GradientAlphaKey(0, 1) });
            var color = effect.colorOverLifetime; color.enabled = true; color.color = new ParticleSystem.MinMaxGradient(gradient);
            var renderer = effect.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return box;
        }
        private static Bounds LocalBounds(Transform parent, string name)
        {
            var node = parent.Find(name); var box = node != null ? node.GetComponent<BoxCollider>() : null;
            if (box == null) throw new InvalidOperationException("Missing vent geometry: " + parent.name + "/" + name);
            var bounds = new Bounds(); bool first = true;
            for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) for (int z = -1; z <= 1; z += 2)
            {
                Vector3 corner = box.center + Vector3.Scale(box.size * .5f, new Vector3(x, y, z));
                Vector3 point = parent.InverseTransformPoint(box.transform.TransformPoint(corner));
                if (first) { bounds = new Bounds(point, Vector3.zero); first = false; } else bounds.Encapsulate(point);
            }
            return bounds;
        }
        [MenuItem("Tools/Asylum/Install Vent Fires in MainScene")]
        public static void InstallToMainScene()
        {
            Build();
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            foreach (var point in UnityEngine.Object.FindObjectsByType<EnemyPatrolPoint>(FindObjectsSortMode.None).Where(p => p.IsVent && p.UsesPortals))
            {
                var pipe = point.exitPortal.transform.parent;
                if (pipe.GetComponentInChildren<VentFire>(true) != null) continue;
                Bounds floor = LocalBounds(pipe, "Cube"), roof = LocalBounds(pipe, "Cube (3)");
                Bounds right = LocalBounds(pipe, "Cube (1)"), left = LocalBounds(pipe, "Cube (2)");
                Bounds front = LocalBounds(pipe, "Cube (4)"), back = LocalBounds(pipe, "Cube (5)");
                Vector3 min = new Vector3(left.max.x, floor.max.y, Mathf.Max(floor.min.z, front.max.z, left.min.z, right.min.z));
                Vector3 max = new Vector3(right.min.x, roof.min.y, Mathf.Min(roof.max.z, back.min.z, left.max.z, right.max.z));
                if (min.x >= max.x || min.y >= max.y || min.z >= max.z) throw new InvalidOperationException("Invalid pipe interior: " + pipe.name);
                var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pipe); root.name = "vent_fire";
                Vector3 origin = Vector3.up * floor.max.y; root.transform.localPosition = origin; root.transform.localRotation = Quaternion.identity;
                var fire = root.GetComponent<VentFire>(); var first = root.GetComponentInChildren<BoxCollider>();
                first.transform.localPosition = (min + max) * .5f - origin; first.size = max - min;
                PrefabUtility.RecordPrefabInstancePropertyModifications(first.transform); PrefabUtility.RecordPrefabInstancePropertyModifications(first);
                var volumes = new List<BoxCollider> { first };
                if (pipe.Find("Cube (7)") != null)
                {
                    Bounds bottom = LocalBounds(pipe, "Cube (7)"), lowerFront = LocalBounds(pipe, "Cube (6)");
                    Vector3 shaftMin = new Vector3(min.x, bottom.max.y, lowerFront.max.z);
                    Vector3 shaftMax = new Vector3(max.x, floor.max.y, back.min.z);
                    if (shaftMin.z >= shaftMax.z || shaftMin.y >= shaftMax.y) throw new InvalidOperationException("Invalid vent shaft");
                    volumes.Add(CreateRegion(root.transform, "Lower Shaft", new Bounds((shaftMin + shaftMax) * .5f - origin, shaftMax - shaftMin), material));
                }
                fire.Configure(volumes.ToArray(), volumes.Select(v => v.GetComponent<ParticleSystem>()).ToArray());
                PrefabUtility.RecordPrefabInstancePropertyModifications(fire);
            }
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        }
    }
}
