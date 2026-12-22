using System;
using UnityEngine;

/// <summary>
/// Lines the player up with the breakable object in front of them when a skill starts,
/// then damages it when the skill lands. Ki sets how hard it hits, and practice how well it lands.
/// </summary>
[RequireComponent(typeof(PlayerSkills), typeof(SkillLevels), typeof(PlayerMovement)), RequireComponent(typeof(Ki))]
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
        [Tooltip("Height of the strike above the ground (meters).")]
        public float height = 1.4f;
        [Tooltip("Thickness of the strike (meters).")]
        public float radius = 0.1f;
        [Tooltip("Speed given to the pieces when this strike breaks something (m/s).")]
        public float pushSpeed = 4f;
        [Tooltip("Radius of the dent it leaves without any ki (meters).")]
        public float dentRadius = 0.08f;
        [Tooltip("Depth of that dent (meters).")]
        public float dentDepth = 0.04f;
    }

    [SerializeField] Strike punch = new Strike { damage = 30f, reach = 1.65f, contactDistance = 0.75f, step = 0.523f, height = 1.42f, radius = 0.08f, pushSpeed = 5f, dentRadius = 0.075f, dentDepth = 0.04f };
    [SerializeField] Strike kick = new Strike { damage = 40f, reach = 1.5f, contactDistance = 1.265f, height = 1.23f, radius = 0.12f, pushSpeed = 7f, dentRadius = 0.12f, dentDepth = 0.055f };
    [SerializeField] Strike palm = new Strike { damage = 50f, reach = 1.65f, contactDistance = 0.85f, step = 0.416f, lunge = true, height = 1.35f, radius = 0.2f, pushSpeed = 8f, dentRadius = 0.19f, dentDepth = 0.035f };

    [Tooltip("How much bigger dents get each time ki doubles the power.")]
    [SerializeField] float dentPerDoubling = 0.18f;

    [Header("Hit stop")]
    [Tooltip("Seconds the strike freezes on contact, how much each doubling of the power adds, and a critical hit.")]
    [SerializeField] float hitStop = 0.05f;
    [SerializeField] float hitStopPerDoubling = 0.01f;
    [SerializeField] float criticalHitStop = 0.05f;

    /// <summary>Raised when a strike lands but is too weak to do any damage.</summary>
    public event Action<SkillType> TooWeak;

    /// <summary>Raised when a strike does damage, with the amount and how well it landed.</summary>
    public event Action<SkillType, float, HitQuality> Landed;

    /// <summary>The last object that took damage.</summary>
    public Breakable LastTarget { get; private set; }

    PlayerSkills skills;
    SkillLevels levels;
    Ki ki;
    PlayerMovement movement;

    void Awake()
    {
        skills = GetComponent<PlayerSkills>();
        levels = GetComponent<SkillLevels>();
        ki = GetComponent<Ki>();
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
        float step = skills.KeepsGround ? 0f : strike.step;
        if (FindTarget(strike, out RaycastHit hit) != null)
            step = Vector3.Dot(hit.point - transform.position, transform.forward) - strike.contactDistance;
        movement.StepIn(transform.forward * step, skills.TimeToImpact, skills.SkillLength, strike.lunge,
            skills.StartOffset, skills.BlendTime);
    }

    void Hit(SkillType skill)
    {
        Strike strike = Get(skill);
        Breakable target = FindTarget(strike, out RaycastHit hit);
        if (target == null) return;
        if (!target.CanBeHit)
        {
            skills.HitStop(hitStop);
            return;
        }

        float fullDamage = strike.damage * ki.Power;
        HitQuality quality = levels.QualityOf(skill, UnityEngine.Random.value);
        levels.AddPractice(skill); // a strike that does nothing is still practice
        if (fullDamage < target.MinDamage) // luck makes no difference here
        {
            skills.HitStop(hitStop);
            TooWeak?.Invoke(skill);
            return;
        }

        LastTarget = target;
        float damage = fullDamage * levels.DamageOf(quality);
        float dentScale = 1f + dentPerDoubling * ki.Doublings;
        Landed?.Invoke(skill, damage, quality);
        target.TakeHit(damage, hit.point, transform.forward, strike.pushSpeed, strike.dentRadius * dentScale, strike.dentDepth * dentScale);
        skills.HitStop(hitStop + hitStopPerDoubling * ki.Doublings + (quality == HitQuality.Critical ? criticalHitStop : 0f));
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
