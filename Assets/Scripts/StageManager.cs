using System.Collections;
using UnityEngine;

/// <summary>Runs the game loop: break the object, face the next one, and finish at the last one.</summary>
public class StageManager : MonoBehaviour
{
    [Tooltip("Objects to break, in order. Breaking the last one ends the game.")]
    [SerializeField] Breakable[] stages;
    [Tooltip("The first stage's object, already placed in the scene. Later ones line up with its front face.")]
    [SerializeField] Breakable current;
    [SerializeField] SkillLevels player;
    [SerializeField] EndScreen endScreen;
    [Tooltip("Seconds to watch the pieces fall before moving to the next object.")]
    [SerializeField] float nextStageDelay = 2.5f;
    [Tooltip("Black image covering the screen while the next object is put in place.")]
    [SerializeField] UnityEngine.UI.Graphic fade;
    [SerializeField] float fadeTime = 0.3f;
    [Tooltip("Seconds to watch the last object fall before the end screen appears.")]
    [SerializeField] float endDelay = 4f;

    FirstPersonLook view;
    PlayerMovement movement;
    Vector3 frontPosition;
    Quaternion spawnRotation;

    /// <summary>Current stage, starting at 1.</summary>
    public int Stage { get; private set; } = 1;

    void Awake()
    {
        view = player.GetComponent<FirstPersonLook>();
        movement = player.GetComponent<PlayerMovement>();
        spawnRotation = current.transform.rotation;
        frontPosition = current.transform.position - spawnRotation * Vector3.forward * current.FrontDepth;
        current.Broken += OnBroken;
    }

    void OnBroken()
    {
        player.LevelUpReadySkills();
        StartCoroutine(Stage >= stages.Length ? EndGame() : GoToNextStage());
    }

    IEnumerator EndGame()
    {
        yield return new WaitForSeconds(endDelay);
        view.enabled = false;
        endScreen.Open();
    }

    IEnumerator GoToNextStage()
    {
        yield return new WaitForSeconds(nextStageDelay);
        yield return Fade(1f);
        NextStage();
        yield return Fade(0f);
    }

    IEnumerator Fade(float target)
    {
        fade.enabled = true;
        Color color = fade.color;
        while (color.a != target)
        {
            color.a = Mathf.MoveTowards(color.a, target, Time.deltaTime / fadeTime);
            fade.color = color;
            yield return null;
        }
        fade.enabled = target > 0f;
    }

    void NextStage()
    {
        current.Broken -= OnBroken;
        Destroy(current.gameObject);
        Stage++;
        Breakable next = stages[Stage - 1];
        current = Instantiate(next, frontPosition + spawnRotation * Vector3.forward * next.FrontDepth, spawnRotation);
        movement.ReturnToStart(); // the player may have walked past where the new object appears
        current.Broken += OnBroken;
    }
}
