using System.Collections.Generic;
using Sincroniza.Core.Logging;
using Xunit;

namespace Sincroniza.Core.Tests.Logging
{
    public class TaggedLogTests
    {
        private sealed class RecordingLog : ILog
        {
            public readonly List<string> Lines = new List<string>();
            public void Debug(string message) => Lines.Add(message);
            public void Info(string message) => Lines.Add(message);
            public void Warn(string message) => Lines.Add(message);
            public void Error(string message) => Lines.Add(message);
        }

        [Fact]
        public void Every_level_carries_the_tag()
        {
            var inner = new RecordingLog();
            var log = new TaggedLog("Server", inner);

            log.Debug("a");
            log.Info("b");
            log.Warn("c");
            log.Error("d");

            Assert.Equal(new[] { "[Server] a", "[Server] b", "[Server] c", "[Server] d" }, inner.Lines);
        }
    }
}
