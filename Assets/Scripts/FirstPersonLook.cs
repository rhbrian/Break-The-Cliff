using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// First-person view: the mouse turns the body left/right and tilts the camera up/down.
/// The camera follows the animated head bone, and the head mesh is hidden from view.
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
    [SerializeField] InputAction look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");

    Transform headBone;
    float yaw;
    float pitch;
    int captureFrame = -1;

    /// <summary>True once the mouse is captured. The click that captures it does not count as a skill.</summary>
    public bool HasControl => Cursor.lockState == CursorLockMode.Locked && Time.frameCount > captureFrame;

    void Awake()
    {
        headBone = GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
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
        playerCamera.transform.SetPositionAndRotation(
            headBone.position + transform.rotation * eyeOffset,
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
