using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Shatters the surface of a breakable object where strikes land: rings of broken plates sunk toward a dark center,
/// and a web of cracks around them. Hitting the same spot again makes the hollow bigger and breaks it up more.
/// </summary>
public class ImpactCraters : MonoBehaviour
{
    const int Spokes = 10;
    const int Slots = Spokes * 2; // points around each ring: one on every spoke and one between
    const float Near = 0.35f, Far = 0.7f;
    // How far out the cross cracks of the web are, compared to the edge of the hollow. One more for every hit.
    static readonly float[] WebRings = { 1.38f, 1.85f, 2.4f };
    // Where the breaks between the rings of plates are, from the center to the edge.
    static readonly float[][] RingSets = { new[] { 0.34f, 1f }, new[] { 0.24f, 0.58f, 1f }, new[] { 0.17f, 0.42f, 0.7f, 1f } };
    const int MaxCraters = 12; // each one needs its own stencil value and place in the draw order
    const int FirstQueue = 2451;

    static readonly int OutwardId = Shader.PropertyToID("_Outward");
    static readonly int StencilRefId = Shader.PropertyToID("_StencilRef");
    static readonly int StencilCompId = Shader.PropertyToID("_StencilComp");
    static readonly int StencilPassId = Shader.PropertyToID("_StencilPass");
    static readonly int ZTestId = Shader.PropertyToID("_ZTest");
    static readonly int ColorMaskId = Shader.PropertyToID("_ColorMask");

    [SerializeField] Material material;
    [Tooltip("Color of the plates, the same as the surface they broke from.")]
    [SerializeField] Color surfaceColor = Color.gray;
    [Tooltip("Color of the fresh material on the broken edges.")]
    [SerializeField] Color insideColor = Color.gray;
    [Tooltip("Splinter along the vertical grain, like wood, instead of shattering evenly.")]
    [SerializeField] bool splinters;
    [Tooltip("Dents stop growing at this size (meters).")]
    [SerializeField] float maxRadius = 0.45f;
    [SerializeField] float maxDepth = 0.12f;
    [Tooltip("How much a dent grows when the same spot is hit again.")]
    [SerializeField] float growth = 1.1f;

    class Crater
    {
        public Vector3 center, normal; // in local space
        public float radius, depth;
        public int hits, seed;
        public GameObject view;
        public Mesh mesh;
        public Material opening, bowl;
    }

    readonly List<Crater> craters = new List<Crater>();
    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<Vector3> normals = new List<Vector3>();
    readonly List<Color> colors = new List<Color>();
    readonly List<int>[] triangles = { new List<int>(), new List<int>() };
    int oldest;

    /// <summary>Adds a dent, or grows the one that is already there. Call Rebuild afterwards.</summary>
    /// <param name="direction">World direction of the strike.</param>
    public void Add(Vector3 point, Vector3 direction, float radius, float depth)
    {
        if (!FindSurface(point - direction * 0.3f, direction, out Vector3 surface, out Vector3 normal))
        {
            surface = point;
            normal = -direction;
        }
        Vector3 center = transform.InverseTransformPoint(surface);

        foreach (Crater crater in craters)
        {
            if (Vector3.Distance(crater.center, center) > Mathf.Max(crater.radius, radius) * 0.75f) continue;
            crater.radius = Mathf.Min(Mathf.Max(crater.radius, radius) * growth, maxRadius);
            crater.depth = Mathf.Min(Mathf.Max(crater.depth, depth) * growth, maxDepth);
            crater.hits++;
            return;
        }

        Crater added = craters.Count < MaxCraters ? Create(craters.Count) : craters[oldest++ % MaxCraters];
        added.center = center;
        added.normal = transform.InverseTransformDirection(normal);
        added.radius = Mathf.Min(radius, maxRadius);
        added.depth = Mathf.Min(depth, maxDepth);
        added.hits = 1;
        added.seed = Random.Range(0, int.MaxValue);
    }

    /// <summary>Fits every dent to the surface as it is now.</summary>
    public void Rebuild()
    {
        foreach (Crater crater in craters) Build(crater);
    }

    public void Clear()
    {
        foreach (Crater crater in craters)
        {
            Destroy(crater.view);
            Destroy(crater.mesh);
            Destroy(crater.opening);
            Destroy(crater.bowl);
        }
        craters.Clear();
    }

    void OnDestroy() => Clear();

