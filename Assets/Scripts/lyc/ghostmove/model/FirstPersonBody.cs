using UnityEngine;

/// <summary>
/// 掛在角色模型 Prefab（Model_Commander / Model_Glitch / Model_Freddy）上，設定「自己（第一人稱）」要藏哪些部位。
/// CharacterModelSwitcher 生成本機玩家的模型時會呼叫 EnableFirstPerson()：
///  - hideObjectNames：這些物件自己的 Renderer 關掉（不含子物件）。給拆成零件的模型用（例如 Commander 的頭、身體）。
///  - shrinkBoneNames：這些骨頭每幀縮成 0，蒙皮網格上綁在這根骨頭的部位（頭）就會消失；給一整塊蒙皮的模型用（Glitch、Freddy）。
/// 沒列到的部位（手、腳、輪椅…）照常顯示，所以低頭看得到自己的下半身和手。
///  - eyeAnchorName / eyeOffset：鏡頭放到這個物件的眼睛高度（靜止姿勢，固定不晃；Commander 的頭比玩家原點高，鏡頭原本會在身體裡）。
/// 其他玩家看到的模型完全不受影響（只在本機玩家呼叫）。
/// </summary>
public class FirstPersonBody : MonoBehaviour
{
    [Tooltip("本機玩家時要隱藏的物件名稱（只關該物件自己的 Renderer，子物件照常顯示）")]
    [SerializeField] private string[] hideObjectNames = new string[0];

    [Tooltip("本機玩家時要縮成 0 的骨頭名稱（蒙皮模型的頭）")]
    [SerializeField] private string[] shrinkBoneNames = new string[0];

    [Header("鏡頭跟著眼睛（空白 = 不移動鏡頭）")]
    [Tooltip("鏡頭要跟著的物件名稱（例如 Commander 的 Puppet_Head）")]
    [SerializeField] private string eyeAnchorName = "";
    [Tooltip("選填：第二個物件，眼睛取兩者之間（例如 Glitch 的 eye.L / eye.R）")]
    [SerializeField] private string eyeAnchorName2 = "";
    [Tooltip("有第二個物件時，取兩者之間的比例（0 = 第一個，1 = 第二個）")]
    [Range(0f, 1f)] [SerializeField] private float eyeAnchorBlend = 0.5f;
    [Tooltip("眼睛相對於該物件的位置")]
    [SerializeField] private Vector3 eyeOffset = Vector3.zero;
    [Tooltip("勾選：eyeOffset 用模型的座標（公尺，y 上、z 前）；不勾：用該物件自己的座標（給 Commander 這種零件模型）")]
    [SerializeField] private bool eyeOffsetInModelSpace = false;
    [Tooltip("生成後等幾秒（動畫進入待機姿勢）再記下眼睛位置；0 = 立刻")]
    [SerializeField] private float eyeCaptureDelay = 0f;

    private Transform[] _bones = new Transform[0];
    private Transform _eyeAnchor, _eyeAnchor2;
    private Vector3[] _boneScales = new Vector3[0];
    private Vector3 _eyeLocal;   // 靜止姿勢時，眼睛在玩家座標裡的位置
    private bool _hasEye;
    private float _eyeTimer;
    private Vector3 _lastWritten = new Vector3(float.NaN, 0f, 0f);
    private Vector3 _extra;      // 其他腳本加在鏡頭上的位移（例如 glitch.cs 的漂浮上下晃）
    private Camera _camera;
    private bool _active;

    public void EnableFirstPerson()
    {
        _active = true;
        Transform[] all = GetComponentsInChildren<Transform>(true);

        foreach (Transform t in all)
        {
            if (!Contains(hideObjectNames, t.name)) continue;
            Renderer r = t.GetComponent<Renderer>(); // 只關這個物件自己的，不影響子物件（例如身體底下的手）
            if (r != null) r.enabled = false;
        }

        var bones = new System.Collections.Generic.List<Transform>();
        foreach (Transform t in all)
        {
            if (Contains(shrinkBoneNames, t.name)) bones.Add(t);
        }
        _bones = bones.ToArray();
        _boneScales = new Vector3[_bones.Length];
        for (int i = 0; i < _bones.Length; i++) _boneScales[i] = _bones[i].localScale;
        Shrink();

        if (!string.IsNullOrEmpty(eyeAnchorName))
        {
            foreach (Transform t in all)
            {
                if (t.name == eyeAnchorName && _eyeAnchor == null) _eyeAnchor = t;
                if (!string.IsNullOrEmpty(eyeAnchorName2) && t.name == eyeAnchorName2 && _eyeAnchor2 == null) _eyeAnchor2 = t;
            }
            // 記下眼睛在玩家座標的位置，之後鏡頭固定在這裡（不跟動畫晃，避免抽搐）
            if (eyeCaptureDelay <= 0f) CaptureEye();
        }
    }

