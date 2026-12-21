using UnityEngine;

/// <summary>
/// Style test: applies another set of materials (anime or weathered) in the scene it is placed in. Pieces that breakables create while
/// playing still arrive with the normal materials, so those are swapped for that style's versions here.
/// </summary>
[ExecuteAlways, DefaultExecutionOrder(1000)]
public class ToonStyle : MonoBehaviour
{
    static readonly int ToonLight = Shader.PropertyToID("_ToonLight");

    [Tooltip("Normal materials, in the same order as the toon versions below.")]
    public Material[] normal = { };
    public Material[] toon = { };

    [Tooltip("Light crater damage in anime bands. Off for realistic styles.")]
    public bool bandedCraters = true;

    void OnEnable() => Shader.SetGlobalFloat(ToonLight, bandedCraters ? 1f : 0f);
    void OnDisable() => Shader.SetGlobalFloat(ToonLight, 0f);

    Breakable[] breakables = { };
    int[] childCounts = { };

    void Start()
    {
        if (!Application.isPlaying) return;
        breakables = FindObjectsByType<Breakable>(FindObjectsInactive.Include);
        childCounts = new int[breakables.Length];
    }

    // A breakable adds its pieces when it is first hit, and again each time it comes back.
    void LateUpdate()
    {
        for (int i = 0; i < breakables.Length; i++)
        {
            if (breakables[i] == null || breakables[i].transform.childCount == childCounts[i]) continue;
            childCounts[i] = breakables[i].transform.childCount;
            foreach (Renderer part in breakables[i].GetComponentsInChildren<Renderer>(true)) Swap(part);
        }
    }

    public bool Swap(Renderer part)
    {
        Material[] used = part.sharedMaterials;
        bool changed = false;
        for (int i = 0; i < used.Length; i++)
        {
            int match = used[i] == null ? -1 : System.Array.IndexOf(normal, used[i]);
            if (match < 0) continue;
            used[i] = toon[match];
            changed = true;
        }
        if (changed) part.sharedMaterials = used;
        return changed;
    }
}
