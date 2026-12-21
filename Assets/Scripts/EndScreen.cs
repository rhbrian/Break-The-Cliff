using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Shown when the last stage breaks. Play again by clicking the button or pressing Enter.</summary>
public class EndScreen : MonoBehaviour
{
    [SerializeField] GameObject panel;
    [SerializeField] Button playAgain;

    public bool IsOpen => panel.activeSelf;

    void Awake()
    {
        panel.SetActive(false);
        playAgain.onClick.AddListener(Restart);
    }

    public void Open() => panel.SetActive(true);

    void Update()
    {
        if (IsOpen && Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame) Restart();
    }

    void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().name);
}
