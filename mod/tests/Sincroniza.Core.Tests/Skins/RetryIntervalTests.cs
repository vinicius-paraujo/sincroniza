using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using Xunit;

namespace Sincroniza.Core.Tests.Skins;

public class RetryIntervalTests
{
    private static readonly SkinChoice Hud = new SkinChoice(201, 1);
    private readonly RetryInterval _retries = new RetryInterval();

    [Fact]
    public void An_entry_is_asked_for_at_once_and_again_after_the_interval()
    {
        Assert.True(_retries.TryAsk(Hud, 0f));
        Assert.False(_retries.TryAsk(Hud, RetryInterval.Seconds - 1f));
        Assert.True(_retries.TryAsk(Hud, RetryInterval.Seconds));
    }

    [Fact]
    public void Each_entry_has_its_own_interval()
    {
        _retries.TryAsk(Hud, 0f);
        Assert.True(_retries.TryAsk(new SkinChoice(202, 1), 1f));
    }

    [Fact]
    public void A_reset_forgets_the_requests()
    {
        _retries.TryAsk(Hud, 0f);
        _retries.Reset();
        Assert.True(_retries.TryAsk(Hud, 1f));
    }
}
