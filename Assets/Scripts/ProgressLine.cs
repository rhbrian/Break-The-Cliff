using UnityEngine;

/// <summary>A line with a diamond that travels along it as the current object gets closer to breaking.</summary>
public class ProgressLine : MonoBehaviour
{
    [SerializeField] StageManager stages;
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

    void Start()
    {
        shown = stages.Current;
        Place(0f);
    }

    void Update()
    {
        bool finished = shown != stages.Current; // it broke, and the next stage has begun
        float target = finished ? 1f : 1f - shown.HealthFraction;
        float next = Mathf.Lerp(position, target, 1f - Mathf.Exp(-speed * Time.deltaTime));
        if (Mathf.Abs(target - next) < 0.002f) next = target;
        if (next == 1f && position < 1f) restUntil = Time.time + restAtEnd;
        Place(next);

        if (finished && position == 1f && Time.time >= restUntil)
        {
            shown = stages.Current;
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
