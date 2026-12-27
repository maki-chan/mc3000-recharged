using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Simulation;
using Microsoft.Extensions.Time.Testing;

namespace Mc3000Recharged.Core.Tests;

public sealed class PollingRateTests
{
    #region Constants

    private const PollingRate UnknownRate = (PollingRate)3;

    #endregion

    #region Public Methods

    [Theory]
    [InlineData(PollingRate.Standard, 250)]
    [InlineData(PollingRate.HighResolution, 100)]
    [InlineData(PollingRate.HighestResolution, 50)]
    public void Interval_KnownRate_IsUsedByOptions(PollingRate rate, int milliseconds)
    {
        Assert.Equal(TimeSpan.FromMilliseconds(milliseconds), rate.Interval);
        Assert.Equal(rate.Interval, new Mc3000ClientOptions { PollingRate = rate }.PollInterval);
    }

    [Fact]
    public void Interval_AllRates_AreAtLeast50Milliseconds()
    {
        Assert.All(Enum.GetValues<PollingRate>(), rate => Assert.True(rate.Interval >= TimeSpan.FromMilliseconds(50)));
    }

    [Fact]
    public void Interval_UnknownRate_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => UnknownRate.Interval);
    }

    [Fact]
    public void PollingRate_DefaultOptions_IsStandard()
    {
        Assert.Equal(PollingRate.Standard, new Mc3000ClientOptions().PollingRate);
    }

    [Theory]
    [InlineData(UnknownRate)]
    [InlineData((PollingRate)(-1))]
    public void PollingRate_UnknownRate_IsRefusedByOptions(PollingRate rate)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Mc3000ClientOptions { PollingRate = rate });
    }

    [Theory]
    [InlineData(PollingRate.Standard)]
    [InlineData(PollingRate.HighResolution)]
    [InlineData(PollingRate.HighestResolution)]
    public async Task MonitorAsync_SelectedRate_WaitsForIntervalBetweenPolls(PollingRate rate)
    {
        var time = new FakeTimeProvider();
        await using var client = await Mc3000Client.ConnectAsync(
            new SimulatedCharger(), new Mc3000ClientOptions { PollingRate = rate, TimeProvider = time });
        await using var readings = client.MonitorAsync().GetAsyncEnumerator();
        await readings.MoveNextAsync();
        var first = readings.Current;

        var next = readings.MoveNextAsync().AsTask();
        time.Advance(rate.Interval - TimeSpan.FromMilliseconds(1));
        Assert.False(next.IsCompleted);
        time.Advance(TimeSpan.FromMilliseconds(1));

        Assert.True(await next.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal(first.Slot + 1, readings.Current.Slot);
        Assert.Equal(rate.Interval, readings.Current.Timestamp - first.Timestamp);
    }

    #endregion
}
