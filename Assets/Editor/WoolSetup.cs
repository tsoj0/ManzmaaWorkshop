using UnityEngine;
using UnityEditor;

public class WoolSetup : EditorWindow
{
    [MenuItem("Tools/Setup Wool Children")]
    static void SetupWool()
    {
        // Make sure "Wool" tag exists
        // You still need to manually add "Wool" tag in Tags & Layers first!

        GameObject selected = Selection.activeGameObject;

        if (selected == null)
        {
            Debug.LogError("Select the sheep GameObject first!");
            return;
        }

        int count = 0;

        foreach (Transform child in selected.GetComponentsInChildren<Transform>())
        {
            if (child.gameObject == selected) continue; // skip parent

            // Add tag
            child.gameObject.tag = "Wool";

            // Add collider if missing
            if (child.GetComponent<Collider>() == null)
                child.gameObject.AddComponent<BoxCollider>();

            count++;
        }

        Debug.Log($"Setup complete! {count} wool objects tagged and colliders added.");
    }
}