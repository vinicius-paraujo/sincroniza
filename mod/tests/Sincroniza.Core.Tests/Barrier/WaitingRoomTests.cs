using System.Collections.Generic;
using Sincroniza.Core.Barrier;
using Xunit;

namespace Sincroniza.Core.Tests.Barrier;

public class WaitingRoomTests
{
    [Theory]
    [InlineData(13f, 5.5f, true)]
    [InlineData(13.01f, 4f, false)]
    [InlineData(10f, 5.51f, false)]
    [InlineData(30f, 4f, false)]
    [InlineData(float.NaN, 4f, false)]
    [InlineData(float.PositiveInfinity, 4f, false)]
    public void Only_positions_inside_the_shared_area_count(float x, float y, bool accepted)
    {
        WaitingRoom room = Room(2);
        room.Arrive("fight", 1, new WaitPoint(10f, 4f));
        Assert.Equal(accepted, room.Arrive("fight", 2, new WaitPoint(x, y)));
        Assert.Equal(accepted, _started.Contains("fight"));
        if (!accepted) Assert.Equal(1, room.Waiting("fight"));
    }
    [Fact]
    public void An_arrival_checked_against_the_gates_counts_anywhere_in_the_arena()
    {
        WaitingRoom room = Room(2);
        room.Arrive("fight", 1, new WaitPoint(10f, 4f));
        Assert.True(room.Arrive("fight", 2, new WaitPoint(40f, 4f), anywhere: true));
        Assert.Contains("fight", _started);
    }

    private readonly List<string> _started = new List<string>();
    private readonly List<string> _changed = new List<string>();
    private readonly List<string> _cancelled = new List<string>();
    private readonly List<string> _ready = new List<string>();

    private int _required;

    private void Require(WaitingRoom room, int players)
    {
        _required = players;
        room.Recount();
    }

    private WaitingRoom Room(int players)
    {
        _required = players;
        var room = new WaitingRoom(_ => _required);
        room.CountdownStarted += _started.Add;
        room.CountdownCancelled += _cancelled.Add;
        room.FightReady += _ready.Add;
        room.Changed += _changed.Add;
        return room;
    }

    [Fact]
    public void Increasing_n_announces_the_new_requirement_without_changing_arrivals()
    {
        WaitingRoom room = Room(2); room.Arrive("xero", 1); _changed.Clear();
        Require(room, 3);
        Assert.Equal(new[] { "xero" }, _changed); Assert.Equal(1, room.Waiting("xero")); Assert.Empty(_started);
        Require(room, 3); Assert.Single(_changed);
    }

    [Fact]
    public void The_first_arrival_fixes_the_point_for_everyone()
    {
        WaitingRoom room = Room(3);
        room.Arrive("gruz-mother", 1, new WaitPoint(10f, 4f));
        room.Arrive("gruz-mother", 2, new WaitPoint(30f, 8f));
        Assert.Equal(10f, room.PointOf("gruz-mother").Value.X);
        Assert.Equal(4f, room.PointOf("gruz-mother").Value.Y);
    }

    [Fact]
    public void The_point_is_forgotten_when_the_wait_empties_or_the_fight_starts()
    {
        WaitingRoom room = Room(2);
        room.Arrive("gruz-mother", 1, new WaitPoint(10f, 4f));
        room.Leave("gruz-mother", 1);
        Assert.Null(room.PointOf("gruz-mother"));
        room.Arrive("gruz-mother", 2, new WaitPoint(20f, 4f));
        Assert.Equal(20f, room.PointOf("gruz-mother").Value.X);
        room.Arrive("gruz-mother", 1, new WaitPoint(19f, 4f));
        room.Finish("gruz-mother");
        Assert.Null(room.PointOf("gruz-mother"));
    }

    [Fact]
    public void The_fight_waits_until_everyone_arrives()
    {
        WaitingRoom room = Room(2);
        room.Arrive("false-knight", 1);

        Assert.Empty(_started);
        Assert.Equal(1, room.Waiting("false-knight"));
    }

    [Fact]
    public void The_last_arrival_starts_the_countdown_and_keeps_everyone_waiting()
    {
        WaitingRoom room = Room(2);
        room.Arrive("false-knight", 1);
        room.Arrive("false-knight", 2);

        Assert.Equal(new[] { "false-knight" }, _started);
        Assert.Empty(_ready);
        Assert.True(room.IsCounting("false-knight"));
        Assert.Equal(2, room.Waiting("false-knight"));
    }

    [Fact]
    public void The_fight_starts_when_the_countdown_finishes()
    {
        WaitingRoom room = Room(2);
        room.Arrive("false-knight", 1, new WaitPoint(10f, 4f));
        room.Arrive("false-knight", 2, new WaitPoint(11f, 4f));

        Assert.True(room.Finish("false-knight"));
        Assert.Equal(new[] { "false-knight" }, _ready);
        Assert.Equal(0, room.Waiting("false-knight"));
        Assert.Null(room.PointOf("false-knight"));
        Assert.False(room.Finish("false-knight"));
    }

