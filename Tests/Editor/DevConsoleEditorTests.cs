using Haru.Diagnostics.Console;
using Haru.Diagnostics.Editor;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Haru.Diagnostics.Tests
{
    public sealed class DevConsoleEditorTests
    {
        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void IsConsoleEnabledInCurrentBuild_IsTrueInEditor()
        {
            Assert.IsTrue(DevConsoleController.IsConsoleEnabledInCurrentBuild);
        }

        [Test]
        public void EnsureDevConsoleControllerInScene_CreatesOnceAndReusesExisting()
        {
            var first = DevConsoleSceneUtility.EnsureDevConsoleControllerInScene();
            Assert.That(first, Is.Not.Null);

            var second = DevConsoleSceneUtility.EnsureDevConsoleControllerInScene();
            Assert.That(second, Is.SameAs(first));

#if UNITY_6000_3_OR_NEWER
            var all = Object.FindObjectsByType<DevConsoleController>(FindObjectsInactive.Include);
#else
            var all = Object.FindObjectsByType<DevConsoleController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#endif
            Assert.That(all.Length, Is.EqualTo(1));
        }

        [Test]
        public void DevConsoleController_LogOutputClearOutputAndConsoleSnapshot_WorkTogether()
        {
            var go = new GameObject("TestDevConsoleController");
            var controller = go.AddComponent<DevConsoleController>();
            var changeEvents = 0;
            controller.OutputChanged += () => changeEvents++;

            controller.History.Push("help");
            controller.History.Push("bugreport");
            controller.LogOutput("hello");
            Assert.That(controller.OutputLines.Count, Is.EqualTo(1));
            Assert.That(controller.OutputLines[0], Is.EqualTo("hello"));
            Assert.That(changeEvents, Is.EqualTo(1));

            var snapshot = controller.BuildConsoleSnapshot();
            Assert.IsNotNull(snapshot);
            CollectionAssert.AreEqual(new[] { "help", "bugreport" }, snapshot.commandHistory);
            CollectionAssert.AreEqual(new[] { "hello" }, snapshot.outputLines);

            controller.ClearOutput();
            Assert.That(controller.OutputLines.Count, Is.EqualTo(0));
            Assert.That(changeEvents, Is.EqualTo(2));

            Object.DestroyImmediate(go);
        }
    }
}
