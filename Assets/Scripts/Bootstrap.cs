using UnityEngine;

/// <summary>
/// Entry point. Because it runs automatically after any scene loads, you can open the project,
/// press Play in an empty scene, and the whole game builds itself from code.
/// </summary>
public static class Bootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Start()
    {
        if (Object.FindAnyObjectByType<Game>() != null) return;
        var go = new GameObject("The Blue Ace");
        go.AddComponent<Game>();
    }
}
