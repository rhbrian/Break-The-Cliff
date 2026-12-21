using UnityEngine;

/// <summary>A line with a diamond that travels along it as the current object gets closer to breaking.</summary>
public class ProgressLine : MonoBehaviour
{
    [SerializeField] StageManager stages;
    [SerializeField] SkillHits hits;
    [Tooltip("Stretches from the left end of the line to the diamond.")]
    [SerializeField] RectTransform fill;
    [SerializeField] RectTransform diamond;
    [Tooltip("How quickly the diamond catches up. Higher is faster.")]
    [SerializeField] float speed = 9f;
    [Tooltip("Seconds the diamond rests at the end after an object breaks, before it starts over for the next one.")]
    [SerializeField] float restAtEnd = 0.6f;

    Breakable shown;
    float position;
    float restUntil;

    // The object the player is working on: one they have started breaking, or else the one for this stage.
    Breakable Target
    {
        get
        {
            Breakable last = hits.LastTarget;
            return last != null && !last.IsBroken && last.HealthFraction < 1f ? last : stages.Current;
        }
    }

    void Start()
    {
        shown = Target;
        Place(0f);
    }

    void Update()
    {
        Breakable target = Target;
        if (shown == null || !shown.IsBroken) shown = target;

        float next = Mathf.Lerp(position, 1f - shown.HealthFraction, 1f - Mathf.Exp(-speed * Time.deltaTime));
        if (Mathf.Abs(1f - shown.HealthFraction - next) < 0.002f) next = 1f - shown.HealthFraction;
        if (next == 1f && position < 1f) restUntil = Time.time + restAtEnd;
        Place(next);

        if (shown.IsBroken && shown != target && position == 1f && Time.time >= restUntil)
        {
            shown = target;
            Place(0f);
        }
    }

    void Place(float value)
    {
        position = value;
        fill.anchorMax = new Vector2(value, 1f);
        diamond.anchorMin = diamond.anchorMax = new Vector2(value, 0.5f);
    }
}
