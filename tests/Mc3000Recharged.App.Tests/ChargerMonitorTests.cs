using System.Diagnostics;
using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Tests.Support;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.Tests;

public sealed class ChargerMonitorTests
{
    #region Constants

    private const int ReadingCount = 9;

    #endregion

    #region Public Methods

    [Fact]
    public async Task RunAsync_FastSimulator_ReportsTimeOfSimulator()
    {
        const int speed = 1000;

        var (chargerTime, _) = await MeasureAsync(new SimulatedChargerConnector(speed));

        // Eight polls take about 0.4 real seconds.
        chargerTime.Should().BeGreaterThan(TimeSpan.FromSeconds(0.2 * speed));
    }

    [Fact]
    public async Task RunAsync_ConnectorWithoutSpeed_ReportsRealTime()
    {
        var (chargerTime, realTime) = await MeasureAsync(new TestConnector());

        chargerTime.Should().BePositive().And.BeLessThan(realTime + TimeSpan.FromSeconds(1));
    }

    #endregion

    #region Private Methods

    /// <summary>Returns the time between the first and the last reading, and how long it really took.</summary>
    private static async Task<(TimeSpan ChargerTime, TimeSpan RealTime)> MeasureAsync(IChargerConnector connector)
    {
        using var stop = new CancellationTokenSource();
        var hasEnough = new TaskCompletionSource();
        var monitor = new ChargerMonitor(connector, PollingRate.HighestResolution);
        var readings = new List<SlotReading>();
        var stopwatch = Stopwatch.StartNew();
        monitor.ReadingReceived += (_, reading) =>
        {
            readings.Add(reading);

            if (readings.Count == ReadingCount)
            {
                hasEnough.SetResult();
            }
        };

        var running = monitor.RunAsync(stop.Token);
        await hasEnough.Task.WaitAsync(TestApp.Timeout);
        await stop.CancelAsync();
        await running;

        return (readings[ReadingCount - 1].Timestamp - readings[0].Timestamp, stopwatch.Elapsed);
    }

    #endregion
}
