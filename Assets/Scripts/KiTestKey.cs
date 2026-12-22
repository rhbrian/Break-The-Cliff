using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// For testing until herbs give ki: K goes to the next amount in the list, Shift+K back to none.
/// Does nothing in a release build.
/// </summary>
[RequireComponent(typeof(Ki))]
public class KiTestKey : MonoBehaviour
{
    [Tooltip("Years of ki, in rising order.")]
    [SerializeField] float[] steps = { 1f / 52f, 1f / 12f, 1f, 10f, 30f, 100f, 1000f };

    Ki ki;

    void Awake()
    {
        ki = GetComponent<Ki>();
        if (!Debug.isDebugBuild) enabled = false; // true in the editor
    }

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.kKey.wasPressedThisFrame) return;
        if (keyboard.shiftKey.isPressed) ki.Set(0f);
        else Next();
    }

    public void Next()
    {
        foreach (float step in steps)
        {
            if (step <= ki.Years * 1.001f) continue;
            ki.Set(step);
            return;
        }
    }
}
