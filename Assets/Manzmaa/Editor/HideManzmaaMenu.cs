using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools/Manzmaa/Hide Manzmaa (For Recording): a tick means that she, her bubble and her text strip aren't seen.
/// Click it again to bring her back. It's the Hidden box on the Manzmaa object, saved with the scene.
/// </summary>
static class HideManzmaaMenu
{
    const string Item = "Tools/Manzmaa/Hide Manzmaa (For Recording)";

    static SerializedProperty Hidden()
    {
        var her = Object.FindAnyObjectByType<ManzmaaCharacter>(FindObjectsInactive.Include);
        return her != null ? new SerializedObject(her).FindProperty("hidden") : null;
    }

    [MenuItem(Item)]
    static void Toggle()
    {
        SerializedProperty hidden = Hidden();
        hidden.boolValue = !hidden.boolValue;
        hidden.serializedObject.ApplyModifiedProperties();
        EditorSceneManager.SaveScene(((Component)hidden.serializedObject.targetObject).gameObject.scene);
        Debug.Log(hidden.boolValue ? "Manzmaa and her words are hidden." : "Manzmaa is back.");
    }

    [MenuItem(Item, true)]
    static bool Check()
    {
        SerializedProperty hidden = Hidden();
        Menu.SetChecked(Item, hidden != null && hidden.boolValue);
        return hidden != null && !EditorApplication.isPlaying;      // Play mode would forget it
    }
}
