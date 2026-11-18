using System.Collections.Generic;
using Sincroniza.Core.Logging;
using Xunit;

namespace Sincroniza.Core.Tests.Logging
{
    public class CompositeLogTests
    {
        private sealed class RecordingLog : ILog
        {
            public readonly List<string> Lines = new List<string>();
            public void Debug(string message) => Lines.Add("D " + message);
            public void Info(string message) => Lines.Add("I " + message);
            public void Warn(string message) => Lines.Add("W " + message);
            public void Error(string message) => Lines.Add("E " + message);
        }

        [Fact]
        public void Every_level_reaches_every_log()
        {
            var first = new RecordingLog();
            var second = new RecordingLog();
            var log = new CompositeLog(first, second);

            log.Debug("a");
            log.Info("b");
            log.Warn("c");
            log.Error("d");

            var expected = new[] { "D a", "I b", "W c", "E d" };
            Assert.Equal(expected, first.Lines);
            Assert.Equal(expected, second.Lines);
        }
    }
}
