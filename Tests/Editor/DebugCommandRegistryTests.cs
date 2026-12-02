using System;
using Haru.Diagnostics.Commands;
using Haru.Diagnostics.Console;
using NUnit.Framework;
using UnityEngine;

namespace Haru.Diagnostics.Tests
{
    public sealed class DebugCommandRegistryTests
    {
        private enum SampleMode
        {
            Normal,
            Hardcore
        }

        private static class AttributedCommandHost
        {
            public static string LastReceived;
            public static int LastAmount;

            [DebugCommand("grant_gold", "Grants gold to player", "grant_gold <amount> [reason]")]
            public static void GrantGold(int amount, string reason = "debug")
            {
                LastAmount = amount;
                LastReceived = reason;
            }
        }

        [Test]
        public void Execute_DispatchesParameterlessDynamicAndTypedCommands()
        {
            var registry = new DebugCommandRegistry();
            var pinged = false;
            var receivedArgs = Array.Empty<string>();
            var parsedHealth = 0;
            SampleMode parsedMode = SampleMode.Normal;
            var parsedFlag = false;

            registry.Register(new DebugCommand("ping", "Ping test", "ping", () => pinged = true));
            registry.Register(new DynamicDebugCommand("echo", "Echo args", "echo <msg>", args => receivedArgs = args));
            registry.Register(new DebugCommand<int>("set_hp", "Set HP", "set_hp <value>", hp => parsedHealth = hp));
            registry.Register(new DebugCommand<SampleMode, bool>("set_mode", "Set mode", "set_mode <mode> <flag>", (m, f) =>
            {
                parsedMode = m;
                parsedFlag = f;
            }));

            Assert.AreEqual(CommandExecutionStatus.Success, registry.Execute("PING").Status);
            Assert.IsTrue(pinged);

            Assert.AreEqual(CommandExecutionStatus.Success, registry.Execute("echo \"hello world\" 42").Status);
            Assert.That(receivedArgs, Is.EqualTo(new[] { "hello world", "42" }));

            Assert.AreEqual(CommandExecutionStatus.Success, registry.Execute("set_hp 150").Status);
            Assert.AreEqual(150, parsedHealth);

            Assert.AreEqual(CommandExecutionStatus.InvalidArguments, registry.Execute("set_hp not_an_int").Status);

            Assert.AreEqual(CommandExecutionStatus.Success, registry.Execute("set_mode hardcore 1").Status);
            Assert.AreEqual(SampleMode.Hardcore, parsedMode);
            Assert.IsTrue(parsedFlag);

            Assert.AreEqual(CommandExecutionStatus.UnknownCommand, registry.Execute("does_not_exist").Status);
        }

        [Test]
        public void Execute_ParsesVector2Vector3AndColorTypedArguments()
        {
            var registry = new DebugCommandRegistry();
            Vector2 parsedV2 = Vector2.zero;
            Vector3 parsedV3 = Vector3.zero;
            Color parsedColor = Color.clear;

            registry.Register(new DebugCommand<Vector2>("set_v2", "", "set_v2 <x,y>", v => parsedV2 = v));
            registry.Register(new DebugCommand<Vector3>("set_v3", "", "set_v3 <x,y,z>", v => parsedV3 = v));
            registry.Register(new DebugCommand<Color>("set_color", "", "set_color <color>", c => parsedColor = c));

            Assert.AreEqual(CommandExecutionStatus.Success, registry.Execute("set_v2 1.5,-2.5").Status);
            Assert.AreEqual(new Vector2(1.5f, -2.5f), parsedV2);

            Assert.AreEqual(CommandExecutionStatus.Success, registry.Execute("set_v3 1,2.5,-3").Status);
            Assert.AreEqual(new Vector3(1f, 2.5f, -3f), parsedV3);

            Assert.AreEqual(CommandExecutionStatus.Success, registry.Execute("set_color #FF0000").Status);
            Assert.AreEqual(1f, parsedColor.r, 0.01f);
            Assert.AreEqual(0f, parsedColor.g, 0.01f);
            Assert.AreEqual(0f, parsedColor.b, 0.01f);

            Assert.AreEqual(CommandExecutionStatus.InvalidArguments, registry.Execute("set_v3 1,2").Status);
            Assert.AreEqual(CommandExecutionStatus.InvalidArguments, registry.Execute("set_color not_a_color").Status);
        }

        [Test]
        public void RegisterAttributedMethods_SupportsDefaultParametersAndValidation()
        {
            var registry = new DebugCommandRegistry();
            AttributedCommandHost.LastAmount = 0;
            AttributedCommandHost.LastReceived = null;

            var registered = registry.RegisterAttributedMethods(typeof(AttributedCommandHost));
            Assert.AreEqual(1, registered);

            var withDefault = registry.Execute("grant_gold 250");
            Assert.AreEqual(CommandExecutionStatus.Success, withDefault.Status);
            Assert.AreEqual(250, AttributedCommandHost.LastAmount);
            Assert.AreEqual("debug", AttributedCommandHost.LastReceived);

            var withReason = registry.Execute("grant_gold 500 \"quest reward\"");
            Assert.AreEqual(CommandExecutionStatus.Success, withReason.Status);
            Assert.AreEqual(500, AttributedCommandHost.LastAmount);
            Assert.AreEqual("quest reward", AttributedCommandHost.LastReceived);

            var missingRequired = registry.Execute("grant_gold");
            Assert.AreEqual(CommandExecutionStatus.InvalidArguments, missingRequired.Status);
        }

        [Test]
        public void GetSuggestions_PrioritizesPrefixMatchesBeforeSubstringMatches()
        {
            var registry = new DebugCommandRegistry();
            registry.Register(new DebugCommand("reset_hp", "", "reset_hp", () => { }));
            registry.Register(new DebugCommand("set_hp", "", "set_hp", () => { }));
            registry.Register(new DebugCommand("set_gold", "", "set_gold", () => { }));

            var suggestions = registry.GetSuggestions("set");
            Assert.That(suggestions, Is.EqualTo(new[] { "set_gold", "set_hp", "reset_hp" }));
        }

        [Test]
        public void Unregister_RemovesCommandFromRegistry()
        {
            var registry = new DebugCommandRegistry();
            registry.Register(new DebugCommand("temp", "", "temp", () => { }));
            Assert.IsTrue(registry.Contains("temp"));
            Assert.IsTrue(registry.Unregister("TEMP"));
            Assert.IsFalse(registry.Contains("temp"));
        }
    }
}
