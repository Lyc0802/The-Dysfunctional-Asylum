using UnityEngine;

/// <summary>
/// 用一小段時間（預設 0.15 秒）的位移算角色的移動速度，給模型動畫用。
/// 多人時位置是一個網路 tick 一個 tick 更新（主機上沒有內插、客戶端有預測修正），
/// 如果用「每一幀」的位移算速度，會在 0 和很大之間跳，動畫就會抽搐；取一段時間的平均就穩定了。
/// </summary>
public class MotionSampler
{
    private readonly float _window;
    private Vector3 _lastPos;
    private float _lastYaw;
    private float _elapsed;
    private bool _started;

    /// <summary>水平速度（m/s）</summary>
    public float Speed { get; private set; }
    /// <summary>沿著面向的前進速度（m/s，後退為負）</summary>
    public float ForwardSpeed { get; private set; }
    /// <summary>轉向速度（rad/s，往右轉為正）</summary>
    public float YawRate { get; private set; }

    public MotionSampler(float window = 0.15f)
    {
        _window = Mathf.Max(0.02f, window);
    }

    public void Update(Transform t, float dt)
    {
        if (!_started)
        {
            _lastPos = t.position;
            _lastYaw = t.eulerAngles.y;
            _started = true;
            return;
        }

        _elapsed += dt;
        if (_elapsed < _window) return;

        Vector3 delta = t.position - _lastPos;
        delta.y = 0f;
        float yaw = t.eulerAngles.y;

        if (delta.magnitude > 3f) // 瞬移（重生、傳送）不算
        {
            Speed = 0f;
            ForwardSpeed = 0f;
            YawRate = 0f;
        }
        else
        {
            Speed = delta.magnitude / _elapsed;
            ForwardSpeed = Vector3.Dot(delta, t.forward) / _elapsed;
            YawRate = Mathf.DeltaAngle(_lastYaw, yaw) * Mathf.Deg2Rad / _elapsed;
        }

        _lastPos = t.position;
        _lastYaw = yaw;
        _elapsed = 0f;
    }
}
