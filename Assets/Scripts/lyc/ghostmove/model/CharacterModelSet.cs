using System;
using UnityEngine;

/// <summary>
/// PC 角色 → 模型 對照表（資料放在 Resources/CharacterModels.asset，可在 Inspector 直接換模型）。
/// CharacterModelSwitcher 會依玩家選的角色套用對應模型。
/// </summary>
[CreateAssetMenu(menuName = "Asylum/Character Model Set", fileName = "CharacterModels")]
public class CharacterModelSet : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public PCPlayerCharacter character;

        [Tooltip("要顯示的模型（FBX 或 Prefab）")]
        public GameObject model;

        [Tooltip("0 = 直接使用 Prefab 的大小和位置；> 0 時程式會自動縮放到這個高度（公尺）並置中")]
        public float height = 2.2f;

        [Tooltip("模型面向修正（度），模型背對前進方向時填 180")]
        public float yawOffset;
    }

    public Entry[] entries = Array.Empty<Entry>();

    public Entry Find(PCPlayerCharacter character)
    {
        foreach (Entry e in entries)
        {
            if (e != null && e.character == character) return e;
        }

        return null;
    }
}
