using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows the player's total ki, and for a moment how much damage the last strike did.</summary>
public class KiDisplay : MonoBehaviour
{
    [SerializeField] Ki ki;
    [SerializeField] SkillHits hits;
    [SerializeField] Text amount;
    [SerializeField] Text damage;
    [Tooltip("Seconds the damage of a strike stays, including the fade.")]
    [SerializeField] float damageTime = 1.1f;
    [SerializeField] Color normalColor = Color.white;
    [SerializeField] Color glancingColor = new Color(0.75f, 0.75f, 0.75f);
    [SerializeField] Color criticalColor = new Color(1f, 0.78f, 0.25f);

    float shownAt = float.NegativeInfinity;

    void OnEnable()
    {
        ki.Changed += Refresh;
        hits.Landed += OnLanded;
        Refresh();
    }

    void OnDisable()
    {
        ki.Changed -= Refresh;
        hits.Landed -= OnLanded;
    }

    void Refresh() => amount.text = $"Ki   {Ki.Describe(ki.Years)}";

    void OnLanded(SkillType skill, float dealt, HitQuality quality)
    {
        damage.text = quality switch
        {
            HitQuality.Critical => $"{dealt:N0}\nCritical",
            HitQuality.Glancing => $"{dealt:N0}\nGlancing",
            _ => $"{dealt:N0}"
        };
        damage.color = quality switch
        {
            HitQuality.Critical => criticalColor,
            HitQuality.Glancing => glancingColor,
            _ => normalColor
        };
        shownAt = Time.time;
    }

    void Update()
    {
        Color color = damage.color;
        color.a = Mathf.Clamp01(2f * (1f - (Time.time - shownAt) / damageTime));
        if (damage.color.a != color.a) damage.color = color;
    }
}
