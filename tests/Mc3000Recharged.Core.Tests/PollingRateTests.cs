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
        var options = new Mc3000ClientOptions { PollingRate = rate };

        rate.Interval.Should().Be(TimeSpan.FromMilliseconds(milliseconds));
        options.PollInterval.Should().Be(rate.Interval);
    }

    [Fact]
    public void Interval_AllRates_AreAtLeast50Milliseconds()
    {
        var intervals = Enum.GetValues<PollingRate>().Select(rate => rate.Interval);

        intervals.Should().AllSatisfy(interval => interval.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(50)));
    }

    [Fact]
    public void Interval_UnknownRate_Throws()
    {
        var act = () => UnknownRate.Interval;

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void PollingRate_DefaultOptions_IsStandard()
    {
        var options = new Mc3000ClientOptions();

        options.PollingRate.Should().Be(PollingRate.Standard);
    }

    [Theory]
    [InlineData(UnknownRate)]
    [InlineData((PollingRate)(-1))]
    public void PollingRate_UnknownRate_IsRefusedByOptions(PollingRate rate)
    {
        var act = () => new Mc3000ClientOptions { PollingRate = rate };

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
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
        var isEarly = next.IsCompleted;
        time.Advance(TimeSpan.FromMilliseconds(1));
        var hasNext = await next.WaitAsync(TimeSpan.FromSeconds(10));

        isEarly.Should().BeFalse();
        hasNext.Should().BeTrue();
        readings.Current.Slot.Should().Be(first.Slot + 1);
        (readings.Current.Timestamp - first.Timestamp).Should().Be(rate.Interval);
    }

    [Fact]
    public async Task MonitorAsync_OtherRateThanInOptions_UsesOtherRate()
    {
        var time = new FakeTimeProvider();
        await using var client = await Mc3000Client.ConnectAsync(new SimulatedCharger(), new Mc3000ClientOptions { TimeProvider = time });
        await using var readings = client.MonitorAsync(PollingRate.HighestResolution).GetAsyncEnumerator();
        await readings.MoveNextAsync();

        var next = readings.MoveNextAsync().AsTask();
        time.Advance(PollingRate.HighestResolution.Interval);
        var hasNext = await next.WaitAsync(TimeSpan.FromSeconds(10));

        hasNext.Should().BeTrue();
        readings.Current.Slot.Should().Be(1);
    }

    [Fact]
    public async Task MonitorAsync_UnknownRate_Throws()
    {
        await using var client = await Mc3000Client.ConnectAsync(new SimulatedCharger());

        var act = client.Invoking(x => x.MonitorAsync((PollingRate)3));

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    #endregion
}
