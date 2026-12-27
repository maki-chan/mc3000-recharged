using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Simulation;
using Mc3000Recharged.Core.Tests.Support;

namespace Mc3000Recharged.Core.Tests;

public sealed class CommandGuardTests
{
    #region Public Methods

    [Fact]
    public void IsAllowed_ReadWriteAccess_AllowsOnlyKnownCommands()
    {
        var allowed = Enumerable.Range(0, 256).Where(command => CommandGuard.IsAllowed((byte)command, TransportAccess.ReadWrite));

        Assert.Equal([0x05, 0x11, 0x55, 0x5A, 0x5F, 0xFE], allowed);
    }

    [Fact]
    public void IsAllowed_ReadOnlyAccess_AllowsOnlyReading()
    {
        var allowed = Enumerable.Range(0, 256).Where(command => CommandGuard.IsAllowed((byte)command, TransportAccess.ReadOnly));

        Assert.Equal([0x55, 0x5A, 0x5F], allowed);
    }

    [Fact]
    public async Task SendAsync_FirmwareUpdateCommand_IsRefused()
    {
        await using var charger = new SimulatedCharger();
        var frame = new byte[64];
        Convert.FromHexString("0F03880088FFFF").CopyTo(frame, 0);

        var exception = await Assert.ThrowsAsync<CommandNotAllowedException>(async () => await charger.SendAsync(frame));

        Assert.Equal(0x88, exception.Command);
    }

    [Fact]
    public async Task SendAsync_ReadOnlyAccess_RefusesToWriteAndStart()
    {
        await using var charger = new SimulatedCharger(new SimulatedChargerOptions { Access = TransportAccess.ReadOnly });

        var frames = new[] { PacketBuilder.WriteSettings(0, TestData.VectorSettings), PacketBuilder.StartAll(), PacketBuilder.StopAll() };

        foreach (var frame in frames)
        {
            await Assert.ThrowsAsync<CommandNotAllowedException>(async () => await charger.SendAsync(frame));
        }

        Assert.Equal(0, charger.WriteCount);
    }

    [Theory]
    [InlineData(0, 0x0E)]
    [InlineData(1, 0x05)]
    [InlineData(1, 0xFF)]
    [InlineData(4, 0x01)]
    [InlineData(5, 0x00)]
    [InlineData(6, 0x00)]
    [InlineData(7, 0x00)]
    [InlineData(40, 0x01)]
    public void EnsureAllowed_DamagedFrame_ThrowsProtocolException(int offset, byte value)
    {
        var frame = PacketBuilder.ReadLive(0);
        frame[offset] = value;

        Assert.Throws<ProtocolException>(() => CommandGuard.EnsureAllowed(frame, TransportAccess.ReadWrite));
    }

    [Fact]
    public void EnsureAllowed_OtherLength_ThrowsProtocolException()
    {
        Assert.Throws<ProtocolException>(() => CommandGuard.EnsureAllowed(new byte[65], TransportAccess.ReadWrite));
        Assert.Throws<ProtocolException>(() => CommandGuard.EnsureAllowed([], TransportAccess.ReadWrite));
    }

    #endregion
}
