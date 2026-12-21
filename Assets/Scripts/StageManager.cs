using System.Collections;
using UnityEngine;

/// <summary>Runs the game loop: break the object, choose an upgrade, face the next object, and finish at the last one.</summary>
public class StageManager : MonoBehaviour
{
    [Tooltip("Objects to break, in order. Breaking the last one ends the game.")]
    [SerializeField] Breakable[] stages;
    [Tooltip("The first stage's object, already placed in the scene. Later ones line up with its front face.")]
    [SerializeField] Breakable current;
    [SerializeField] SkillLevels player;
    [SerializeField] UpgradeMenu menu;
    [SerializeField] EndScreen endScreen;
    [Tooltip("Seconds to watch the pieces fall before the upgrade choice appears.")]
    [SerializeField] float menuDelay = 1.5f;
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

    void OnBroken() => StartCoroutine(Stage >= stages.Length ? EndGame() : OfferUpgrade());

    IEnumerator EndGame()
    {
        yield return new WaitForSeconds(endDelay);
        view.enabled = false;
        endScreen.Open();
    }

    IEnumerator OfferUpgrade()
    {
        yield return new WaitForSeconds(menuDelay);
        if (!player.CanUpgradeAny)
        {
            NextStage();
            yield break;
        }
        view.enabled = false; // frees the mouse and blocks skills while choosing
        menu.Open(player, OnUpgradeChosen);
    }

    void OnUpgradeChosen(SkillType skill)
    {
        player.Upgrade(skill);
        view.enabled = true;
        NextStage();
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
