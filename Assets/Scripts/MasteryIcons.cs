using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One round icon per skill, in the color of its level. The ring around it fills with practice, in the color of the next level.
/// </summary>
public class MasteryIcons : MonoBehaviour
{
    [Serializable]
    public class Icon
    {
        public Graphic picture;
        [Tooltip("Radial image that fills up as the skill is practiced.")]
        public Image ring;
        public Text level;
    }

    [SerializeField] SkillLevels levels;
    [Tooltip("One icon per skill, in the order punch, kick, palm.")]
    [SerializeField] Icon[] icons;
    [Tooltip("How quickly a ring catches up. Higher is faster.")]
    [SerializeField] float speed = 9f;

    void OnEnable()
    {
        levels.Changed += Refresh;
        Refresh();
    }

    void OnDisable() => levels.Changed -= Refresh;

    void Refresh()
    {
        for (int i = 0; i < icons.Length; i++)
        {
            var skill = (SkillType)i;
            icons[i].picture.color = levels.ColorOf(skill);
            icons[i].level.text = levels.LevelOf(skill).ToString();
            if (levels.PracticeOf(skill) == 0) icons[i].ring.fillAmount = 0f; // start over after a level up
        }
    }

    void Update()
    {
        for (int i = 0; i < icons.Length; i++)
        {
            var skill = (SkillType)i;
            float progress = levels.ProgressOf(skill);
            Image ring = icons[i].ring;
            ring.fillAmount = Mathf.MoveTowards(Mathf.Lerp(ring.fillAmount, progress, 1f - Mathf.Exp(-speed * Time.deltaTime)), progress, 0.001f);
            ring.color = levels.ColorOfLevel(levels.LevelOf(skill) + 1);
        }
    }
}
