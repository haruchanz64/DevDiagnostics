using Haru.Diagnostics.Console;
using UnityEditor;
using UnityEngine;

namespace Haru.Diagnostics.Editor
{
    /// <summary>
    /// Scene setup menu items and helpers for creating or selecting a <see cref="DevConsoleController"/>.
    /// </summary>
    public static class DevConsoleSceneUtility
    {
        /// <summary>
        /// Menu entry under Tools that ensures a <see cref="DevConsoleController"/> exists in the active scene.
        /// </summary>
        [MenuItem("Tools/Haru/Analysis/Diagnostics/Add DevConsoleController to Scene", false, 162)]
        public static void AddDevConsoleControllerFromToolsMenu()
        {
            EnsureDevConsoleControllerInScene();
        }

        /// <summary>
        /// Hierarchy context menu entry that ensures a <see cref="DevConsoleController"/> exists in the scene
        /// and aligns it under the selected parent if newly created or moved.
        /// </summary>
        /// <param name="menuCommand">Unity menu command providing the optional parent <see cref="GameObject"/> context.</param>
        [MenuItem("GameObject/Haru/Diagnostics/DevConsoleController", false, 10)]
        public static void AddDevConsoleControllerFromGameObjectMenu(MenuCommand menuCommand)
        {
            var controller = EnsureDevConsoleControllerInScene();
            if (controller != null && menuCommand?.context is GameObject parent)
            {
                GameObjectUtility.SetParentAndAlign(controller.gameObject, parent);
            }
        }

        /// <summary>
        /// Selects an existing <see cref="DevConsoleController"/> in the active scene or creates a new zero-prefab
        /// <see cref="GameObject"/> with <see cref="DevConsoleController"/> attached.
        /// </summary>
        /// <returns>The existing or newly created <see cref="DevConsoleController"/> component.</returns>
        public static DevConsoleController EnsureDevConsoleControllerInScene()
        {
            var existing = Object.FindAnyObjectByType<DevConsoleController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                EditorGUIUtility.PingObject(existing.gameObject);
                Debug.Log("[Haru.Diagnostics] A DevConsoleController already exists in the scene. Selected existing instance.", existing);
                return existing;
            }

            var instance = new GameObject("DevConsoleController");
            Undo.RegisterCreatedObjectUndo(instance, "Add DevConsoleController");
            var controller = Undo.AddComponent<DevConsoleController>(instance);

            Selection.activeGameObject = instance;
            EditorGUIUtility.PingObject(instance);
            return controller;
        }
    }
}
