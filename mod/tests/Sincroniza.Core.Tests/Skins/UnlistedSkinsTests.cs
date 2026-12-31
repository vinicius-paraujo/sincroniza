using System.Collections.Generic;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using Xunit;

namespace Sincroniza.Core.Tests.Skins;

public class UnlistedSkinsTests
{
    private const float Later = UnlistedSkins.IntervalSeconds;
    private static readonly SkinChoice New = new SkinChoice(300, 1);
    private static readonly SkinChoice Newer = new SkinChoice(301, 1);
    private readonly HashSet<SkinChoice> _listed = new HashSet<SkinChoice> { SkinChoice.Default, new SkinChoice(3, 1) };
    private readonly UnlistedSkins _unlisted = new UnlistedSkins();

    private bool ShouldRefresh(float now, params SkinChoice[] worn) => _unlisted.ShouldRefresh(worn, _listed.Contains, now);

    [Fact]
    public void Listed_skins_need_no_reading() => Assert.False(ShouldRefresh(0f, SkinChoice.Default, new SkinChoice(3, 1)));

    [Fact]
    public void An_unlisted_skin_asks_for_one_reading_at_once()
    {
        Assert.True(ShouldRefresh(0f, New));
        Assert.False(ShouldRefresh(1f, New));
    }

    [Fact]
    public void A_skin_the_site_does_not_list_either_is_not_asked_about_again()
    {
        ShouldRefresh(0f, New);
        _unlisted.Answered(true);
        Assert.False(ShouldRefresh(Later, New));
    }

    [Fact]
    public void A_silent_site_is_asked_again_only_after_the_interval()
    {
        ShouldRefresh(0f, New);
        _unlisted.Answered(false);
        Assert.False(ShouldRefresh(Later - 1f, New));
        Assert.True(ShouldRefresh(Later, New));
    }

    [Fact]
    public void Another_unlisted_skin_waits_for_the_interval_and_is_then_asked_about()
    {
        ShouldRefresh(0f, New);
        Assert.False(ShouldRefresh(1f, New, Newer));
        _unlisted.Answered(true);
        Assert.True(ShouldRefresh(Later, New, Newer));
    }

    [Fact]
    public void A_new_session_asks_again()
    {
        ShouldRefresh(0f, New);
        _unlisted.Answered(true);
        _unlisted.Reset();
        Assert.True(ShouldRefresh(Later, New));
    }
}
