using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows the skills and their practice while the player meditates.</summary>
public class MeditationMenu : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public Graphic picture;
        [Tooltip("Practice, in the color of the next level.")]
        public Image ring;
        public Text title;
        public Text status;
    }

    [SerializeField] CanvasGroup panel;
    [Tooltip("One entry per skill, in the order punch, kick, palm.")]
    [SerializeField] Entry[] entries;
    [SerializeField] float fadeTime = 0.25f;

    public bool IsOpen { get; private set; }

    void Awake()
    {
        panel.alpha = 0f;
        panel.gameObject.SetActive(false);
    }

    public void Open(SkillLevels levels)
    {
        IsOpen = true;
        panel.gameObject.SetActive(true);
        for (int i = 0; i < entries.Length; i++)
        {
            Entry entry = entries[i];
            var skill = (SkillType)i;
            entry.picture.color = levels.ColorOf(skill);
            entry.ring.color = levels.ColorOfLevel(levels.LevelOf(skill) + 1);
            entry.ring.fillAmount = levels.ProgressOf(skill);
            entry.title.text = $"{SkillLevels.NameOf(skill)}\nLevel {levels.LevelOf(skill)}";
            entry.status.text = levels.CanUpgrade(skill) ? $"Practice {levels.PracticeOf(skill)} / {levels.PracticeNeeded(skill)}" : "Mastered";
        }
    }

    public void Close() => IsOpen = false;

    void Update()
    {
        if (!panel.gameObject.activeSelf) return;
        panel.alpha = Mathf.MoveTowards(panel.alpha, IsOpen ? 1f : 0f, Time.deltaTime / fadeTime);
        if (!IsOpen && panel.alpha == 0f) panel.gameObject.SetActive(false);
    }
}
