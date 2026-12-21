using System;
using UnityEngine;

/// <summary>
/// When a skill lands, damages the breakable object in front of the player and raises that skill's mastery.
/// </summary>
[RequireComponent(typeof(PlayerSkills), typeof(SkillLevels))]
public class SkillHits : MonoBehaviour
{
    [Serializable]
    public class Strike
    {
        public float damage = 30f;
        [Tooltip("How far in front of the player the strike reaches (meters).")]
        public float reach = 1f;
        [Tooltip("Height of the strike above the ground (meters).")]
        public float height = 1.4f;
        [Tooltip("Thickness of the strike (meters).")]
        public float radius = 0.1f;
        [Tooltip("Speed given to the pieces when this strike breaks something (m/s).")]
        public float pushSpeed = 4f;
    }

    [SerializeField] Strike punch = new Strike { damage = 30f, reach = 1f, height = 1.48f, radius = 0.08f, pushSpeed = 5f };
    [SerializeField] Strike kick = new Strike { damage = 40f, reach = 1.1f, height = 1.25f, radius = 0.12f, pushSpeed = 7f };
    [SerializeField] Strike palm = new Strike { damage = 50f, reach = 1.1f, height = 1.45f, radius = 0.2f, pushSpeed = 8f };

    PlayerSkills skills;
    SkillLevels levels;

    void Awake()
    {
        skills = GetComponent<PlayerSkills>();
        levels = GetComponent<SkillLevels>();
    }

    void OnEnable() => skills.SkillImpact += Hit;
    void OnDisable() => skills.SkillImpact -= Hit;

    void Hit(SkillType skill)
    {
        Strike strike = Get(skill);
        Vector3 origin = transform.position + Vector3.up * strike.height;
        if (!Physics.SphereCast(origin, strike.radius, transform.forward, out RaycastHit hit,
                strike.reach - strike.radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;

        Breakable target = hit.collider.GetComponentInParent<Breakable>();
        if (target == null || target.IsBroken) return;

        float damage = strike.damage * levels.DamageMultiplier(skill);
        levels.AddMastery(skill, damage); // before the hit, so the breaking strike counts too
        target.TakeHit(damage, hit.point, transform.forward, strike.pushSpeed);
    }

    Strike Get(SkillType skill) => skill switch
    {
        SkillType.Punch => punch,
        SkillType.Kick => kick,
        _ => palm
    };
}
