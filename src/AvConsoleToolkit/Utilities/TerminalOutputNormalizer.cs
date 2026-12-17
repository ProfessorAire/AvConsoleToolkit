// <copyright file="TerminalOutputNormalizer.cs">
// The MIT License
// Copyright © Christopher McNeely
// Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"),
// to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense,
// and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:
// The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
// </copyright>

using System.Text;
using System.Text.RegularExpressions;

namespace AvConsoleToolkit.Utilities
{
    /// <summary>
    /// Removes device prompt echoes from captured terminal output.
    /// </summary>
    internal static class TerminalOutputNormalizer
    {
        public static string NormalizeCapturedOutput(string? value, string? prompt = null)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (!string.IsNullOrWhiteSpace(prompt))
            {
                var promptWithSpace = $"{prompt} ";
                value = value.Replace(promptWithSpace, string.Empty);
                value = value.Replace(prompt, string.Empty);
            }

            return value;
        }
    }

    /// <summary>
    /// Suppresses startup output through the first device prompt.
    /// </summary>
    internal sealed class InitialPromptFilter
    {
        private readonly StringBuilder startup = new();

        private readonly Regex promptRegex;

        private bool skipPromptSpace;

        public InitialPromptFilter(Regex promptRegex)
        {
            this.promptRegex = promptRegex;
        }

        public string? Prompt { get; private set; }

        public string Append(string value)
        {
            if (this.Prompt != null)
            {
                if (this.skipPromptSpace && value.Length > 0)
                {
                    this.skipPromptSpace = false;
                    return value[0] == ' ' ? value[1..] : value;
                }

                return value;
            }

            this.startup.Append(value);
            var buffered = this.startup.ToString();
            var match = this.promptRegex.Match(buffered);
            if (!match.Success)
            {
                return string.Empty;
            }

            this.Prompt = match.Groups[1].Value;
            var end = match.Index + match.Length;
            this.skipPromptSpace = end == buffered.Length && match.Value.EndsWith('>');
            this.startup.Clear();
            return buffered[end..];
        }
    }

    /// <summary>
    /// Keeps an unfinished remote line available for the live display until it can be committed.
    /// </summary>
    internal sealed class RemoteOutputBuffer
    {
        private readonly StringBuilder pending = new();

        public string Pending => this.pending.ToString();

        public string Append(string value)
        {
            this.pending.Append(value);
            var lastNewLine = -1;
            for (var i = this.pending.Length - 1; i >= 0; i--)
            {
                if (this.pending[i] == '\n')
                {
                    lastNewLine = i;
                    break;
                }
            }

            if (lastNewLine < 0)
            {
                return string.Empty;
            }

            var completed = this.pending.ToString(0, lastNewLine + 1);
            this.pending.Remove(0, lastNewLine + 1);
            return completed;
        }

        public string TakePending()
        {
            var result = this.pending.ToString();
            this.pending.Clear();
            return result;
        }
    }
}
