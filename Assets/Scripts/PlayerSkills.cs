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
/// Plays the three skills from player input, one at a time, from two mirrored stances.
/// The clips are made for the left-forward stance. In the right-forward stance the same clips play mirrored,
/// from Animator states with the same name plus "Mirror".
/// A kick lands on the kicking foot and so changes the stance, and so does a punch after a punch, which steps through
/// with the rear foot. The next skill starts from that stance. When none follows, the player steps back to left forward.
/// Skills with more practice play faster.
/// </summary>
[RequireComponent(typeof(Animator), typeof(FirstPersonLook), typeof(SkillLevels))]
public class PlayerSkills : MonoBehaviour
{
    [SerializeField] InputAction punch = new InputAction("Punch", InputActionType.Button, "<Mouse>/leftButton");
    [SerializeField] InputAction kick = new InputAction("Kick", InputActionType.Button, "<Mouse>/rightButton");
    [Tooltip("Has no key for now: Space is for jumping.")]
    [SerializeField] InputAction palm = new InputAction("Palm", InputActionType.Button);
    [Tooltip("Seconds to blend from the guard stance into a skill.")]
    [SerializeField] float blendTime = 0.05f;
    [Tooltip("Seconds after a skill ends in which the next one continues from the same stance.")]
    [SerializeField] float comboTime = 0.5f;

    // Matches the PunchFromKickLeft clip: it starts this long before the end of the kick, with the foot still in the air...
    const float PunchFromKickTime = 0.25f;
    // ...and the foot touches down this long after it starts.
    const float KickFootDownTime = 5f / 30f;

    // The PunchCombo clips start while the last punch is still held out, this long after its impact.
    const float PunchHeldFrom = 2f / 30f;
    const float PunchHeldUntil = 4.5f / 30f;

    static readonly int MovingId = Animator.StringToHash("Moving");

    /// <summary>Raised when a skill begins (for the wind lines and lining up the strike).</summary>
    public event Action<SkillType> SkillStarted;

    /// <summary>Raised on the frame the strike lands (for hits and breaking).</summary>
    public event Action<SkillType> SkillImpact;

    public bool IsBusy => Time.time < busyUntil;

    /// <summary>True when the right foot and hand lead, false when the left ones do.</summary>
    public bool RightForward { get; private set; }

    /// <summary>True when the current punch or kick is done with the right hand or foot.</summary>
    public bool StrikesWithRight { get; private set; }

    /// <summary>True during a skill, and until the player is back in the left-forward guard.</summary>
    public bool OutOfGuard => IsBusy || landed || RightForward || Time.time < resetUntil;

    /// <summary>Seconds from the start of the current skill's clip until it lands, at the speed it plays.</summary>
    public float TimeToImpact => clipImpact / speed;

    /// <summary>Seconds of the current skill's clip that were skipped, to join it to the kick before it.</summary>
    public float StartOffset => clipOffset / speed;

    /// <summary>True for a punch that follows another one without stepping back in between.</summary>
    public bool KeepsGround { get; private set; }

    public float BlendTime => blendTime;

    /// <summary>Length of the current skill in seconds, at the speed it plays.</summary>
    public float SkillLength => clipLength / speed;

    Animator animator;
    FirstPersonLook view;
    SkillLevels levels;
    float speed = 1f; // of the current skill
    float clipLength, clipImpact, clipOffset; // in seconds of the clip, whatever its speed
    float busyUntil;
    float impactDeadline;
    Coroutine hitStop;
    SkillType? pendingImpact;
    SkillType? last; // the latest skill, while another one can continue from it
    string lastClip;
    bool landed; // the kicking foot is still where it came down
    SkillType? queued;
    float resetUntil;

