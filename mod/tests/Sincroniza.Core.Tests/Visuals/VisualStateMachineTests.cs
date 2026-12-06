using Sincroniza.Core.Visuals;
using Xunit;

namespace Sincroniza.Core.Tests.Visuals;

public class MenuLifecycleTests
{
    [Fact]
    public void A_pause_without_the_button_starts_the_installation()
    {
        var menu = new MenuLifecycle();
        Assert.Equal(MenuAction.Install, menu.Handle(MenuEvent.PauseAvailable));
        Assert.Equal(MenuState.Installing, menu.State);
    }

    [Theory]
    [InlineData(MenuEvent.Installed)]
    [InlineData(MenuEvent.AssemblyFailed)]
    [InlineData(MenuEvent.PauseLost)]
    [InlineData(MenuEvent.OpenRequested)]
    [InlineData(MenuEvent.Closed)]
    [InlineData(MenuEvent.Failure)]
    public void Without_a_pause_every_other_event_is_ignored(MenuEvent happened)
    {
        var menu = new MenuLifecycle();
        Assert.Equal(MenuAction.None, menu.Handle(happened));
        Assert.Equal(MenuState.NoPause, menu.State);
    }

    [Theory]
    [InlineData(MenuEvent.Installed, MenuState.Installed, MenuAction.None)]
    [InlineData(MenuEvent.AssemblyFailed, MenuState.NoPause, MenuAction.None)]
    [InlineData(MenuEvent.Failure, MenuState.NoPause, MenuAction.DiscardAssembly)]
    [InlineData(MenuEvent.OpenRequested, MenuState.Installing, MenuAction.None)]
    [InlineData(MenuEvent.PauseLost, MenuState.Installing, MenuAction.None)]
    [InlineData(MenuEvent.Closed, MenuState.Installing, MenuAction.None)]
    public void Installing_follows_its_table(MenuEvent happened, MenuState next, MenuAction action)
    {
        MenuLifecycle menu = In(MenuState.Installing);
        Assert.Equal(action, menu.Handle(happened));
        Assert.Equal(next, menu.State);
    }

    [Theory]
    [InlineData(MenuEvent.OpenRequested, MenuState.Open, MenuAction.ShowScreen)]
    [InlineData(MenuEvent.PauseLost, MenuState.NoPause, MenuAction.ForgetPause)]
    [InlineData(MenuEvent.Failure, MenuState.NoPause, MenuAction.ForgetPause)]
    [InlineData(MenuEvent.Closed, MenuState.Installed, MenuAction.None)]
    [InlineData(MenuEvent.PauseAvailable, MenuState.Installed, MenuAction.None)]
    public void Installed_follows_its_table(MenuEvent happened, MenuState next, MenuAction action)
    {
        MenuLifecycle menu = In(MenuState.Installed);
        Assert.Equal(action, menu.Handle(happened));
        Assert.Equal(next, menu.State);
    }

    [Theory]
    [InlineData(MenuEvent.Closed, MenuState.Installed, MenuAction.ReturnToPause)]
    [InlineData(MenuEvent.PauseLost, MenuState.NoPause, MenuAction.ForgetPause)]
    [InlineData(MenuEvent.Failure, MenuState.NoPause, MenuAction.ReturnToNativePause)]
    [InlineData(MenuEvent.OpenRequested, MenuState.Open, MenuAction.None)]
    [InlineData(MenuEvent.PauseAvailable, MenuState.Open, MenuAction.None)]
    public void Open_follows_its_table(MenuEvent happened, MenuState next, MenuAction action)
    {
        MenuLifecycle menu = In(MenuState.Open);
        Assert.Equal(action, menu.Handle(happened));
        Assert.Equal(next, menu.State);
    }

    private static MenuLifecycle In(MenuState state)
    {
        var menu = new MenuLifecycle();
        menu.Handle(MenuEvent.PauseAvailable);
        if (state == MenuState.Installing) return menu;
        menu.Handle(MenuEvent.Installed);
        if (state == MenuState.Open) menu.Handle(MenuEvent.OpenRequested);
        return menu;
    }
}

public class BodyLookTests
{
    [Fact]
    public void An_unknown_body_that_shows_a_skin_logs_it_as_applied()
    {
        var look = new BodyLook();
        Assert.Equal(LookAction.LogApplied, look.Handle(LookEvent.Shown(new SkinChoice(5, 1))));
        Assert.Equal(LookState.Skin, look.State);
        Assert.Equal(new SkinChoice(5, 1), look.Skin);
    }

