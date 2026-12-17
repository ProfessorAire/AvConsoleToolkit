using AvConsoleToolkit.Utilities;
using NUnit.Framework;

namespace AvConsoleToolkit.Tests.Utilities
{
    [TestFixture]
    public sealed class TerminalOutputNormalizerTests
    {
        [Test]
        public void NormalizeCapturedOutput_PreservesActualNewLinesAndRemovesPromptEcho()
        {
            const string value = "Program Boot Directory:01: \\SIMPL\\app01\nLoading Application:01........\nACT> ";

            var normalized = TerminalOutputNormalizer.NormalizeCapturedOutput(value, "ACT>");

            Assert.That(normalized, Is.EqualTo("Program Boot Directory:01: \\SIMPL\\app01\nLoading Application:01........\n"));
        }

        [Test]
        public void NormalizeCapturedOutput_PreservesAllLineEndingsAndBlankLines()
        {
            const string value = "first\r\n\r\n\n\nsecond\r";

            Assert.That(TerminalOutputNormalizer.NormalizeCapturedOutput(value, "ACT>"), Is.EqualTo(value));
        }

        [Test]
        public void RemoteOutputBuffer_PreservesStreamAtEverySplitPosition()
        {
            const string output = "21:57:21 DBUG [Dux.Devices.Hvac.HzThStat] OutdoorTemperature: 44.6?F\r\n" +
                                  "21:57:39 DBUG [Dux.Devices.Hvac.HzThStat] LocalTemperature: 68.7?F\n\npartial";

            for (var split = 0; split <= output.Length; split++)
            {
                var buffer = new RemoteOutputBuffer();
                var completed = buffer.Append(output[..split]) + buffer.Append(output[split..]);

                Assert.That(completed + buffer.Pending, Is.EqualTo(output), $"Split at {split}");
                Assert.That(buffer.Pending, Is.EqualTo("partial"), $"Split at {split}");
                Assert.That(buffer.TakePending(), Is.EqualTo("partial"));
                Assert.That(buffer.Pending, Is.Empty);
            }
        }

        [Test]
        public void RemoteOutputBuffer_PreservesLineWhenReceivedOneCharacterAtATime()
        {
            const string line = "21:57:21 DBUG [Dux.Devices.Hvac.HzThStat] OutdoorTemperature: 44.6?F\r\n";
            var buffer = new RemoteOutputBuffer();
            var completed = string.Empty;

            foreach (var character in line)
            {
                completed += buffer.Append(character.ToString());
            }

            Assert.That(completed, Is.EqualTo(line));
            Assert.That(buffer.Pending, Is.Empty);
        }
    }
}