    Crater Create(int index)
    {
        var crater = new Crater { mesh = new Mesh { name = "Crater" }, view = new GameObject("Crater") };
        crater.view.transform.SetParent(transform, false);
        crater.view.AddComponent<MeshFilter>().sharedMesh = crater.mesh;

        // The opening marks its own number where nothing is in front of it, and shows no color itself.
        crater.opening = new Material(material) { renderQueue = FirstQueue + index * 2 };
        crater.opening.SetFloat(StencilRefId, index + 1);
        crater.opening.SetFloat(StencilPassId, (float)StencilOp.Replace);
        crater.opening.SetFloat(ColorMaskId, 0f);
        // The bowl lies behind the surface, so it ignores depth and fills just that mark.
        crater.bowl = new Material(material) { renderQueue = FirstQueue + index * 2 + 1 };
        crater.bowl.SetFloat(StencilRefId, index + 1);
        crater.bowl.SetFloat(StencilCompId, (float)CompareFunction.Equal);
        crater.bowl.SetFloat(ZTestId, (float)CompareFunction.Always);

        var view = crater.view.AddComponent<MeshRenderer>();
        view.sharedMaterials = new[] { crater.opening, crater.bowl };
        view.shadowCastingMode = ShadowCastingMode.Off;
        craters.Add(crater);
        return crater;
    }

