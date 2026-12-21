using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// The values are stored in the animation clips' impact events: do not renumber them.
public enum SkillType
{
    Punch = 0,
    Kick = 1,
    Palm = 2
}

/// <summary>
/// Plays the three skills from player input, one at a time.
/// Each enum name matches an Animator state and its clip.
/// Punches and kicks thrown in a row alternate sides. A kick lands on the kicking foot, then the player steps back,
/// unless another kick follows or a punch uses that landing as its step.
/// </summary>
[RequireComponent(typeof(Animator), typeof(FirstPersonLook))]
public class PlayerSkills : MonoBehaviour
{
    [SerializeField] InputAction punch = new InputAction("Punch", InputActionType.Button, "<Mouse>/leftButton");
    [SerializeField] InputAction kick = new InputAction("Kick", InputActionType.Button, "<Mouse>/rightButton");
    [SerializeField] InputAction palm = new InputAction("Palm", InputActionType.Button, "<Keyboard>/space");
    [Tooltip("Seconds to blend from the guard stance into a skill.")]
    [SerializeField] float blendTime = 0.05f;
    [Tooltip("Seconds after a punch or kick ends in which another one comes from the other side.")]
    [SerializeField] float comboTime = 0.5f;

    // Matches the PunchFromKick clips: they start this long before the end of the kick, with the foot still in the air...
    const float PunchFromKickTime = 0.25f;
    // ...and the foot touches down this long after they start.
    const float KickFootDownTime = 5f / 30f;

    // The PunchCombo clips start while the last punch is still held out, this long after its impact.
    const float PunchHeldFrom = 2f / 30f;
    const float PunchHeldUntil = 4.5f / 30f;

    enum Side { None, Left, Right }
    static readonly int MovingId = Animator.StringToHash("Moving");

    /// <summary>Raised when a skill begins (for the aura and impact lines).</summary>
    public event Action<SkillType> SkillStarted;

    /// <summary>Raised on the frame the strike lands (for hits and breaking).</summary>
    public event Action<SkillType> SkillImpact;

    public bool IsBusy => Time.time < busyUntil;

    /// <summary>True during a skill, and until the feet are back in the guard after a kick.</summary>
    public bool OutOfGuard => IsBusy || kickedWith != Side.None || Time.time < resetUntil;

    /// <summary>Seconds from the start of the current skill's clip until it lands.</summary>
    public float TimeToImpact { get; private set; }

    /// <summary>Seconds of the current skill's clip that were skipped, to join it to the kick before it.</summary>
    public float StartOffset { get; private set; }

    /// <summary>True for a punch that follows another one without stepping back in between.</summary>
    public bool KeepsGround { get; private set; }

    public float BlendTime => blendTime;

    /// <summary>Length of the current skill in seconds.</summary>
    public float SkillLength { get; private set; }

    Animator animator;
    FirstPersonLook view;
    float busyUntil;
    float impactDeadline;
    Coroutine hitStop;
    SkillType? pendingImpact;
    Side kickedWith; // the leg of the latest kick, until the player steps back
    Side punchedWith; // the hand of the latest punch, while the other one can follow
    string kickState;
    string punchState;
    SkillType? queued;
    float resetUntil;

    void Awake()
    {
        animator = GetComponent<Animator>();
        view = GetComponent<FirstPersonLook>();
    }

    void OnEnable()
    {
        punch.Enable();
        kick.Enable();
        palm.Enable();
    }

    void OnDisable()
    {
        punch.Disable();
        kick.Disable();
        palm.Disable();
        EndHitStop();
    }

    void Update()
    {
        // If a long frame made the Animator skip the impact event, land the hit anyway.
        if (pendingImpact.HasValue && Time.time >= impactDeadline) Land(pendingImpact.Value);

        if (!IsBusy || queued == SkillType.Punch && PunchIsHeld) FollowUp();

        if (!view.HasControl) return;
        if (punch.WasPressedThisFrame()) TryUse(SkillType.Punch);
        else if (kick.WasPressedThisFrame()) TryUse(SkillType.Kick);
        else if (palm.WasPressedThisFrame()) TryUse(SkillType.Palm);
    }

    // Time left in the current clip. It plays faster after the freeze on contact.
    float ClipTimeLeft => (busyUntil - Time.time) * animator.speed;

    // The arm of the last punch is still straight, so the next punch can take over from there.
    bool PunchIsHeld
    {
        get
        {
            if (punchedWith == Side.None || !IsBusy || pendingImpact.HasValue || animator.speed == 0f) return false;
            float sinceImpact = SkillLength - ClipTimeLeft - TimeToImpact;
            return sinceImpact >= PunchHeldFrom && sinceImpact <= PunchHeldUntil;
        }
    }

