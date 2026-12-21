using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Chips low-poly dents into a breakable object where strikes land, with cracks running out from them.
/// Hitting the same spot again makes its dent bigger.
/// </summary>
public class ImpactCraters : MonoBehaviour
{
    const int RimPoints = 10;
    const int CrackSteps = 4;
    const int MaxCracks = 7;
    const int MaxCraters = 12; // each one needs its own stencil value and place in the draw order
    const int FirstQueue = 2451;

    static readonly int OutwardId = Shader.PropertyToID("_Outward");
    static readonly int StencilRefId = Shader.PropertyToID("_StencilRef");
    static readonly int StencilCompId = Shader.PropertyToID("_StencilComp");
    static readonly int StencilPassId = Shader.PropertyToID("_StencilPass");
    static readonly int ZTestId = Shader.PropertyToID("_ZTest");
    static readonly int ColorMaskId = Shader.PropertyToID("_ColorMask");

    [SerializeField] Material material;
    [Tooltip("Color of the fresh material inside the dent.")]
    [SerializeField] Color insideColor = Color.gray;
    [Tooltip("Splinter along the vertical grain, like wood, instead of chipping evenly.")]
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
        public Material opening, bowl, chips;
    }

    readonly List<Crater> craters = new List<Crater>();
    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<Vector3> normals = new List<Vector3>();
    readonly List<Color> colors = new List<Color>();
    readonly List<int>[] triangles = { new List<int>(), new List<int>(), new List<int>() };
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
            Destroy(crater.chips);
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
        crater.chips = new Material(material) { renderQueue = FirstQueue + MaxCraters * 2 };
        // Leaves the opening clear, so cracks cut through the chipped edge.
        crater.chips.SetFloat(StencilRefId, index + 1);
        crater.chips.SetFloat(StencilCompId, (float)CompareFunction.NotEqual);

        var view = crater.view.AddComponent<MeshRenderer>();
        view.sharedMaterials = new[] { crater.opening, crater.bowl, crater.chips };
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
        float radius = crater.radius;
        float lip = crater.depth * 0.18f;

        // Wood tears into long splinters up and down the grain.
        Vector3 Around(float angle) => splinters
            ? right * (Mathf.Cos(angle) * 0.85f) + up * (Mathf.Sin(angle) * 1.25f)
            : right * Mathf.Cos(angle) + up * Mathf.Sin(angle);

        Vector3 center = Project(crater, crater.center, out _);
        var rim = new Vector3[RimPoints];
        var edge = new Vector3[RimPoints];
        var floor = new Vector3[RimPoints];
        var angles = new float[RimPoints];
        for (int i = 0; i < RimPoints; i++)
        {
            angles[i] = (i + Range(-0.3f, 0.3f)) / RimPoints * Mathf.PI * 2f;
            float reach = radius * Range(0.82f, 1.15f);
            float tear = Range(0.75f, 1.5f);
            if (splinters && Mathf.Abs(Mathf.Sin(angles[i])) > 0.7f) reach *= tear; // some splinters run further than others
            Vector3 outward = Around(angles[i]) * reach;
            float chip = Range(1.12f, 1.38f);
            Vector3 surface = ProjectInside(crater, center, outward);
            edge[i] = ProjectInside(crater, center, (surface - center) * chip);
            rim[i] = surface + normal * lip;
            floor[i] = center + (surface - center) * Range(0.4f, 0.62f) - normal * (crater.depth * Range(0.65f, 0.9f));
        }
        Vector3 bottom = center - normal * crater.depth + (right * Range(-0.15f, 0.15f) + up * Range(-0.15f, 0.15f)) * radius;

        Color inside = insideColor.linear;
        Color wall = inside * 0.8f, deep = inside * 0.6f;
        for (int i = 0; i < RimPoints; i++)
        {
            int next = (i + 1) % RimPoints;
            Triangle(0, center + normal * lip, rim[i], rim[next], normal, inside);
            Triangle(1, rim[i], rim[next], floor[i], normal, wall);
            Triangle(1, floor[i], rim[next], floor[next], normal, wall);
            Triangle(1, floor[i], floor[next], bottom, normal, deep);
            Triangle(2, rim[i], rim[next], edge[i], normal, inside);
            Triangle(2, edge[i], rim[next], edge[next], normal, inside);
        }

        // More cracks, and longer ones, every time the spot is hit.
        int cracks = Mathf.Min(2 + crater.hits, MaxCracks);
        float length = radius * Mathf.Min(0.8f + 0.3f * crater.hits, 3f);
        for (int c = 0; c < cracks; c++)
        {
            int start = c * 3 % RimPoints;
            var own = new System.Random(crater.seed + 1 + c); // so a new crack does not change the others
            Crack(crater, own, rim[start] - normal * lip, Around(angles[start]).normalized, length, radius * 0.26f, CrackSteps, true);
        }

        crater.mesh.Clear();
        crater.mesh.SetVertices(vertices);
        crater.mesh.SetNormals(normals);
        crater.mesh.SetColors(colors);
        crater.mesh.subMeshCount = 3;
        for (int i = 0; i < 3; i++) crater.mesh.SetTriangles(triangles[i], i);
        crater.mesh.RecalculateBounds();

        Vector4 world = transform.TransformDirection(normal);
        crater.opening.SetVector(OutwardId, world);
        crater.bowl.SetVector(OutwardId, world);
        crater.chips.SetVector(OutwardId, world);
    }

    // Splits the surface open along a line of straight pieces with sharp corners. The groove has two walls that meet
    // in the dark, and is seen through the opening like the bowl is.
    void Crack(Crater crater, System.Random random, Vector3 from, Vector3 direction, float length, float width, int steps, bool forks)
    {
        float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

        Vector3 normal = crater.normal;
        if (splinters)
        {
            // Wood splits along the grain.
            Vector3 grain = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
            direction = (grain * (Vector3.Dot(direction, grain) < 0f ? -1f : 1f) + direction * 0.12f).normalized;
            length *= 2f;
            width *= 0.6f;
        }
        length *= Range(0.65f, 1.2f);
        width *= Range(0.75f, 1.2f);
        float bend = splinters ? 7f : 32f;
        float turn = random.Next(2) == 0 ? -1f : 1f;
        int forkAt = random.Next(1, steps);

        // Find the corners first, so neighboring pieces can share them.
        var points = new List<Vector3> { from };
        var facing = new List<Vector3> { normal };
        for (int s = 0; s < steps; s++, turn = -turn)
        {
            Vector3 way = Quaternion.AngleAxis(turn * Range(0.4f, 1f) * bend, normal) * direction;
            float stride = length / steps * Range(0.7f, 1.3f);
            Vector3 to = Project(crater, points[s] + way * stride, out bool onSurface, out Vector3 surfaceNormal);
            if (!onSurface) break;
            points.Add(to);
            facing.Add(surfaceNormal);
        }
        int last = points.Count - 1;
        if (last == 0) return;

        Color inside = insideColor.linear;
        Color top = inside * 0.42f, bottom = inside * 0.05f;
        Vector3 left = default, right = default, deep = default;
        for (int i = 0; i <= last; i++)
        {
            Vector3 along = points[Mathf.Min(i + 1, last)] - points[Mathf.Max(i - 1, 0)];
            Vector3 side = Vector3.Cross(facing[i], along).normalized;
            // Stays wide for a while, then closes to a point.
            float t = i / (float)last;
            float open = width * 0.5f * (1f - t * t);
            Vector3 nextLeft = points[i] - side * (open * Range(0.7f, 1.3f));
            Vector3 nextRight = points[i] + side * (open * Range(0.7f, 1.3f));
            Vector3 nextDeep = points[i] - facing[i] * (open * 2.2f);
            float flake = Range(0.5f, 1.5f), flakeAt = Range(0.25f, 0.75f);
            bool flakeLeft = random.Next(2) == 0;
            if (i > 0)
            {
                Triangle(0, left, right, nextRight, normal, inside);
                Triangle(0, left, nextRight, nextLeft, normal, inside);
                Wall(left, nextLeft, deep, nextDeep, side);
                Wall(right, nextRight, deep, nextDeep, -side);

                // A flake broken off the edge.
                Vector3 a = flakeLeft ? left : right, b = flakeLeft ? nextLeft : nextRight;
                Vector3 tip = Vector3.Lerp(a, b, flakeAt) + side * ((flakeLeft ? -1f : 1f) * open * flake);
                Triangle(2, a, b, tip, normal, inside * 0.85f);
            }
            left = nextLeft;
            right = nextRight;
            deep = nextDeep;

            if (forks && i == forkAt && i < last)
            {
                Vector3 branch = Quaternion.AngleAxis((flakeLeft ? -1f : 1f) * Range(35f, 60f), normal) * direction;
                Crack(crater, random, points[i], branch, length * 0.45f, open * 1.3f, 2, false);
            }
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
        if (Vector3.Dot(normal, outward) < 0f)
        {
            (b, c) = (c, b);
            (colorB, colorC) = (colorC, colorB);
            normal = -normal;
        }
        normal.Normalize();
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
    Vector3 Project(Crater crater, Vector3 point, out bool onSurface) => Project(crater, point, out onSurface, out _);

    Vector3 Project(Crater crater, Vector3 point, out bool onSurface, out Vector3 surfaceNormal)
    {
        surfaceNormal = crater.normal;
        float distance = Vector3.ProjectOnPlane(point - crater.center, crater.normal).magnitude;
        float slope = 0.03f + distance * 0.7f; // anything deeper is a gap between pieces or another face
        Vector3 flat = crater.center + Vector3.ProjectOnPlane(point - crater.center, crater.normal);
        onSurface = FindSurface(transform.TransformPoint(flat + crater.normal * 0.4f), -transform.TransformDirection(crater.normal), out Vector3 surface, out Vector3 worldNormal);
        if (!onSurface) return flat;
        surfaceNormal = transform.InverseTransformDirection(worldNormal);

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
