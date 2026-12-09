using UnityEngine;

/// <summary>
/// 掛在 Model_Freddy Prefab 上：讓玩家版 Freddy 播 New Animator Controller 的站立 / 跑步動畫。
///  - 跟 FreddyEnemy 用同一個 Animator Controller（參數 move = bool、attack = trigger）。
///  - 用模型實際的水平移動速度判斷是否在移動（位置是網路同步的），所以每台電腦看到的都一樣，
///    不依賴 Freddy.Move（那只在有輸入權限的那台執行，而且 Freddy.Awake 時模型還沒生成，抓不到 Animator）。
/// </summary>
public class FreddyModelAnimator : MonoBehaviour
{
    [Tooltip("超過這個水平速度（m/s）切到跑步")]
    [SerializeField] private float moveSpeed = 0.3f;
    [Tooltip("低於這個速度切回站立（比 moveSpeed 小，避免來回閃）")]
    [SerializeField] private float stopSpeed = 0.15f;

    private static readonly int MoveId = Animator.StringToHash("move");
    private static readonly int AttackId = Animator.StringToHash("attack");

    private Animator _animator;
    private readonly MotionSampler _motion = new MotionSampler(); // 取 0.15 秒平均，避免網路 tick 造成抽動
    private float _speed;
    private bool _moving;

    private void Start()
    {
        _animator = GetComponentInChildren<Animator>(true);
        if (_animator != null) _animator.applyRootMotion = false;
    }

    private void LateUpdate()
    {
        if (_animator == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        _motion.Update(transform, dt); // 瞬移不算
        _speed = Mathf.Lerp(_speed, _motion.Speed, 1f - Mathf.Exp(-8f * dt));

        if (!_moving && _speed > moveSpeed) _moving = true;
        else if (_moving && _speed < stopSpeed) _moving = false;

        _animator.SetBool(MoveId, _moving);
    }

    /// <summary>之後有 Freddy 攻擊的網路事件時呼叫這個播攻擊動畫。</summary>
    public void PlayAttack()
    {
        if (_animator != null) _animator.SetTrigger(AttackId);
    }
}
