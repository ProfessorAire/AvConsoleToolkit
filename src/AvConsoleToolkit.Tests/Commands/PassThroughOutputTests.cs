using System.Text;
using System.Text.RegularExpressions;
using AvConsoleToolkit.Commands;
using AvConsoleToolkit.Utilities;
using Spectre.Console;
using Spectre.Console.Rendering;
using Spectre.Console.Testing;

namespace AvConsoleToolkit.Tests.Commands
{
    [TestFixture]
    public sealed class PassThroughOutputTests
    {
        private const string ColoredLogLine = "\u001b[38;5;0246m22:09:24\u001b[0m\u001b[38;5;0242m \u001b[0m" +
                                              "\u001b[37mDBUG\u001b[0m\u001b[38;5;0242m [\u001b[0m" +
                                              "\u001b[38;5;0246mDux.Devices.Hvac.HzThStat\u001b[0m\u001b[38;5;0242m] \u001b[0m" +
                                              "\u001b[38;5;0079mRemote2Temperature\u001b[0m\u001b[38;5;0253m: \u001b[0m" +
                                              "\u001b[38;5;151m44.2\u001b[0m\u001b[38;5;0253m?\u001b[0m\u001b[38;5;0216mF\u001b[0m";

        [Test]
        public void StartupOutputIsSuppressedAtEveryReadBoundary()
        {
            const string startup = "echo off\r\n\r\nMC4 Control Console\r\n\r\n\r\n\r\nMC4> ";
            const string afterPrompt = "\r\nfirst line\r\n\r\n\r\nsecond line\r\n";
            var input = startup + afterPrompt;
            var regex = new PromptTestCommand().DevicePromptRegex;

            for (var split = 0; split <= input.Length; split++)
            {
                var filter = new InitialPromptFilter(regex);
                var output = filter.Append(input[..split]) + filter.Append(input[split..]);

                Assert.That(filter.Prompt, Is.EqualTo("MC4>"), $"Split at {split}");
                Assert.That(output, Is.EqualTo(afterPrompt), $"Split at {split}");
            }
        }

        [Test]
        public void StartupOutputIsSuppressedWhenReceivedOneCharacterAtATime()
        {
            const string afterPrompt = "\r\n\r\n\r\noutput\r\n";
            var filter = new InitialPromptFilter(new PromptTestCommand().DevicePromptRegex);
            var output = new StringBuilder();

            foreach (var character in "echo off\r\n\r\nMC4> " + afterPrompt)
            {
                output.Append(filter.Append(character.ToString()));
            }

            Assert.That(filter.Prompt, Is.EqualTo("MC4>"));
            Assert.That(output.ToString(), Is.EqualTo(afterPrompt));
            Assert.That(filter.Append("\u001b[31mnext\u001b[0m\r\n"), Is.EqualTo("\u001b[31mnext\u001b[0m\r\n"));
        }

