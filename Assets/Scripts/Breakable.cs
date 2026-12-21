using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// An object that cracks as it takes damage and falls apart when its health runs out.
/// </summary>
public class Breakable : MonoBehaviour
{
    [SerializeField] float maxHealth = 100f;
    [Tooltip("Skills below this level do no damage.")]
    [SerializeField] int requiredLevel = 1;
    [Tooltip("Stand up again after the loose pieces are removed, to train on.")]
    [SerializeField] bool returns;
    [Tooltip("The undamaged model. Hidden as soon as the object cracks.")]
    [SerializeField] Renderer intactModel;
    [Tooltip("Hit by strikes while the object is standing. Turned off when it breaks.")]
    [SerializeField] Collider solidCollider;
    [Tooltip("The same object split into pieces, each with a Rigidbody and a Collider.")]
    [SerializeField] GameObject piecesPrefab;
    [Tooltip("Distance from the pivot to the face the player strikes (meters). Used to line stages up in front of the player.")]
    [SerializeField] float frontDepth;

    [Header("Cracks")]
    [Tooltip("How far pieces shift when the object is nearly broken (meters).")]
    [SerializeField] float maxCrackShift = 0.012f;
    [Tooltip("How far pieces twist when the object is nearly broken (degrees).")]
    [SerializeField] float maxCrackTwist = 2.5f;

    [Tooltip("How bright the inside looks through the gaps while the object stands. Dark gaps read as deep cracks.")]
    [SerializeField, Range(0f, 1f)] float gapBrightness = 0.08f;

    [Header("Hit shake")]
    [SerializeField] float shakeDistance = 0.03f;
    [SerializeField] float shakeTime = 0.2f;

    [Header("Breaking")]
    [Tooltip("Pieces this far from the hit get about half of the push (meters).")]
    [SerializeField] float pushRadius = 0.7f;
    [Tooltip("Share of the push that even the furthest pieces get.")]
    [SerializeField, Range(0f, 1f)] float minPush = 0.3f;
    [Tooltip("Seconds before the loose pieces are removed. 0 keeps them.")]
    [SerializeField] float piecesLifetime = 10f;

    /// <summary>Raised after a hit that did not break the object, with the health left from 0 to 1.</summary>
    public event Action<float> Damaged;

    /// <summary>Raised once, when the object breaks.</summary>
    public event Action Broken;

    public float Health { get; private set; }
    /// <summary>Health left, from 0 to 1.</summary>
    public float HealthFraction => Health / maxHealth;

    public bool IsBroken { get; private set; }
    public float FrontDepth => frontDepth;
    public int RequiredLevel => requiredLevel;

    /// <summary>False while it is not this object's turn: strikes land on it but do no damage.</summary>
    public bool CanBeHit { get; set; } = true;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    ImpactCraters craters;
    Rigidbody[] pieces;
    Collider[] pieceColliders;
    Vector3[] pieceRestPositions;
    Quaternion[] pieceRestRotations;
    Vector3 restPosition;
    Coroutine shake;

    void Awake()
    {
        Health = maxHealth;
        craters = GetComponent<ImpactCraters>();
        restPosition = transform.localPosition;
    }

    /// <param name="point">World position of the hit.</param>
    /// <param name="direction">World direction of the strike.</param>
    /// <param name="pushSpeed">Speed given to the nearest pieces if this hit breaks the object (m/s).</param>
    /// <param name="dentRadius">Size of the dent the hit leaves (meters).</param>
    /// <param name="dentDepth">Depth of that dent (meters).</param>
    public void TakeHit(float damage, Vector3 point, Vector3 direction, float pushSpeed, float dentRadius, float dentDepth)
    {
        if (IsBroken || !CanBeHit || damage <= 0f) return;

        Health = Mathf.Max(0f, Health - damage);
        ShowPieces();

        if (Health <= 0f)
        {
            Break(point, direction.normalized, pushSpeed);
            return;
        }

        SpreadCracks(1f - HealthFraction);
        if (craters != null) Dent(point, direction.normalized, dentRadius, dentDepth);
        if (shake != null) StopCoroutine(shake);
        shake = StartCoroutine(Shake(direction.normalized));
        Damaged?.Invoke(HealthFraction);
    }

