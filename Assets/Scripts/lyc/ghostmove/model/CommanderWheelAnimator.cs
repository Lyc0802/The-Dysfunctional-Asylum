using UnityEngine;

/// <summary>
/// 掛在 Model_Commander Prefab 上：輪椅輪子依移動自動轉動（不做手推動作）。
///  - 每台電腦都用輪椅實際的位移和轉向來算，所有玩家看到的方向一致。
///  - 前進 / 後退：兩個大輪同方向轉；原地或邊走邊轉彎：外側輪轉得快、內側輪慢（差速），原地轉時兩輪反向。
///  - 前方小腳輪也跟著前進方向滾動。
///  - 大輪那一側的輪框、手推圈、輪輻、輪軸一起轉。
/// </summary>
public class CommanderWheelAnimator : MonoBehaviour
{
    [Tooltip("左大輪一起轉的物件（第一個是輪子本體，用來算輪心與半徑）")]
    [SerializeField] private string[] leftWheelParts = { "LRearWheel", "LHandRim", "LSpoke1", "LSpoke2", "LAxel" };

    [Tooltip("右大輪一起轉的物件（第一個是輪子本體，用來算輪心與半徑）")]
    [SerializeField] private string[] rightWheelParts = { "RRearWheel", "RHandRim", "RSpoke1", "RSpoke2", "RAxel" };

    [Tooltip("前方小腳輪")]
    [SerializeField] private string[] casters = { "LCaster", "RCaster" };

    [Tooltip("轉速倍率（1 = 剛好不打滑）")]
    [SerializeField] private float spinMultiplier = 1f;

    [Tooltip("移動速度平滑（越大越即時）")]
    [SerializeField] private float smoothing = 12f;

    private class Part
    {
        public Transform t;
        public Vector3 restLocalPos;
        public Quaternion restLocalRot;
    }

    private class Wheel
    {
        public Part[] parts;
        public Vector3 centerLocal;   // 輪心（以本物件為座標）
        public float radius;
        public float sideOffset;      // 輪心離中線的橫向距離（世界單位，右側為正）
        public float angle;
    }

    private Wheel _left, _right;
    private Wheel[] _casters;
    private bool _ready;

    private readonly MotionSampler _motion = new MotionSampler(); // 取 0.15 秒平均，避免網路 tick 造成抽動
    private float _speed;      // 前進速度（m/s，後退為負）
    private float _yawRate;    // 轉向速度（rad/s，往右轉為正）

    private void LateUpdate()
    {
        if (!_ready && !Setup()) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // 用整台輪椅的實際位移與轉向來算（網路同步的位置，所有玩家一致）
        // 取一小段時間的平均（MotionSampler），瞬移也已排除
        _motion.Update(transform, dt);
        float rawSpeed = _motion.ForwardSpeed;
        float rawYaw = _motion.YawRate;

        float k = 1f - Mathf.Exp(-smoothing * dt);
        _speed = Mathf.Lerp(_speed, rawSpeed, k);
        _yawRate = Mathf.Lerp(_yawRate, rawYaw, k);

        // 差速：輪子前進速度 = 車速 - 轉向速度 × 輪子的橫向位置（往右轉時左側輪走得比較多）
        Spin(_left, _speed - _yawRate * _left.sideOffset, dt);
        Spin(_right, _speed - _yawRate * _right.sideOffset, dt);
        if (_casters != null)
        {
            foreach (Wheel c in _casters) Spin(c, _speed, dt);
        }
    }

    private void Spin(Wheel w, float linearSpeed, float dt)
    {
        if (w == null || w.radius < 0.001f) return;

        w.angle = Mathf.Repeat(w.angle + linearSpeed / w.radius * Mathf.Rad2Deg * dt * spinMultiplier, 360f);

        Vector3 center = transform.TransformPoint(w.centerLocal);
        Vector3 axle = transform.right; // 正角度 = 輪子頂端往前滾 = 前進
        foreach (Part p in w.parts)
        {
            p.t.localPosition = p.restLocalPos;
            p.t.localRotation = p.restLocalRot;
            p.t.RotateAround(center, axle, w.angle);
        }
    }

    private bool Setup()
    {
        _left = BuildWheel(leftWheelParts);
        _right = BuildWheel(rightWheelParts);
        if (_left == null || _right == null) return false;

        var list = new System.Collections.Generic.List<Wheel>();
        foreach (string c in casters)
        {
            Wheel w = BuildWheel(new[] { c });
            if (w != null) list.Add(w);
        }
        _casters = list.ToArray();

        _ready = true;
        return true;
    }

    private Wheel BuildWheel(string[] names)
    {
        if (names == null || names.Length == 0) return null;

        Transform main = FindDeep(names[0]);
        Renderer r = main != null ? main.GetComponent<Renderer>() : null;
        if (r == null) return null;

        var parts = new System.Collections.Generic.List<Part>();
        foreach (string n in names)
        {
            Transform t = FindDeep(n);
            if (t == null) continue;
            parts.Add(new Part { t = t, restLocalPos = t.localPosition, restLocalRot = t.localRotation });
        }

        Bounds b = r.bounds;
        Vector3 local = transform.InverseTransformPoint(b.center);
        return new Wheel
        {
            parts = parts.ToArray(),
            centerLocal = local,
            sideOffset = local.x * transform.lossyScale.x,
            radius = b.extents.y // 輪子是直立的，垂直半長 = 半徑（世界單位）
        };
    }

    private Transform FindDeep(string n)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == n) return t;
        }

        return null;
    }
}
