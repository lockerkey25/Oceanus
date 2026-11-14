using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
// Menu: Oceanus > Setup (already done) > Create Bird Stage (Overfishing)
// Makes the nearly empty scene "Overfishing" (a camera, a Global Light 2D and an audio listener) and adds it
// to Build Settings after the Reef. BirdStage builds everything else when the scene starts.
// Dev tests (Oceanus > Dev): Start Bird Stage, Bird Stage Starts Near The End, Reef Net Comes Quickly.
public static class BirdStageSetup
{
    const string ScenePath = "Assets/Scenes/Overfishing.unity";
    const string UrpRuntime = "Unity.RenderPipelines.Universal.Runtime";

    [MenuItem("Oceanus/Setup (already done)/Create Bird Stage (Overfishing)", false, 302)]
    public static void Create()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        Camera cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.78f, 0.95f, 1f);
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        camGo.AddComponent<AudioListener>();
        System.Type data = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, " + UrpRuntime);
        if (data != null) camGo.AddComponent(data);

        GameObject light = new GameObject("Global Light 2D");
        System.Type t = System.Type.GetType("UnityEngine.Rendering.Universal.Light2D, " + UrpRuntime);
        if (t != null)
        {
            Component c = light.AddComponent(t);
            SerializedObject so = new SerializedObject(c);
            SerializedProperty type = so.FindProperty("m_LightType");
            if (type != null) { type.intValue = 4; so.ApplyModifiedPropertiesWithoutUndo(); }   // 4 = Global
        }
        else Debug.LogWarning("Bird stage: Light2D type not found; BirdStage will add one at run time.");

        System.IO.Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildSettings();
        Debug.Log("Created " + ScenePath + " and added it to Build Settings. Use Oceanus > Dev > Start Bird Stage to try it.");
    }

    static void AddToBuildSettings()
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == ScenePath)) return;
        int after = scenes.FindIndex(s => s.path == "Assets/Scenes/Reef.unity");
        var entry = new EditorBuildSettingsScene(ScenePath, true);
        if (after >= 0) scenes.Insert(after + 1, entry); else scenes.Add(entry);
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    [MenuItem("Oceanus/Dev/Start Bird Stage", false, 101)]
    static void StartBird()
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        if (!System.IO.File.Exists(ScenePath)) Create();
        else AddToBuildSettings();
        if (!System.IO.File.Exists(ScenePath)) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        OceanusDevToggles.PlayOpenSceneOnce();
    }

    const string NearEndMenu = "Oceanus/Dev/Bird Stage Starts Near The End";
    [MenuItem(NearEndMenu, false, 140)]
    static void ToggleNearEnd()
    {
        bool on = !EditorPrefs.GetBool(SceneFlow.DevBirdNearEndKey, false);
        EditorPrefs.SetBool(SceneFlow.DevBirdNearEndKey, on);
        Debug.Log(on ? "Dev: the bird stage starts with the sea mostly covered in oil." : "Dev: the bird stage starts clean.");
    }
    [MenuItem(NearEndMenu, true)]
    static bool ToggleNearEndCheck()
    {
        Menu.SetChecked(NearEndMenu, EditorPrefs.GetBool(SceneFlow.DevBirdNearEndKey, false));
        return true;
    }

    const string QuickNetMenu = "Oceanus/Dev/Reef Net Comes Quickly";
    [MenuItem(QuickNetMenu, false, 141)]
    static void ToggleQuickNet()
    {
        bool on = !EditorPrefs.GetBool(SceneFlow.DevQuickNetKey, false);
        EditorPrefs.SetBool(SceneFlow.DevQuickNetKey, on);
        Debug.Log(on ? "Dev: the Reef net drops after a few metres of swimming." : "Dev: the Reef net comes at the normal distance.");
    }
    [MenuItem(QuickNetMenu, true)]
    static bool ToggleQuickNetCheck()
    {
        Menu.SetChecked(QuickNetMenu, EditorPrefs.GetBool(SceneFlow.DevQuickNetKey, false));
        return true;
    }
}
