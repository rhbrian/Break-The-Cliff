using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lets the player sit down cross-legged in the center of the pavilion to level up skills, and stand up again to train.
/// </summary>
[RequireComponent(typeof(PlayerSkills), typeof(PlayerMovement), typeof(FirstPersonLook))]
public class Meditation : MonoBehaviour
{
    [Tooltip("Where the player sits.")]
    [SerializeField] Transform spot;
    [Tooltip("How close the player has to be to sit down (meters).")]
    [SerializeField] float radius = 2f;
    [SerializeField] MeditationMenu menu;
    [SerializeField] InputAction meditate = new InputAction("Meditate", InputActionType.Button, "<Keyboard>/e");
    [SerializeField] InputAction leave = new InputAction("Leave", InputActionType.Button, "<Keyboard>/escape");
    [SerializeField] float blendTime = 0.15f;
    [Tooltip("Lengths of the SitDown and StandUp clips (seconds).")]
    [SerializeField] float sitDownTime = 34f / 30f;
    [SerializeField] float standUpTime = 34f / 30f;

    PlayerSkills skills;
    PlayerMovement movement;
    FirstPersonLook view;
    SkillLevels levels;
    Animator animator;
    CharacterController body;
    float wantedUntil;

    /// <summary>True from sitting down until the player stands again.</summary>
    public bool IsMeditating { get; private set; }

    public bool InReach => Vector3.ProjectOnPlane(transform.position - spot.position, Vector3.up).magnitude <= radius;

    void Awake()
    {
        skills = GetComponent<PlayerSkills>();
        movement = GetComponent<PlayerMovement>();
        view = GetComponent<FirstPersonLook>();
        levels = GetComponent<SkillLevels>();
        animator = GetComponent<Animator>();
        body = GetComponent<CharacterController>();
    }

    void OnEnable()
    {
        meditate.Enable();
        leave.Enable();
    }

    void OnDisable()
    {
        meditate.Disable();
        leave.Disable();
    }

    void Update()
    {
        if (IsMeditating) return;
        if (view.HasControl && meditate.WasPressedThisFrame()) wantedUntil = Time.time + 1.5f; // finish the current strike first
        if (Time.time < wantedUntil) TryBegin();
    }

    /// <summary>Sits down, if the player is at the spot and not in the middle of a strike.</summary>
    public bool TryBegin()
    {
        if (IsMeditating || !InReach || skills.OutOfGuard) return false;
        wantedUntil = 0f;
        StartCoroutine(Meditate());
        return true;
    }

    IEnumerator Meditate()
    {
        IsMeditating = true;
        movement.Stop();
        movement.enabled = skills.enabled = false;
        view.Seated = true;

        animator.CrossFadeInFixedTime("SitDown", blendTime);
        Vector3 from = transform.position;
        for (float t = 0f; t < sitDownTime; t += Time.deltaTime)
        {
            // Shuffle to the middle on the way down.
            Vector3 position = Vector3.Lerp(from, spot.position, Mathf.SmoothStep(0f, 1f, t / (sitDownTime * 0.7f)));
            body.Move(Vector3.ProjectOnPlane(position - transform.position, Vector3.up) + Vector3.down * 0.02f);
            yield return null;
        }

        menu.Open(levels);
        while (!leave.WasPressedThisFrame()) yield return null;
        menu.Close();
        view.LookDown = false;

        animator.CrossFadeInFixedTime("StandUp", blendTime);
        yield return new WaitForSeconds(standUpTime);
        view.Seated = false;
        movement.enabled = skills.enabled = true;
        IsMeditating = false;
    }
}
