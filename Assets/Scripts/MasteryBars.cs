using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows each skill's level and its progress to the next one, in the color of the current level.</summary>
public class MasteryBars : MonoBehaviour
{
    [Serializable]
    public class Bar
    {
        public Text label;
        public Text amount;
        [Tooltip("Stretches from the left edge of the bar as mastery grows.")]
        public Graphic fill;
    }

    [SerializeField] SkillLevels levels;
    [Tooltip("One bar per skill, in the order punch, kick, palm.")]
    [SerializeField] Bar[] bars;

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
            float needed = levels.MasteryNeeded(skill);
            float progress = needed > 0f ? levels.MasteryOf(skill) / needed : 1f;
            bars[i].label.text = $"{SkillLevels.NameOf(skill)}   Lv {levels.LevelOf(skill)}";
            bars[i].amount.text = needed <= 0f ? "MAX" : levels.IsReady(skill) ? "FULL" : $"{levels.MasteryOf(skill):0} / {needed:0}";
            bars[i].fill.color = levels.ColorOf(skill);
            bars[i].fill.rectTransform.anchorMax = new Vector2(progress, 1f);
        }
    }
}
