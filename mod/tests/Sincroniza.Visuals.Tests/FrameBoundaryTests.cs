using System;
using System.Collections.Generic;
using Sincroniza.Client.Visuals;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Visuals;
using Xunit;

namespace Sincroniza.Visuals.Tests;

public sealed class FrameBoundaryTests
{
    private readonly Log _log = new Log();
    private readonly Owner _owner = new Owner();
    private readonly FrameBoundary _boundary;

    public FrameBoundaryTests() => _boundary = new FrameBoundary(new VisualTrace(_log));

    [Fact]
    public void Work_that_succeeds_neither_logs_nor_resets_the_owner()
    {
        _boundary.Run(_owner, () => { });
        Assert.Empty(_log.Errors);
        Assert.Equal(0, _owner.Resets);
    }

    [Fact]
    public void An_exception_is_logged_with_its_owner_and_state_and_the_owner_starts_over()
    {
        _boundary.Run(_owner, () => throw new InvalidOperationException("screen gone"));
        string line = Assert.Single(_log.Errors);
        Assert.Contains("owner", line);
        Assert.Contains("Installed", line);
        Assert.Contains("screen gone", line);
        Assert.Equal(1, _owner.Resets);
    }

    [Fact]
    public void A_failure_that_repeats_every_frame_is_logged_once_and_then_by_its_total()
    {
        for (int i = 0; i < FailureCounter.Period; i++) _boundary.Run(_owner, () => throw new InvalidOperationException("again"));
        Assert.Equal(2, _log.Errors.Count);
        Assert.Contains(FailureCounter.Period.ToString(), _log.Errors[1]);
        Assert.Equal(FailureCounter.Period, _owner.Resets);
    }

    [Fact]
    public void A_reset_that_fails_is_logged_without_escaping_into_the_game()
    {
        _owner.ResetThrows = true;
        _boundary.Run(_owner, () => throw new InvalidOperationException("first"));
        Assert.Equal(2, _log.Errors.Count);
    }

    private sealed class Owner : IVisualOwner
    {
        public int Resets;
        public bool ResetThrows;
        public string Name => "owner";
        public string StateName => "Installed";
        public void Reset()
        {
            Resets++;
            if (ResetThrows) throw new InvalidOperationException("reset");
        }
    }

    private sealed class Log : ILog
    {
        public readonly List<string> Errors = new List<string>();
        public void Debug(string message) { }
        public void Info(string message) { }
        public void Warn(string message) { }
        public void Error(string message) => Errors.Add(message);
    }
}