    [Fact]
    public void An_unknown_body_without_its_skin_receives_the_texture_and_stays_unknown()
    {
        var look = new BodyLook();
        Assert.Equal(LookAction.Deliver, look.Handle(LookEvent.Missing(new SkinChoice(5, 1))));
        Assert.Equal(LookState.Unknown, look.State);
    }

    [Fact]
    public void An_unknown_body_shown_as_the_game_knight_keeps_the_reason()
    {
        var look = new BodyLook();
        Assert.Equal(LookAction.ShowNative, look.Handle(LookEvent.Native(NativeReason.ChoiceUnknown)));
        Assert.Equal(LookState.Native, look.State);
        Assert.Equal(NativeReason.ChoiceUnknown, look.Reason);
    }

    [Fact]
    public void An_unknown_body_ignores_other_collections_and_leaving()
    {
        var look = new BodyLook();
        Assert.Equal(LookAction.None, look.Handle(LookEvent.OtherCollection));
        Assert.Equal(LookAction.None, look.Handle(LookEvent.Left));
        Assert.Equal(LookState.Unknown, look.State);
    }

    [Fact]
    public void A_skin_shown_again_does_nothing_and_another_skin_is_logged()
    {
        BodyLook look = Showing(new SkinChoice(5, 1));
        Assert.Equal(LookAction.None, look.Handle(LookEvent.Shown(new SkinChoice(5, 1))));
        Assert.Equal(LookAction.LogApplied, look.Handle(LookEvent.Shown(new SkinChoice(6, 1))));
        Assert.Equal(new SkinChoice(6, 1), look.Skin);
    }

    [Fact]
    public void A_skin_removed_from_the_renderer_is_reapplied_in_the_same_state()
    {
        BodyLook look = Showing(new SkinChoice(5, 1));
        Assert.Equal(LookAction.Reapply, look.Handle(LookEvent.Missing(new SkinChoice(5, 1))));
        Assert.Equal(LookState.Skin, look.State);
    }

    [Fact]
    public void A_new_choice_missing_from_the_renderer_is_delivered_and_not_counted_as_a_reapplication()
    {
        BodyLook look = Showing(new SkinChoice(5, 1));
        Assert.Equal(LookAction.Deliver, look.Handle(LookEvent.Missing(new SkinChoice(6, 1))));
        Assert.Equal(LookAction.LogApplied, look.Handle(LookEvent.Shown(new SkinChoice(6, 1))));
        Assert.Equal(new SkinChoice(6, 1), look.Skin);
    }

    [Fact]
    public void A_skin_lost_to_the_game_knight_records_why()
    {
        BodyLook look = Showing(new SkinChoice(5, 1));
        Assert.Equal(LookAction.ShowNative, look.Handle(LookEvent.Native(NativeReason.InvalidSheet)));
        Assert.Equal(NativeReason.InvalidSheet, look.Reason);
    }

    [Fact]
    public void Another_sprite_collection_keeps_the_skin_state()
    {
        BodyLook look = Showing(new SkinChoice(5, 1));
        Assert.Equal(LookAction.None, look.Handle(LookEvent.OtherCollection));
        Assert.Equal(LookState.Skin, look.State);
    }

    [Fact]
    public void A_body_that_leaves_starts_over_as_unknown()
    {
        BodyLook look = Showing(new SkinChoice(5, 1));
        Assert.Equal(LookAction.None, look.Handle(LookEvent.Left));
        Assert.Equal(LookState.Unknown, look.State);
    }

    [Fact]
    public void The_game_knight_with_the_same_reason_does_nothing_and_a_new_reason_is_logged()
    {
        var look = new BodyLook();
        look.Handle(LookEvent.Native(NativeReason.ChoiceUnknown));
        Assert.Equal(LookAction.None, look.Handle(LookEvent.Native(NativeReason.ChoiceUnknown)));
        Assert.Equal(LookAction.ShowNative, look.Handle(LookEvent.Native(NativeReason.SkinNotInstalled)));
        Assert.Equal(NativeReason.SkinNotInstalled, look.Reason);
    }

    [Fact]
    public void The_game_knight_moves_to_a_skin_once_it_shows()
    {
        var look = new BodyLook();
        look.Handle(LookEvent.Native(NativeReason.ChoiceUnknown));
        Assert.Equal(LookAction.Deliver, look.Handle(LookEvent.Missing(new SkinChoice(5, 1))));
        Assert.Equal(LookAction.LogApplied, look.Handle(LookEvent.Shown(new SkinChoice(5, 1))));
        Assert.Equal(LookState.Skin, look.State);
    }

