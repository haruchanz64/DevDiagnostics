using System;
using System.Collections.Generic;
using System.Text;

namespace Haru.Diagnostics.Console
{
    /// <summary>
    /// Splits console input lines into tokens while respecting single/double quotes and backslash escapes.
    /// </summary>
    public static class CommandTokenizer
    {
        /// <summary>
        /// Splits an input line into whitespace-delimited tokens while keeping single- or double-quoted spans intact.
        /// Supports escaping the active quote character or backslash inside quoted spans.
        /// </summary>
        /// <param name="input">Raw console command line.</param>
        /// <returns>Array of parsed tokens, or an empty array when <paramref name="input"/> is null or whitespace.</returns>
        public static string[] Tokenize(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return Array.Empty<string>();
            }

            var tokens = new List<string>();
            var current = new StringBuilder();
            var inQuotes = false;
            var quoteChar = '\0';
            var hasTokenContent = false;

            for (var i = 0; i < input.Length; i++)
            {
                var ch = input[i];

                if (inQuotes)
                {
                    if (ch == '\\' && i + 1 < input.Length)
                    {
                        var next = input[i + 1];
                        if (next == quoteChar || next == '\\')
                        {
                            current.Append(next);
                            i++;
                            continue;
                        }
                    }

                    if (ch == quoteChar)
                    {
                        inQuotes = false;
                        quoteChar = '\0';
                    }
                    else
                    {
                        current.Append(ch);
                    }
                }
                else
                {
                    if (char.IsWhiteSpace(ch))
                    {
                        if (hasTokenContent)
                        {
                            tokens.Add(current.ToString());
                            current.Clear();
                            hasTokenContent = false;
                        }
                    }
                    else if (ch == '"' || ch == '\'')
                    {
                        inQuotes = true;
                        quoteChar = ch;
                        hasTokenContent = true;
                    }
                    else
                    {
                        current.Append(ch);
                        hasTokenContent = true;
                    }
                }
            }

            if (hasTokenContent)
            {
                tokens.Add(current.ToString());
            }

            return tokens.ToArray();
        }
    }
}
