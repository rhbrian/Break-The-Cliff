using System;
using UnityEngine;

/// <summary>
/// Tracks the mastery of each skill. Hitting breakable objects raises the mastery of the skill used,
/// by the damage it dealt, until its bar is full. Skills with a full bar level up when the object breaks.
/// Each level brings a new color and multiplies the damage.
/// </summary>
public class SkillLevels : MonoBehaviour
{
    [Tooltip("Aura and impact-line color for each level, starting at level 1. The number of colors is the highest level.")]
    [SerializeField] Color[] levelColors =
    {
        new Color(1f, 1f, 1f),          // 1 white
        new Color(0.15f, 1f, 0.3f),     // 2 green
        new Color(0.1f, 0.4f, 1f),      // 3 blue
        new Color(0.6f, 0.15f, 1f),     // 4 purple
        new Color(1f, 0.1f, 0.08f),     // 5 red
        new Color(1f, 0.72f, 0.1f)      // 6 gold
    };
    [Tooltip("Damage is multiplied by this at every level. 2 doubles it each time.")]
    [SerializeField] float damageGrowth = 2f;
    [Tooltip("Mastery gained for each point of damage.")]
    [SerializeField] float masteryPerDamage = 1f;
    [Tooltip("Mastery needed to go from each level to the next, starting with level 1 to 2.")]
    [SerializeField] float[] masteryToNextLevel = { 100f, 300f, 700f, 3000f, 6000f };

    static readonly string[] SkillNames = { "Straight Punch", "Front Kick", "Force Palm" };

    /// <summary>Raised after a skill gains mastery or a level.</summary>
    public event Action Changed;

    readonly int[] levels = { 1, 1, 1 };
    readonly float[] mastery = new float[3];

    public static string NameOf(SkillType skill) => SkillNames[(int)skill];
    public int MaxLevel => Mathf.Min(levelColors.Length, masteryToNextLevel.Length + 1);
    public int LevelOf(SkillType skill) => levels[(int)skill];
    public bool CanUpgrade(SkillType skill) => LevelOf(skill) < MaxLevel;
    public Color ColorOf(SkillType skill) => ColorOfLevel(LevelOf(skill));
    public Color ColorOfLevel(int level) => levelColors[Mathf.Clamp(level, 1, MaxLevel) - 1];
    public float DamageMultiplier(SkillType skill) => Mathf.Pow(damageGrowth, LevelOf(skill) - 1);

    /// <summary>Mastery gained since the current level began.</summary>
    public float MasteryOf(SkillType skill) => mastery[(int)skill];

    /// <summary>Mastery needed for the next level, or 0 at the highest level.</summary>
    public float MasteryNeeded(SkillType skill) => CanUpgrade(skill) ? masteryToNextLevel[LevelOf(skill) - 1] : 0f;

    /// <summary>True when the bar is full and the skill will level up as soon as the object breaks.</summary>
    public bool IsReady(SkillType skill) => CanUpgrade(skill) && MasteryOf(skill) >= MasteryNeeded(skill);

    /// <summary>Raises mastery by the damage of a hit, up to what the next level needs.</summary>
    public void AddMastery(SkillType skill, float damage)
    {
        if (!CanUpgrade(skill)) return;
        mastery[(int)skill] = Mathf.Min(mastery[(int)skill] + damage * masteryPerDamage, MasteryNeeded(skill));
        Changed?.Invoke();
    }

    /// <summary>Raises every skill with a full bar by one level. Called when an object breaks.</summary>
    public void LevelUpReadySkills()
    {
        for (int i = 0; i < levels.Length; i++)
        {
            if (!IsReady((SkillType)i)) continue;
            levels[i]++;
            mastery[i] = 0f;
        }
        Changed?.Invoke();
    }
}
