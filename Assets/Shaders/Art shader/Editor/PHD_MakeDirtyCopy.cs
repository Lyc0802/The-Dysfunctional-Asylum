// 在場景裡選取醫院的最上層物件，然後按選單 Tools > Art Shader > 在旁邊複製一份髒污版。
// 會複製你目前場景裡的版本（你刪掉的家具也不會出現），放到旁邊，並把材質換成 M_PHD_ 髒污版。
// 原本那份完全不動。可以用 Ctrl/Cmd+Z 復原。
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ArtShader.Hospital
{
    public static class PHD_MakeDirtyCopy
    {
        const string Folder = "Assets/Shaders/Art shader/";

        // 乾淨材質名（FBX 原名）→ 髒污版材質
        static readonly Dictionary<string, string> Map = new Dictionary<string, string>
        {
            { "PH_Floor_CheckerClean", "M_PHD_Floor_CheckerDirty" },
            { "PH_Floor_TileWhite",    "M_PHD_Floor_TileDirty" },
            { "PH_Wall_MintCream",     "M_PHD_Wall_RoomDirty" },
            { "PH_Wall_Corridor",      "M_PHD_Wall_CorridorDirty" },
            { "PH_Glass_OneWay",       "M_PHD_Glass_Dirty" },
            { "PH_Ceiling_Panel",      "M_PHD_Ceiling_Panel_Flicker" },
            { "PH_Lamp_Warm",          "M_PHD_Lamp_Warm_Flicker" },
            { "PH_Screen",             "M_PHD_Screen_Flicker" },
            { "PH_LED_Red",            "M_PHD_LED_Red_Flicker" },
            { "PH_LED_Green",          "M_PHD_LED_Green_Flicker" },
        };

        [MenuItem("Tools/Art Shader/在旁邊複製一份髒污版 (Make Dirty Copy)")]
        static void MakeDirtyCopy()
        {
            var src = Selection.activeGameObject;
            if (src == null || !src.scene.IsValid())
            {
                EditorUtility.DisplayDialog("髒污版複製", "請先在 Hierarchy 選取醫院的最上層物件。", "好");
                return;
            }

            // 算出整棟的寬度，複製品往 +X 方向放在旁邊，中間留 20 公尺
            var renderers = src.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                EditorUtility.DisplayDialog("髒污版複製", "選取的物件底下沒有任何模型。", "好");
                return;
            }
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            float offsetX = Mathf.Ceil(b.size.x + 20f);

            var copy = Object.Instantiate(src, src.transform.parent);
            copy.name = src.name + "_Dirty";
            copy.transform.SetPositionAndRotation(src.transform.position + new Vector3(offsetX, 0f, 0f), src.transform.rotation);
            copy.transform.localScale = src.transform.localScale;
            Undo.RegisterCreatedObjectUndo(copy, "Make Dirty Copy");

            var cache = new Dictionary<string, Material>();
            int swapped = 0;
            var missing = new HashSet<string>();
            foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string key = mats[i].name;
                    if (key.StartsWith("M_PH_")) key = key.Substring(2);   // M_PH_xxx（乾淨版）→ PH_xxx
                    if (!Map.TryGetValue(key, out var dirtyName)) continue;
                    if (!cache.TryGetValue(dirtyName, out var dirty))
                    {
                        dirty = AssetDatabase.LoadAssetAtPath<Material>(Folder + dirtyName + ".mat");
                        cache[dirtyName] = dirty;
                    }
                    if (dirty == null) { missing.Add(dirtyName); continue; }
                    mats[i] = dirty;
                    changed = true;
                    swapped++;
                }
                if (changed) r.sharedMaterials = mats;
            }

            EditorSceneManager.MarkSceneDirty(copy.scene);
            Selection.activeGameObject = copy;
            Debug.Log($"[Art Shader] 已建立 {copy.name}，往 +X 移 {offsetX} 公尺，換了 {swapped} 個材質格。" +
                      (missing.Count > 0 ? " 找不到：" + string.Join(", ", missing) : ""));
        }
    }
}
