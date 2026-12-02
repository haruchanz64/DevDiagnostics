using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Haru.Diagnostics.BugReporting
{
    /// <summary>
    /// Collects a lightweight <see cref="SceneSnapshot"/> describing loaded Unity scenes, the main camera pose,
    /// and root GameObjects in the active scene.
    /// </summary>
    public static class SceneSnapshotCollector
    {
        /// <summary>
        /// Captures active and loaded scene names, <see cref="Camera.main"/> transform pose,
        /// and component summaries for root GameObjects in the active scene.
        /// </summary>
        /// <param name="maxRootObjects">Maximum number of active scene root GameObjects to inspect.</param>
        /// <returns>A populated <see cref="SceneSnapshot"/> for the current scene state.</returns>
        public static SceneSnapshot Capture(int maxRootObjects = 64)
        {
            var snapshot = new SceneSnapshot();
            Scene active = SceneManager.GetActiveScene();
            snapshot.activeSceneName = active.IsValid() ? active.name : "(None)";

            int sceneCount = SceneManager.sceneCount;
            for (int i = 0; i < sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (s.IsValid())
                    snapshot.loadedScenes.Add(s.name);
            }

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                snapshot.mainCameraPosition = mainCam.transform.position.ToString("F2");
                snapshot.mainCameraRotationEuler = mainCam.transform.eulerAngles.ToString("F1");
            }

            if (active.IsValid())
            {
                GameObject[] roots = active.GetRootGameObjects();
                int limit = Mathf.Min(roots.Length, maxRootObjects);
                var sb = new StringBuilder();

                for (int i = 0; i < limit; i++)
                {
                    GameObject go = roots[i];
                    if (go == null)
                        continue;

                    sb.Clear();
                    Component[] comps = go.GetComponents<Component>();
                    for (int c = 0; c < comps.Length; c++)
                    {
                        if (c > 0) sb.Append(", ");
                        sb.Append(comps[c] != null ? comps[c].GetType().Name : "MissingScript");
                    }

                    snapshot.rootObjects.Add(new SceneObjectSummary
                    {
                        name = go.name,
                        activeInHierarchy = go.activeInHierarchy,
                        childCount = go.transform.childCount,
                        position = go.transform.position.ToString("F2"),
                        components = sb.ToString()
                    });
                }
            }

            return snapshot;
        }
    }
}