    // Swap the intact model for the fitted pieces, held in place until the object breaks.
    void ShowPieces()
    {
        if (pieces != null) return;

        GameObject root = Instantiate(piecesPrefab, transform);
        root.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        pieces = root.GetComponentsInChildren<Rigidbody>();
        pieceColliders = new Collider[pieces.Length];
        pieceRestPositions = new Vector3[pieces.Length];
        pieceRestRotations = new Quaternion[pieces.Length];
        for (int i = 0; i < pieces.Length; i++)
        {
            pieces[i].isKinematic = true;
            pieceColliders[i] = pieces[i].GetComponent<Collider>();
            pieceColliders[i].enabled = false;
            pieceRestPositions[i] = pieces[i].transform.localPosition;
            pieceRestRotations[i] = pieces[i].transform.localRotation;
        }
        DarkenGaps(true);
        intactModel.enabled = false;
    }

    // The inside faces are the ones with a material the intact model does not have.
    void DarkenGaps(bool dark)
    {
        Material[] outside = intactModel.sharedMaterials;
        var block = new MaterialPropertyBlock();
        foreach (Rigidbody piece in pieces)
        {
            Renderer view = piece.GetComponent<Renderer>();
            Material[] materials = view.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (Array.IndexOf(outside, materials[i]) >= 0) continue;
                if (dark) block.SetColor(BaseColorId, materials[i].GetColor(BaseColorId) * gapBrightness);
                view.SetPropertyBlock(dark ? block : null, i);
            }
        }
    }

    void SpreadCracks(float damageFraction)
    {
        for (int i = 0; i < pieces.Length; i++)
        {
            pieces[i].transform.SetLocalPositionAndRotation(
                pieceRestPositions[i] + UnityEngine.Random.insideUnitSphere * (maxCrackShift * damageFraction),
                pieceRestRotations[i] * Quaternion.AngleAxis(maxCrackTwist * damageFraction, UnityEngine.Random.onUnitSphere));
        }
    }

    // The pieces have just shifted, so fit the dents to them and not to the simpler solid shape.
    void Dent(Vector3 point, Vector3 direction, float radius, float depth)
    {
        solidCollider.enabled = false;
        foreach (Collider piece in pieceColliders) piece.enabled = true;
        Physics.SyncTransforms();
        craters.Add(point, direction, radius, depth);
        craters.Rebuild();
        foreach (Collider piece in pieceColliders) piece.enabled = false;
        solidCollider.enabled = true;
    }

    void Break(Vector3 point, Vector3 direction, float pushSpeed)
    {
        IsBroken = true;
        if (shake != null) StopCoroutine(shake);
        transform.localPosition = restPosition;
        solidCollider.enabled = false;
        if (craters != null) craters.Clear();
        DarkenGaps(false);

        foreach (Rigidbody piece in pieces)
        {
            piece.GetComponent<Collider>().enabled = true;
            piece.isKinematic = false;
            // Neighbouring pieces touch, so stop physics from bursting them apart too hard.
            piece.maxDepenetrationVelocity = 1f;

            Vector3 fromHit = piece.worldCenterOfMass - point;
            // Every piece gets some push, so rubble falls away from the player.
            float push = pushSpeed * Mathf.Lerp(minPush, 1f, Mathf.Exp(-fromHit.magnitude / pushRadius));
            Vector3 outward = Vector3.ProjectOnPlane(fromHit, direction).normalized;
            piece.linearVelocity = direction * push + outward * (push * 0.3f);
            piece.angularVelocity = UnityEngine.Random.insideUnitSphere * push;
        }

        if (piecesLifetime > 0f) Destroy(pieces[0].transform.parent.gameObject, piecesLifetime);
        if (returns) StartCoroutine(Return());
        Broken?.Invoke();
    }

    IEnumerator Return()
    {
        Bounds bounds = intactModel.bounds;
        yield return new WaitForSeconds(piecesLifetime + 1f);
        // Not on top of the player.
        while (PlayerInside(bounds)) yield return new WaitForSeconds(0.5f);

        pieces = null;
        Health = maxHealth;
        IsBroken = false;
        intactModel.enabled = true;
        solidCollider.enabled = true;
    }

    static bool PlayerInside(Bounds bounds)
    {
        foreach (Collider other in Physics.OverlapBox(bounds.center, bounds.extents + Vector3.one * 0.6f))
            if (other is CharacterController) return true;
        return false;
    }

    IEnumerator Shake(Vector3 worldDirection)
    {
        Vector3 direction = transform.parent != null ? transform.parent.InverseTransformDirection(worldDirection) : worldDirection;
        for (float t = 0f; t < shakeTime; t += Time.deltaTime)
        {
            float fade = 1f - t / shakeTime;
            transform.localPosition = restPosition + direction * (shakeDistance * fade * Mathf.Cos(t * 60f));
            yield return null;
        }
        transform.localPosition = restPosition;
        shake = null;
    }
}
