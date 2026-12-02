using System.IO;
using Haru.Diagnostics.BugReporting;
using Haru.Diagnostics.Editor.UI;
using UnityEditor;
using UnityEngine;

namespace Haru.Diagnostics.Editor
{
    /// <summary>
    /// Custom Inspector for <see cref="BugReporterConfig"/> that adds quick-action buttons
    /// to reveal the effective local reports folder and open <see cref="DevQAWorkbenchWindow"/>.
    /// </summary>
    [CustomEditor(typeof(BugReporterConfig))]
    public sealed class BugReporterConfigEditor : UnityEditor.Editor
    {
        /// <inheritdoc/>
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space(10f);
            var cfg = (BugReporterConfig)target;

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Open Reports Folder", GUILayout.Height(26f)))
                {
                    string dir = cfg.GetEffectiveOutputDirectory();
                    Directory.CreateDirectory(dir);
                    EditorUtility.RevealInFinder(dir);
                }

                if (GUILayout.Button("Open DevQA Workbench", GUILayout.Height(26f)))
                {
                    DevQAWorkbenchWindow.ShowWindow(1);
                }
            }
        }
    }
}
