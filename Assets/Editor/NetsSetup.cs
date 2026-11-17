using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Menu items for the fishing nets.
//   Oceanus > Nets > Add Nets To Reef        adds a "Reef Nets" object (ReefNets) to the Reef and saves.
//   Oceanus > Nets > Remove Nets From Reef   deletes it again and saves.
//   Oceanus > Nets > Show Karma / Reset Karma
// The shark chase needs no setup: its nets and seabed hazards are made by ChaseLevel at run
// time (toggles "Nets" and "Seabed Hazards" on the ChaseLevel, "Net Start Seconds" on the ChaseDirector).
public static class NetsSetup
{
    const string ObjectName = "Reef Nets";
    static string ReefPath => $"Assets/Scenes/{SceneFlow.Game}.unity";

    [MenuItem("Oceanus/Nets/Add Nets To Reef", false, 70)]
    public static void AddToReef()
    {
        Scene reef = OpenReef();
        if (!reef.IsValid()) return;

        GameObject existing = Find(reef);
        if (existing != null)
        {
            Selection.activeGameObject = existing;
            EditorUtility.DisplayDialog("Reef Nets", "The Reef already has a \"Reef Nets\" object. It is selected.", "OK");
            return;
        }

        GameObject go = new GameObject(ObjectName);
        SceneManager.MoveGameObjectToScene(go, reef);
        go.AddComponent<ReefNets>();
        Undo.RegisterCreatedObjectUndo(go, "Add Reef Nets");
        EditorSceneManager.MarkSceneDirty(reef);
        EditorSceneManager.SaveScene(reef);
        Selection.activeGameObject = go;
        Debug.Log("Reef Nets added to the Reef and saved. Press Play: nets are scattered in open water, some with trapped fish.");
    }

    [MenuItem("Oceanus/Nets/Remove Nets From Reef", false, 71)]
    public static void RemoveFromReef()
    {
        Scene reef = OpenReef();
        if (!reef.IsValid()) return;
        GameObject existing = Find(reef);
        if (existing == null)
        {
            EditorUtility.DisplayDialog("Reef Nets", "There is no \"Reef Nets\" object in the Reef.", "OK");
            return;
        }
        Undo.DestroyObjectImmediate(existing);
        EditorSceneManager.MarkSceneDirty(reef);
        EditorSceneManager.SaveScene(reef);
        Debug.Log("Reef Nets removed from the Reef and saved.");
    }

    [MenuItem("Oceanus/Nets/Show Karma", false, 90)]
    public static void ShowKarma()
    {
        Debug.Log($"Karma: {Karma.Value} (fish freed: {Karma.CountOf("Freed fish")})");
    }

    [MenuItem("Oceanus/Nets/Reset Karma", false, 91)]
    public static void ResetKarma()
    {
        Karma.ResetRun();
        Debug.Log("Karma reset to 0.");
    }

    static Scene OpenReef()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Reef Nets", "Press Stop first, then run this again.", "OK");
            return default;
        }
        Scene active = SceneManager.GetActiveScene();
        if (active.path == ReefPath) return active;
        if (!File.Exists(ReefPath))
        {
            EditorUtility.DisplayDialog("Reef Nets", $"Couldn't find {ReefPath}.", "OK");
            return default;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return default;
        return EditorSceneManager.OpenScene(ReefPath, OpenSceneMode.Single);
    }

    static GameObject Find(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == ObjectName || root.GetComponent<ReefNets>() != null) return root;
        return null;
    }
}
