using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Shows the skills while the player meditates. Holding the mouse on a skill whose ring is full gathers aura into it,
/// and when enough has gathered it bursts out and the skill levels up.
/// </summary>
public class MeditationMenu : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        [Tooltip("The round button. The mouse is held on it.")]
        public RectTransform button;
        public Graphic picture;
        [Tooltip("Mastery, in the color of the next level.")]
        public Image ring;
        [Tooltip("Outer ring that closes while the button is held.")]
        public Image charge;
        [Tooltip("Lights up behind the picture as aura gathers.")]
        public Graphic glow;
        [Tooltip("Ring that flies outward when the skill levels up.")]
        public Graphic wave;
        public Text title;
        public Text status;

        [NonSerialized] public float held, pop, spawn;
    }

    [SerializeField] CanvasGroup panel;
    [SerializeField] AuraParticles aura;
    [Tooltip("One entry per skill, in the order punch, kick, palm.")]
    [SerializeField] Entry[] entries;
    [Tooltip("Seconds to hold before a skill levels up.")]
    [SerializeField] float holdTime = 1.8f;
    [SerializeField] float fadeTime = 0.25f;
    [Tooltip("Seconds the burst lasts.")]
    [SerializeField] float burstTime = 0.7f;

    SkillLevels levels;
    int pressed = -1;

    public bool IsOpen { get; private set; }

    void Awake()
    {
        panel.alpha = 0f;
        panel.gameObject.SetActive(false);
    }

    public void Open(SkillLevels skillLevels)
    {
        levels = skillLevels;
        IsOpen = true;
        pressed = -1;
        foreach (Entry entry in entries) entry.held = entry.pop = entry.spawn = 0f;
        panel.gameObject.SetActive(true);
        Refresh();
    }

    public void Close()
    {
        IsOpen = false;
        pressed = -1;
    }

    void Update()
    {
        if (!panel.gameObject.activeSelf) return;
        panel.alpha = Mathf.MoveTowards(panel.alpha, IsOpen ? 1f : 0f, Time.deltaTime / fadeTime);
        if (!IsOpen && panel.alpha == 0f)
        {
            aura.Clear();
            panel.gameObject.SetActive(false);
            return;
        }

        Mouse mouse = Mouse.current;
        if (IsOpen && mouse != null)
        {
            if (mouse.leftButton.wasPressedThisFrame) pressed = EntryAt(mouse.position.ReadValue());
            else if (!mouse.leftButton.isPressed) pressed = -1;
            else if (pressed >= 0 && EntryAt(mouse.position.ReadValue()) != pressed) pressed = -1;
        }
        Tick(pressed, Time.deltaTime);
    }

    int EntryAt(Vector2 screenPoint)
    {
        for (int i = 0; i < entries.Length; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(entries[i].button, screenPoint, null)) return i;
        return -1;
    }

    /// <summary>Advances the menu one frame, with the given entry held down (-1 for none).</summary>
    public void Tick(int heldEntry, float deltaTime)
    {
        for (int i = 0; i < entries.Length; i++)
        {
            Entry entry = entries[i];
            var skill = (SkillType)i;
            bool gathering = i == heldEntry && IsOpen && levels.IsReady(skill);
            Color next = levels.ColorOfLevel(levels.LevelOf(skill) + 1);
            Vector2 center = aura.rectTransform.InverseTransformPoint(entry.button.position);
            float size = entry.button.rect.width * 0.5f;

            entry.held = gathering ? entry.held + deltaTime / holdTime : Mathf.MoveTowards(entry.held, 0f, deltaTime * 2.5f);
            if (gathering)
            {
                // Aura comes in faster and faster.
                entry.spawn += deltaTime * Mathf.Lerp(25f, 120f, entry.held);
                for (; entry.spawn >= 1f; entry.spawn--) aura.Gather(center, size * 2.6f, next);
            }
            if (entry.held >= 1f)
            {
                levels.LevelUp(skill);
                entry.held = 0f;
                entry.pop = 1f;
                pressed = -1; // hold again for another level
                aura.Burst(center, size * 0.8f, 90, next);
                Refresh();
            }
            entry.pop = Mathf.MoveTowards(entry.pop, 0f, deltaTime / burstTime);

            float tension = entry.held * entry.held;
            Vector2 tremble = UnityEngine.Random.insideUnitCircle * (tension * 5f);
            entry.picture.rectTransform.anchoredPosition = tremble;
            entry.button.localScale = Vector3.one * (1f + 0.1f * entry.held + 0.3f * entry.pop * entry.pop);
            entry.charge.fillAmount = entry.held;
            entry.charge.color = next;

            Color light = entry.pop > 0f ? levels.ColorOf(skill) : next;
            light.a = Mathf.Max(tension * 0.75f, entry.pop);
            entry.glow.color = light;

            Color wave = levels.ColorOf(skill);
            wave.a = entry.pop * entry.pop;
            entry.wave.color = wave;
            entry.wave.rectTransform.localScale = Vector3.one * Mathf.Lerp(3f, 1f, entry.pop * entry.pop);
        }
    }

    void Refresh()
    {
        for (int i = 0; i < entries.Length; i++)
        {
            Entry entry = entries[i];
            var skill = (SkillType)i;
            float needed = levels.MasteryNeeded(skill);
            entry.picture.color = levels.ColorOf(skill);
            entry.ring.color = levels.ColorOfLevel(levels.LevelOf(skill) + 1);
            entry.ring.fillAmount = needed > 0f ? levels.MasteryOf(skill) / needed : 1f;
            entry.title.text = $"{SkillLevels.NameOf(skill)}\nLevel {levels.LevelOf(skill)}";
            entry.status.text = needed <= 0f ? "Mastered" : levels.IsReady(skill) ? "Hold to level up" : $"Mastery {levels.MasteryOf(skill):0} / {needed:0}";
        }
    }
}