    [Fact]
    public void A_disconnection_during_the_countdown_cancels_it()
    {
        WaitingRoom room = Room(3);
        foreach (ushort player in new ushort[] { 1, 2, 3 }) room.Arrive("hornet-1", player);
        room.Remove(3);

        Assert.Equal(new[] { "hornet-1" }, _cancelled);
        Assert.False(room.Finish("hornet-1"));
        Assert.Empty(_ready);
    }

    [Fact]
    public void The_countdown_restarts_when_the_others_are_still_all_here()
    {
        WaitingRoom room = Room(3);
        foreach (ushort player in new ushort[] { 1, 2, 3 }) room.Arrive("hornet-1", player);
        room.Remove(3);
        Require(room, 2);

        Assert.Equal(new[] { "hornet-1", "hornet-1" }, _started);
        Assert.True(room.Finish("hornet-1"));
    }

    [Fact]
    public void A_player_joining_the_session_during_the_countdown_must_arrive_too()
    {
        WaitingRoom room = Room(2);
        room.Arrive("hornet-1", 1);
        room.Arrive("hornet-1", 2);
        Require(room, 3);

        Assert.Equal(new[] { "hornet-1" }, _cancelled);
        Assert.False(room.IsCounting("hornet-1"));
        Assert.False(room.Finish("hornet-1"));
    }

    [Fact]
    public void A_repeated_arrival_does_not_restart_the_countdown()
    {
        WaitingRoom room = Room(2);
        room.Arrive("hornet-1", 1);
        room.Arrive("hornet-1", 2);
        room.Arrive("hornet-1", 2);

        Assert.Single(_started);
        Assert.Empty(_cancelled);
    }

    [Fact]
    public void A_single_player_starts_immediately()
    {
        Room(1).Arrive("hornet-1", 1);
        Assert.Equal(new[] { "hornet-1" }, _started);
    }

    [Fact]
    public void Arriving_twice_counts_once()
    {
        WaitingRoom room = Room(3);
        room.Arrive("false-knight", 1);
        room.Arrive("false-knight", 1);

        Assert.Equal(1, room.Waiting("false-knight"));
        Assert.Single(_changed);
    }

    [Fact]
    public void A_player_who_leaves_is_no_longer_counted()
    {
        WaitingRoom room = Room(2);
        room.Arrive("false-knight", 1);
        room.Leave("false-knight", 1);
        room.Arrive("false-knight", 2);

        Assert.Empty(_started);
        Assert.False(room.IsWaiting("false-knight", 1));
    }

    [Fact]
    public void Waiting_at_another_fight_leaves_the_previous_one()
    {
        WaitingRoom room = Room(2);
        room.Arrive("false-knight", 1);
        room.Arrive("hornet-1", 1);

        Assert.Equal(0, room.Waiting("false-knight"));
        Assert.Equal(1, room.Waiting("hornet-1"));
    }

    [Fact]
    public void A_disconnection_that_lowers_n_can_start_the_fight()
    {
        WaitingRoom room = Room(3);
        room.Arrive("mantis-lords", 1);
        room.Arrive("mantis-lords", 2);

        room.Remove(3);
        Require(room, 2);

        Assert.Equal(new[] { "mantis-lords" }, _started);
    }

    [Fact]
    public void A_disconnected_player_stops_waiting()
    {
        WaitingRoom room = Room(3);
        room.Arrive("mantis-lords", 1);
        room.Remove(1);

        Assert.Equal(0, room.Waiting("mantis-lords"));
    }

    [Fact]
    public void Fights_are_counted_separately()
    {
        WaitingRoom room = Room(2);
        room.Arrive("false-knight", 1);
        room.Arrive("hornet-1", 2);

        Assert.Empty(_started);
    }

    [Fact]
    public void Without_players_nothing_starts()
    {
        WaitingRoom room = Room(0);
        Require(room, 0);
        Assert.Empty(_started);
    }

    [Fact]
    public void Each_fight_waits_only_for_its_own_players()
    {
        var required = new Dictionary<string, int> { ["false-knight"] = 1, ["hornet-1"] = 2 };
        var room = new WaitingRoom(fightId => required[fightId]);
        room.CountdownStarted += _started.Add;
        room.CountdownCancelled += _cancelled.Add;
        room.Arrive("hornet-1", 2);
        room.Arrive("false-knight", 1);
        Assert.Equal(new[] { "false-knight" }, _started);

        required["hornet-1"] = 1;
        room.Recount();
        Assert.Equal(new[] { "false-knight", "hornet-1" }, _started);
        Assert.Empty(_cancelled);
    }

    [Fact]
    public void A_player_entering_the_room_during_the_countdown_cancels_it()
    {
        WaitingRoom room = Room(1);
        room.Arrive("hornet-1", 1);
        Require(room, 2);
        Assert.Equal(new[] { "hornet-1" }, _cancelled);
        room.Arrive("hornet-1", 2);
        Assert.True(room.Finish("hornet-1"));
    }
}
