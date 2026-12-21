using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Walks the player with WASD or the arrow keys, relative to where they are looking. Hold Shift to sprint forward.
/// The player plants their feet while using a skill.
/// </summary>
[RequireComponent(typeof(CharacterController), typeof(PlayerSkills), typeof(FirstPersonLook))]
public class PlayerMovement : MonoBehaviour
{
    static readonly int MovingId = Animator.StringToHash("Moving");
    static readonly int MoveXId = Animator.StringToHash("MoveX");
    static readonly int MoveYId = Animator.StringToHash("MoveY");
    static readonly int WalkRateId = Animator.StringToHash("WalkRate");
    static readonly int SprintingId = Animator.StringToHash("Sprinting");
    static readonly int SprintRateId = Animator.StringToHash("SprintRate");

    [SerializeField] float forwardSpeed = 0.85f;
    [Tooltip("Speed when stepping sideways or backwards (m/s).")]
    [SerializeField] float sideSpeed = 0.75f;
    [SerializeField] float sprintSpeed = 4f;
    [Tooltip("How quickly the player starts and stops (m/s per second).")]
    [SerializeField] float acceleration = 14f;
    [Tooltip("Closest distance to an unbroken object, so the fists do not poke through it (meters).")]
    [SerializeField] float standoff = 0.7f;
    [Tooltip("How far the player can walk from where they started (meters).")]
    [SerializeField] float maxDistance = 30f;

    [Header("Animation")]
    [Tooltip("Ground speed that matches the walk clips at normal playback speed (m/s).")]
    [SerializeField] float forwardClipSpeed = 0.726f;
    [SerializeField] float sideClipSpeed = 0.726f;
    [SerializeField] float sprintClipSpeed = 3.97f;

    [Header("Rubble")]
    [Tooltip("Loose pieces up to this mass are pushed aside when walked into (kg).")]
    [SerializeField] float maxPushMass = 150f;

    [SerializeField] InputAction move = new InputAction("Move", InputActionType.Value);
    [SerializeField] InputAction sprint = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/shift");

    /// <summary>Current walking velocity in world space (m/s).</summary>
    public Vector3 Velocity { get; private set; }

    CharacterController body;
    PlayerSkills skills;
    FirstPersonLook view;
    Animator animator;
    Vector3 startPosition;
    float startYaw;
    float fallSpeed;

    void Reset()
    {
        move = new InputAction("Move", InputActionType.Value);
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
    }

    void Awake()
    {
        body = GetComponent<CharacterController>();
        skills = GetComponent<PlayerSkills>();
        view = GetComponent<FirstPersonLook>();
        animator = GetComponent<Animator>();
        startPosition = transform.position;
        startYaw = transform.eulerAngles.y;
    }

    void OnEnable()
    {
        move.Enable();
        sprint.Enable();
    }

    void OnDisable()
    {
        move.Disable();
        sprint.Disable();
    }

    void Update() => Move(view.HasControl ? move.ReadValue<Vector2>() : Vector2.zero, view.HasControl && sprint.IsPressed(), Time.deltaTime);

    /// <summary>Moves one frame. Input is right (x) and forward (y), from -1 to 1.</summary>
    public void Move(Vector2 input, bool wantsSprint, float deltaTime)
    {
        if (deltaTime <= 0f) return;
        input = skills.IsBusy ? Vector2.zero : Vector2.ClampMagnitude(input, 1f);

        var target = new Vector3(input.x * sideSpeed, 0f, input.y * (input.y <= 0f ? sideSpeed : wantsSprint ? sprintSpeed : forwardSpeed));
        Velocity = Vector3.MoveTowards(Velocity, transform.rotation * target, acceleration * deltaTime);
        Velocity = KeepClear(Velocity);

        Vector3 fromStart = transform.position + Velocity * deltaTime - startPosition;
        fromStart.y = 0f;
        if (fromStart.magnitude > maxDistance && Vector3.Dot(Velocity, fromStart) > 0f)
            Velocity = Vector3.ProjectOnPlane(Velocity, fromStart.normalized);

        fallSpeed = body.isGrounded ? -2f : fallSpeed + Physics.gravity.y * deltaTime;
        Vector3 before = transform.position;
        body.Move((Velocity + Vector3.up * fallSpeed) * deltaTime);

        // Animate the distance really covered, so the legs stop when the player is blocked.
        Vector3 covered = (transform.position - before) / deltaTime;
        covered.y = 0f;
        Animate(Quaternion.Inverse(transform.rotation) * Vector3.ClampMagnitude(covered, sprintSpeed));
    }

    /// <summary>Puts the player back where they started, facing the way they first faced.</summary>
    public void ReturnToStart()
    {
        body.enabled = false;
        transform.position = startPosition;
        body.enabled = true;
        Velocity = Vector3.zero;
        fallSpeed = 0f;
        view.Face(startYaw);
    }

    // Removes the part of the movement that would bring the player too close to an unbroken object.
    Vector3 KeepClear(Vector3 velocity)
    {
        float speed = velocity.magnitude;
        if (speed < 0.01f) return velocity;

        Vector3 direction = velocity / speed;
        float radius = body.radius * 0.9f;
        Vector3 bottom = transform.position + Vector3.up * (radius + body.stepOffset);
        Vector3 top = transform.position + Vector3.up * (body.height - radius);
        foreach (RaycastHit hit in Physics.CapsuleCastAll(bottom, top, radius, direction, standoff * 2f,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance <= 0f) continue; // already touching; the hit has no usable normal
            Breakable target = hit.collider.GetComponentInParent<Breakable>();
            if (target == null || target.IsBroken) continue;

            Vector3 normal = hit.normal;
            normal.y = 0f;
            normal.Normalize();
            float gap = hit.distance * -Vector3.Dot(direction, normal) + radius;
            float approach = -Vector3.Dot(velocity, normal);
            if (gap < standoff && approach > 0f) velocity += normal * approach;
        }
        return velocity;
    }

    void Animate(Vector3 localVelocity)
    {
        float speed = localVelocity.magnitude;
        bool moving = speed > 0.15f;
        animator.SetBool(MovingId, moving);
        // Halfway between walking and sprinting, change from the combat step to the run.
        animator.SetBool(SprintingId, localVelocity.z > (forwardSpeed + sprintSpeed) * 0.5f);
        if (!moving) return;
        animator.SetFloat(SprintRateId, speed / sprintClipSpeed);

        Vector3 direction = localVelocity / speed;
        animator.SetFloat(MoveXId, direction.x, 0.08f, Time.deltaTime);
        animator.SetFloat(MoveYId, direction.z, 0.08f, Time.deltaTime);

        // Diagonals blend a forward/back clip with a side clip, which shortens the stride.
        float side = Mathf.Abs(direction.x) / (Mathf.Abs(direction.x) + Mathf.Abs(direction.z));
        float clipSpeed = new Vector2(side * sideClipSpeed, (1f - side) * (direction.z > 0f ? forwardClipSpeed : sideClipSpeed)).magnitude;
        animator.SetFloat(WalkRateId, speed / clipSpeed);
    }

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        Rigidbody piece = hit.rigidbody;
        if (piece == null || piece.isKinematic || piece.mass > maxPushMass || hit.moveDirection.y < -0.3f) return;
        Vector3 push = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z) * Velocity.magnitude;
        piece.linearVelocity = new Vector3(push.x, piece.linearVelocity.y, push.z);
    }
}
