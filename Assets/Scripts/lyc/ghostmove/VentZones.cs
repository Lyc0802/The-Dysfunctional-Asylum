using System.Collections.Generic;
using Asylum.Enemies;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Shared pipe occupancy for PC movement and the minimap. Routes identify pipes independently of hierarchy names.</summary>
public static class VentZones
{
    public const float VentSpeedMultiplier = 1f;
    private const string GameSceneName = "MainScene";

    private struct Volume
    {
        public Transform pipe;
        public Bounds interior;
    }

    private static readonly List<Volume> volumes = new List<Volume>();
    private static readonly HashSet<Transform> pipes = new HashSet<Transform>();
    private static Scene cachedScene;
    private static bool cached;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        cached = false;
        volumes.Clear();
        pipes.Clear();
    }

    public static float SpeedMultiplier(Vector3 position) => IsInVent(position) ? VentSpeedMultiplier : 1f;

    public static bool IsInVent(Vector3 position)
    {
        EnsureCache();
        foreach (var volume in volumes)
            if (volume.pipe != null && volume.interior.Contains(volume.pipe.InverseTransformPoint(position))) return true;
        return false;
    }

    // Keep off-map pipe meshes out of the baked map even if their parent is renamed or nested.
    public static bool IsPipeGeometry(Transform node)
    {
        EnsureCache();
        for (var ancestor = node; ancestor != null; ancestor = ancestor.parent)
            if (pipes.Contains(ancestor)) return true;
        return false;
    }

    private static void EnsureCache()
    {
        Scene scene = SceneManager.GetSceneByName(GameSceneName);
        if (!scene.isLoaded) { ResetCache(); return; }
        if (cached && cachedScene == scene) return;
        ResetCache();

        foreach (var root in scene.GetRootGameObjects())
            foreach (var point in root.GetComponentsInChildren<EnemyPatrolPoint>(true))
            {
                if (!point.IsVent || point.exitPortal == null) continue;
                Transform pipe = point.exitPortal.transform.parent;
                // Standalone routes can share a scene root instead of having a separate pipe shell.
                if (pipe == null || pipes.Contains(pipe) || point.entrancePortal == null ||
                    point.entrancePortal.transform.IsChildOf(pipe)) continue;

                int before = volumes.Count;
                AddInterior(pipe, "A");
                AddInterior(pipe, "B");
                if (volumes.Count == before) AddLegacyInterior(pipe);
                if (volumes.Count > before) pipes.Add(pipe);
            }

        cachedScene = scene;
        cached = true;
    }

    private static void AddInterior(Transform pipe, string part)
    {
        if (!TryLocalBounds(pipe, "Floor " + part, out var floor) ||
            !TryLocalBounds(pipe, "Ceiling " + part, out var ceiling)) return;
        Vector3 min = new Vector3(Mathf.Max(floor.min.x, ceiling.min.x), floor.max.y - .02f, Mathf.Max(floor.min.z, ceiling.min.z));
        Vector3 max = new Vector3(Mathf.Min(floor.max.x, ceiling.max.x), ceiling.min.y + .02f, Mathf.Min(floor.max.z, ceiling.max.z));
        if (min.x >= max.x || min.y >= max.y || min.z >= max.z) return;
        volumes.Add(new Volume { pipe = pipe, interior = new Bounds((min + max) * .5f, max - min) });
    }

    private static bool TryLocalBounds(Transform pipe, string name, out Bounds bounds)
    {
        var part = pipe.Find(name);
        var box = part != null ? part.GetComponent<BoxCollider>() : null;
        bounds = default;
        if (box == null || !box.enabled || box.isTrigger) return false;
        EncapsulateBox(pipe, box, ref bounds, false);
        return true;
    }

    private static void AddLegacyInterior(Transform pipe)
    {
        Bounds bounds = default;
        bool found = false;
        foreach (var box in pipe.GetComponentsInChildren<BoxCollider>())
        {
            if (!box.enabled || box.isTrigger || box.GetComponentInParent<NetworkObject>() != null) continue;
            EncapsulateBox(pipe, box, ref bounds, found);
            found = true;
        }
        if (found) volumes.Add(new Volume { pipe = pipe, interior = bounds });
    }

    private static void EncapsulateBox(Transform pipe, BoxCollider box, ref Bounds bounds, bool initialized)
    {
        for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) for (int z = -1; z <= 1; z += 2)
        {
            Vector3 corner = box.center + Vector3.Scale(box.size * .5f, new Vector3(x, y, z));
            Vector3 local = pipe.InverseTransformPoint(box.transform.TransformPoint(corner));
            if (initialized) bounds.Encapsulate(local);
            else { bounds = new Bounds(local, Vector3.zero); initialized = true; }
        }
    }
}
