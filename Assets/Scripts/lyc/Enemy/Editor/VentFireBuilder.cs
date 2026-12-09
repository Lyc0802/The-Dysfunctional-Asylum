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
            ConfigureEffect(region.AddComponent<ParticleSystem>(), box, material);
            return box;
        }
        private static void ConfigureEffect(ParticleSystem effect, BoxCollider box, Material material)
        {
            effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = effect.main; main.playOnAwake = false; main.loop = false; main.duration = VentFire.BurnSeconds;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.45f, .75f); main.startSpeed = 0;
            main.startSize3D = true; main.startSizeX = new ParticleSystem.MinMaxCurve(.18f, .4f); main.startSizeY = new ParticleSystem.MinMaxCurve(.65f, 1.2f); main.startSizeZ = 1;
            main.startRotation = new ParticleSystem.MinMaxCurve(-.12f, .12f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var shape = effect.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.position = box.center; shape.scale = box.size;
            float volume = box.size.x * box.size.y * box.size.z;
            float rate = Mathf.Clamp(volume * 5, 60, 2500);
            short burst = (short)Mathf.Clamp(Mathf.CeilToInt(volume * 2), 20, 1000);
            main.maxParticles = Mathf.CeilToInt(rate * main.startLifetime.constantMax + burst) + 32;
            var emission = effect.emission; emission.rateOverTime = rate;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0, burst) });
            var velocity = effect.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(0, 0); velocity.y = new ParticleSystem.MinMaxCurve(.6f, 1.2f); velocity.z = new ParticleSystem.MinMaxCurve(0, 0);
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(new Color(1, .85f, .25f), 0), new GradientColorKey(new Color(1, .3f, .025f), .55f), new GradientColorKey(new Color(.8f, .04f, .005f), 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(.85f, .7f), new GradientAlphaKey(0, 1) });
            var color = effect.colorOverLifetime; color.enabled = true; color.color = new ParticleSystem.MinMaxGradient(gradient);
            var renderer = effect.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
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
        public static Bounds[] ReadPipeInteriors(Transform pipe)
        {
            if (pipe.Find("Floor A") != null)
            {
                return new[] { Interior("A"), Interior("B") };
                Bounds Interior(string part)
                {
                    Bounds floor = LocalBounds(pipe, "Floor " + part), roof = LocalBounds(pipe, "Ceiling " + part);
                    Vector3 min = new Vector3(Mathf.Max(floor.min.x, roof.min.x), floor.max.y, Mathf.Max(floor.min.z, roof.min.z));
                    Vector3 max = new Vector3(Mathf.Min(floor.max.x, roof.max.x), roof.min.y, Mathf.Min(floor.max.z, roof.max.z));
                    if (min.x >= max.x || min.y >= max.y || min.z >= max.z) throw new InvalidOperationException("Invalid pipe interior: " + pipe.name + "/" + part);
                    return new Bounds((min + max) * .5f, max - min);
                }
            }
            // Retain support for the original straight corridor and lower shaft layout.
            Bounds oldFloor = LocalBounds(pipe, "Cube"), oldRoof = LocalBounds(pipe, "Cube (3)");
            Bounds right = LocalBounds(pipe, "Cube (1)"), left = LocalBounds(pipe, "Cube (2)");
            Bounds front = LocalBounds(pipe, "Cube (4)"), back = LocalBounds(pipe, "Cube (5)");
            Vector3 oldMin = new Vector3(left.max.x, oldFloor.max.y, Mathf.Max(oldFloor.min.z, front.max.z, left.min.z, right.min.z));
            Vector3 oldMax = new Vector3(right.min.x, oldRoof.min.y, Mathf.Min(oldRoof.max.z, back.min.z, left.max.z, right.max.z));
            if (oldMin.x >= oldMax.x || oldMin.y >= oldMax.y || oldMin.z >= oldMax.z) throw new InvalidOperationException("Invalid pipe interior: " + pipe.name);
            var interiors = new List<Bounds> { new Bounds((oldMin + oldMax) * .5f, oldMax - oldMin) };
            if (pipe.Find("Cube (7)") != null)
            {
                Bounds bottom = LocalBounds(pipe, "Cube (7)"), lowerFront = LocalBounds(pipe, "Cube (6)");
                Vector3 shaftMin = new Vector3(oldMin.x, bottom.max.y, lowerFront.max.z);
                Vector3 shaftMax = new Vector3(oldMax.x, oldFloor.max.y, back.min.z);
                if (shaftMin.z >= shaftMax.z || shaftMin.y >= shaftMax.y) throw new InvalidOperationException("Invalid vent shaft: " + pipe.name);
                interiors.Add(new Bounds((shaftMin + shaftMax) * .5f, shaftMax - shaftMin));
            }
            return interiors.ToArray();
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
                var interiors = ReadPipeInteriors(pipe);
                var fire = pipe.GetComponentInChildren<VentFire>(true);
                var root = fire != null ? fire.gameObject : (GameObject)PrefabUtility.InstantiatePrefab(prefab, pipe);
                root.name = "vent_fire";
                fire = root.GetComponent<VentFire>();
                Vector3 origin = Vector3.up * interiors[0].min.y;
                root.transform.localPosition = origin; root.transform.localRotation = Quaternion.identity; root.transform.localScale = Vector3.one;
                var oldRegions = root.GetComponentsInChildren<BoxCollider>(true);
                var volumes = new List<BoxCollider>();
                for (int index = 0; index < interiors.Length; index++)
                {
                    string name = index == 0 ? "Pipe Interior" : "Pipe Interior B";
                    var node = root.transform.Find(name);
                    var box = node != null ? node.GetComponent<BoxCollider>() : null;
                    if (box == null) box = CreateRegion(root.transform, name, new Bounds(interiors[index].center - origin, interiors[index].size), material);
                    box.transform.localPosition = interiors[index].center - origin;
                    box.transform.localRotation = Quaternion.identity; box.transform.localScale = Vector3.one;
                    box.center = Vector3.zero; box.size = interiors[index].size; box.enabled = false; box.isTrigger = true;
                    ConfigureEffect(box.GetComponent<ParticleSystem>(), box, material);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(box.transform);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(box);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(box.GetComponent<ParticleSystem>());
                    volumes.Add(box);
                }
                foreach (var obsolete in oldRegions) if (!volumes.Contains(obsolete)) UnityEngine.Object.DestroyImmediate(obsolete.gameObject);
                fire.Configure(volumes.ToArray(), volumes.Select(v => v.GetComponent<ParticleSystem>()).ToArray());
                PrefabUtility.RecordPrefabInstancePropertyModifications(root.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(fire);
            }
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        }
    }
}
