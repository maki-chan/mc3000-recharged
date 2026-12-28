using Mc3000Recharged.App.Connection;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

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

        options.Should().Be(new AppOptions(true, speed, AllowsWriting: false));
    }

    [Fact]
    public async Task ConnectAsync_SimulatedCharger_CanStartAndStop()
    {
        await using var client = await new SimulatedChargerConnector(1).ConnectAsync(CancellationToken.None);

        await client.StopAllAsync();
        var stopped = await client.ReadLiveAsync(0);
        await client.StartAllAsync(new Dictionary<int, SlotSettings>());
        var started = await client.ReadLiveAsync(0);

        stopped.Status.IsWorking.Should().BeFalse();
        started.Status.IsWorking.Should().BeTrue();
    }

    [Theory]
    [InlineData("", TransportAccess.ReadOnly)]
    [InlineData("--allow", TransportAccess.ReadOnly)]
    [InlineData("--speed --allow-writing-not", TransportAccess.ReadOnly)]
    [InlineData("--allow-writing", TransportAccess.WriteSettings)]
    public void Access_RealCharger_IsReadOnlyWithoutTheExactOption(string arguments, TransportAccess expected)
    {
        var connector = AppOptions.Parse(arguments.Split(' ')).CreateConnector();

        connector.IsSimulated.Should().BeFalse();
        connector.Access.Should().Be(expected);
    }

    #endregion
}
