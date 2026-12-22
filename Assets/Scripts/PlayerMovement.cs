using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Walks the player with WASD or the arrow keys, relative to where they are looking. Hold Shift to sprint forward,
/// and press Space to jump.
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

    [SerializeField] float forwardSpeed = 1.02f;
    [Tooltip("Speed when stepping sideways or backwards (m/s).")]
    [SerializeField] float sideSpeed = 0.9f;
    [SerializeField] float sprintSpeed = 8f;
    [Tooltip("How quickly the player starts and stops (m/s per second).")]
    [SerializeField] float acceleration = 14f;
    [Tooltip("How high the player jumps (meters).")]
    [SerializeField] float jumpHeight = 1.2f;
    [Tooltip("Closest distance to an unbroken object, leaving room to step into a strike (meters).")]
    [SerializeField] float standoff = 1.28f;
    [Tooltip("How far the player can walk from where they started (meters).")]
    [SerializeField] float maxDistance = 80f;

    [Header("Animation")]
    [Tooltip("Ground speed that matches the walk clips at normal playback speed (m/s).")]
    [SerializeField] float forwardClipSpeed = 1.105f;
    [SerializeField] float sideClipSpeed = 1.105f;
    [SerializeField] float sprintClipSpeed = 3.97f;

    [Header("Rubble")]
    [Tooltip("Loose pieces up to this mass are pushed aside when walked into (kg).")]
    [SerializeField] float maxPushMass = 150f;

    [SerializeField] InputAction move = new InputAction("Move", InputActionType.Value);
    [SerializeField] InputAction sprint = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/shift");
    [SerializeField] InputAction jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");

    // A jump still counts when Space is pressed just before landing, or just after running off an edge (seconds).
    const float JumpLeeway = 0.12f;

    /// <summary>Current walking velocity in world space (m/s).</summary>
    public Vector3 Velocity { get; private set; }

    CharacterController body;
    PlayerSkills skills;
    FirstPersonLook view;
    Animator animator;
    Vector3 startPosition;
    float startYaw;
    float fallSpeed;
    float airTime; // seconds since the player last stood on something
    float jumpWanted; // seconds left in which a pressed jump still counts
    bool jumped;
    Vector3 stepOffset;
    Vector3 stepTravelled;
    bool lunge;
    float stepStart;
    float stepArrive;
    float stepLeave;
    float stepHome;
    float stepTime;
    float stepFrom;
    float stepBlend;
    float stepProgress;
    bool stepping;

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
        jump.Enable();
    }

    void OnDisable()
    {
        move.Disable();
        sprint.Disable();
        jump.Disable();
    }

    void Update()
    {
        if (view.HasControl && jump.WasPressedThisFrame()) Jump();
        Move(view.HasControl ? move.ReadValue<Vector2>() : Vector2.zero, view.HasControl && sprint.IsPressed(), Time.deltaTime);
    }

    /// <summary>Jumps on the next move, if the player is standing or about to land.</summary>
    public void Jump() => jumpWanted = JumpLeeway;

    /// <summary>Moves one frame. Input is right (x) and forward (y), from -1 to 1.</summary>
    public void Move(Vector2 input, bool wantsSprint, float deltaTime)
    {
        if (deltaTime <= 0f) return;
        input = skills.IsBusy ? Vector2.zero : Vector2.ClampMagnitude(input, 1f);

        var target = new Vector3(input.x * sideSpeed, 0f, input.y * (input.y <= 0f ? sideSpeed : wantsSprint ? sprintSpeed : forwardSpeed));
        // A strike in the air does not stop the jump.
        Vector3 wanted = skills.IsBusy && airTime > JumpLeeway ? Velocity : transform.rotation * target;
        Velocity = Vector3.MoveTowards(Velocity, wanted, acceleration * deltaTime);
        // Also look where the player is trying to go: while sliding along an object, the velocity points past it.
        Velocity = KeepClear(Velocity, wanted);
        Velocity = KeepClear(Velocity, Velocity);

        Vector3 fromStart = transform.position + Velocity * deltaTime - startPosition;
        fromStart.y = 0f;
        if (fromStart.magnitude > maxDistance && Vector3.Dot(Velocity, fromStart) > 0f)
            Velocity = Vector3.ProjectOnPlane(Velocity, fromStart.normalized);

        UpdateFall(deltaTime);
        Vector3 before = transform.position;
        CollisionFlags touched = body.Move((Velocity + Vector3.up * fallSpeed) * deltaTime);
        if ((touched & CollisionFlags.Above) != 0) fallSpeed = Mathf.Min(fallSpeed, 0f);
        Vector3 covered = (transform.position - before) / deltaTime;
        TakeStep(deltaTime);

        // Animate the distance really covered, so the legs stop when the player is blocked.
        covered.y = 0f;
        Animate(Quaternion.Inverse(transform.rotation) * Vector3.ClampMagnitude(covered, sprintSpeed));
    }

    void UpdateFall(float deltaTime)
    {
        if (body.isGrounded && fallSpeed <= 0f)
        {
            airTime = 0f;
            jumped = false;
            fallSpeed = -2f - Velocity.magnitude; // enough to stay on the ground when running downhill
        }
        else
        {
            if (airTime == 0f && !jumped) fallSpeed = 0f; // ran off an edge
            airTime += deltaTime;
            fallSpeed += Physics.gravity.y * deltaTime;
        }

        if (jumpWanted <= 0f) return;
        jumpWanted -= deltaTime;
        if (jumped || airTime > JumpLeeway || skills.IsBusy || OnSteepGround()) return;
        jumpWanted = 0f;
        jumped = true;
        fallSpeed = Mathf.Sqrt(2f * -Physics.gravity.y * jumpHeight);
    }

    // Slopes that are too steep to walk up are also too steep to jump up.
    bool OnSteepGround() =>
        Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground, 1.5f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
        && Vector3.Angle(ground.normal, Vector3.up) > body.slopeLimit;

    /// <summary>
    /// Steps by an offset to line up a strike, then steps back. The timing matches the footwork in the skill clips:
    /// the step ends shortly before the impact, or exactly on it for a lunge, and the return starts shortly after.
    /// </summary>
    /// <param name="startTime">Where in the clip the skill starts.</param>
    /// <param name="blendTime">How long the clip takes to blend in; the part of the step before startTime is caught up in that time.</param>
    public void StepIn(Vector3 offset, float impactTime, float clipLength, bool landWithStrike, float startTime, float blendTime)
    {
        // A strike that cuts off the end of another one also takes over what is left of its way back.
        stepTravelled = stepping ? stepTravelled * stepProgress : Vector3.zero;
        float recovery = clipLength - impactTime;
        stepOffset = offset;
        lunge = landWithStrike;
        stepStart = lunge ? impactTime * 0.4f : 0f;
        stepArrive = lunge ? impactTime : impactTime * 0.75f;
        stepLeave = impactTime + recovery * 0.3f;
        stepHome = impactTime + recovery * 0.9f;
        stepTime = stepFrom = startTime;
        stepBlend = Mathf.Max(blendTime, 0.01f);
        stepProgress = 0f;
        stepping = true;
    }

    void TakeStep(float deltaTime)
    {
        if (!stepping) return;
        stepTime += deltaTime * animator.speed; // pauses with the strike on contact
        bool returning = stepTime >= stepLeave;
        float progress = returning
            ? 1f - Mathf.SmoothStep(0f, 1f, (stepTime - stepLeave) / (stepHome - stepLeave))
            : StepProgress(Mathf.Clamp01((stepTime - stepStart) / (stepArrive - stepStart))) * Mathf.Clamp01((stepTime - stepFrom) / stepBlend);

        Vector3 before = transform.position;
        // Go back only as far as the player really came, in case something blocked the step.
        body.Move((returning ? stepTravelled : stepOffset) * (progress - stepProgress));
        stepProgress = progress;
        if (!returning) stepTravelled += Vector3.ProjectOnPlane(transform.position - before, Vector3.up);
        else if (progress <= 0f) stepping = false;
    }

    // A lunge accelerates all the way into the target.
    float StepProgress(float t) => lunge ? t * t : Mathf.SmoothStep(0f, 1f, t);

    /// <summary>Stands still right away.</summary>
    public void Stop()
    {
        Velocity = Vector3.zero;
        stepping = false;
        animator.SetBool(MovingId, false);
        animator.SetBool(SprintingId, false);
    }

    /// <summary>Puts the player back where they started, facing the way they first faced.</summary>
    public void ReturnToStart()
    {
        body.enabled = false;
        transform.position = startPosition;
        body.enabled = true;
        Velocity = Vector3.zero;
        stepping = false;
        fallSpeed = jumpWanted = 0f;
        view.Face(startYaw);
    }

    // Removes the part of the movement that would bring the player too close to an unbroken object in the given direction.
    Vector3 KeepClear(Vector3 velocity, Vector3 heading)
    {
        if (heading.magnitude < 0.01f) return velocity;

        Vector3 direction = heading.normalized;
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
        bool moving = speed > 0.15f && airTime <= JumpLeeway && !jumped; // hold the guard in the air
        animator.SetBool(MovingId, moving);
        // Halfway between walking and sprinting, change from the combat step to the run.
        animator.SetBool(SprintingId, moving && localVelocity.z > (forwardSpeed + sprintSpeed) * 0.5f);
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
