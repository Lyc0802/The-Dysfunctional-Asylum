using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// 掛在 Model_Glitch Prefab 上：Glitch（MXES）的動畫。
///  - 待機（Glitch_Idle）：漂浮上下浮動、頭慢慢歪來歪去、尾巴擺動、身邊的碎片繞圈。
///  - 移動（Glitch_Move）：身體前傾、手往後拖、尾巴甩動；依實際移動速度和待機混合。
///  - 攻擊（Glitch_Attack）：背後擊殺時舉手 → 往前撲抓，播完停在撲抓姿勢一段時間。
/// 速度用模型實際位移計算（位置是網路同步的），所有玩家看到一致；攻擊由 GlitchBackstabSkill 在每台電腦呼叫 PlayAttack()。
/// </summary>
public class GlitchAnimator : MonoBehaviour
{
    [SerializeField] private AnimationClip idleClip;
    [SerializeField] private AnimationClip moveClip;
    [SerializeField] private AnimationClip attackClip;

    [Tooltip("達到這個水平速度（m/s）時完全切換成移動動畫")]
    [SerializeField] private float fullMoveSpeed = 2f;

    [Tooltip("動畫切換平滑（越大越快）")]
    [SerializeField] private float blendSharpness = 8f;

    [Tooltip("攻擊動畫播完後維持撲抓姿勢的秒數")]
    [SerializeField] private float attackHold = 1.5f;

    private PlayableGraph _graph;
    private AnimationMixerPlayable _mixer;
    private AnimationClipPlayable _idle, _move, _attack;
    private bool _ok;

    private Vector3 _lastPos;
    private float _moveWeight;
    private float _attackWeight;
    private float _attackTimer = -1f;

    /// <summary>開始播放攻擊（背後擊殺）動畫。</summary>
    public void PlayAttack()
    {
        if (!_ok || attackClip == null) return;
        _attackTimer = 0f;
        _attack.SetTime(0);
    }

    private void Start()
    {
        Animator animator = GetComponentInChildren<Animator>(true);
        if (animator == null || idleClip == null)
        {
            Debug.LogWarning("GlitchAnimator：找不到 Animator 或待機動畫，Glitch 不會播放動畫");
            enabled = false;
            return;
        }

        animator.runtimeAnimatorController = null;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        _graph = PlayableGraph.Create("GlitchAnimator");
        _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        var output = AnimationPlayableOutput.Create(_graph, "Glitch", animator);

        _mixer = AnimationMixerPlayable.Create(_graph, 3);
        _idle = AnimationClipPlayable.Create(_graph, idleClip);
        _move = AnimationClipPlayable.Create(_graph, moveClip != null ? moveClip : idleClip);
        _attack = AnimationClipPlayable.Create(_graph, attackClip != null ? attackClip : idleClip);

        _graph.Connect(_idle, 0, _mixer, 0);
        _graph.Connect(_move, 0, _mixer, 1);
        _graph.Connect(_attack, 0, _mixer, 2);
        output.SetSourcePlayable(_mixer);

        _mixer.SetInputWeight(0, 1f);
        _mixer.SetInputWeight(1, 0f);
        _mixer.SetInputWeight(2, 0f);

        _graph.Play();
        _lastPos = transform.position;
        _ok = true;
    }

    private void Update()
    {
        if (!_ok) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // 水平移動速度（瞬移不算）
        Vector3 delta = transform.position - _lastPos;
        _lastPos = transform.position;
        delta.y = 0f;
        float speed = delta.magnitude > 2f ? 0f : delta.magnitude / dt;

        float k = 1f - Mathf.Exp(-blendSharpness * dt);
        _moveWeight = Mathf.Lerp(_moveWeight, Mathf.Clamp01(speed / Mathf.Max(0.01f, fullMoveSpeed)), k);

        // 攻擊：播完維持最後姿勢 attackHold 秒，再淡回去
        bool attacking = false;
        if (_attackTimer >= 0f)
        {
            _attackTimer += dt;
            float len = attackClip != null ? attackClip.length : 0f;
            if (_attack.GetTime() > len) _attack.SetTime(len);
            attacking = _attackTimer < len + attackHold;
            if (!attacking) _attackTimer = -1f;
        }
        _attackWeight = Mathf.Lerp(_attackWeight, attacking ? 1f : 0f, attacking ? 1f - Mathf.Exp(-25f * dt) : k);

        // 待機 / 移動 循環播放
        Loop(_idle, idleClip);
        Loop(_move, moveClip != null ? moveClip : idleClip);

        float rest = 1f - _attackWeight;
        _mixer.SetInputWeight(0, rest * (1f - _moveWeight));
        _mixer.SetInputWeight(1, rest * _moveWeight);
        _mixer.SetInputWeight(2, _attackWeight);
    }

    private static void Loop(AnimationClipPlayable p, AnimationClip clip)
    {
        if (clip == null || clip.length <= 0f) return;
        double t = p.GetTime();
        if (t > clip.length) p.SetTime(t % clip.length);
    }

    private void OnDestroy()
    {
        if (_graph.IsValid()) _graph.Destroy();
    }
}
