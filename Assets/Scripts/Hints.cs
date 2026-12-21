using UnityEngine;
using UnityEngine.UI;

/// <summary>A line of help: why a strike did nothing, when to go and meditate, and how to start.</summary>
public class Hints : MonoBehaviour
{
    [SerializeField] Text label;
    [SerializeField] SkillHits hits;
    [SerializeField] SkillLevels levels;
    [SerializeField] Meditation meditation;
    [Tooltip("Seconds a message about a strike stays.")]
    [SerializeField] float messageTime = 2.5f;

    string message;
    float messageUntil;

    void OnEnable() => hits.TooWeak += OnTooWeak;
    void OnDisable() => hits.TooWeak -= OnTooWeak;

    void OnTooWeak(SkillType skill, int neededLevel)
    {
        message = $"{SkillLevels.NameOf(skill)} is too weak. It needs level {neededLevel}.";
        messageUntil = Time.time + messageTime;
    }

    void Update()
    {
        string text = "";
        if (!meditation.IsMeditating)
        {
            if (Time.time < messageUntil) text = message;
            else if (meditation.InReach) text = "Press E to meditate";
            else if (AnyReady()) text = "A skill is ready to level up. Return to the center of the pavilion.";
        }
        if (label.text != text) label.text = text;
    }

    bool AnyReady()
    {
        for (int i = 0; i < 3; i++)
            if (levels.IsReady((SkillType)i)) return true;
        return false;
    }
}
