using System.Collections;
using UnityEngine;

/// <summary>Runs the game loop: break the object, choose an upgrade, then face the next object.</summary>
public class StageManager : MonoBehaviour
{
    [Tooltip("Objects to break, in order. The last one repeats until more stages are added.")]
    [SerializeField] Breakable[] stages;
    [Tooltip("The first stage's object, already placed in the scene. Later ones appear in the same spot.")]
    [SerializeField] Breakable current;
    [SerializeField] SkillLevels player;
    [SerializeField] UpgradeMenu menu;
    [Tooltip("Seconds to watch the pieces fall before the upgrade choice appears.")]
    [SerializeField] float menuDelay = 1.5f;

    FirstPersonLook view;
    Vector3 spawnPosition;
    Quaternion spawnRotation;

    /// <summary>Current stage, starting at 1.</summary>
    public int Stage { get; private set; } = 1;

    void Awake()
    {
        view = player.GetComponent<FirstPersonLook>();
        current.transform.GetPositionAndRotation(out spawnPosition, out spawnRotation);
        current.Broken += OnBroken;
    }

    void OnBroken() => StartCoroutine(OfferUpgrade());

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
        current = Instantiate(stages[Mathf.Min(Stage, stages.Length) - 1], spawnPosition, spawnRotation);
        current.Broken += OnBroken;
    }
}
