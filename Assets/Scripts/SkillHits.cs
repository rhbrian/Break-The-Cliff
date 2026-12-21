using System;
using UnityEngine;

/// <summary>
/// Lines the player up with the breakable object in front of them when a skill starts,
/// then damages it when the skill lands and raises that skill's mastery.
/// </summary>
[RequireComponent(typeof(PlayerSkills), typeof(SkillLevels), typeof(PlayerMovement))]
public class SkillHits : MonoBehaviour
{
    [Serializable]
    public class Strike
    {
        public float damage = 30f;
        [Tooltip("How far in front of the player the strike reaches (meters).")]
        public float reach = 1f;
        [Tooltip("Distance from the player to the fist, foot or palm at the moment of impact (meters). The player steps in or back to match it.")]
        public float contactDistance = 0.75f;
        [Tooltip("How far the body travels when there is nothing to hit; matches the footwork in the clip (meters).")]
        public float step;
        [Tooltip("Keep speeding up until the strike lands, instead of finishing the step just before it.")]
        public bool lunge;
        [Tooltip("The same two distances for a punch that steps in with the landing foot of a kick (meters).")]
        public float contactDistanceFromKick;
        public float stepFromKick;
        [Tooltip("Height of the strike above the ground (meters).")]
        public float height = 1.4f;
        [Tooltip("Thickness of the strike (meters).")]
        public float radius = 0.1f;
        [Tooltip("Speed given to the pieces when this strike breaks something (m/s).")]
        public float pushSpeed = 4f;
    }

    [SerializeField] Strike punch = new Strike { damage = 30f, reach = 1.45f, contactDistance = 0.75f, step = 0.32f, contactDistanceFromKick = 0.87f, stepFromKick = 0.2f, height = 1.5f, radius = 0.08f, pushSpeed = 5f };
    [SerializeField] Strike kick = new Strike { damage = 40f, reach = 1.25f, contactDistance = 1.06f, height = 1.23f, radius = 0.12f, pushSpeed = 7f };
    [SerializeField] Strike palm = new Strike { damage = 50f, reach = 1.45f, contactDistance = 0.85f, step = 0.216f, lunge = true, height = 1.44f, radius = 0.2f, pushSpeed = 8f };

    [Header("Hit stop")]
    [Tooltip("Seconds the strike freezes on contact at level 1, and how much each level adds.")]
    [SerializeField] float hitStop = 0.05f;
    [SerializeField] float hitStopPerLevel = 0.01f;

    PlayerSkills skills;
    SkillLevels levels;
    PlayerMovement movement;

    void Awake()
    {
        skills = GetComponent<PlayerSkills>();
        levels = GetComponent<SkillLevels>();
        movement = GetComponent<PlayerMovement>();
    }

    void OnEnable()
    {
        skills.SkillStarted += LineUp;
        skills.SkillImpact += Hit;
    }

    void OnDisable()
    {
        skills.SkillStarted -= LineUp;
        skills.SkillImpact -= Hit;
    }

    void LineUp(SkillType skill)
    {
        Strike strike = Get(skill);
        float step = skills.FromKick ? strike.stepFromKick : strike.step;
        float contact = skills.FromKick ? strike.contactDistanceFromKick : strike.contactDistance;
        if (FindTarget(strike, out RaycastHit hit) != null)
            step = Vector3.Dot(hit.point - transform.position, transform.forward) - contact;
        movement.StepIn(transform.forward * step, skills.TimeToImpact, skills.SkillLength, strike.lunge,
            skills.StartOffset, skills.BlendTime);
    }

    void Hit(SkillType skill)
    {
        Strike strike = Get(skill);
        Breakable target = FindTarget(strike, out RaycastHit hit);
        if (target == null) return;

        float damage = strike.damage * levels.DamageMultiplier(skill);
        int level = levels.LevelOf(skill);
        levels.AddMastery(skill, damage); // before the hit, so the breaking strike counts too
        target.TakeHit(damage, hit.point, transform.forward, strike.pushSpeed);
        skills.HitStop(hitStop + hitStopPerLevel * (level - 1));
    }

    Breakable FindTarget(Strike strike, out RaycastHit hit)
    {
        Vector3 origin = transform.position + Vector3.up * strike.height;
        if (!Physics.SphereCast(origin, strike.radius, transform.forward, out hit,
                strike.reach - strike.radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return null;

        Breakable target = hit.collider.GetComponentInParent<Breakable>();
        return target != null && !target.IsBroken ? target : null;
    }

    Strike Get(SkillType skill) => skill switch
    {
        SkillType.Punch => punch,
        SkillType.Kick => kick,
        _ => palm
    };
}
