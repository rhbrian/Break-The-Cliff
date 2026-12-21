using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows each skill's level as a segmented bar, in the color of that level.</summary>
public class MasteryBars : MonoBehaviour
{
    [Serializable]
    public class Bar
    {
        public Text label;
        [Tooltip("One segment per level, from left to right.")]
        public Graphic[] segments;
    }

    [SerializeField] SkillLevels levels;
    [Tooltip("One bar per skill, in the order punch, kick, palm.")]
    [SerializeField] Bar[] bars;
    [SerializeField] Color emptyColor = new Color(1f, 1f, 1f, 0.15f);

    void OnEnable()
    {
        levels.Changed += Refresh;
        Refresh();
    }

    void OnDisable() => levels.Changed -= Refresh;

    void Refresh()
    {
        for (int i = 0; i < bars.Length; i++)
        {
            var skill = (SkillType)i;
            int level = levels.LevelOf(skill);
            bars[i].label.text = $"{SkillLevels.NameOf(skill)}   Lv {level}" + (levels.CanUpgrade(skill) ? "" : " (max)");
            for (int s = 0; s < bars[i].segments.Length; s++)
                bars[i].segments[s].color = s < level ? levels.ColorOf(skill) : emptyColor;
        }
    }
}
