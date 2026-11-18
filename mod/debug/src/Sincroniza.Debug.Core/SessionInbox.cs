using System;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace Sincroniza.Debug.Core
{
    public sealed class SessionRequest
    {
        public string Ticket { get; set; }
        public string Scenario { get; set; }
        public bool Cancel { get; set; }
        public DateTime CreatedUtc { get; set; }
    }

    /// <summary>Accepts one local request at a time; old requests never replay after a process restart.</summary>
    public sealed class SessionInbox
    {
        private readonly string _path;
        private readonly DateTime _startedUtc;
        private string _lastTicket;
        public SessionInbox(string folder, DateTime startedUtc)
        {
            Directory.CreateDirectory(folder);
            _path = Path.Combine(folder, "request.json");
            _startedUtc = startedUtc.ToUniversalTime();
        }
        public bool TryTake(out SessionRequest request)
        {
            request = null;
            if (!File.Exists(_path)) return false;
            try { request = JsonConvert.DeserializeObject<SessionRequest>(File.ReadAllText(_path)); }
            catch (IOException) { return false; }
            catch (JsonException) { return false; } // An external writer may not have completed its atomic replacement yet.
            if (request == null || request.CreatedUtc.ToUniversalTime() < _startedUtc || request.Ticket == _lastTicket) return false;
            if (request.Ticket == null || !Regex.IsMatch(request.Ticket, "^[a-zA-Z0-9_-]{1,80}$"))
                throw new ScenarioException("A session request needs a safe, unique ticket.");
            _lastTicket = request.Ticket;
            if (!request.Cancel && (string.IsNullOrWhiteSpace(request.Scenario) || !Path.IsPathRooted(request.Scenario)))
                throw new ScenarioException("A session request needs an absolute scenario path.");
            return true;
        }
    }
}
