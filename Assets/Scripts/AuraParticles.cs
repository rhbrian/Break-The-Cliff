using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Streaks of aura drawn on the screen: they spiral in toward a point, or burst out of it.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class AuraParticles : MaskableGraphic
{
    struct Streak
    {
        public Vector2 center;
        public float angle, radius, spin, speed, age, life, size;
        public bool gathering;
        public Color color;
    }

    const int MaxStreaks = 260;
    readonly List<Streak> streaks = new List<Streak>();

    /// <summary>Adds a streak that is drawn into the point.</summary>
    public void Gather(Vector2 center, float fromRadius, Color tint)
    {
        if (streaks.Count >= MaxStreaks) return;
        float life = Random.Range(0.5f, 0.85f);
        streaks.Add(new Streak
        {
            center = center, angle = Random.Range(0f, Mathf.PI * 2f), radius = fromRadius * Random.Range(0.75f, 1.15f),
            spin = Random.Range(1.6f, 2.6f), life = life, size = Random.Range(3f, 7f), gathering = true, color = tint
        });
    }

    /// <summary>Throws streaks out of the point in all directions.</summary>
    public void Burst(Vector2 center, float fromRadius, int count, Color tint)
    {
        for (int i = 0; i < count && streaks.Count < MaxStreaks; i++)
            streaks.Add(new Streak
            {
                center = center, angle = (i + Random.value) / count * Mathf.PI * 2f, radius = fromRadius, spin = Random.Range(0.1f, 0.5f),
                speed = Random.Range(320f, 900f), life = Random.Range(0.5f, 1f), size = Random.Range(5f, 11f), color = tint
            });
    }

    public void Clear()
    {
        streaks.Clear();
        SetVerticesDirty();
    }

    void Update()
    {
        if (streaks.Count == 0) return;
        for (int i = streaks.Count - 1; i >= 0; i--)
        {
            Streak streak = streaks[i];
            streak.age += Time.deltaTime;
            if (streak.age >= streak.life) streaks.RemoveAt(i);
            else streaks[i] = streak;
        }
        SetVerticesDirty();
    }

    static Vector2 PointOf(Streak streak, float age)
    {
        float t = Mathf.Clamp01(age / streak.life);
        // Gathering streaks speed up on the way in; released ones slow down on the way out.
        float radius = streak.gathering ? streak.radius * (1f - t * t) : streak.radius + streak.speed * streak.life * (1f - (1f - t) * (1f - t)) * 0.5f;
        float angle = streak.angle + streak.spin * t * (streak.gathering ? 1f + t : 1f);
        return streak.center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        foreach (Streak streak in streaks)
        {
            Vector2 tip = PointOf(streak, streak.age), middle = PointOf(streak, streak.age - 0.035f), tail = PointOf(streak, streak.age - 0.13f);
            Vector2 along = tip - tail;
            if (along.sqrMagnitude < 0.01f) continue;
            float t = streak.age / streak.life;
            Color strong = streak.color, faint = streak.color;
            strong.a *= streak.gathering ? Mathf.Clamp01(t * 4f) : 1f - t;
            faint.a = 0f;
            Vector2 side = new Vector2(-along.y, along.x).normalized * (streak.size * 0.5f);
            int first = mesh.currentVertCount;
            mesh.AddVert(tip, strong, Vector2.zero);
            mesh.AddVert(middle + side, strong, Vector2.zero);
            mesh.AddVert(middle - side, strong, Vector2.zero);
            mesh.AddVert(tail, faint, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first + 1, first + 3, first + 2);
        }
    }
}
