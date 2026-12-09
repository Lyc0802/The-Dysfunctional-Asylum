using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 依 PC 玩家選的角色換模型（所有電腦都會套用，角色是網路同步的）。
///  - 對照表：Resources/CharacterModels.asset（CharacterModelSet），指向 Prefabs/Characters 裡的三個模型 Prefab：
///    Commander = Model_Commander（木偶坐輪椅）、Glitch = Model_Glitch（MXES）、Freddy = Model_Freddy。
///    大小、高度、位置都在 Prefab 的 Offset 物件上設定好，要調整直接改 Prefab。
///  - 對照表裡沒有的角色（還沒選角）維持原本的膠囊模型（PlayerInfo.prefabPC）。
///  - 換模型時把原本的膠囊整個停用，Prefab 直接生成在玩家底下（原點對齊玩家）。
///  - 自己（本機玩家）的模型：有 FirstPersonBody 就只藏頭等部位（看得到自己的手腳），沒有就整隻關掉 Renderer。
///  - 先放靜態模型（沒有動畫）。
/// 執行期自動建立，不需要放進場景。
/// </summary>
public class CharacterModelSwitcher : MonoBehaviour
{
    private const string ModelSetPath = "CharacterModels";

    [SerializeField] private float refreshInterval = 0.2f;

    private class State
    {
        public bool applied;
        public PCPlayerCharacter shown;
        public GameObject baseModel;   // 原本的膠囊（prefabPC 的實例）
        public GameObject model;       // 換上去的角色模型
    }

    private readonly Dictionary<PlayerInfo, State> _states = new Dictionary<PlayerInfo, State>();
    private readonly List<PlayerInfo> _dead = new List<PlayerInfo>();
    private CharacterModelSet _set;
    private float _nextRefresh;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<CharacterModelSwitcher>() != null) return;

        var go = new GameObject("CharacterModelSwitcher");
        DontDestroyOnLoad(go);
        go.AddComponent<CharacterModelSwitcher>();
    }

    private void Awake()
    {
        _set = Resources.Load<CharacterModelSet>(ModelSetPath);
        if (_set == null)
            Debug.LogWarning($"CharacterModelSwitcher：找不到 Resources/{ModelSetPath}.asset，角色模型不會更換");
    }

    private void LateUpdate()
    {
        if (_set == null || Time.unscaledTime < _nextRefresh) return;
        _nextRefresh = Time.unscaledTime + refreshInterval;

        foreach (PlayerInfo pi in FindObjectsByType<PlayerInfo>(FindObjectsSortMode.None))
        {
            if (pi == null || pi.Object == null || !pi.Object.IsValid) continue;
            if (pi.Device != DeviceType.PC) continue;

            if (!_states.TryGetValue(pi, out State st))
            {
                st = new State();
                _states[pi] = st;
            }

            if (st.baseModel == null) st.baseModel = FindBaseModel(pi);
            if (st.baseModel == null) continue; // 膠囊還沒生成（PlayerInfo.SpawnModel 尚未執行）

            if (st.applied && st.shown == pi.character) continue;
            Apply(pi, st);
        }

        // 已經離開的玩家
        _dead.Clear();
        foreach (PlayerInfo pi in _states.Keys)
        {
            if (pi == null) _dead.Add(pi);
        }
        foreach (PlayerInfo pi in _dead) _states.Remove(pi);
    }

    private void Apply(PlayerInfo pi, State st)
    {
        st.applied = true;
        st.shown = pi.character;

        if (st.model != null)
        {
            Destroy(st.model);
            st.model = null;
        }

        CharacterModelSet.Entry entry = _set.Find(pi.character);
        if (entry == null || entry.model == null)
        {
            st.baseModel.SetActive(true); // 沒設定模型：用回膠囊
            return;
        }

        st.baseModel.SetActive(false);

        Transform root = pi.transform;
        GameObject model = Instantiate(entry.model, root);
        model.name = $"CharacterModel_{pi.character}";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.Euler(0f, entry.yawOffset, 0f);
        model.transform.localScale = Vector3.one;

        // height > 0 才自動縮放置中；目前三個角色都用已經擺好位置的 Prefab（height = 0），不經程式調整
        if (entry.height > 0f) FitToPlayer(pi, model.transform, entry.height);

        // 模型只是外觀：拿掉可能附帶的碰撞，避免影響移動
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;

        // 自己（第一人稱）：模型上有 FirstPersonBody 就只藏頭（和設定的部位），低頭看得到下半身和手；
        // 沒有的話整隻藏起來（原本的做法）
        if (pi.HasInputAuthority)
        {
            FirstPersonBody fp = model.GetComponent<FirstPersonBody>();
            if (fp != null) fp.EnableFirstPerson();
            else foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        st.model = model;
    }

    // 等比例縮放到指定高度，腳踩在 CharacterController 底部，水平置中在玩家位置
    private static void FitToPlayer(PlayerInfo pi, Transform model, float height)
    {
        if (!TryGetMainBounds(model, out Bounds b) || b.size.y < 0.001f) return;

        float parentScale = Mathf.Max(0.0001f, pi.transform.lossyScale.y);
        float s = height / b.size.y;
        Vector3 pivot = model.position;
        model.localScale = Vector3.one * (s / parentScale);

        // 縮放後的範圍（以模型原點為中心等比例縮放）
        Vector3 center = pivot + (b.center - pivot) * s;
        float minY = pivot.y + (b.min.y - pivot.y) * s;

        float floorY = GetFloorY(pi);
        Vector3 target = pi.transform.position;
        model.position += new Vector3(target.x - center.x, floorY - minY, target.z - center.z);
    }

    private static float GetFloorY(PlayerInfo pi)
    {
        CharacterController cc = pi.GetComponent<CharacterController>();
        if (cc != null)
        {
            Vector3 bottom = pi.transform.TransformPoint(cc.center - Vector3.up * (cc.height * 0.5f));
            return bottom.y;
        }

        return pi.transform.position.y;
    }

    // 以頂點數最多的 Renderer 當主體（避免特效網格把範圍撐大）
    private static bool TryGetMainBounds(Transform model, out Bounds bounds)
    {
        bounds = default;
        int best = -1;

        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            int count = 0;
            if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null) count = smr.sharedMesh.vertexCount;
            else if (r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null) count = mf.sharedMesh.vertexCount;

            if (count > best)
            {
                best = count;
                bounds = r.bounds;
            }
        }

        return best >= 0;
    }

    // PlayerInfo.SpawnModel 用 prefabPC 生成在玩家底下的那個子物件
    private static GameObject FindBaseModel(PlayerInfo pi)
    {
        if (pi.prefabPC == null) return null;

        string cloneName = pi.prefabPC.name + "(Clone)";
        foreach (Transform child in pi.transform)
        {
            if (child.name == cloneName) return child.gameObject;
        }

        return null;
    }
}
