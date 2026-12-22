using System;
using UnityEngine;

/// <summary>How well a strike landed.</summary>
public enum HitQuality
{
    Glancing,
    Full,
    Critical
}

/// <summary>
/// Tracks the practice of each skill. Every strike that lands on a breakable object counts, and with enough of them
/// the skill levels up. A higher level makes the skill faster and more precise. How hard it hits comes from <see cref="Ki"/>.
/// </summary>
public class SkillLevels : MonoBehaviour
{
    [Tooltip("Wind and impact-line color for each level, starting at level 1. The number of colors is the highest level.")]
    [SerializeField] Color[] levelColors =
    {
        new Color(1f, 1f, 1f),          // 1 white
        new Color(0.15f, 1f, 0.3f),     // 2 green
        new Color(0.1f, 0.4f, 1f),      // 3 blue
        new Color(0.6f, 0.15f, 1f),     // 4 purple
        new Color(1f, 0.1f, 0.08f),     // 5 red
        new Color(1f, 0.72f, 0.1f)      // 6 gold
    };
    [Tooltip("Strikes that have to land to go from each level to the next, starting with level 1 to 2.")]
    [SerializeField] int[] hitsToNextLevel = { 10, 25, 50, 100, 200 };

    [Header("At level 1 and at the highest level")]
    [Tooltip("Speed of the skill's animation.")]
    [SerializeField] Vector2 speed = new Vector2(1f, 1.3f);
    [Tooltip("Chance that a strike does more than full damage.")]
    [SerializeField] Vector2 criticalChance = new Vector2(0.05f, 0.3f);
    [Tooltip("Chance that a strike only glances off and does part of its damage.")]
    [SerializeField] Vector2 glancingChance = new Vector2(0.25f, 0f);

    [Header("Damage")]
    [SerializeField] float criticalDamage = 2f;
    [SerializeField] float glancingDamage = 0.6f;

    static readonly string[] SkillNames = { "Straight Punch", "Front Kick", "Force Palm" };

    /// <summary>Raised after a skill gains practice or a level.</summary>
    public event Action Changed;

    /// <summary>Raised after a skill reaches a new level.</summary>
    public event Action<SkillType, int> LeveledUp;

    readonly int[] levels = { 1, 1, 1 };
    readonly int[] practice = new int[3];

    public static string NameOf(SkillType skill) => SkillNames[(int)skill];
    public int MaxLevel => Mathf.Min(levelColors.Length, hitsToNextLevel.Length + 1);
    public int LevelOf(SkillType skill) => levels[(int)skill];
    public bool CanUpgrade(SkillType skill) => LevelOf(skill) < MaxLevel;
    public Color ColorOf(SkillType skill) => ColorOfLevel(LevelOf(skill));
    public Color ColorOfLevel(int level) => levelColors[Mathf.Clamp(level, 1, MaxLevel) - 1];

    public float SpeedOf(SkillType skill) => AtLevel(speed, skill);
    public float CriticalChanceOf(SkillType skill) => AtLevel(criticalChance, skill);
    public float GlancingChanceOf(SkillType skill) => AtLevel(glancingChance, skill);

    /// <summary>Strikes landed since the current level began.</summary>
    public int PracticeOf(SkillType skill) => practice[(int)skill];

    /// <summary>Strikes needed for the next level, or 0 at the highest level.</summary>
    public int PracticeNeeded(SkillType skill) => CanUpgrade(skill) ? hitsToNextLevel[LevelOf(skill) - 1] : 0;

    /// <summary>Progress to the next level, from 0 to 1. Always 1 at the highest level.</summary>
    public float ProgressOf(SkillType skill) => CanUpgrade(skill) ? PracticeOf(skill) / (float)PracticeNeeded(skill) : 1f;

    /// <summary>Decides how well a strike lands. Skills with more practice land better.</summary>
    /// <param name="roll">A random number from 0 to 1.</param>
    public HitQuality QualityOf(SkillType skill, float roll)
    {
        if (roll < CriticalChanceOf(skill)) return HitQuality.Critical;
        return roll > 1f - GlancingChanceOf(skill) ? HitQuality.Glancing : HitQuality.Full;
    }

    public float DamageOf(HitQuality quality) => quality switch
    {
        HitQuality.Critical => criticalDamage,
        HitQuality.Glancing => glancingDamage,
        _ => 1f
    };

    /// <summary>Counts a strike that landed, and levels the skill up when there have been enough.</summary>
    public void AddPractice(SkillType skill)
    {
        if (!CanUpgrade(skill)) return;
        int i = (int)skill;
        practice[i]++;
        bool leveledUp = practice[i] >= PracticeNeeded(skill);
        if (leveledUp)
        {
            levels[i]++;
            practice[i] = 0;
        }
        Changed?.Invoke();
        if (leveledUp) LeveledUp?.Invoke(skill, levels[i]);
    }

    float AtLevel(Vector2 range, SkillType skill) => Mathf.Lerp(range.x, range.y, (LevelOf(skill) - 1f) / Mathf.Max(1, MaxLevel - 1));
}
