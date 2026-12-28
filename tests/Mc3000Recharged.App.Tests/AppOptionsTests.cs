using Mc3000Recharged.App.Connection;
using Mc3000Recharged.Core.Exceptions;

namespace Mc3000Recharged.App.Tests;

public sealed class AppOptionsTests
{
    #region Public Methods

    [Fact]
    public void CreateConnector_WithoutArguments_UsesRealCharger()
    {
        var connector = AppOptions.Parse([]).CreateConnector();

        connector.Should().BeOfType<UsbChargerConnector>();
        connector.IsSimulated.Should().BeFalse();
    }

    [Fact]
    public void CreateConnector_Simulate_UsesSimulatedCharger()
    {
        var connector = AppOptions.Parse(["--simulate"]).CreateConnector();

        connector.Should().BeOfType<SimulatedChargerConnector>();
        connector.IsSimulated.Should().BeTrue();
    }

    [Theory]
    [InlineData("--simulate", 1)]
    [InlineData("--simulate --speed 60", 60)]
    [InlineData("--speed 2.5 --simulate", 2.5)]
    [InlineData("--simulate --speed", 1)]
    [InlineData("--simulate --speed 0", 1)]
    [InlineData("--simulate --speed -5", 1)]
    [InlineData("--simulate --speed fast", 1)]
    [InlineData("--simulate --speed 100001", 1)]
    public void Parse_Simulator_ReadsSpeedOrUsesRealTime(string arguments, double speed)
    {
        var options = AppOptions.Parse(arguments.Split(' '));

        options.Should().Be(new AppOptions(true, speed));
    }

    [Fact]
    public async Task ConnectAsync_SimulatedCharger_CanReadButNotStartOrStop()
    {
        await using var client = await new SimulatedChargerConnector(1).ConnectAsync(CancellationToken.None);

        var data = await client.ReadLiveAsync(0);
        var startAll = client.Awaiting(x => x.StartAllAsync());
        var stopAll = client.Awaiting(x => x.StopAllAsync());

        await startAll.Should().ThrowExactlyAsync<CommandNotAllowedException>();
        await stopAll.Should().ThrowExactlyAsync<CommandNotAllowedException>();
        data.Slot.Should().Be(0);
    }

    #endregion
}
