using System;
using UnityEngine;

/// <summary>Tracks the level of each skill, and the color and strength that come with it.</summary>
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
    [Tooltip("Extra damage per level. 0.5 means +50% of the base damage each level.")]
    [SerializeField] float damagePerLevel = 0.5f;

    static readonly string[] SkillNames = { "Straight Punch", "Front Kick", "Force Palm" };

    /// <summary>Raised after a skill gains a level.</summary>
    public event Action Changed;

    readonly int[] levels = { 1, 1, 1 };

    public static string NameOf(SkillType skill) => SkillNames[(int)skill];
    public int MaxLevel => levelColors.Length;
    public int LevelOf(SkillType skill) => levels[(int)skill];
    public bool CanUpgrade(SkillType skill) => LevelOf(skill) < MaxLevel;
    public bool CanUpgradeAny => Array.Exists(levels, level => level < MaxLevel);
    public Color ColorOf(SkillType skill) => ColorOfLevel(LevelOf(skill));
    public Color ColorOfLevel(int level) => levelColors[Mathf.Clamp(level, 1, MaxLevel) - 1];
    public float DamageMultiplier(SkillType skill) => 1f + damagePerLevel * (LevelOf(skill) - 1);

    public bool Upgrade(SkillType skill)
    {
        if (!CanUpgrade(skill)) return false;
        levels[(int)skill]++;
        Changed?.Invoke();
        return true;
    }
}