        [Test]
        public void StartupOutputRemainsSuppressedUntilAPromptArrives()
        {
            var filter = new InitialPromptFilter(new PromptTestCommand().DevicePromptRegex);

            Assert.That(filter.Append("echo off\r\n\r\n"), Is.Empty);
            Assert.That(filter.Append("MC4 Control Console\r\n"), Is.Empty);
            Assert.That(filter.Prompt, Is.Null);
            Assert.That(filter.Append("MC4>"), Is.Empty);
            Assert.That(filter.Prompt, Is.EqualTo("MC4>"));
            Assert.That(filter.Append(string.Empty), Is.Empty);
            Assert.That(filter.Append(" data"), Is.EqualTo("data"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InitialPromptHasConsistentBlankLineAcrossRedraws(bool showDirectory)
        {
            using var console = new TestConsole { EmitAnsiSequences = true };
            console.Profile.Width = 80;
            const string directory = @"D:\work";
            var command = new PromptTestCommand();
            AnsiRemoteOutput.Write(console, "Press Ctrl+X to exit\r\n\r\n");

            console.Live(command.RenderPromptContent(showDirectory, directory)).Start(context =>
            {
                context.UpdateTarget(command.RenderPromptContent(showDirectory, directory));
                context.UpdateTarget(command.RenderPromptContent(showDirectory, directory));

                var screen = RenderScreen(console.Output, 80);
                Assert.That(screen[0], Is.EqualTo("Press Ctrl+X to exit"));
                Assert.That(screen[1], Is.Empty);
                Assert.That(screen[2], Is.Empty);
                Assert.That(screen[3], Is.EqualTo(showDirectory ? "D:/work" : "ACT>"));
                if (showDirectory)
                {
                    Assert.That(screen[4], Is.EqualTo("ACT>"));
                }

                var output = command.ProcessRemoteOutput("remote output\r\n", isInitialDisplay: false);
                PassThroughCommand<PassThroughSettings>.WriteRemoteOutput(context, console, output, command.RenderPromptContent(showDirectory, directory));
                screen = RenderScreen(console.Output, 80);
                Assert.That(screen[2], Is.EqualTo("remote output"));
                Assert.That(screen[3], Is.Empty);
                Assert.That(screen[4], Is.EqualTo(showDirectory ? "D:/work" : "ACT>"));
                if (showDirectory)
                {
                    Assert.That(screen[5], Is.EqualTo("ACT>"));
                }
            });
        }

        [Test]
        public void PromptSeparatorOccupiesItsOwnRowAndClearsWithPromptAfterOutput()
        {
            using var console = new TestConsole { EmitAnsiSequences = true };
            const int width = 40;
            console.Profile.Width = width;
            var command = new PromptTestCommand();
            var prompt = command.RenderPromptContent(true, "D:/work", consoleWidth: width, showPromptSeparator: true);

            console.Live(prompt).Start(context =>
            {
                context.UpdateTarget(prompt);
                var initialScreen = RenderScreen(console.Output, width);
                var initialSeparatorLine = Array.FindIndex(initialScreen, line => line.Length == width - 1 && line.All(character => character == '─'));
                var initialDirectoryLine = Array.IndexOf(initialScreen, "D:/work");
                var initialPromptLine = Array.FindIndex(initialScreen, line => line.StartsWith("ACT>", StringComparison.Ordinal));
                Assert.That(initialSeparatorLine, Is.GreaterThanOrEqualTo(0));
                Assert.That(initialDirectoryLine, Is.EqualTo(initialSeparatorLine + 1));
                Assert.That(initialPromptLine, Is.EqualTo(initialDirectoryLine + 1));

                var currentLineField = typeof(PassThroughCommand<PassThroughSettings>).GetField(
                    "currentLine",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.That(currentLineField, Is.Not.Null);
                currentLineField!.SetValue(command, "ls");
                var typedPrompt = command.RenderPromptContent(true, "D:/work", consoleWidth: width, showPromptSeparator: true);
                context.UpdateTarget(typedPrompt);
                var typedScreen = RenderScreen(console.Output, width);
                var typedSeparatorLine = Array.FindIndex(typedScreen, line => line.Length == width - 1 && line.All(character => character == '─'));
                var typedDirectoryLine = Array.IndexOf(typedScreen, "D:/work");
                var typedCommandLine = Array.FindIndex(typedScreen, line => line.StartsWith("ACT> ls", StringComparison.Ordinal));
                Assert.That(typedSeparatorLine, Is.GreaterThanOrEqualTo(0));
                Assert.That(typedDirectoryLine, Is.EqualTo(typedSeparatorLine + 1));
                Assert.That(typedCommandLine, Is.EqualTo(typedDirectoryLine + 1));
                currentLineField.SetValue(command, string.Empty);

                var output = command.ProcessRemoteOutput("command output\r\n", isInitialDisplay: false);
                PassThroughCommand<PassThroughSettings>.WriteRemoteOutput(
                    context,
                    console,
                    output,
                    command.RenderPromptContent(true, "D:/work", consoleWidth: width, showPromptSeparator: true));

                var screen = RenderScreen(console.Output, width);
                var outputLine = Array.IndexOf(screen, "command output");
                var separatorLine = Array.FindLastIndex(screen, line => line.Length == width - 1 && line.All(character => character == '─'));
                var directoryLine = Array.IndexOf(screen, "D:/work");
                var promptLine = Array.FindIndex(screen, line => line.StartsWith("ACT>", StringComparison.Ordinal));

                Assert.That(outputLine, Is.GreaterThanOrEqualTo(0));
                Assert.That(separatorLine, Is.GreaterThan(outputLine));
                Assert.That(screen[separatorLine - 1], Is.Empty);
                Assert.That(directoryLine, Is.EqualTo(separatorLine + 1));
                Assert.That(promptLine, Is.EqualTo(directoryLine + 1));
            });
        }

        [Test]
        public void WorkingDirectoryUsesForwardSlashesWhenNoTruncationIsNeeded()
        {
            var rendered = PassThroughCommand<PassThroughSettings>.TruncateWorkingDirectory(@"c:\this\is\a\directory", 0, 0, 80);

            Assert.That(rendered, Is.EqualTo("c:/this/is/a/directory"));
        }

        [Test]
        public void WorkingDirectoryTruncationHonorsMaximumLengthWithoutPartialNames()
        {
            const string directory = "c:/this/is/a/long/test/directory";

            var rendered = PassThroughCommand<PassThroughSettings>.TruncateWorkingDirectory(directory, 20, 0, 80);

            Assert.That(rendered, Is.EqualTo(".../test/directory"));
        }

        [Test]
        public void WorkingDirectoryTruncationHonorsParentDirectoryLimit()
        {
            const string directory = "c:/this/is/a/long/test/directory/";

            var rendered = PassThroughCommand<PassThroughSettings>.TruncateWorkingDirectory(directory, 0, 3, 80);

            Assert.That(rendered, Is.EqualTo(".../a/long/test/directory"));
        }

        [Test]
        public void WorkingDirectoryTruncationUsesConsoleWidthWhenOtherLimitsAreDisabled()
        {
            const string directory = "c:/this/is/a/long/test/directory";

            var rendered = PassThroughCommand<PassThroughSettings>.TruncateWorkingDirectory(directory, 0, 0, 20);

            Assert.That(rendered, Is.EqualTo(".../test/directory"));
            Assert.That(rendered.Length, Is.LessThanOrEqualTo(20));
        }

        [Test]
        public void WorkingDirectoryTruncationKeepsAnOverlongDirectoryNameWhole()
        {
            var rendered = PassThroughCommand<PassThroughSettings>.TruncateWorkingDirectory("c:/this/is/a/verylongname", 8, 0, 80);

            Assert.That(rendered, Is.EqualTo("..."));
        }

        [Test]
        public void RenderedPromptUsesConfiguredWorkingDirectoryTruncation()
        {
            using var console = new TestConsole { EmitAnsiSequences = true };
            var command = new PromptTestCommand();
            var options = new RenderOptions(console.Profile.Capabilities, new Size(80, 24));

            var rendered = command.RenderPromptContent(true, "c:/this/is/a/long/test/directory", 0, 3, 80)
                .Render(options, 80);
            var text = string.Concat(rendered.Select(segment => segment.Text));

            Assert.That(text, Does.Contain(".../a/long/test/directory"));
        }

        [Test]
        public void PartialRemoteOutputRestoresPromptSeparation()
        {
            using var console = new TestConsole { EmitAnsiSequences = true };
            var command = new PromptTestCommand();
            var options = new RenderOptions(console.Profile.Capabilities, new Size(80, 24));

            Assert.That(command.ProcessRemoteOutput("partial", isInitialDisplay: false), Is.Empty);
            var rendered = command.RenderPromptContent(false, string.Empty).Render(options, 80);
            var text = string.Concat(rendered.Select(segment => segment.Text)).Replace("\r\n", "\n");
            Assert.That(text, Does.StartWith("partial\n\nACT>"));
        }

        [Test]
        public void ColoredRemoteLineIsWrittenWithoutSyntheticLineBreaks()
        {
            using var console = new TestConsole { EmitAnsiSequences = true };
            console.Profile.Width = 80;
            IRenderable prompt = new Text("\nMC4> typing");

            console.Live(prompt).Start(context =>
            {
                context.UpdateTarget(prompt);
                var start = console.Output.Length;
                PassThroughCommand<PassThroughSettings>.WriteRemoteOutput(context, console, ColoredLogLine + "\r\n", prompt);

                var written = console.Output[start..];
                Assert.That(written, Does.Contain(ColoredLogLine + "\r\n"));
                var lineStart = written.IndexOf(ColoredLogLine, StringComparison.Ordinal);
                var visibleLine = Regex.Replace(written.Substring(lineStart, ColoredLogLine.Length), @"\x1b\[[0-9;]*m", string.Empty);
                Assert.That(visibleLine, Is.EqualTo("22:09:24 DBUG [Dux.Devices.Hvac.HzThStat] Remote2Temperature: 44.2?F"));
            });
        }

        [Test]
        public void ColoredLinesRemainWholeOnTheTerminalScreenAfterLiveRedraws()
        {
            using var console = new TestConsole { EmitAnsiSequences = true };
            console.Profile.Width = 80;
            IRenderable prompt = new Text("\nMC4> typing");
            var secondLine = ColoredLogLine.Replace("22:09:24", "22:09:25", StringComparison.Ordinal);
            const string firstVisible = "22:09:24 DBUG [Dux.Devices.Hvac.HzThStat] Remote2Temperature: 44.2?F";
            const string secondVisible = "22:09:25 DBUG [Dux.Devices.Hvac.HzThStat] Remote2Temperature: 44.2?F";

            console.Live(prompt).Start(context =>
            {
                context.UpdateTarget(new Rows(PassThroughCommand<PassThroughSettings>.RenderRemoteOutput(ColoredLogLine[..90]), prompt));
                PassThroughCommand<PassThroughSettings>.WriteRemoteOutput(context, console, ColoredLogLine + "\r\n", prompt);
                context.UpdateTarget(new Rows(PassThroughCommand<PassThroughSettings>.RenderRemoteOutput(secondLine), prompt));
                PassThroughCommand<PassThroughSettings>.WriteRemoteOutput(context, console, secondLine + "\r\n", prompt);

                var screen = RenderScreen(console.Output, 80);
                var index = Array.IndexOf(screen, firstVisible);
                Assert.That(index, Is.GreaterThanOrEqualTo(0));
                Assert.That(screen[index + 1], Is.EqualTo(secondVisible));
            });
        }

        [Test]
        public void ColoredPartialLineIsRenderedWithoutSyntheticLineBreaks()
        {
            using var console = new TestConsole { EmitAnsiSequences = true };
            console.Profile.Width = 80;
            IRenderable prompt = new Text("\nMC4> typing");

            console.Live(prompt).Start(context =>
            {
                var start = console.Output.Length;
                context.UpdateTarget(new Rows(PassThroughCommand<PassThroughSettings>.RenderRemoteOutput(ColoredLogLine), prompt));

                Assert.That(console.Output[start..], Does.Contain(ColoredLogLine));
            });
        }

        [Test]
        public void PartialAnsiSequencesWaitForCompletion()
        {
            using var console = new TestConsole { EmitAnsiSequences = true };
            var options = new RenderOptions(console.Profile.Capabilities, new Size(80, 24));
            (string Input, string Expected)[] cases =
            [
                ("log \u001b", "log "),
                ("log \u001b[38;5;", "log "),
                ("log \u001b]0;title", "log "),
                ("log \u001b[38;5;79mready\u001b[0m", "log \u001b[38;5;79mready\u001b[0m"),
                ("log \u001b]0;title\aok", "log \u001b]0;title\aok"),
            ];

            foreach (var (input, expected) in cases)
            {
                var rendered = ((IRenderable)new AnsiRemoteOutput(input)).Render(options, 80);
                Assert.That(string.Concat(rendered.Select(segment => segment.Text)), Is.EqualTo(expected));
            }
        }

        [Test]
        public void ColoredLineReceivedOneCharacterAtATimeDoesNotWrapInTheLiveArea()
        {
            using var console = new TestConsole { EmitAnsiSequences = true };
            var options = new RenderOptions(console.Profile.Capabilities, new Size(80, 24));
            var buffer = new RemoteOutputBuffer();

            foreach (var character in ColoredLogLine)
            {
                Assert.That(buffer.Append(character.ToString()), Is.Empty);
                var rendered = PassThroughCommand<PassThroughSettings>.RenderRemoteOutput(buffer.Pending).Render(options, 80);
                Assert.That(rendered.Any(segment => segment.IsLineBreak), Is.False);
            }

            Assert.That(buffer.Append("\r\n"), Is.EqualTo(ColoredLogLine + "\r\n"));
        }

        [Test]
        public void PartialOutputWrapsByVisibleCellWidth()
        {
            using var console = new TestConsole { EmitAnsiSequences = true };
            var options = new RenderOptions(console.Profile.Capabilities, new Size(2, 24));
            var rendered = ((IRenderable)new AnsiRemoteOutput("A\u001b[31m\u4e2dB\u001b[0m")).Render(options, 2);

            var visible = Regex.Replace(string.Concat(rendered.Select(segment => segment.Text)), @"\x1b\[[0-9;]*m", string.Empty)
                .Replace("\r\n", "\n");
            Assert.That(visible, Is.EqualTo("A\n\u4e2d\nB"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RemoteOutputClearsAllLiveRowsBeforeWriting(bool showDirectory)
        {
            using var console = new TestConsole { EmitAnsiSequences = true };
            const string directory = @"D:\long\working\directory\for\pass-through";
            IRenderable prompt = showDirectory
                ? new Rows(new Text("\n" + directory), new Text("MC4> typing"), new Text("> history item"))
                : new Rows(new Text("\nMC4> typing"), new Text("> history item"));

            console.Live(prompt).Start(context =>
            {
                context.UpdateTarget(prompt);
                for (var i = 0; i < 2; i++)
                {
                    var start = console.Output.Length;
                    var output = $"log {i}\nshort\n";
                    PassThroughCommand<PassThroughSettings>.WriteRemoteOutput(context, console, output, prompt);

                    var written = console.Output[start..].Replace("\r\n", "\n");
                    var outputIndex = written.IndexOf(output, StringComparison.Ordinal);
                    Assert.That(outputIndex, Is.GreaterThanOrEqualTo(0));

                    var clearing = Regex.Replace(written[..outputIndex], @"\x1b\[[0-9;?]*[A-Za-z]", string.Empty);
                    var width = showDirectory ? directory.Length : "> history item".Length;
                    var clearedRows = clearing.Split('\n').Count(line => line.Count(c => c == ' ') >= width);
                    Assert.That(clearedRows, Is.GreaterThanOrEqualTo(showDirectory ? 4 : 3));
                    Assert.That(written[(outputIndex + output.Length)..], Does.Contain("MC4> typing"));
                }
            });
        }

        [Test]
        public void FragmentedRemoteLineIsCommittedTogetherAboveThePrompt()
        {
            using var console = new TestConsole { EmitAnsiSequences = true };
            var buffer = new RemoteOutputBuffer();
            const string prefix = "21:57:21 DBUG [Dux.Devices.Hvac.HzThStat]";
            const string suffix = " OutdoorTemperature: 44.6?F\n";
            IRenderable prompt = new Text("\nMC4> typing");

            console.Live(prompt).Start(context =>
            {
                Assert.That(buffer.Append(prefix), Is.Empty);
                context.UpdateTarget(new Rows(new Text(buffer.Pending), prompt));
                Assert.That(console.Output, Does.Contain(prefix));

                var completed = buffer.Append(suffix);
                var start = console.Output.Length;
                PassThroughCommand<PassThroughSettings>.WriteRemoteOutput(context, console, completed, prompt);

                Assert.That(console.Output[start..].Replace("\r\n", "\n"), Does.Contain(prefix + suffix));
                Assert.That(buffer.Pending, Is.Empty);
            });
        }

        [Test]
        public void FragmentedLogLinesAreCommittedWithoutSyntheticLineBreaks()
        {
            using var console = new TestConsole { EmitAnsiSequences = true };
            var buffer = new RemoteOutputBuffer();
            IRenderable prompt = new Text("\nMC4> typing");
            string[] fragments =
            [
                "21:57:21 DBUG [Dux.Devices.Hvac.HzThStat]",
                " OutdoorTemperature: 44.6?F\r",
                "\n21:57:39 DBUG [Dux.Devices.Hvac.",
                "HzThStat] LocalTemperature: 68.7?F\r\n21:57:39 DBUG [Dux.Devices.Hvac.HzThStat]",
                " RegulationTemperature: 68.7?F\r\n21:58:14 DBUG [Dux.Devices.Hvac.HzThStat] LocalTemperature: 68.6?F\r\n",
                "21:58:14 DBUG [Dux.Devices.Hvac.HzThStat] RegulationTemperature: 68.6?F\r\n",
            ];
            const string expected = "21:57:21 DBUG [Dux.Devices.Hvac.HzThStat] OutdoorTemperature: 44.6?F\r\n" +
                                    "21:57:39 DBUG [Dux.Devices.Hvac.HzThStat] LocalTemperature: 68.7?F\r\n" +
                                    "21:57:39 DBUG [Dux.Devices.Hvac.HzThStat] RegulationTemperature: 68.7?F\r\n" +
                                    "21:58:14 DBUG [Dux.Devices.Hvac.HzThStat] LocalTemperature: 68.6?F\r\n" +
                                    "21:58:14 DBUG [Dux.Devices.Hvac.HzThStat] RegulationTemperature: 68.6?F\r\n";
            var committed = string.Empty;

            console.Live(prompt).Start(context =>
            {
                foreach (var fragment in fragments)
                {
                    var completed = buffer.Append(fragment);
                    if (completed.Length == 0)
                    {
                        context.UpdateTarget(new Rows(new Text(buffer.Pending), prompt));
                        continue;
                    }

                    var start = console.Output.Length;
                    var target = buffer.Pending.Length == 0
                        ? prompt
                        : new Rows(new Text(buffer.Pending), prompt);
                    PassThroughCommand<PassThroughSettings>.WriteRemoteOutput(context, console, completed, target);
                    Assert.That(console.Output[start..], Does.Contain(completed));
                    committed += completed;
                }
            });

            Assert.That(committed, Is.EqualTo(expected));
            Assert.That(buffer.Pending, Is.Empty);
        }

        private static string[] RenderScreen(string output, int width)
        {
            var lines = new List<StringBuilder> { new() };
            var row = 0;
            var column = 0;

            for (var index = 0; index < output.Length; index++)
            {
                var character = output[index];
                if (character == '\u001b')
                {
                    var match = Regex.Match(output[index..], @"^\x1b\[([0-9;?]*)([A-Za-z])");
                    if (!match.Success)
                    {
                        throw new InvalidOperationException("Unexpected terminal escape sequence.");
                    }

                    var parameter = match.Groups[1].Value;
                    var count = int.TryParse(parameter, out var value) && value > 0 ? value : 1;
                    switch (match.Groups[2].Value)
                    {
                        case "A": row = Math.Max(0, row - count); break;
                        case "B": row += count; break;
                        case "C": column += count; break;
                        case "D": column = Math.Max(0, column - count); break;
                        case "K":
                            while (lines.Count <= row) lines.Add(new StringBuilder());
                            if (parameter == "2") lines[row].Clear();
                            else if (column < lines[row].Length) lines[row].Length = column;
                            break;
                        case "m":
                        case "h":
                        case "l": break;
                        default: throw new InvalidOperationException("Unexpected terminal control: " + match.Value);
                    }

                    index += match.Length - 1;
                }
                else if (character == '\r')
                {
                    column = 0;
                }
                else if (character == '\n')
                {
                    row++;
                }
                else
                {
                    if (column >= width)
                    {
                        row++;
                        column = 0;
                    }

                    while (lines.Count <= row) lines.Add(new StringBuilder());
                    while (lines[row].Length <= column) lines[row].Append(' ');
                    lines[row][column++] = character;
                }
            }

            return lines.Select(line => line.ToString().TrimEnd()).ToArray();
        }

        private sealed class PromptTestCommand : PassThroughCommand<PassThroughSettings>
        {
            public Regex DevicePromptRegex => this.PromptRegex;

            protected override string CommandBranch => "test";

            protected override string ExitCommand => "exit";
        }
    }
}
