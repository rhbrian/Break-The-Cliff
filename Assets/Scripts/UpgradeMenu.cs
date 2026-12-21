using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Lets the player pick one skill to upgrade, by clicking or with the 1, 2 and 3 keys.</summary>
public class UpgradeMenu : MonoBehaviour
{
    static readonly string[] SkillNames = { "Straight Punch", "Front Kick", "Force Palm" };

    [SerializeField] GameObject panel;
    [Tooltip("One button per skill, in the order punch, kick, palm.")]
    [SerializeField] Button[] buttons;
    [SerializeField] Text[] labels;
    [Tooltip("Shows the color the skill will have after the upgrade.")]
    [SerializeField] Graphic[] colorBars;

    SkillLevels levels;
    Action<SkillType> onChosen;

    public bool IsOpen => panel.activeSelf;

    void Awake()
    {
        panel.SetActive(false);
        for (int i = 0; i < buttons.Length; i++)
        {
            var skill = (SkillType)i;
            buttons[i].onClick.AddListener(() => Choose(skill));
        }
    }

    public void Open(SkillLevels skillLevels, Action<SkillType> chosen)
    {
        levels = skillLevels;
        onChosen = chosen;
        for (int i = 0; i < buttons.Length; i++)
        {
            var skill = (SkillType)i;
            int level = levels.LevelOf(skill);
            bool canUpgrade = levels.CanUpgrade(skill);
            buttons[i].interactable = canUpgrade;
            labels[i].text = $"[{i + 1}]  {SkillNames[i]}\n" + (canUpgrade ? $"Level {level} > {level + 1}" : $"Level {level} (max)");
            colorBars[i].color = levels.ColorOfLevel(level + 1);
        }
        panel.SetActive(true);
    }

    public void Choose(SkillType skill)
    {
        if (!IsOpen || !levels.CanUpgrade(skill)) return;
        panel.SetActive(false);
        onChosen?.Invoke(skill);
    }

    void Update()
    {
        if (!IsOpen || Keyboard.current == null) return;
        if (Keyboard.current.digit1Key.wasPressedThisFrame) Choose(SkillType.Punch);
        else if (Keyboard.current.digit2Key.wasPressedThisFrame) Choose(SkillType.Kick);
        else if (Keyboard.current.digit3Key.wasPressedThisFrame) Choose(SkillType.Palm);
    }
}
