using UnityEngine;

/// <summary>
/// 掛在 Model_Commander Prefab 上：輪椅木偶的提線木偶動作（不用骨架，直接轉模型裡拆好的零件）。
///  - 零件（CommanderWheelchair.fbx）：Puppet = 身體（支點在屁股），底下有 Puppet_Head / Puppet_ArmL / Puppet_ArmR；
///    Puppet_LegL / Puppet_LegR 在最外層（坐著，不跟身體一起動）。
///  - 待機：身體像呼吸一樣微微起伏、左右輕晃；頭慢慢歪頭點頭，每隔一段時間像被線猛拉一下；手臂跟著輕擺。
///  - 移動：身體挺直往前傾，頭補回角度看正前方，待機晃動幾乎停掉。
///  - 書（Book_Back，底下是 Book_Front）跟著雙手的平均位置移動，翻書仍由 CommanderBookAnimator 處理。
/// 移動速度用模型實際位移計算（位置是網路同步的），所有玩家看到一致。
/// </summary>
public class CommanderPuppetAnimator : MonoBehaviour
{
    [Header("零件名稱")]
    [SerializeField] private string torsoName = "Puppet";
    [SerializeField] private string headName = "Puppet_Head";
    [SerializeField] private string leftArmName = "Puppet_ArmL";
    [SerializeField] private string rightArmName = "Puppet_ArmR";
    [SerializeField] private string leftLegName = "Puppet_LegL";
    [SerializeField] private string rightLegName = "Puppet_LegR";
    [SerializeField] private string bookName = "Book_Back";

    [Header("待機")]
    [Tooltip("待機動作幅度倍率")]
    [SerializeField] private float idleAmplitude = 1f;
    [Tooltip("頭被線猛拉一下的間隔（秒）")]
    [SerializeField] private float jerkInterval = 6.5f;

    [Header("移動")]
    [Tooltip("移動時身體往前傾的角度（度）")]
    [SerializeField] private float moveLean = 23f;
    [Tooltip("達到這個水平速度（m/s）時完全切換成移動姿勢")]
    [SerializeField] private float fullMoveSpeed = 0.8f;
    [Tooltip("低於這個速度視為停下")]
    [SerializeField] private float stopSpeed = 0.05f;
    [Tooltip("待機 / 移動切換平滑（越大越快）")]
    [SerializeField] private float blendSharpness = 6f;
    [Tooltip("移動時保留多少待機晃動（0~1）")]
    [SerializeField] private float idleWhileMoving = 0.1f;

    private class Part
    {
        public Transform t;
        public Vector3 restPos;
        public Quaternion restRot;
    }

    private Part _torso, _head, _armL, _armR, _legL, _legR, _book;
    private Vector3 _bookInArmL, _bookInArmR; // 書在左右手座標裡的位置（靜止時）
    private bool _ready;

    private Vector3 _lastPos;
    private float _speed, _move, _t;

    private void LateUpdate()
    {
        if (!_ready && !Setup()) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        _t += dt;

        // ---- 移動速度（水平位移） ----
        Vector3 pos = transform.position;
        Vector3 delta = pos - _lastPos;
        _lastPos = pos;
        delta.y = 0f;
        float raw = delta.magnitude > 2f ? 0f : delta.magnitude / dt; // 瞬移不算
        _speed = Mathf.Lerp(_speed, raw, 1f - Mathf.Exp(-10f * dt));

        float target = Mathf.InverseLerp(stopSpeed, fullMoveSpeed, _speed);
        _move = Mathf.Lerp(_move, target, 1f - Mathf.Exp(-blendSharpness * dt));

        float a = idleAmplitude * Mathf.Lerp(1f, idleWhileMoving, _move);
        float lean = moveLean * _move;
        float tau = Mathf.PI * 2f;
        float breath = Mathf.Sin(tau * _t / 4.2f);
        float jerk = Jerk(_t, jerkInterval, 1.2f);

        // ---- 身體：支點在屁股 ----
        Apply(_torso,
            a * 1.43f * breath + lean,
            0f,
            a * 1.26f * Mathf.Sin(tau * _t / 6.3f));
        if (_torso != null) _torso.t.localPosition = _torso.restPos + Vector3.up * (0.006f * a * breath);

        // ---- 頭：待機歪頭點頭 + 被線拉一下；移動時補回前傾角度看正前方 ----
        Apply(_head,
            a * (4.0f * Mathf.Sin(tau * _t / 3.7f + 1f) - 5.7f * jerk) + _move * (-moveLean - 2.3f + 0.86f * Mathf.Sin(tau * _t * 2.2f)),
            a * 5.7f * Mathf.Sin(tau * _t / 7.9f),
            a * (8.0f * Mathf.Sin(tau * _t / 5.1f) + 4.6f * jerk));

        // ---- 手臂：繞肩膀輕擺；移動時反向補回前傾，手臂維持原本角度 ----
        Apply(_armL,
            -lean + a * (1.7f * Mathf.Sin(tau * _t / 4.2f + 0.6f) - 1.4f * Jerk(_t, jerkInterval, 1.0f)),
            0f,
            a * 0.86f * Mathf.Sin(tau * _t / 5.5f));
        Apply(_armR,
            -lean + a * (1.7f * Mathf.Sin(tau * _t / 4.2f + 2.2f) - 1.4f * Jerk(_t, jerkInterval, 0.9f)),
            0f,
            -a * 0.86f * Mathf.Sin(tau * _t / 5.9f));

        // ---- 腿：坐著，只有很細的晃動 ----
        Apply(_legL, a * 0.69f * Mathf.Sin(tau * _t / 5.3f), 0f, 0f);
        Apply(_legR, a * 0.69f * Mathf.Sin(tau * _t / 5.3f + 1.7f), 0f, 0f);

        // ---- 書跟著雙手 ----
        if (_book != null && _armL != null && _armR != null)
        {
            Vector3 hands = (_armL.t.TransformPoint(_bookInArmL) + _armR.t.TransformPoint(_bookInArmR)) * 0.5f;
            _book.t.position = hands;
            _book.t.localRotation = _book.restRot;
        }
    }

    // 每隔 period 秒被線拉一下：快速上提，再慢慢放下（0~1）
    private static float Jerk(float t, float period, float offset)
    {
        float x = Mathf.Repeat(t + offset, period) / period;
        return x < 0.04f ? Mathf.Sin(x / 0.04f * Mathf.PI * 0.5f) : Mathf.Exp(-(x - 0.04f) * 14f);
    }

    private static void Apply(Part p, float pitch, float yaw, float roll)
    {
        if (p == null) return;
        p.t.localRotation = p.restRot * Quaternion.Euler(pitch, yaw, roll);
    }

    private bool Setup()
    {
        _torso = Find(torsoName);
        if (_torso == null) return false;

        _head = Find(headName);
        _armL = Find(leftArmName);
        _armR = Find(rightArmName);
        _legL = Find(leftLegName);
        _legR = Find(rightLegName);
        _book = Find(bookName);

        if (_book != null && _armL != null && _armR != null)
        {
            _bookInArmL = _armL.t.InverseTransformPoint(_book.t.position);
            _bookInArmR = _armR.t.InverseTransformPoint(_book.t.position);
        }

        _lastPos = transform.position;
        _ready = true;
        return true;
    }

    private Part Find(string n)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == n) return new Part { t = t, restPos = t.localPosition, restRot = t.localRotation };
        }

        return null;
    }
}
