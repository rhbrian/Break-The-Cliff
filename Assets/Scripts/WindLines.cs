using UnityEngine;

/// <summary>
/// Sheer bands of wind in the color of the skill's level. They wrap loosely around the striking limb, run along it and off
/// the hand or foot, and after the strike lands they peel away and fade.
/// </summary>
[DefaultExecutionOrder(100)] // after FirstPersonLook has placed the body and the camera for this frame
[RequireComponent(typeof(Animator), typeof(PlayerSkills), typeof(SkillLevels))]
public class WindLines : MonoBehaviour
{
    const int PointsPerLine = 24;
    const int MaxLines = 14;

    [SerializeField] Material material;

    [Header("Lines")]
    [Tooltip("Lines around a limb at level 1, and how many each level adds.")]
    [SerializeField] int lines = 5;
    [SerializeField] int linesPerLevel = 1;
    [Tooltip("Widest part of a line (meters).")]
    [SerializeField] float width = 0.075f;
    [Tooltip("Length of a line, as a share of the limb, and how much each level adds.")]
    [SerializeField] float length = 0.5f;
    [SerializeField] float lengthPerLevel = 0.05f;
    [SerializeField, Range(0f, 1f)] float opacity = 0.6f;

    [Header("Wrapping")]
    [Tooltip("Gap between the skin and the lines (meters).")]
    [SerializeField] float gap = 0.012f;
    [Tooltip("Turns around the limb from one end to the other.")]
    [SerializeField] float turns = 1.1f;
    [Tooltip("How fast the lines run along the limb (limb lengths per second).")]
    [SerializeField] float flowSpeed = 3.2f;
    [Tooltip("How closely the front and the tail of a line follow the limb. Lower values trail further behind.")]
    [SerializeField] float frontGrip = 70f;
    [SerializeField] float tailGrip = 45f;

    [Header("Fading away")]
    [Tooltip("Seconds the lines keep wrapping the limb after the strike lands.")]
    [SerializeField] float holdAfterImpact = 0.08f;
    [SerializeField] float fadeTime = 0.55f;
    [Tooltip("How fast the lines drift off the limb (m/s).")]
    [SerializeField] float driftSpeed = 0.4f;

    class Line
    {
        public float head, delay, angle, gap, speed, width;
        public bool placed;
        public readonly Vector3[] points = new Vector3[PointsPerLine];
        public readonly Vector3[] drift = new Vector3[PointsPerLine];
        public readonly Vector3[] outward = new Vector3[PointsPerLine];
        public readonly float[] alpha = new float[PointsPerLine];
    }

    // The lines around one arm or leg.
    class Gust
    {
        public Transform upper, lower, end, tip;
        public float start, tipLength;
        public float[] radii;
        public readonly Line[] lines = new Line[MaxLines];
        public int count;
        public float lineLength, releaseAt, fade;
        public Color color;
        public bool visible;

        // The limb this frame: four joints, their positions along it from 0 to 1, and a frame for each part.
        public readonly Vector3[] joints = new Vector3[4];
        public readonly float[] knots = new float[4];
        public readonly Quaternion[] frames = new Quaternion[3];
        public float total;
    }

    PlayerSkills skills;
    SkillLevels levels;
    Gust rightArm, leftArm, rightLeg, leftLeg;
    Gust[] gusts;
    GameObject view;
    Mesh mesh;
    MeshRenderer meshRenderer;
    Vector3[] vertices;
    Vector2[] uvs;
    Color[] colors;

