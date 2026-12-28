using System.Diagnostics;
using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Enums;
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

    [Fact]
    public Task RunAsync_ChargerPluggedInLater_Connects()
    {
        var connector = new TestConnector { IsPluggedIn = false };

        return RunAsync(connector, async monitor =>
        {
            await TestApp.WaitUntilAsync(() => connector.Attempts > 1);
            var before = monitor.State;
            connector.IsPluggedIn = true;
            await TestApp.WaitUntilAsync(() => monitor.State == ConnectionState.Connected);

            before.Should().Be(ConnectionState.NotConnected);
            monitor.Firmware.Should().NotBeNull();
        });
    }

    [Fact]
    public Task RunAsync_UnpluggedAndPluggedInAgain_GoesOnReading()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async monitor =>
        {
            var readings = 0;
            monitor.ReadingReceived += (_, _) => readings++;
            await TestApp.WaitUntilAsync(() => readings > 0);

            connector.Unplug();
            await TestApp.WaitUntilAsync(() => monitor.State == ConnectionState.Lost);
            var attempts = connector.Attempts;
            await TestApp.WaitUntilAsync(() => connector.Attempts > attempts + 1);
            var whileUnplugged = monitor.State;
            var before = readings;
            connector.IsPluggedIn = true;
            await TestApp.WaitUntilAsync(() => readings > before);

            whileUnplugged.Should().Be(ConnectionState.Lost);
            monitor.State.Should().Be(ConnectionState.Connected);
        });
    }

    [Fact]
    public Task RunAsync_ChargerStopsAnswering_ReportsLostConnection()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async monitor =>
        {
            var missing = 0;
            monitor.ReadingReceived += (_, reading) => missing += reading.Data is null ? 1 : 0;
            await TestApp.WaitUntilAsync(() => monitor.State == ConnectionState.Connected);

            connector.IsPluggedIn = false;
            connector.Charger.DropNextResponses(int.MaxValue);
            await TestApp.WaitUntilAsync(() => monitor.State == ConnectionState.Lost);

            missing.Should().Be(20);
        });
    }

    [Fact]
    public Task RunAsync_ChargerPausesWhileStarting_StaysConnected()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async monitor =>
        {
            var states = new List<ConnectionState>();
            var missing = 0;
            var answersAfterwards = 0;
            await TestApp.WaitUntilAsync(() => monitor.State == ConnectionState.Connected);
            monitor.StateChanged += (_, _) => states.Add(monitor.State);
            monitor.ReadingReceived += (_, reading) =>
            {
                missing += reading.Data is null ? 1 : 0;
                answersAfterwards += reading.Data is not null && missing > 0 ? 1 : 0;
            };

            connector.Charger.DropNextResponses(13);
            await TestApp.WaitUntilAsync(() => answersAfterwards > 0);

            missing.Should().Be(13);
            states.Should().BeEmpty();
        });
    }

    [Fact]
    public async Task RunAsync_CancelledWithoutCharger_Ends()
    {
        using var stop = new CancellationTokenSource();
        var monitor = new ChargerMonitor(new TestConnector { IsPluggedIn = false }, PollingRate.Standard);

        var running = monitor.RunAsync(stop.Token);
        await stop.CancelAsync();
        await running.WaitAsync(TestApp.Timeout);

        monitor.State.Should().Be(ConnectionState.NotConnected);
    }

    #endregion

    #region Private Methods

    /// <summary>Runs on the thread of the user interface, like in the app.</summary>
    private static Task RunAsync(TestConnector connector, Func<ChargerMonitor, Task> test)
    {
        return TestApp.RunAsync(async () =>
        {
            using var stop = new CancellationTokenSource();
            var monitor = new ChargerMonitor(connector, PollingRate.HighestResolution) { RetryInterval = TimeSpan.FromMilliseconds(20) };
            var running = monitor.RunAsync(stop.Token);

            try
            {
                await test(monitor);
            }
            finally
            {
                await stop.CancelAsync();
                await running;
            }
        });
    }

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