    // 動畫每幀會寫骨頭，在動畫之後再縮一次
    private void LateUpdate()
    {
        if (!_active) return;
        Shrink();
        FollowEye();
    }

    // 玩家的鏡頭（PlayerInfo 生成在玩家底下的 PlayerCamera）放到眼睛高度；旋轉照舊由角色腳本控制。
    // 位置固定在靜止姿勢的眼睛（玩家座標），不跟頭的動畫晃，網路位置修正時也不會抽。
    private void CaptureEye()
    {
        if (_eyeAnchor == null || transform.parent == null) return;

        // 頭的骨頭被縮成 0 時，眼睛骨頭也會跟著縮到同一點：先暫時還原大小再量
        for (int i = 0; i < _bones.Length; i++)
            if (_bones[i] != null) _bones[i].localScale = _boneScales[i];

        Vector3 basePos = _eyeAnchor2 != null
            ? Vector3.Lerp(_eyeAnchor.position, _eyeAnchor2.position, eyeAnchorBlend)
            : _eyeAnchor.position;
        Vector3 eyeWorld = eyeOffsetInModelSpace || _eyeAnchor2 != null
            ? basePos + transform.TransformVector(eyeOffset)
            : _eyeAnchor.TransformPoint(eyeOffset);
        _eyeLocal = ClampInsideCollider(transform.parent.InverseTransformPoint(eyeWorld));
        _hasEye = true;

        Shrink();
    }

    private void FollowEye()
    {
        if (!_hasEye)
        {
            if (_eyeAnchor == null) return;
            _eyeTimer += Time.deltaTime;
            if (_eyeTimer < eyeCaptureDelay) return;
            CaptureEye();
            if (!_hasEye) return;
        }
        if (_camera == null)
        {
            Transform player = transform.parent;
            if (player == null) return;
            foreach (Camera c in player.GetComponentsInChildren<Camera>(true))
            {
                if (!c.transform.IsChildOf(transform)) { _camera = c; break; }
            }
            if (_camera == null) return; // 鏡頭還沒生成

            // 第一次接手鏡頭：從玩家原點開始算，不繼承上一個角色模型留下的高度（換角色時才不會一直往上疊）
            if (_camera.transform.parent == transform.parent) _camera.transform.localPosition = Vector3.zero;
            if (_camera.nearClipPlane > 0.05f) _camera.nearClipPlane = 0.05f; // 鏡頭離牆很近時不要切到牆
            _extra = Vector3.zero;
            _lastWritten = Vector3.zero;
        }

        Transform cam = _camera.transform;
        if (cam.parent != transform.parent)
        {
            cam.position = transform.parent.TransformPoint(_eyeLocal);
            return;
        }

        // 如果這一幀有別的腳本寫過鏡頭位置（例如 glitch.cs 的漂浮晃動），把它當成額外位移保留下來
        Vector3 cur = cam.localPosition;
        if (cur != _lastWritten) _extra = cur;
        _lastWritten = _eyeLocal + _extra;
        cam.localPosition = _lastWritten;
    }

    // 鏡頭水平方向不能超出玩家的碰撞膠囊（CharacterController），不然貼牆時鏡頭會在牆裡面、看穿牆壁
    private Vector3 ClampInsideCollider(Vector3 p)
    {
        CharacterController cc = transform.parent.GetComponent<CharacterController>();
        if (cc == null) return p;

        Vector3 c = cc.center;
        float margin = 0.1f; // 留一點距離給鏡頭的近裁切面
        float r = Mathf.Max(0f, cc.radius - margin);

        Vector2 h = new Vector2(p.x - c.x, p.z - c.z);
        if (h.magnitude > r) h = h.normalized * r;

        // 只限制水平（前後左右）；高度照眼睛，Glitch / Freddy 的眼睛比膠囊頂端高，壓下來鏡頭會掉進身體裡
        return new Vector3(c.x + h.x, p.y, c.z + h.y);
    }

    // 換角色時這個模型會被刪掉：把鏡頭放回玩家原點，交給下一個模型
    private void OnDestroy()
    {
        if (_camera == null || transform.parent == null) return;
        Transform cam = _camera.transform;
        if (cam.parent == transform.parent) cam.localPosition = _extra;
    }

    private void Shrink()
    {
        foreach (Transform b in _bones)
        {
            if (b != null) b.localScale = Vector3.zero;
        }
    }

    private static bool Contains(string[] list, string name)
    {
        foreach (string s in list)
        {
            if (s == name) return true;
        }
        return false;
    }
}
