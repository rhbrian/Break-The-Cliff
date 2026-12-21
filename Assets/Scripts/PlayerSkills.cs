using System;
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
/// </summary>
[RequireComponent(typeof(Animator), typeof(FirstPersonLook))]
public class PlayerSkills : MonoBehaviour
{
    [SerializeField] InputAction punch = new InputAction("Punch", InputActionType.Button, "<Mouse>/leftButton");
    [SerializeField] InputAction kick = new InputAction("Kick", InputActionType.Button, "<Mouse>/rightButton");
    [SerializeField] InputAction palm = new InputAction("Palm", InputActionType.Button, "<Keyboard>/space");
    [Tooltip("Seconds to blend from the guard stance into a skill.")]
    [SerializeField] float blendTime = 0.05f;

    /// <summary>Raised when a skill begins (for the aura and impact lines).</summary>
    public event Action<SkillType> SkillStarted;

    /// <summary>Raised on the frame the strike lands (for hits and breaking).</summary>
    public event Action<SkillType> SkillImpact;

    public bool IsBusy => Time.time < busyUntil;

    Animator animator;
    FirstPersonLook view;
    float busyUntil;
    float impactDeadline;
    SkillType? pendingImpact;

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
    }

    void Update()
    {
        // If a long frame made the Animator skip the impact event, land the hit anyway.
        if (pendingImpact.HasValue && Time.time >= impactDeadline) Land(pendingImpact.Value);

        if (!view.HasControl) return;
        if (punch.WasPressedThisFrame()) TryUse(SkillType.Punch);
        else if (kick.WasPressedThisFrame()) TryUse(SkillType.Kick);
        else if (palm.WasPressedThisFrame()) TryUse(SkillType.Palm);
    }

    /// <summary>Starts a skill unless another one is still playing.</summary>
    public bool TryUse(SkillType skill)
    {
        if (IsBusy) return false;
        string state = skill.ToString();
        if (pendingImpact.HasValue) Land(pendingImpact.Value);
        AnimationClip clip = FindClip(state);
        busyUntil = Time.time + clip.length;
        impactDeadline = Time.time + (clip.events.Length > 0 ? clip.events[0].time : 0f) + 0.1f;
        pendingImpact = skill;
        animator.CrossFadeInFixedTime(state, blendTime, 0, 0f);
        SkillStarted?.Invoke(skill);
        return true;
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

    AnimationClip FindClip(string clipName)
    {
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            if (clip.name == clipName) return clip;
        throw new InvalidOperationException($"No animation clip named '{clipName}'.");
    }
}
