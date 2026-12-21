using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// First-person view: the mouse turns the body left/right and tilts the camera up/down.
/// The camera stays steady while standing and walking, and follows the head during skills.
/// The head mesh is hidden from view.
/// </summary>
[RequireComponent(typeof(Animator))]
public class FirstPersonLook : MonoBehaviour
{
    [SerializeField] Camera playerCamera;
    [SerializeField] Renderer headRenderer;
    [Tooltip("Eye position relative to the head bone: right, up, forward (meters).")]
    [SerializeField] Vector3 eyeOffset = new Vector3(0f, 0.1f, 0.1f);
    [Tooltip("Degrees turned per unit of mouse movement.")]
    [SerializeField] float sensitivity = 0.1f;
    [SerializeField, Range(0f, 89f)] float maxPitch = 80f;
    [Tooltip("How far down the player looks while seated (degrees).")]
    [SerializeField] float seatedPitch = 44f;
    [Tooltip("Seconds to change between the steady camera and following the head during a skill.")]
    [SerializeField] float followBlendTime = 0.15f;
    [SerializeField] InputAction look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");

    PlayerSkills skills;
    Transform headBone;
    Transform spineBone;
    Vector3 spineRestPosition;
    Vector3? steadyHead;
    float follow;
    float yaw;
    float pitch;
    int captureFrame = -1;
    bool seated;
    float standingPitch;

    /// <summary>True once the mouse is captured. The click that captures it does not count as a skill.</summary>
    public bool HasControl => Cursor.lockState == CursorLockMode.Locked && Time.frameCount > captureFrame;

    /// <summary>
    /// While the player is seated the camera follows the head, looks a little down, and the mouse is free for menus.
    /// </summary>
    public bool Seated
    {
        get => seated;
        set
        {
            seated = value;
            LookDown = value;
            if (!value)
            {
                CaptureMouse();
                return;
            }
            standingPitch = pitch;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    /// <summary>While seated: look down at the crossed legs, or back up to where the player looked before.</summary>
    public bool LookDown { get; set; }

    void Awake()
    {
        headBone = GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
        spineBone = GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Spine);
        spineRestPosition = spineBone.localPosition;
        skills = GetComponent<PlayerSkills>();
        yaw = transform.eulerAngles.y;
        // Keep the head's shadow, but never draw it in front of the camera.
        if (headRenderer != null) headRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
    }

    void OnEnable()
    {
        look.Enable();
        CaptureMouse();
    }

    void OnDisable()
    {
        look.Disable();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Update()
    {
        if (seated)
        {
            pitch = Mathf.Lerp(pitch, LookDown ? seatedPitch : standingPitch, 1f - Mathf.Exp(-4f * Time.deltaTime));
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) CaptureMouse();
            return;
        }

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        Vector2 delta = look.ReadValue<Vector2>() * sensitivity;
        yaw += delta.x;
        pitch = Mathf.Clamp(pitch - delta.y, -maxPitch, maxPitch);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    // After the animation has moved the head bone for this frame.
    void LateUpdate()
    {
        if (playerCamera == null || headBone == null) return;

        // The Animator does not reset this bone's position, so undo last frame's adjustment first.
        spineBone.localPosition = spineRestPosition;

        // The guard stance on the first frame sets the steady eye position.
        Vector3 head = transform.InverseTransformPoint(headBone.position);
        steadyHead ??= head;
        follow = Mathf.MoveTowards(follow, seated || skills != null && skills.OutOfGuard ? 1f : 0f, Time.deltaTime / followBlendTime);
        // Long steps lower the hips. Keep the upper body level so the hands stay still in view.
        spineBone.position += transform.up * ((steadyHead.Value.y - head.y) * (1f - follow));
        head = Vector3.Lerp(steadyHead.Value, head, follow);

        playerCamera.transform.SetPositionAndRotation(
            transform.TransformPoint(head + eyeOffset),
            transform.rotation * Quaternion.Euler(pitch, 0f, 0f));
    }

    /// <summary>Turns the player to face a direction and levels the view.</summary>
    public void Face(float newYaw)
    {
        yaw = newYaw;
        pitch = 0f;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    void CaptureMouse()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        captureFrame = Time.frameCount;
    }
}
