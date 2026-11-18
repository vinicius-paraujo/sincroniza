using System;
using System.Diagnostics;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace Sincroniza.Debug
{
    /// <summary>
    /// Ties the recorders of two copies of the game on one computer. Both copies keep their data in the same
    /// folder, so the leading copy writes there where it last went and the other reads it.
    /// </summary>
    public sealed class RecorderLink
    {
        // Read a few times a second: often enough that the follower enters close behind, rarely enough to cost nothing.
        private const float PollSeconds = 0.25f;

        private readonly DateTime _since;
        private float _wait;
        private int _seen;

        private RecorderLink(bool follows)
        {
            Follows = follows;
            // A file left by an earlier run is older than this copy of the game and is not followed.
            _since = Process.GetCurrentProcess().StartTime;
        }

        public static RecorderLink Lead() => new RecorderLink(false);
        public static RecorderLink Follow() => new RecorderLink(true);

        public bool Follows { get; }

        private static string Folder => Path.Combine(Application.persistentDataPath, "Sincroniza Recordings");
        private static string File => Path.Combine(Folder, "recorder-link.json");
        private static string Answer => Path.Combine(Folder, "recorder-link-follower.json");

        /// <summary>Where the leading copy went and in which mode; every journey counts a new visit.</summary>
        public sealed class State
        {
            public int Index { get; set; }
            public Sincroniza.Core.Bosses.Retreat.ArenaSpot Anchor { get; set; }
            public string FightId { get; set; }
            public bool Live { get; set; }
            public int Visit { get; set; }
            public bool Done { get; set; }

            /// <summary>
            /// The following copy is to leave the arena before the leading one enters it, so the room is never
            /// handed from one copy to the other: a guest copy never sets a sleeping enemy's body as the game does,
            /// and taking the room over drops it through the floor.
            /// </summary>
            public bool Leave { get; set; }

            /// <summary>The room the leading copy is about to enter, which the following copy must be out of.</summary>
            public string Scene { get; set; }

            /// <summary>In normal play, the way out kept for the fight, so a knight giving up here walks it too.</summary>
            public System.Collections.Generic.List<Sincroniza.Core.Bosses.Retreat.RetreatPoint> Path { get; set; }

            /// <summary>In normal play, the ways out kept for each side of an arena reached from both.</summary>
            public System.Collections.Generic.List<Sincroniza.Core.Bosses.Retreat.RetreatPoint> LeftPath { get; set; }
            public System.Collections.Generic.List<Sincroniza.Core.Bosses.Retreat.RetreatPoint> RightPath { get; set; }
            public float Height { get; set; }

            /// <summary>The left and right ways out are for the halves of the room, not for its doors.</summary>
            public bool Fork { get; set; }
            public float Raise { get; set; }
            public float WidenLeft { get; set; }
            public float WidenRight { get; set; }
        }

        public void Share(State state)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File));
            System.IO.File.WriteAllText(File, JsonConvert.SerializeObject(state));
        }

        /// <summary>The following copy's word that it stands outside a room, for the journey it answers.</summary>
        private sealed class Away
        {
            public int Visit { get; set; }
            public string Scene { get; set; }
        }

        public void Report(int visit, string scene)
        {
            Directory.CreateDirectory(Folder);
            System.IO.File.WriteAllText(Answer, JsonConvert.SerializeObject(new Away { Visit = visit, Scene = scene }));
        }

        /// <summary>Whether the following copy said, for this journey, that it stands outside the room.</summary>
        public bool Left(int visit, string room)
        {
            try
            {
                if (!System.IO.File.Exists(Answer) || System.IO.File.GetLastWriteTime(Answer) < _since) return false;
                var away = JsonConvert.DeserializeObject<Away>(System.IO.File.ReadAllText(Answer));
                return away != null && away.Visit == visit && away.Scene != room;
            }
            catch (IOException)
            {
                return false;
            }
        }

        /// <summary>The leading copy's latest journey, once, or null while there is nothing new.</summary>
        public State Next()
        {
            _wait -= Time.unscaledDeltaTime;
            if (_wait > 0f) return null;
            _wait = PollSeconds;
            try
            {
                if (!System.IO.File.Exists(File) || System.IO.File.GetLastWriteTime(File) < _since) return null;
                var state = JsonConvert.DeserializeObject<State>(System.IO.File.ReadAllText(File));
                if (state == null || (!state.Done && state.Visit == _seen)) return null;
                _seen = state.Visit;
                return state;
            }
            catch (IOException)
            {
                // Caught while the other copy writes; read again on the next poll.
                return null;
            }
        }
    }
}
