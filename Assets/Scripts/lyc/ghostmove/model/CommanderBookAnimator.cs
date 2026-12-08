using UnityEngine;

/// <summary>
/// 掛在 Model_Commander Prefab 上：木偶手上的破舊書本。
///  - 指揮官發動地圖技能（PlayerInfo.isUsingMapSkill，網路同步）時，書的上半部（Book_Front）沿書脊翻開；關閉技能時闔上。
///  - 所有玩家都看得到翻書動作。
/// </summary>
public class CommanderBookAnimator : MonoBehaviour
{
    [Tooltip("翻開的角度（度）")]
    [SerializeField] private float openAngle = 175f;

    [Tooltip("翻書速度（度 / 秒）")]
    [SerializeField] private float openSpeed = 300f;

    [Tooltip("模型裡書本上半部的物件名稱")]
    [SerializeField] private string frontPartName = "Book_Front";

    private PlayerInfo _player;
    private Transform _front;
    private Quaternion _closedLocalRotation;
    private Vector3 _closedLocalPosition;
    private float _sign = 1f;
    private float _angle;
    private bool _ready;

    private void LateUpdate()
    {
        if (!_ready && !Setup()) return;

        bool open = _player != null && _player.Object != null && _player.Object.IsValid && _player.isUsingMapSkill;
        _angle = Mathf.MoveTowards(_angle, open ? openAngle : 0f, openSpeed * Time.deltaTime);

        // 從闔上的姿勢出發，繞書脊（模型的前方軸，經過 Book_Front 原點）旋轉
        _front.localPosition = _closedLocalPosition;
        _front.localRotation = _closedLocalRotation;
        if (_angle > 0.01f)
            _front.RotateAround(_front.position, transform.forward, _sign * _angle);
    }

    private bool Setup()
    {
        if (_player == null) _player = GetComponentInParent<PlayerInfo>();
        if (_front == null) _front = FindDeep(transform, frontPartName);
        if (_front == null) return false;

        _closedLocalRotation = _front.localRotation;
        _closedLocalPosition = _front.localPosition;

        // 決定往哪個方向翻：要讓書頁往上掀，而不是往下穿過大腿
        Renderer r = _front.GetComponent<Renderer>();
        if (r != null)
        {
            Vector3 fromHinge = r.bounds.center - _front.position;
            Vector3 turned = Quaternion.AngleAxis(10f, transform.forward) * fromHinge;
            _sign = turned.y >= fromHinge.y ? 1f : -1f;
        }

        _ready = true;
        return true;
    }

    private static Transform FindDeep(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == name) return t;
        }

        return null;
    }
}
