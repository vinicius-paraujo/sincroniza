using System;
using System.IO;
using Newtonsoft.Json;
using Xunit;

namespace Sincroniza.Debug.Core.Tests
{
    public sealed class SessionInboxTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "sincroniza-inbox-" + Guid.NewGuid().ToString("N"));
        private readonly DateTime _started = new DateTime(2026, 10, 24, 0, 0, 0, DateTimeKind.Utc);
        private void Write(SessionRequest request) => File.WriteAllText(Path.Combine(_folder, "request.json"), JsonConvert.SerializeObject(request));
        [Fact]
        public void A_completed_request_does_not_replay_and_a_new_case_uses_the_same_inbox()
        {
            var inbox = new SessionInbox(_folder, _started);
            Write(new SessionRequest { Ticket = "first", Scenario = Path.Combine(_folder, "case.json"), CreatedUtc = _started });
            Assert.True(inbox.TryTake(out var first)); Assert.Equal("first", first.Ticket);
            Assert.False(inbox.TryTake(out _));
            Write(new SessionRequest { Ticket = "second", Scenario = first.Scenario, CreatedUtc = _started });
            Assert.True(inbox.TryTake(out var second)); Assert.Equal("second", second.Ticket);
        }
        [Fact]
        public void An_equivalent_UTC_offset_is_not_mistaken_for_a_stale_local_timestamp()
        {
            var inbox = new SessionInbox(_folder, _started);
            var json = JsonConvert.SerializeObject(new
            {
                Ticket = "offset",
                Scenario = Path.Combine(_folder, "case.json"),
                CreatedUtc = _started.AddSeconds(1).ToString("yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + "+00:00",
            });
            File.WriteAllText(Path.Combine(_folder, "request.json"), json);
            Assert.True(inbox.TryTake(out var request)); Assert.Equal("offset", request.Ticket);
        }

        [Fact]
        public void Requests_from_a_previous_process_are_ignored()
        {
            var inbox = new SessionInbox(_folder, _started);
            Write(new SessionRequest { Ticket = "old", Scenario = Path.Combine(_folder, "case.json"), CreatedUtc = _started.AddSeconds(-1) });
            Assert.False(inbox.TryTake(out _));
        }
        [Fact]
        public void Incomplete_json_does_not_consume_the_next_request()
        {
            var inbox = new SessionInbox(_folder, _started);
            File.WriteAllText(Path.Combine(_folder, "request.json"), "{"); Assert.False(inbox.TryTake(out _));
            Write(new SessionRequest { Ticket = "cancel", Cancel = true, CreatedUtc = _started });
            Assert.True(inbox.TryTake(out var request)); Assert.True(request.Cancel);
        }
        [Theory]
        [InlineData("../escape", "case.json")]
        [InlineData("valid-ticket", "relative.json")]
        public void Unsafe_tickets_and_relative_scenarios_are_rejected(string ticket, string scenario)
        {
            var inbox = new SessionInbox(_folder, _started);
            Write(new SessionRequest { Ticket = ticket, Scenario = scenario, CreatedUtc = _started });
            Assert.Throws<ScenarioException>(() => inbox.TryTake(out _));
        }
        public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }
    }
}
