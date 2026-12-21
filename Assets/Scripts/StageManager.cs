using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Runs the game loop: break the objects in order, each in its own place on the map, and finish at the last one.
/// Objects that share a place with an earlier one start inactive and appear, behind a fade, when it is their turn.
/// </summary>
public class StageManager : MonoBehaviour
{
    [Serializable]
    public struct StageInfo
    {
        [Tooltip("The object to break, placed in the scene.")]
        public Breakable target;
        [Tooltip("Shown on screen during this stage.")]
        public string objective;
    }

    [Tooltip("Objects to break, in order. Breaking the last one ends the game.")]
    [SerializeField] StageInfo[] stages;
    [SerializeField] SkillLevels player;
    [SerializeField] EndScreen endScreen;
    [SerializeField] Text objectiveLabel;
    [Tooltip("Seconds to watch the pieces fall before an object appears in the same place.")]
    [SerializeField] float nextStageDelay = 2.5f;
    [Tooltip("Black image covering the screen while the next object is put in place.")]
    [SerializeField] Graphic fade;
    [SerializeField] float fadeTime = 0.3f;
    [Tooltip("Seconds to watch the last object fall before the end screen appears.")]
    [SerializeField] float endDelay = 4f;

    FirstPersonLook view;
    PlayerMovement movement;

    /// <summary>Current stage, starting at 1.</summary>
    public int Stage { get; private set; } = 1;

    /// <summary>The object to break now.</summary>
    public Breakable Current => stages[Stage - 1].target;

    void Awake()
    {
        view = player.GetComponent<FirstPersonLook>();
        movement = player.GetComponent<PlayerMovement>();
        foreach (StageInfo stage in stages) stage.target.CanBeHit = false;
        BeginStage();
    }

    void BeginStage()
    {
        Current.CanBeHit = true;
        Current.Broken += OnBroken;
        objectiveLabel.text = stages[Stage - 1].objective;
    }

    void OnBroken()
    {
        Current.Broken -= OnBroken;
        player.LevelUpReadySkills();
        if (Stage >= stages.Length)
        {
            StartCoroutine(EndGame());
        }
        else if (stages[Stage].target.gameObject.activeSelf)
        {
            Stage++;
            BeginStage();
        }
        else
        {
            StartCoroutine(RevealNext());
        }
    }

    IEnumerator EndGame()
    {
        objectiveLabel.text = "";
        yield return new WaitForSeconds(endDelay);
        view.enabled = false;
        endScreen.Open();
    }

    // The next object takes the place of the broken one.
    IEnumerator RevealNext()
    {
        yield return new WaitForSeconds(nextStageDelay);
        yield return Fade(1f);
        Destroy(Current.gameObject);
        Stage++;
        Current.gameObject.SetActive(true);
        BeginStage();
        movement.ReturnToStart(); // the player may be standing where the new object appears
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
}