    // Between skills: start a queued one, or let the combo end.
    void FollowUp()
    {
        if (queued.HasValue)
        {
            TryUse(queued.Value);
            return;
        }

        bool comboOver = Time.time >= busyUntil + comboTime;
        if (comboOver) punchedWith = Side.None;
        if (kickedWith == Side.None) return;

        // The kicking foot is still in front: walk off, or step back into the guard.
        if (animator.GetBool(MovingId))
        {
            kickedWith = Side.None;
            animator.CrossFadeInFixedTime("Walk", 0.2f);
        }
        else if (comboOver)
        {
            string state = kickedWith == Side.Right ? "KickResetRight" : "KickResetLeft";
            kickedWith = Side.None;
            resetUntil = Time.time + FindClip(state).length;
            animator.CrossFadeInFixedTime(state, blendTime, 0, 0f);
        }
    }

    /// <summary>
    /// Starts a skill unless another one is still playing. A punch pressed during a punch, or a kick pressed after a kick
    /// has hit, is queued. A punch in the last moments of a kick starts right away.
    /// </summary>
    public bool TryUse(SkillType skill)
    {
        bool lateInKick = kickedWith != Side.None && busyUntil - Time.time <= PunchFromKickTime;
        bool nextInCombo = queued == SkillType.Punch && skill == SkillType.Punch && PunchIsHeld;
        if (IsBusy && !nextInCombo && !(skill == SkillType.Punch && lateInKick))
        {
            if (skill == SkillType.Punch && punchedWith != Side.None) queued = skill;
            if (skill == SkillType.Kick && kickedWith != Side.None && !pendingImpact.HasValue) queued = skill;
            return false;
        }

        string state = PickState(skill);
        punchState = skill == SkillType.Punch ? state : null;
        queued = null;
        resetUntil = 0f;
        if (pendingImpact.HasValue) Land(pendingImpact.Value);
        AnimationClip clip = FindClip(state);
        SkillLength = clip.length;
        busyUntil = Time.time + clip.length - StartOffset;
        TimeToImpact = clip.events.Length > 0 ? clip.events[0].time : 0f;
        impactDeadline = Time.time + TimeToImpact - StartOffset + 0.1f;
        EndHitStop();
        pendingImpact = skill;
        animator.CrossFadeInFixedTime(state, blendTime, 0, StartOffset);
        SkillStarted?.Invoke(skill);
        return true;
    }

    // Chooses the clip that continues from the last strike, and remembers which side it uses.
    string PickState(SkillType skill)
    {
        Side lastKick = kickedWith, lastPunch = punchedWith;
        KeepsGround = skill == SkillType.Punch && PunchIsHeld;
        kickedWith = punchedWith = Side.None;
        StartOffset = 0f;

        if (skill == SkillType.Kick)
        {
            kickedWith = lastKick == Side.Right ? Side.Left : Side.Right;
            kickState = lastKick == Side.None ? "Kick" : "Kick" + kickedWith;
            return kickState;
        }
        if (skill != SkillType.Punch) return skill.ToString();

        if (lastKick == Side.None)
        {
            punchedWith = lastPunch == Side.Right ? Side.Left : Side.Right;
            if (!KeepsGround) return punchedWith == Side.Left ? "PunchLeft" : "Punch";
            if (punchedWith == Side.Right) return "PunchComboRight";
            // After a left kick the rear foot stands further forward.
            return punchState == "PunchFromKickLeft" || punchState == "PunchFromLandingLeft" ? "PunchComboLeftFromKick" : "PunchComboLeft";
        }

        // The kicking foot becomes the front foot, so the fist on the other side strikes.
        punchedWith = lastKick == Side.Right ? Side.Left : Side.Right;
        float elapsed = PunchFromKickTime - ClipTimeLeft;
        if (elapsed >= KickFootDownTime) return "PunchFromLanding" + lastKick;
        StartOffset = Mathf.Max(0f, elapsed);
        return "PunchFrom" + kickState;
    }

    // Called by the impact event inside each skill's animation clip.
    void OnSkillImpact(int skill)
    {
        if (pendingImpact == (SkillType)skill) Land((SkillType)skill);
    }

    void Land(SkillType skill)
    {
        pendingImpact = null;
        SkillImpact?.Invoke(skill);
    }

    /// <summary>
    /// Freezes the strike for a moment on contact, then plays the rest a little faster so the skill takes no longer overall.
    /// </summary>
    public void HitStop(float duration)
    {
        float remaining = busyUntil - Time.time;
        duration = Mathf.Min(duration, remaining * 0.5f);
        if (duration <= 0f) return;
        EndHitStop();
        hitStop = StartCoroutine(Freeze(duration, remaining));
    }

    IEnumerator Freeze(float duration, float remaining)
    {
        animator.speed = 0f;
        yield return new WaitForSeconds(duration);
        animator.speed = remaining / (remaining - duration);
        yield return new WaitForSeconds(remaining - duration);
        animator.speed = 1f;
        hitStop = null;
    }

    void EndHitStop()
    {
        if (hitStop != null) StopCoroutine(hitStop);
        hitStop = null;
        animator.speed = 1f;
    }

    AnimationClip FindClip(string clipName)
    {
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            if (clip.name == clipName) return clip;
        throw new InvalidOperationException($"No animation clip named '{clipName}'.");
    }
}
