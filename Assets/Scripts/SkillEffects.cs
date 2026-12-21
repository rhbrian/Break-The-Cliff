using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows impact lines when a skill lands, in the color of that skill's level.
/// </summary>
[RequireComponent(typeof(PlayerSkills), typeof(SkillLevels))]
public class SkillEffects : MonoBehaviour
{
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int StrengthId = Shader.PropertyToID("_Strength");
    static readonly int SeedId = Shader.PropertyToID("_Seed");

    [SerializeField] Graphic impactLines;

    [SerializeField] float linesFadeOut = 0.4f;

    PlayerSkills skills;
    SkillLevels levels;
    Material linesMaterial;
    float linesStrength;

    void Awake()
    {
        skills = GetComponent<PlayerSkills>();
        levels = GetComponent<SkillLevels>();
        linesMaterial = impactLines.material = new Material(impactLines.material);
        impactLines.enabled = false;
    }

    void OnEnable()
    {
        skills.SkillImpact += OnSkillImpact;
    }

    void OnDisable()
    {
        skills.SkillImpact -= OnSkillImpact;
        linesStrength = 0f;
        if (impactLines != null) impactLines.enabled = false;
    }

    void OnDestroy()
    {
        Destroy(linesMaterial);
    }

    void OnSkillImpact(SkillType skill)
    {
        linesMaterial.SetColor(ColorId, levels.ColorOf(skill));
        linesMaterial.SetFloat(SeedId, Random.Range(0f, 100f));
        linesStrength = 1f;
    }

    void Update()
    {
        linesMaterial.SetFloat(StrengthId, linesStrength);
        impactLines.enabled = linesStrength > 0f;
        linesStrength = Mathf.MoveTowards(linesStrength, 0f, Time.deltaTime / linesFadeOut);
    }
}