    void Build(Crater crater)
    {
        var random = new System.Random(crater.seed); // the same numbers every time, so the dent keeps its shape
        float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

        vertices.Clear();
        normals.Clear();
        colors.Clear();
        foreach (List<int> list in triangles) list.Clear();

        Vector3 normal = crater.normal;
        Vector3 up = Vector3.ProjectOnPlane(Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.forward, normal).normalized;
        Vector3 right = Vector3.Cross(up, normal);
        float size = crater.radius * 1.5f;
        float depth = crater.depth * 1.6f;

        // Wood breaks up along the grain.
        Vector3 Around(float angle) => splinters
            ? right * (Mathf.Cos(angle) * 0.7f) + up * (Mathf.Sin(angle) * 1.3f)
            : right * Mathf.Cos(angle) + up * Mathf.Sin(angle);

        // The jagged edge.
        Vector3 center = Project(crater, crater.center, out _);
        var edge = new Vector3[Slots];
        var angles = new float[Slots];
        for (int i = 0; i < Slots; i++)
        {
            angles[i] = (i + Range(-0.35f, 0.35f)) / Slots * Mathf.PI * 2f;
            float reach = i % 2 == 0 ? Range(0.9f, 1.2f) : Range(0.72f, 1f); // points run out along the cracks
            edge[i] = ProjectInside(crater, center, Around(angles[i]) * (size * reach));
        }
        // Points in between, so the hollow follows curved surfaces and corners.
        var near = new Vector3[Slots];
        var far = new Vector3[Slots];
        for (int i = 0; i < Slots; i++)
        {
            near[i] = Between(Near);
            far[i] = Between(Far);

            Vector3 Between(float t)
            {
                Vector3 point = Project(crater, Vector3.Lerp(center, edge[i], t), out bool onSurface);
                return onSurface ? point : Vector3.Lerp(center, edge[i], t);
            }
        }
        // The opening, and the same shape in black so every gap between the plates is dark.
        Vector3 lift = normal * (size * 0.03f);
        for (int part = 0; part < 2; part++)
        for (int i = 0; i < Slots; i++)
        {
            int next = (i + 1) % Slots;
            Triangle(part, center + lift, near[i] + lift, near[next] + lift, normal, Color.black);
            Triangle(part, near[i] + lift, far[i] + lift, far[next] + lift, normal, Color.black);
            Triangle(part, near[i] + lift, far[next] + lift, near[next] + lift, normal, Color.black);
            Triangle(part, far[i] + lift, edge[i], edge[next], normal, Color.black);
            Triangle(part, far[i] + lift, edge[next], far[next] + lift, normal, Color.black);
        }

        // A point on the unbroken surface, from the center (0) to the edge (1).
        Vector3 Surface(int slot, float t) =>
            t < Near ? Vector3.Lerp(center, near[slot], t / Near)
            : t < Far ? Vector3.Lerp(near[slot], far[slot], (t - Near) / (Far - Near))
            : Vector3.Lerp(far[slot], edge[slot], (t - Far) / (1f - Far));

        Web(crater, center, edge, angles, size, Around);

        // The plates, from the middle outward, because the outer ones are in front.
        float[] rings = RingSets[Mathf.Clamp(crater.hits - 1, 0, RingSets.Length - 1)];
        var inner = new Vector3[Slots];
        System.Array.Fill(inner, center - normal * depth + Around(Range(0f, Mathf.PI * 2f)) * (size * rings[0] * Range(0.1f, 0.4f)));
        for (int r = 0; r < rings.Length; r++)
        {
            bool last = r == rings.Length - 1;
            var outer = new Vector3[Slots];
            for (int i = 0; i < Slots; i++)
            {
                float t = last ? 1f : rings[r] * Range(0.78f, 1.22f);
                Vector3 surface = Vector3.Lerp(Surface(i, t), Surface((i + 1) % Slots, t), last ? 0f : Range(0f, 0.6f));
                outer[i] = surface - normal * (depth * (1f - Mathf.Pow(Mathf.Min(t, 1f), 1.7f)));
            }
            if (r == 0)
            {
                // A few larger pieces in the middle.
                for (int i = 0; i < Slots;)
                {
                    int end = Mathf.Min(i + random.Next(3, 6), Slots);
                    if (Slots - end < 3) end = Slots;
                    var corners = new List<Vector3> { inner[0] };
                    for (int k = i; k <= end; k++) corners.Add(outer[k % Slots]);
                    Plate(corners.ToArray());
                    i = end;
                }
            }
            else for (int i = 0; i < Slots; i += 2)
            {
                int middle = i + 1, next = (i + 2) % Slots;
                float cut = Range(0f, 1f);
                if (cut < (r == 1 ? 0.15f : 0.45f))
                {
                    Plate(inner[i], outer[i], outer[middle], inner[middle]);
                    Plate(inner[middle], outer[middle], outer[next], inner[next]);
                }
                else if (cut < 0.7f)
                {
                    Plate(inner[i], outer[i], outer[middle]);
                    Plate(inner[i], outer[middle], outer[next], inner[next], inner[middle]);
                }
                else Plate(inner[i], outer[i], outer[middle], outer[next], inner[next], inner[middle]);
            }
            inner = outer;
        }

        // One broken piece of the surface: a flat face with dark gaps around it and thick sides.
        void Plate(params Vector3[] corners)
        {
            Vector3 middle = Vector3.zero, facing = Vector3.zero;
            foreach (Vector3 corner in corners) middle += corner / corners.Length;
            for (int i = 0; i < corners.Length; i++)
                facing += Vector3.Cross(corners[i] - middle, corners[(i + 1) % corners.Length] - middle);
            facing = (Vector3.Dot(facing, normal) < 0f ? -facing : facing).normalized;

            // Knocked loose: tilted a little and pushed in by different amounts.
            Vector3 tilted = (facing + right * Range(-0.16f, 0.16f) + up * Range(-0.16f, 0.16f)).normalized;
            Vector3 sunk = middle - normal * (depth * Range(0f, 0.14f));
            float gap = size * Range(0.018f, 0.045f);
            float thickness = size * 0.07f;
            Color tone = surfaceColor.linear * Range(0.86f, 1.04f), side = insideColor.linear;

            float Light(Vector3 point) // less of it reaches the middle
            {
                float t = Mathf.Clamp01(Vector3.ProjectOnPlane(point - center, normal).magnitude / size);
                return Mathf.Lerp(0.08f, 1f, t);
            }

            var top = new Vector3[corners.Length];
            var bottom = new Vector3[corners.Length];
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 offset = Vector3.ProjectOnPlane(corners[i] - middle, tilted);
                float distance = offset.magnitude;
                top[i] = sunk + offset * (1f - Mathf.Min(gap / Mathf.Max(distance, 0.0001f), 0.4f));
                bottom[i] = sunk + offset * (1f - Mathf.Min(gap * 0.45f / Mathf.Max(distance, 0.0001f), 0.2f)) - tilted * thickness;
            }
            for (int i = 0; i < corners.Length; i++)
            {
                int next = (i + 1) % corners.Length;
                Vector3 outward = (top[i] + top[next]) * 0.5f - sunk;
                Color high = side * (0.6f * Light(top[i])), low = side * (0.12f * Light(top[i]));
                Triangle(1, top[i], top[next], bottom[i], outward, high, high, low);
                Triangle(1, bottom[i], top[next], bottom[next], outward, low, high, low);
            }
            for (int i = 0; i < corners.Length; i++)
            {
                int next = (i + 1) % corners.Length;
                Triangle(1, sunk, top[i], top[next], normal, tone * Light(sunk), tone * Light(top[i]), tone * Light(top[next]));
            }
        }

