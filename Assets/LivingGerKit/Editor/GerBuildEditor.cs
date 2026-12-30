using UnityEditor;
using UnityEngine;

/// <summary>Buttons for the building animation, in the Inspector of Ger_Living > Building. They work in Play mode.</summary>
[CustomEditor(typeof(GerBuild))]
public class GerBuildEditor : Editor
{
    public override bool RequiresConstantRepaint() => Application.isPlaying;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var build = (GerBuild)target;
        EditorGUILayout.Space();
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Press Play to see the ger being built. The buttons appear here.", MessageType.Info);
            return;
        }

        string step = build.IsBuilding ? $"{build.CurrentStep + 1}. {build.StepName(build.CurrentStep)}" : "The ger is ready";
        EditorGUILayout.LabelField(step, EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        float clock = EditorGUILayout.Slider("Seconds", build.IsBuilding ? build.Clock : build.Length, 0f, build.Length);
        if (EditorGUI.EndChangeCheck()) { build.Pause(); build.SetClock(clock); }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Previous")) build.PreviousStep();
        if (GUILayout.Button(build.IsPlaying ? "Pause" : "Play")) build.TogglePlay();
        if (GUILayout.Button("Next")) build.NextStep();
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Start again")) build.Restart();
        if (GUILayout.Button("Finish")) build.Finish();
        EditorGUILayout.EndHorizontal();
    }
}
