using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Persistent-UI helper. Restart button reloads the active scene (or loads a named scene
/// if one is set); Book button toggles a target object.</summary>
public class TutorialRestart : MonoBehaviour
{
    [Tooltip("Optional object the Book button toggles (e.g. the storybook).")]
    [SerializeField] private GameObject bookTarget;

    [Tooltip("Scene the Restart button loads. Leave empty to reload the active scene (Scene1's " +
             "behaviour). In Scene2 set this to \"Scene1\" so Restart returns to the start.")]
    [SerializeField] private string restartSceneName = "";

    /// <summary>
    /// Restart: load <see cref="restartSceneName"/> if one is set, otherwise reload the active
    /// scene (restarts the whole experience, tutorial included).
    /// </summary>
    public void RestartScene()
    {
        Time.timeScale = 1f;
        if (!string.IsNullOrEmpty(restartSceneName))
            SceneManager.LoadScene(restartSceneName);
        else
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>Toggle the assigned book target's active state.</summary>
    public void ToggleBook()
    {
        if (bookTarget != null)
            bookTarget.SetActive(!bookTarget.activeSelf);
    }
}
