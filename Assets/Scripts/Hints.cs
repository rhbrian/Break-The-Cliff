using UnityEngine;
using UnityEngine.UI;

/// <summary>A line of help: why a strike did nothing, when a skill levels up, and how to meditate.</summary>
public class Hints : MonoBehaviour
{
    [SerializeField] Text label;
    [SerializeField] SkillHits hits;
    [SerializeField] SkillLevels levels;
    [SerializeField] Meditation meditation;
    [Tooltip("Seconds a message about a skill stays.")]
    [SerializeField] float messageTime = 2.5f;

    string message;
    float messageUntil;

    void OnEnable()
    {
        hits.TooWeak += OnTooWeak;
        levels.LeveledUp += OnLeveledUp;
    }

    void OnDisable()
    {
        hits.TooWeak -= OnTooWeak;
        levels.LeveledUp -= OnLeveledUp;
    }

    void OnTooWeak(SkillType skill) => Show($"{SkillLevels.NameOf(skill)} is too weak for this. You need more ki.");

    void OnLeveledUp(SkillType skill, int level) => Show($"{SkillLevels.NameOf(skill)} reached level {level}. It is faster and more precise.");

    void Show(string text)
    {
        message = text;
        messageUntil = Time.time + messageTime;
    }

    void Update()
    {
        string text = "";
        if (!meditation.IsMeditating)
        {
            if (Time.time < messageUntil) text = message;
            else if (meditation.InReach) text = "Press E to meditate";
        }
        if (label.text != text) label.text = text;
    }
}
