using UnityEditor;
using UnityEngine;

// Adds the menu item "Oceanus > Put Coral In Front of Fish".
//
// Sorting layers draw in list order (later = on top). The coral uses the "shelter"
// layer, which sat BEFORE "Default" where the fish live, so fish drew over the coral.
// This moves "shelter" to just after "Default" so fish (player, prey, predators)
// swim BEHIND the coral and can hide there. Layers after Default, like the blue
// "overlay" tint, stay on top. This is a project setting, so it's saved for good.
public static class CoralLayerFix
{
    const string CoralLayer = "shelter";
    const string FishLayer = "Default";

    [MenuItem("Oceanus/Put Coral In Front of Fish")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Coral Layer",
                "Press Stop first, then run this again.", "OK");
            return;
        }

        Object tagManager = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0];
        SerializedObject so = new SerializedObject(tagManager);
        SerializedProperty layers = so.FindProperty("m_SortingLayers");

        int coral = IndexOf(layers, CoralLayer);
        int fish = IndexOf(layers, FishLayer);
        if (coral < 0 || fish < 0)
        {
            EditorUtility.DisplayDialog("Coral Layer",
                $"Couldn't find the '{CoralLayer}' or '{FishLayer}' sorting layer.", "OK");
            return;
        }

        if (coral > fish)
        {
            Debug.Log("Coral is already drawn in front of the fish. Nothing to change.");
            return;
        }

        // Moving coral from before the fish layer to where the fish layer is puts it
        // directly after Default, since everything in between shifts up by one.
        layers.MoveArrayElement(coral, fish);
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();

        Debug.Log("Coral ('shelter' layer) now draws in front of the fish. Sorting layer order: " +
                  string.Join(" > ", SortingLayerNames(layers)));
    }

    static int IndexOf(SerializedProperty layers, string name)
    {
        for (int i = 0; i < layers.arraySize; i++)
            if (layers.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == name)
                return i;
        return -1;
    }

    static string[] SortingLayerNames(SerializedProperty layers)
    {
        string[] names = new string[layers.arraySize];
        for (int i = 0; i < names.Length; i++)
            names[i] = layers.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue;
        return names;
    }
}
