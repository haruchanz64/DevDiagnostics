using Haru.Diagnostics.Console;
using NUnit.Framework;

namespace Haru.Diagnostics.Tests
{
    public sealed class CommandTokenizerAndHistoryTests
    {
        [Test]
        public void Tokenize_HandlesWhitespaceAndEmptyInput()
        {
            Assert.That(CommandTokenizer.Tokenize(null), Is.Empty);
            Assert.That(CommandTokenizer.Tokenize("   \t  "), Is.Empty);
            Assert.That(CommandTokenizer.Tokenize("  give_item   potion   5 "), Is.EqualTo(new[] { "give_item", "potion", "5" }));
        }

        [Test]
        public void Tokenize_PreservesQuotedArgumentsAndEscapes()
        {
            var tokens = CommandTokenizer.Tokenize("say \"hello world\" 'single quoted' \"escaped \\\"quote\\\"\"");
            Assert.That(tokens, Is.EqualTo(new[] { "say", "hello world", "single quoted", "escaped \"quote\"" }));
        }

        [Test]
        public void History_NavigatesDeduplicatesAndRespectsCapacity()
        {
            var history = new CommandHistory(maxEntries: 3);
            Assert.IsNull(history.NavigatePrevious());

            history.Push("help");
            history.Push("help"); // consecutive duplicate ignored
            history.Push("god_mode");
            history.Push("give_item potion 3");
            history.Push("clear"); // evicts "help"

            Assert.AreEqual(3, history.Count);
            Assert.AreEqual("clear", history.NavigatePrevious());
            Assert.AreEqual("give_item potion 3", history.NavigatePrevious());
            Assert.AreEqual("god_mode", history.NavigatePrevious());
            Assert.AreEqual("god_mode", history.NavigatePrevious()); // stays at oldest

            Assert.AreEqual("give_item potion 3", history.NavigateNext());
            Assert.AreEqual("clear", history.NavigateNext());
            Assert.AreEqual(string.Empty, history.NavigateNext()); // past newest clears input
        }
    }
}