    private static BodyLook Showing(SkinChoice skin)
    {
        var look = new BodyLook();
        look.Handle(LookEvent.Shown(skin));
        return look;
    }
}

public class RemoteChoiceTests
{
    [Fact]
    public void A_connected_player_without_a_choice_is_requested_once()
    {
        var choice = new RemoteChoice();
        Assert.Equal(ChoiceAction.Request, choice.Connected());
        Assert.Equal(ChoiceAction.None, choice.Connected());
        Assert.Equal(ChoiceState.Requested, choice.State);
    }

    [Fact]
    public void An_unanswered_request_is_sent_again_after_the_deadline()
    {
        var choice = new RemoteChoice();
        choice.Connected();
        Assert.Equal(ChoiceAction.None, choice.Elapse(RemoteChoice.RequestSeconds / 2));
        Assert.Equal(ChoiceAction.RequestAgain, choice.Elapse(RemoteChoice.RequestSeconds / 2));
        Assert.Equal(ChoiceAction.None, choice.Elapse(0.1f));
    }

    [Fact]
    public void The_answer_stores_the_choice_and_stops_the_requests()
    {
        var choice = new RemoteChoice();
        choice.Connected();
        Assert.Equal(ChoiceAction.Store, choice.Received(Skin(7), 3));
        Assert.Equal(ChoiceState.Known, choice.State);
        Assert.Equal(ChoiceAction.None, choice.Elapse(10));
    }

    [Fact]
    public void A_state_can_arrive_before_the_request()
    {
        var choice = new RemoteChoice();
        Assert.Equal(ChoiceAction.Store, choice.Received(Skin(7), 3));
        Assert.Equal(ChoiceAction.None, choice.Connected());
    }

    [Fact]
    public void A_known_choice_accepts_newer_states_and_ignores_older_ones()
    {
        var choice = new RemoteChoice();
        choice.Received(Skin(7), 3);
        Assert.Equal(ChoiceAction.None, choice.Received(Skin(8), 2));
        Assert.Equal(ChoiceAction.None, choice.Received(Skin(8), 3));
        Assert.Equal(ChoiceAction.Store, choice.Received(Skin(8), 4));
        Assert.Equal(Skin(8), choice.Visual);
    }

    [Fact]
    public void A_sequence_that_wraps_around_is_still_newer()
    {
        var choice = new RemoteChoice();
        choice.Received(Skin(7), uint.MaxValue);
        Assert.Equal(ChoiceAction.Store, choice.Received(Skin(8), 0));
    }

    [Fact]
    public void A_failure_forgets_the_choice_so_it_is_asked_again()
    {
        var choice = new RemoteChoice();
        choice.Received(Skin(7), 3);
        Assert.Equal(ChoiceAction.Forget, choice.Failure());
        Assert.Equal(ChoiceState.Unknown, choice.State);
        Assert.Equal(ChoiceAction.Request, choice.Connected());
    }

    [Fact]
    public void A_player_who_left_ends_for_good()
    {
        var choice = new RemoteChoice();
        choice.Connected();
        Assert.Equal(ChoiceAction.Forget, choice.Left());
        Assert.Equal(ChoiceAction.None, choice.Received(Skin(7), 3));
        Assert.Equal(ChoiceAction.None, choice.Connected());
        Assert.Equal(ChoiceAction.None, choice.Failure());
        Assert.Equal(ChoiceState.Ended, choice.State);
    }
    private static SkinChoice Skin(ushort number) => new SkinChoice(number, 1);
}

public class FailureCounterTests
{
    [Fact]
    public void The_first_failure_is_logged_in_full_and_repeats_only_by_their_total()
    {
        var counter = new FailureCounter();
        Assert.Equal(0, counter.Record("menu", "boom"));
        for (int i = 2; i < FailureCounter.Period; i++) Assert.Equal(-1, counter.Record("menu", "boom"));
        Assert.Equal(FailureCounter.Period, counter.Record("menu", "boom"));
    }

    [Fact]
    public void Each_owner_and_cause_is_counted_apart()
    {
        var counter = new FailureCounter();
        counter.Record("menu", "boom");
        Assert.Equal(0, counter.Record("look", "boom"));
        Assert.Equal(0, counter.Record("menu", "other"));
    }
}
