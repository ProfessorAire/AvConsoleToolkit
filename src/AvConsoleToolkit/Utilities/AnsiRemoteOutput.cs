// <copyright file="AnsiRemoteOutput.cs">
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

using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace AvConsoleToolkit.Utilities
{
    /// <summary>
    /// Renders remote terminal output while treating ANSI escape sequences as zero-width controls.
    /// </summary>
    internal sealed class AnsiRemoteOutput : Renderable
    {
        private static readonly Regex EscapeSequence = new(
            @"\x1b(?:\[[0-?]*[ -/]*[@-~]|\][^\x07\x1b]*(?:\x07|\x1b\\)|[PX^_][^\x1b]*(?:\x1b\\)|(?![\[\]PX^_])[ -/]*[0-~])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private readonly string output;

        public AnsiRemoteOutput(string output)
        {
            this.output = output;
        }

        public static void Write(IAnsiConsole console, string output)
        {
            console.Profile.Out.Writer.Write(output);
            console.Profile.Out.Writer.Flush();
        }

        protected override IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
        {
            if (maxWidth <= 0)
            {
                yield break;
            }

            var segments = new List<Segment>();
            var position = 0;
            while (position < this.output.Length)
            {
                var escape = this.output.IndexOf('\u001b', position);
                if (escape < 0)
                {
                    segments.Add(new Segment(this.output[position..]));
                    break;
                }

                if (escape > position)
                {
                    segments.Add(new Segment(this.output[position..escape]));
                }

                var match = EscapeSequence.Match(this.output, escape);
                if (!match.Success || match.Index != escape)
                {
                    // An escape sequence split across reads is rendered once it is complete.
                    break;
                }

                if (options.Ansi)
                {
                    segments.Add(Segment.Control(match.Value));
                }

                position = escape + match.Length;
            }

            var width = 0;
            foreach (var segment in segments)
            {
                if (segment.IsControlCode)
                {
                    yield return segment;
                    continue;
                }

                var elements = StringInfo.GetTextElementEnumerator(segment.Text);
                while (elements.MoveNext())
                {
                    var element = new Segment(elements.GetTextElement());
                    var elementWidth = element.CellCount();
                    if (width > 0 && width + elementWidth > maxWidth)
                    {
                        yield return Segment.LineBreak;
                        width = 0;
                    }

                    yield return element;
                    width += elementWidth;
                }
            }
        }
    }
}
