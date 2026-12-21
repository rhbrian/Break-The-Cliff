using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows the aura while a skill is being used, and impact lines when it lands,
/// both in the color of that skill's level.
/// </summary>
[RequireComponent(typeof(PlayerSkills), typeof(SkillLevels))]
public class SkillEffects : MonoBehaviour
{
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int StrengthId = Shader.PropertyToID("_Strength");
    static readonly int WidthId = Shader.PropertyToID("_Width");
    static readonly int SeedId = Shader.PropertyToID("_Seed");

    [SerializeField] Renderer aura;
    [SerializeField] Graphic impactLines;

    [Header("Aura")]
    [SerializeField] float auraFadeIn = 0.1f;
    [SerializeField] float auraFadeOut = 0.25f;
    [Tooltip("Thickness of the aura at level 1, and how much each level adds (meters).")]
    [SerializeField] float auraWidth = 0.014f;
    [SerializeField] float auraWidthPerLevel = 0.003f;

    [Header("Impact lines")]
    [SerializeField] float linesFadeOut = 0.4f;

    PlayerSkills skills;
    SkillLevels levels;
    Material auraMaterial;
    Material linesMaterial;
    float auraStrength;
    float linesStrength;

    void Awake()
    {
        skills = GetComponent<PlayerSkills>();
        levels = GetComponent<SkillLevels>();
        auraMaterial = aura.material;
        linesMaterial = impactLines.material = new Material(impactLines.material);
        aura.enabled = false;
        impactLines.enabled = false;
    }

    void OnEnable()
    {
        skills.SkillStarted += OnSkillStarted;
        skills.SkillImpact += OnSkillImpact;
    }

    void OnDisable()
    {
        skills.SkillStarted -= OnSkillStarted;
        skills.SkillImpact -= OnSkillImpact;
        auraStrength = linesStrength = 0f;
        aura.enabled = false;
        if (impactLines != null) impactLines.enabled = false;
    }

    void OnDestroy()
    {
        Destroy(auraMaterial);
        Destroy(linesMaterial);
    }

    void OnSkillStarted(SkillType skill)
    {
        auraMaterial.SetColor(ColorId, levels.ColorOf(skill));
        auraMaterial.SetFloat(WidthId, auraWidth + auraWidthPerLevel * (levels.LevelOf(skill) - 1));
    }

    void OnSkillImpact(SkillType skill)
    {
        linesMaterial.SetColor(ColorId, levels.ColorOf(skill));
        linesMaterial.SetFloat(SeedId, Random.Range(0f, 100f));
        linesStrength = 1f;
    }

    void Update()
    {
        float target = skills.IsBusy ? 1f : 0f;
        auraStrength = Mathf.MoveTowards(auraStrength, target, Time.deltaTime / (target > 0f ? auraFadeIn : auraFadeOut));
        aura.enabled = auraStrength > 0f;
        auraMaterial.SetFloat(StrengthId, auraStrength);

        linesMaterial.SetFloat(StrengthId, linesStrength);
        impactLines.enabled = linesStrength > 0f;
        linesStrength = Mathf.MoveTowards(linesStrength, 0f, Time.deltaTime / linesFadeOut);
    }
}