    void Awake()
    {
        animator = GetComponent<Animator>();
        view = GetComponent<FirstPersonLook>();
        levels = GetComponent<SkillLevels>();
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

        if (!IsBusy && hitStop == null) animator.speed = 1f;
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
            if (last != SkillType.Punch || !IsBusy || pendingImpact.HasValue || animator.speed == 0f) return false;
            float sinceImpact = clipLength - ClipTimeLeft - clipImpact;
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
        if (comboOver) last = null;
        if (!landed && !RightForward) return;

        // Still in the other stance, or where a kick landed: walk off, or step back into the guard.
        if (animator.GetBool(MovingId))
        {
            EndStance();
            animator.CrossFadeInFixedTime("Walk", 0.2f);
        }
        else if (comboOver)
        {
            string clip = !landed ? "StanceReset" : RightForward ? "KickResetRight" : "KickResetLeft";
            EndStance();
            resetUntil = Time.time + FindClip(clip).length;
            animator.CrossFadeInFixedTime(clip, blendTime, 0, 0f);
        }
    }

    void EndStance()
    {
        landed = RightForward = false;
        last = null;
    }

    /// <summary>
    /// Starts a skill unless another one is still playing. A punch pressed during a punch, or a kick pressed after a kick
    /// has hit, is queued. A punch in the last moments of a kick starts right away.
    /// </summary>
    public bool TryUse(SkillType skill)
    {
        bool lateInKick = last == SkillType.Kick && (busyUntil - Time.time) * speed <= PunchFromKickTime;
        bool nextInCombo = queued == SkillType.Punch && skill == SkillType.Punch && PunchIsHeld;
        if (IsBusy && !nextInCombo && !(skill == SkillType.Punch && lateInKick))
        {
            if (skill == SkillType.Punch && last == SkillType.Punch) queued = skill;
            if (skill == SkillType.Kick && last == SkillType.Kick && !pendingImpact.HasValue) queued = skill;
            return false;
        }

        bool mirrored = RightForward; // the stance the skill starts from
        lastClip = PickClip(skill);
        StrikesWithRight = lastClip.Contains("Left") == mirrored; // the clip's own side, swapped when it is mirrored
        last = skill;
        queued = null;
        resetUntil = 0f;
        if (pendingImpact.HasValue) Land(pendingImpact.Value);
        AnimationClip clip = FindClip(lastClip);
        speed = levels.SpeedOf(skill);
        clipLength = clip.length;
        clipImpact = clip.events.Length > 0 ? clip.events[0].time : 0f;
        busyUntil = Time.time + SkillLength - StartOffset;
        impactDeadline = Time.time + TimeToImpact - StartOffset + 0.1f;
        EndHitStop();
        animator.speed = speed;
        pendingImpact = skill;
        animator.CrossFadeInFixedTime(mirrored ? lastClip + "Mirror" : lastClip, blendTime, 0, clipOffset);
        SkillStarted?.Invoke(skill);
        return true;
    }

    // Chooses the clip that continues from the last skill, and changes the stance if the skill does.
    // The names are those of the left-forward versions: there, the left hand strikes after stepping through.
    string PickClip(SkillType skill)
    {
        bool fromLanding = landed;
        KeepsGround = skill == SkillType.Punch && PunchIsHeld;
        landed = skill == SkillType.Kick;
        clipOffset = 0f;

        if (skill == SkillType.Kick)
        {
            RightForward = !RightForward;
            return fromLanding ? "KickRight" : "Kick";
        }
        if (skill == SkillType.Palm) return fromLanding ? "PalmFromLanding" : "Palm";

        if (fromLanding)
        {
            // The kick's step down is the step into the punch.
            float elapsed = PunchFromKickTime - ClipTimeLeft;
            if (elapsed >= KickFootDownTime) return "PunchFromLandingLeft";
            clipOffset = Mathf.Max(0f, elapsed);
            return "PunchFromKickLeft";
        }
        if (last != SkillType.Punch) return "Punch";

        // The rear foot steps through to the front, and the hand that is now at the back strikes.
        RightForward = !RightForward;
        if (!KeepsGround) return "PunchLeft";
        // The first punch leaves the rear foot further back than the others do.
        return lastClip == "Punch" ? "PunchComboLeft" : "PunchComboLeftFromKick";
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
        animator.speed = speed * remaining / (remaining - duration);
        yield return new WaitForSeconds(remaining - duration);
        animator.speed = speed;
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
