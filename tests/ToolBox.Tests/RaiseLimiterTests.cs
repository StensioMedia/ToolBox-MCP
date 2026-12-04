using ToolBox.Services;

namespace ToolBox.Tests;

public class RaiseLimiterTests
{
    [Fact]
    public void Allows_eight_raises_per_second()
    {
        var limiter = new RaiseLimiter();
        for (var i = 0; i < 8; i++) Assert.True(limiter.TryAcquire(nowMs: 1000 + i));
        Assert.False(limiter.TryAcquire(nowMs: 1010));
    }

    [Fact]
    public void Allows_raises_again_after_the_second_has_passed()
    {
        var limiter = new RaiseLimiter();
        for (var i = 0; i < 9; i++) limiter.TryAcquire(nowMs: 1000);
        Assert.True(limiter.TryAcquire(nowMs: 2001));
    }

    [Fact]
    public void Steady_occasional_raises_are_never_blocked()
    {
        var limiter = new RaiseLimiter();
        for (var t = 0; t < 10_000; t += 200) Assert.True(limiter.TryAcquire(t));
    }
}