        crater.mesh.Clear();
        crater.mesh.SetVertices(vertices);
        crater.mesh.SetNormals(normals);
        crater.mesh.SetColors(colors);
        crater.mesh.subMeshCount = 2;
        for (int i = 0; i < 2; i++) crater.mesh.SetTriangles(triangles[i], i);
        crater.mesh.RecalculateBounds();

        Vector4 world = transform.TransformDirection(normal);
        crater.opening.SetVector(OutwardId, world);
        crater.bowl.SetVector(OutwardId, world);
    }

    // Carries the gaps between the plates on into the surface around them: a crack outward from every point of the edge,
    // joined by cross cracks.
    void Web(Crater crater, Vector3 center, Vector3[] edge, float[] angles, float size, System.Func<float, Vector3> around)
    {
        var random = new System.Random(crater.seed + 1);
        float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

        int rings = Mathf.Min(crater.hits, WebRings.Length);
        float WidthAt(int ring) => size * Mathf.Lerp(0.15f, 0.07f, ring / (float)WebRings.Length);

        // Where the cracks meet. Every ring is worked out each time, so the web keeps its shape as it spreads.
        var nodes = new Vector3[WebRings.Length + 1, Spokes];
        var solid = new bool[WebRings.Length + 1, Spokes];
        for (int i = 0; i < Spokes; i++)
        {
            nodes[0, i] = Vector3.Lerp(center, edge[i * 2], 0.92f);
            solid[0, i] = true;
            for (int r = 1; r <= WebRings.Length; r++)
            {
                float angle = angles[i * 2] + Range(-0.13f, 0.13f), reach = size * WebRings[r - 1] * Range(0.88f, 1.12f);
                if (r > rings + 1) continue;
                nodes[r, i] = Project(crater, center + around(angle) * reach, out bool onSurface);
                solid[r, i] = onSurface && solid[r - 1, i];
            }
        }

        var points = new List<Vector3>();
        var widths = new List<float>();
        for (int r = 1; r <= WebRings.Length; r++)
        for (int i = 0; i < Spokes; i++)
        {
            int next = (i + 1) % Spokes;
            bool there = Range(0f, 1f) < (splinters ? 0.55f : r == WebRings.Length ? 0.65f : 0.88f); // a few are missing
            float sag = Range(0f, 0.14f), at = Range(0.25f, 0.45f), sag2 = Range(-0.03f, 0.1f), at2 = Range(0.55f, 0.8f);
            float thick = Range(0.7f, 1.1f), thick2 = Range(0.7f, 1.3f);
            if (r > rings || !there || !solid[r, i] || !solid[r, next]) continue;
            Start(nodes[r, i], WidthAt(r) * 0.8f);
            // Cross cracks bend toward the middle, like the threads of a web.
            Add(Vector3.Lerp(Vector3.Lerp(nodes[r, i], nodes[r, next], at), center, sag), WidthAt(r) * thick);
            Add(Vector3.Lerp(Vector3.Lerp(nodes[r, i], nodes[r, next], at2), center, sag2), WidthAt(r) * thick2);
            Add(nodes[r, next], WidthAt(r) * 0.8f);
            Groove(points, widths, crater.normal);
        }
        for (int i = 0; i < Spokes; i++)
        {
            Start(nodes[0, i], WidthAt(0));
            for (int r = 1; r <= WebRings.Length; r++)
            {
                float bend = Range(-0.09f, 0.09f) * size, bend2 = Range(-0.09f, 0.09f) * size, end = Range(0.25f, 0.6f);
                float thick = Range(0.65f, 1.35f), thick2 = Range(0.55f, 1.2f);
                if (r > rings + 1 || !solid[r, i]) continue;
                Vector3 from = nodes[r - 1, i], way = nodes[r, i] - from;
                if (r > rings)
                {
                    // Past the last cross crack it closes in a short point.
                    Add(from + way * end, 0f);
                    continue;
                }
                Vector3 aside = Vector3.Cross(crater.normal, way).normalized;
                Add(from + way * 0.35f + aside * bend, Mathf.Lerp(WidthAt(r - 1), WidthAt(r), 0.35f) * thick);
                Add(from + way * 0.7f + aside * bend2, Mathf.Lerp(WidthAt(r - 1), WidthAt(r), 0.7f) * thick2);
                Add(nodes[r, i], WidthAt(r));
            }
            if (widths[widths.Count - 1] > 0f) widths[widths.Count - 1] *= 0.5f; // it ran into an edge
            if (points.Count > 1) Groove(points, widths, crater.normal);
        }

        void Start(Vector3 point, float width)
        {
            points.Clear();
            widths.Clear();
            points.Add(point);
            widths.Add(width);
        }

        void Add(Vector3 point, float width)
        {
            points.Add(Project(crater, point, out _));
            widths.Add(width);
        }
    }

    // Splits the surface open along a line. The groove has two walls that meet in the dark, and is seen through its
    // opening like the hollow is.
    void Groove(List<Vector3> points, List<float> widths, Vector3 normal)
    {
        Color inside = insideColor.linear;
        Color top = inside * 0.16f, bottom = Color.black;
        Vector3 left = default, right = default, deep = default;
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 along = points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)];
            Vector3 side = Vector3.Cross(normal, along).normalized;
            float open = widths[i] * 0.5f;
            Vector3 nextLeft = points[i] - side * open;
            Vector3 nextRight = points[i] + side * open;
            Vector3 nextDeep = points[i] - normal * (open * 2f);
            if (i > 0)
            {
                for (int part = 0; part < 2; part++) // the opening, and the same shape in black behind the walls
                {
                    Triangle(part, left, right, nextRight, normal, Color.black);
                    Triangle(part, left, nextRight, nextLeft, normal, Color.black);
                }
                Wall(left, nextLeft, deep, nextDeep, side);
                Wall(right, nextRight, deep, nextDeep, -side);
            }
            left = nextLeft;
            right = nextRight;
            deep = nextDeep;
        }

        void Wall(Vector3 a, Vector3 b, Vector3 deepA, Vector3 deepB, Vector3 inward)
        {
            Triangle(1, a, b, deepA, inward + normal * 0.3f, top, top, bottom);
            Triangle(1, b, deepB, deepA, inward + normal * 0.3f, top, bottom, bottom);
        }
    }

    // Adds a flat-shaded triangle that faces outward.
    void Triangle(int part, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Color color) =>
        Triangle(part, a, b, c, outward, color, color, color);

    void Triangle(int part, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Color colorA, Color colorB, Color colorC)
    {
        Vector3 normal = Vector3.Cross(b - a, c - a);
        // Slivers have no usable direction. Lighting them gives invalid pixels that bloom spreads over the screen.
        float size = normal.magnitude;
        if (size < 1e-7f) return;
        if (Vector3.Dot(normal, outward) < 0f)
        {
            (b, c) = (c, b);
            (colorB, colorC) = (colorC, colorB);
            normal = -normal;
        }
        normal /= size; // Normalize() gives zero for small triangles
        Corner(a, colorA);
        Corner(b, colorB);
        Corner(c, colorC);

        void Corner(Vector3 vertex, Color color)
        {
            triangles[part].Add(vertices.Count);
            vertices.Add(vertex);
            normals.Add(normal);
            colors.Add(color);
        }
    }

    // Pulls a point back toward the center until it is on the object, so dents do not hang over its edges.
    Vector3 ProjectInside(Crater crater, Vector3 center, Vector3 offset)
    {
        for (int i = 0; i < 6; i++, offset *= 0.8f)
        {
            Vector3 point = Project(crater, center + offset, out bool onSurface);
            if (onSurface) return point;
        }
        return center + offset;
    }

    // Moves a local point onto the surface, along the direction the dent faces.
    Vector3 Project(Crater crater, Vector3 point, out bool onSurface)
    {
        float distance = Vector3.ProjectOnPlane(point - crater.center, crater.normal).magnitude;
        float slope = 0.03f + distance * 0.7f; // anything deeper is a gap between pieces or another face
        Vector3 flat = crater.center + Vector3.ProjectOnPlane(point - crater.center, crater.normal);
        onSurface = FindSurface(transform.TransformPoint(flat + crater.normal * 0.4f), -transform.TransformDirection(crater.normal), out Vector3 surface, out _);
        if (!onSurface) return flat;

        float height = Vector3.Dot(transform.InverseTransformPoint(surface) - crater.center, crater.normal);
        onSurface = height > -slope - 0.1f;
        return flat + crater.normal * Mathf.Clamp(height, -slope, slope);
    }

    // The nearest part of this object along a ray.
    bool FindSurface(Vector3 origin, Vector3 direction, out Vector3 point, out Vector3 normal)
    {
        bool found = Physics.Raycast(origin, direction, out RaycastHit hit, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && hit.collider.transform.IsChildOf(transform);
        point = hit.point;
        normal = hit.normal;
        return found;
    }
}
