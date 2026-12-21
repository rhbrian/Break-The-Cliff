using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// An object that cracks as it takes damage and falls apart when its health runs out.
/// </summary>
public class Breakable : MonoBehaviour
{
    [SerializeField] float maxHealth = 100f;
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
    public bool IsBroken { get; private set; }
    public float FrontDepth => frontDepth;

    /// <summary>False while it is not this object's turn: strikes land on it but do no damage.</summary>
    public bool CanBeHit { get; set; } = true;

    Rigidbody[] pieces;
    Vector3[] pieceRestPositions;
    Quaternion[] pieceRestRotations;
    Vector3 restPosition;
    Coroutine shake;

    void Awake()
    {
        Health = maxHealth;
        restPosition = transform.localPosition;
    }

    /// <param name="point">World position of the hit.</param>
    /// <param name="direction">World direction of the strike.</param>
    /// <param name="pushSpeed">Speed given to the nearest pieces if this hit breaks the object (m/s).</param>
    public void TakeHit(float damage, Vector3 point, Vector3 direction, float pushSpeed)
    {
        if (IsBroken || !CanBeHit || damage <= 0f) return;

        Health = Mathf.Max(0f, Health - damage);
        ShowPieces();

        if (Health <= 0f)
        {
            Break(point, direction.normalized, pushSpeed);
            return;
        }

        SpreadCracks(1f - Health / maxHealth);
        if (shake != null) StopCoroutine(shake);
        shake = StartCoroutine(Shake(direction.normalized));
        Damaged?.Invoke(Health / maxHealth);
    }

    // Swap the intact model for the fitted pieces, held in place until the object breaks.
    void ShowPieces()
    {
        if (pieces != null) return;

        GameObject root = Instantiate(piecesPrefab, transform);
        root.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        pieces = root.GetComponentsInChildren<Rigidbody>();
        pieceRestPositions = new Vector3[pieces.Length];
        pieceRestRotations = new Quaternion[pieces.Length];
        for (int i = 0; i < pieces.Length; i++)
        {
            pieces[i].isKinematic = true;
            pieces[i].GetComponent<Collider>().enabled = false;
            pieceRestPositions[i] = pieces[i].transform.localPosition;
            pieceRestRotations[i] = pieces[i].transform.localRotation;
        }
        intactModel.enabled = false;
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

    void Break(Vector3 point, Vector3 direction, float pushSpeed)
    {
        IsBroken = true;
        if (shake != null) StopCoroutine(shake);
        transform.localPosition = restPosition;
        solidCollider.enabled = false;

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
        Broken?.Invoke();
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
