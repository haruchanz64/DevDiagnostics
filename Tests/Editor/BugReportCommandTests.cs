using Haru.Diagnostics.Commands;
using Haru.Diagnostics.Console;
using NUnit.Framework;

namespace Haru.Diagnostics.Tests
{
    public sealed class BugReportCommandTests
    {
        [Test]
        public void DiscoverFromAssemblies_RegistersBuiltInHelpClearAndBugReportCommands()
        {
            var registry = new DebugCommandRegistry();
            registry.DiscoverFromAssemblies(new[] { typeof(BugReportCommand).Assembly });

            Assert.IsTrue(registry.Contains("help"), "Expected built-in 'help' command.");
            Assert.IsTrue(registry.Contains("clear"), "Expected built-in 'clear' command.");
            Assert.IsTrue(registry.Contains("bugreport"), "Expected built-in 'bugreport' command.");
        }

        [Test]
        public void BugReportCommand_OpensOverlayWithOptionalPrefilledTitleAndDescription()
        {
            string openedTitle = "unset";
            string openedDesc = "unset";
            bool submitCalled = false;

            var registry = new DebugCommandRegistry();
            var provider = new BugReportCommand(
                openHandler: (t, d) =>
                {
                    openedTitle = t;
                    openedDesc = d;
                },
                submitHandler: (_, _) => submitCalled = true);
            registry.Register(provider.GetCommand());

            var bare = registry.Execute("bugreport");
            Assert.AreEqual(CommandExecutionStatus.Success, bare.Status);
            Assert.IsNull(openedTitle);
            Assert.IsNull(openedDesc);
            Assert.IsFalse(submitCalled);

            var prefilled = registry.Execute("bugreport \"Missing collider\" \"Walked through north wall\"");
            Assert.AreEqual(CommandExecutionStatus.Success, prefilled.Status);
            Assert.AreEqual("Missing collider", openedTitle);
            Assert.AreEqual("Walked through north wall", openedDesc);
            Assert.IsFalse(submitCalled);
        }

        [Test]
        public void BugReportCommand_SubmitFlagValidatesTitleAndInvokesDirectSubmission()
        {
            bool openCalled = false;
            string submittedTitle = null;
            string submittedDesc = null;

            var registry = new DebugCommandRegistry();
            var provider = new BugReportCommand(
                openHandler: (_, _) => openCalled = true,
                submitHandler: (t, d) =>
                {
                    submittedTitle = t;
                    submittedDesc = d;
                });
            registry.Register(provider.GetCommand());

            var missingTitle = registry.Execute("bugreport --submit");
            Assert.AreEqual(CommandExecutionStatus.InvalidArguments, missingTitle.Status);
            Assert.IsFalse(openCalled);
            Assert.IsNull(submittedTitle);

            var ok = registry.Execute("bugreport --submit \"Crash on boss phase 2\" \"Triggered after dash\"");
            Assert.AreEqual(CommandExecutionStatus.Success, ok.Status);
            Assert.IsFalse(openCalled);
            Assert.AreEqual("Crash on boss phase 2", submittedTitle);
            Assert.AreEqual("Triggered after dash", submittedDesc);
        }
    }
}