    void Awake()
    {
        skills = GetComponent<PlayerSkills>();
        levels = GetComponent<SkillLevels>();
        rightArm = Arm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal);
        leftArm = Arm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal);
        rightLeg = Leg(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes);
        leftLeg = Leg(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes);
        gusts = new[] { rightArm, leftArm, rightLeg, leftLeg };
        BuildMesh();
    }

    Gust Arm(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end, HumanBodyBones tip) =>
        Limb(upper, lower, end, tip, 0.8f, 0.035f, new[] { 0.054f, 0.057f, 0.036f, 0.05f });

    Gust Leg(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end, HumanBodyBones tip) =>
        Limb(upper, lower, end, tip, 0.65f, 0.06f, new[] { 0.085f, 0.07f, 0.055f, 0.05f });

    Gust Limb(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end, HumanBodyBones tip, float start, float tipLength, float[] radii)
    {
        var animator = GetComponent<Animator>();
        var gust = new Gust
        {
            upper = animator.GetBoneTransform(upper), lower = animator.GetBoneTransform(lower),
            end = animator.GetBoneTransform(end), tip = animator.GetBoneTransform(tip),
            start = start, tipLength = tipLength, radii = radii
        };
        for (int i = 0; i < MaxLines; i++) gust.lines[i] = new Line();
        return gust;
    }

    void BuildMesh()
    {
        int points = 4 * MaxLines * PointsPerLine;
        vertices = new Vector3[points * 2];
        uvs = new Vector2[points * 2];
        colors = new Color[points * 2];
        var triangles = new int[4 * MaxLines * (PointsPerLine - 1) * 6];
        int t = 0;
        for (int p = 0; p < points; p++)
        {
            // Along the line and across it. The whole number gives every line its own streaks.
            float along = p / PointsPerLine * 7f + p % PointsPerLine / (float)PointsPerLine;
            uvs[p * 2] = new Vector2(along, 0f);
            uvs[p * 2 + 1] = new Vector2(along, 1f);
            if (p % PointsPerLine == PointsPerLine - 1) continue;
            int v = p * 2;
            triangles[t++] = v; triangles[t++] = v + 1; triangles[t++] = v + 2;
            triangles[t++] = v + 2; triangles[t++] = v + 1; triangles[t++] = v + 3;
        }

        mesh = new Mesh { name = "Wind Lines" };
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.colors = colors;
        mesh.triangles = triangles;

        // The lines are placed in world space, so they can be left behind by the player.
        view = new GameObject("Wind Lines");
        view.AddComponent<MeshFilter>().sharedMesh = mesh;
        meshRenderer = view.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.enabled = false;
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
        foreach (Gust gust in gusts) gust.visible = false;
        if (meshRenderer != null) meshRenderer.enabled = false;
    }

    void OnDestroy()
    {
        Destroy(view);
        Destroy(mesh);
    }

    void OnSkillStarted(SkillType skill)
    {
        // A strike that was cut off lets go of its lines.
        foreach (Gust gust in gusts) gust.releaseAt = Mathf.Min(gust.releaseAt, Time.time);

        bool right = skills.StrikesWithRight;
        if (skill == SkillType.Kick) Begin(right ? rightLeg : leftLeg, skill);
        if (skill == SkillType.Palm || skill == SkillType.Punch && right) Begin(rightArm, skill);
        if (skill == SkillType.Palm || skill == SkillType.Punch && !right) Begin(leftArm, skill);
    }

    void OnSkillImpact(SkillType skill)
    {
        foreach (Gust gust in gusts) gust.releaseAt = Mathf.Min(gust.releaseAt, Time.time + holdAfterImpact);
    }

    void Begin(Gust gust, SkillType skill)
    {
        int level = levels.LevelOf(skill);
        gust.color = levels.ColorOf(skill);
        gust.count = Mathf.Min(lines + linesPerLevel * (level - 1), MaxLines);
        gust.lineLength = length + lengthPerLevel * (level - 1);
        gust.releaseAt = float.PositiveInfinity;
        gust.fade = 1f;
        gust.visible = true;
        for (int i = 0; i < gust.count; i++) Restart(gust.lines[i], i, gust.count, Random.Range(0f, 0.16f));
    }

    void Restart(Line line, int index, int count, float delay)
    {
        line.head = 0f;
        line.delay = delay;
        line.angle = (index + Random.Range(-0.35f, 0.35f)) / count * Mathf.PI * 2f;
        line.gap = gap * Random.Range(0.6f, 1.9f);
        line.speed = flowSpeed * Random.Range(0.8f, 1.25f);
        line.width = width * Random.Range(0.5f, 1f);
        line.placed = false;
        System.Array.Clear(line.alpha, 0, PointsPerLine);
    }

    void LateUpdate()
    {
        bool any = false;
        foreach (Gust gust in gusts)
        {
            if (!gust.visible) continue;
            if (Time.time < gust.releaseAt) Wrap(gust, Time.deltaTime);
            else Drift(gust, Time.deltaTime);
            any |= gust.visible;
        }
        meshRenderer.enabled = any;
        if (any) Draw();
    }

    // Runs the lines along the limb.
    void Wrap(Gust gust, float deltaTime)
    {
        Measure(gust);
        for (int i = 0; i < gust.count; i++)
        {
            Line line = gust.lines[i];
            line.delay -= deltaTime;
            if (line.delay > 0f) continue;

            line.head += line.speed * deltaTime;
            if (line.head - gust.lineLength > 1.2f) Restart(line, i, gust.count, 0f);

            for (int p = 0; p < PointsPerLine; p++)
            {
                float back = p / (PointsPerLine - 1f);
                float along = line.head - back * gust.lineLength;
                Vector3 target = PointAround(gust, line, along, out Vector3 outward);
                float grip = line.placed ? 1f - Mathf.Exp(-Mathf.Lerp(frontGrip, tailGrip, back) * deltaTime) : 1f;
                line.points[p] = Vector3.Lerp(line.points[p], target, grip);
                line.alpha[p] = Mathf.SmoothStep(0f, 1f, along / 0.12f) * (1f - Mathf.SmoothStep(0f, 1f, (along - 1f) / 0.35f));

                line.outward[p] = outward;

                // Where this point goes when the line lets go: outward, a little back along the limb, and up.
                Vector3 back3 = -(gust.frames[1] * Vector3.forward);
                line.drift[p] = (outward + back3 * 0.6f + Vector3.up * 0.35f) * (driftSpeed * Mathf.Lerp(0.7f, 1.3f, back));
            }
            line.placed = true;
        }
    }

    // Carries the lines off in the air until they are gone.
    void Drift(Gust gust, float deltaTime)
    {
        gust.fade -= deltaTime / fadeTime;
        if (gust.fade <= 0f)
        {
            gust.visible = false;
            return;
        }

        float slowing = Mathf.Exp(-2f * deltaTime);
        for (int i = 0; i < gust.count; i++)
        {
            Line line = gust.lines[i];
            for (int p = 0; p < PointsPerLine; p++)
            {
                // A slow wave, so the lines curl instead of moving as one piece.
                float wave = Time.time * 5f + line.angle * 3f + p * 0.35f;
                var curl = new Vector3(Mathf.Sin(wave), Mathf.Sin(wave * 0.8f + 2f), Mathf.Cos(wave));
                line.points[p] += (line.drift[p] + curl * (driftSpeed * 0.45f)) * deltaTime;
                line.drift[p] *= slowing;
            }
        }
    }

    static void Measure(Gust gust)
    {
        Vector3[] joints = gust.joints;
        joints[0] = Vector3.Lerp(gust.upper.position, gust.lower.position, gust.start);
        joints[1] = gust.lower.position;
        joints[2] = gust.end.position;
        joints[3] = gust.tip.position + (gust.tip.position - gust.end.position).normalized * gust.tipLength;

        gust.total = 0f;
        for (int i = 1; i < 4; i++) gust.knots[i] = gust.total += Vector3.Distance(joints[i - 1], joints[i]);
        for (int i = 1; i < 4; i++) gust.knots[i] /= gust.total;

        // Carry one frame along the limb, so the lines do not twist at the joints.
        Vector3 axis = (joints[1] - joints[0]).normalized;
        Vector3 side = Mathf.Abs(Vector3.Dot(axis, gust.upper.up)) < 0.8f ? gust.upper.up : gust.upper.forward;
        gust.frames[0] = Quaternion.LookRotation(axis, side);
        for (int i = 1; i < 3; i++)
        {
            Vector3 next = (joints[i + 1] - joints[i]).normalized;
            gust.frames[i] = Quaternion.FromToRotation(axis, next) * gust.frames[i - 1];
            axis = next;
        }
    }

    Vector3 PointAround(Gust gust, Line line, float along, out Vector3 outward)
    {
        const float round = 0.07f; // rounds off the bend at the joints
        Vector3 center = (Center(gust, along - round) + Center(gust, along) + Center(gust, along + round)) / 3f;
        Quaternion frame = Quaternion.Slerp(gust.frames[0], gust.frames[1], Mathf.InverseLerp(gust.knots[1] - 0.12f, gust.knots[1] + 0.12f, along));
        frame = Quaternion.Slerp(frame, gust.frames[2], Mathf.InverseLerp(gust.knots[2] - 0.12f, gust.knots[2] + 0.12f, along));

        float angle = line.angle + along * turns * Mathf.PI * 2f + Time.time * 1.5f;
        outward = frame * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        float flutter = 1f + 0.35f * Mathf.Sin(along * 9f + line.angle * 5f + Time.time * 11f);
        // Past the hand or foot the lines open up a little.
        float open = 1f + Mathf.Max(0f, along - 1f) * 0.8f;
        return center + outward * ((Radius(gust, along) + line.gap * flutter) * open);
    }

    static Vector3 Center(Gust gust, float along)
    {
        int part = along < gust.knots[1] ? 0 : along < gust.knots[2] ? 1 : 2;
        return gust.joints[part] + gust.frames[part] * Vector3.forward * ((along - gust.knots[part]) * gust.total);
    }

    static float Radius(Gust gust, float along)
    {
        int part = along < gust.knots[1] ? 0 : along < gust.knots[2] ? 1 : 2;
        return Mathf.SmoothStep(gust.radii[part], gust.radii[part + 1], Mathf.InverseLerp(gust.knots[part], gust.knots[part + 1], along));
    }

    // Turns every line into a band that lies around the limb, narrow at both ends.
    void Draw()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 eye = cam.transform.position;
        int v = 0;
        foreach (Gust gust in gusts)
        {
            for (int i = 0; i < MaxLines; i++)
            {
                Line line = gust.lines[i];
                bool shown = gust.visible && i < gust.count && line.placed;
                Vector3 across = Vector3.zero;
                for (int p = 0; p < PointsPerLine; p++, v += 2)
                {
                    if (!shown)
                    {
                        vertices[v] = vertices[v + 1] = Vector3.zero;
                        colors[v] = colors[v + 1] = Color.clear;
                        continue;
                    }

                    Vector3 point = line.points[p];
                    Vector3 direction = line.points[Mathf.Max(p - 1, 0)] - line.points[Mathf.Min(p + 1, PointsPerLine - 1)];
                    float back = p / (PointsPerLine - 1f);
                    float taper = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.04f, 0.98f, Mathf.Pow(back, 0.7f))), 0.8f);
                    Vector3 toEye = eye - point;
                    // Bands close to the eye would cover the view, so keep them slim there.
                    float near = Mathf.Clamp(toEye.magnitude / 0.6f, 0.35f, 1f);
                    // Turn gradually from point to point, so a tight curl does not crumple the band.
                    across = Vector3.Slerp(across, Vector3.Cross(direction, line.outward[p]).normalized, p == 0 ? 1f : 0.35f).normalized;
                    // A band seen from its edge would be a hard line, and a bunched-up one a knot.
                    float facing = Mathf.Abs(Vector3.Dot(Vector3.Cross(direction, across).normalized, toEye.normalized));
                    float visible = Mathf.SmoothStep(0f, 1f, facing / 0.45f) * Mathf.SmoothStep(0f, 1f, direction.magnitude / 0.02f);
                    Vector3 side = across * (line.width * 0.5f * taper * near * Mathf.Lerp(1.6f, 1f, gust.fade));
                    vertices[v] = point - side;
                    vertices[v + 1] = point + side;

                    // The tail goes first.
                    float left = Mathf.Clamp01(gust.fade * 1.6f - back * 0.6f);
                    Color color = gust.color;
                    color.a = opacity * line.alpha[p] * Mathf.Sqrt(taper) * left * visible;
                    colors[v] = colors[v + 1] = color;
                }
            }
        }
        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.bounds = new Bounds(transform.position, Vector3.one * 20f);
    }
}
