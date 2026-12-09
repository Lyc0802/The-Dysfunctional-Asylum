using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 通風管範圍判定（給 PC 怪物玩家的移動用）：在通風管裡移動速度乘上 VentSpeedMultiplier。
/// 通風管範圍的找法跟小地圖（MinimapController）一樣：MainScene 根物件「Vent」底下每一段管子的實體 BoxCollider 包起來的範圍。
/// 範圍是靜態的，第一次用到時掃描一次並快取；主機和客戶端算出來一樣，網路重算時也一致。
/// </summary>
public static class VentZones
{
    /// <summary>在通風管裡的速度倍率</summary>
    public const float VentSpeedMultiplier = 1f; // 通風管裡速度跟外面一樣（之前是 0.5 減半）

    private const string GameSceneName = "MainScene";
    private const string VentRootName = "Vent";

    private static readonly List<Bounds> _bounds = new List<Bounds>();
    private static Scene _cachedScene;
    private static bool _cached;

    /// <summary>這個位置在通風管裡就回傳 VentSpeedMultiplier，否則 1。</summary>
    public static float SpeedMultiplier(Vector3 position)
    {
        return IsInVent(position) ? VentSpeedMultiplier : 1f;
    }

    public static bool IsInVent(Vector3 position)
    {
        EnsureCache();
        foreach (Bounds b in _bounds)
        {
            if (b.Contains(position)) return true;
        }
        return false;
    }

    private static void EnsureCache()
    {
        Scene scene = SceneManager.GetSceneByName(GameSceneName);
        if (!scene.isLoaded)
        {
            _cached = false;
            _bounds.Clear();
            return;
        }
        if (_cached && _cachedScene == scene) return;

        _bounds.Clear();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name != VentRootName) continue;
            foreach (Transform pipe in root.transform)
            {
                Bounds bounds = default;
                bool found = false;
                foreach (BoxCollider box in pipe.GetComponentsInChildren<BoxCollider>())
                {
                    // 只算管子本身的牆 / 地板，不算傳送口和陷阱
                    if (!box.enabled || box.isTrigger || box.GetComponentInParent<NetworkObject>() != null) continue;
                    if (found) bounds.Encapsulate(box.bounds);
                    else { bounds = box.bounds; found = true; }
                }
                if (found) _bounds.Add(bounds);
            }
        }

        _cachedScene = scene;
        _cached = true;
    }
}
