using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Two ticks under Tools/Manzmaa. A tick means hidden, click it again to bring it back. Both are saved with the scene.
///   Hide Manzmaa (For Recording): she, her bubble and her text strip (the Hidden box on the Manzmaa object).
///   Hide The Three-Button Screen: the small screen with Previous / Restart / Next (Switched Off on NavHUD).
/// </summary>
static class HideManzmaaMenu
{
    const string Her = "Tools/Manzmaa/Hide Manzmaa (For Recording)", Screen = "Tools/Manzmaa/Hide The Three-Button Screen";

    [MenuItem(Her)] static void ToggleHer() => Toggle<ManzmaaCharacter>("hidden");
    [MenuItem(Her, true)] static bool CheckHer() => Check<ManzmaaCharacter>(Her, "hidden");
    [MenuItem(Screen)] static void ToggleScreen() => Toggle<LazyFollowPanel>("switchedOff");
    [MenuItem(Screen, true)] static bool CheckScreen() => Check<LazyFollowPanel>(Screen, "switchedOff");

    static SerializedProperty Box<T>(string name) where T : Component
    {
        var it = Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
        return it != null ? new SerializedObject(it).FindProperty(name) : null;
    }

    static void Toggle<T>(string name) where T : Component
    {
        SerializedProperty box = Box<T>(name);
        box.boolValue = !box.boolValue;
        box.serializedObject.ApplyModifiedProperties();
        EditorSceneManager.SaveScene(((Component)box.serializedObject.targetObject).gameObject.scene);
    }

    static bool Check<T>(string item, string name) where T : Component
    {
        SerializedProperty box = Box<T>(name);
        Menu.SetChecked(item, box != null && box.boolValue);
        return box != null && !EditorApplication.isPlaying;      // Play mode would forget it
    }
}
