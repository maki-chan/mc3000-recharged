using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Extensions;
using Mc3000Recharged.Core.Protocol.Layouts;

namespace Mc3000Recharged.Core.Protocol;

/// <summary>Creates the 64-byte requests. The HID report ID is added by the transport.</summary>
internal static class PacketBuilder
{
    #region Constants

    /// <summary>The only data byte of a system request. Its meaning is unknown.</summary>
    private const byte ReadSystemData = 0x04;

    #endregion

    #region Internal Methods

    internal static byte[] ReadLive(int slot) => SlotRequest(ChargerCommand.ReadLive, slot);

    internal static byte[] ReadSettings(int slot) => SlotRequest(ChargerCommand.ReadSettings, slot);

    internal static byte[] ReadSystem() => Build(ChargerCommand.ReadSystem, [ReadSystemData]);

    internal static byte[] StartAll() => Build(ChargerCommand.StartAll, []);

    internal static byte[] StopAll() => Build(ChargerCommand.StopAll, []);

    /// <summary>Creates a write request. Settings outside the limits never become a frame.</summary>
    /// <exception cref="SettingsRejectedException">At least one value is not allowed.</exception>
    internal static byte[] WriteSettings(int slot, SlotSettings settings)
    {
        Frame.EnsureSlot(slot);
        SettingsValidator.EnsureValid(settings);

        var frame = new byte[Frame.Length];
        frame[RequestLayout.Slot] = (byte)slot;
        frame[WriteLayout.BatteryType] = (byte)settings.BatteryType;
        frame.WriteUInt16(WriteLayout.Capacity, settings.CapacityMah);
        frame[WriteLayout.Mode] = (byte)settings.Mode;
        frame.WriteUInt16(WriteLayout.ChargeCurrent, settings.ChargeCurrentMa);
        frame.WriteUInt16(WriteLayout.DischargeCurrent, settings.DischargeCurrentMa);
        frame.WriteUInt16(WriteLayout.DischargeCutoff, settings.DischargeCutoffMv);
        frame.WriteUInt16(WriteLayout.ChargeCutoff, settings.ChargeCutoffMv);
        frame.WriteUInt16(WriteLayout.ChargeEndCurrent, settings.ChargeEndCurrentMa);
        frame.WriteUInt16(WriteLayout.DischargeEndCurrent, settings.DischargeEndCurrentMa);
        frame[WriteLayout.Cycles] = (byte)settings.Cycles;
        frame[WriteLayout.ChargeRest] = (byte)settings.ChargeRestMinutes;
        frame[WriteLayout.DischargeRest] = (byte)settings.DischargeRestMinutes;
        frame[WriteLayout.CycleMode] = (byte)settings.CycleMode;
        frame[WriteLayout.DeltaPeak] = (byte)settings.DeltaPeakMv;
        frame[WriteLayout.TrickleCurrent] = (byte)(settings.TrickleCurrentMa / BatteryLimits.TrickleCurrentStepMa);
        frame[WriteLayout.TrickleTime] = (byte)settings.TrickleTime;
        frame[WriteLayout.CutTemperature] = (byte)settings.CutTemperatureC;
        frame.WriteUInt16(WriteLayout.CutTime, settings.CutTimeMinutes);
        frame.WriteUInt16(WriteLayout.RestartVoltage, settings.RestartVoltageMv);

        return Complete(frame, ChargerCommand.WriteSettings, WriteLayout.DataLength);
    }

    /// <summary>Number of data bytes between the reserved byte 3 and the checksum.</summary>
    internal static int DataLength(ChargerCommand command)
    {
        return command switch
        {
            ChargerCommand.WriteSettings => WriteLayout.DataLength,
            ChargerCommand.StartAll or ChargerCommand.StopAll => 0,
            ChargerCommand.ReadLive or ChargerCommand.ReadSettings or ChargerCommand.ReadSystem => 1,
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, "Unknown command."),
        };
    }

    #endregion

    #region Private Methods

    private static byte[] SlotRequest(ChargerCommand command, int slot)
    {
        Frame.EnsureSlot(slot);

        return Build(command, [(byte)slot]);
    }

    private static byte[] Build(ChargerCommand command, ReadOnlySpan<byte> data)
    {
        var frame = new byte[Frame.Length];
        data.CopyTo(frame.AsSpan(RequestLayout.Data));

        return Complete(frame, command, data.Length);
    }

    /// <summary>Adds everything around the data: the start, length and command, and the checksum and end marker.</summary>
    private static byte[] Complete(byte[] frame, ChargerCommand command, int dataLength)
    {
        var checksumIndex = RequestLayout.Data + dataLength;
        frame[RequestLayout.Start] = Frame.Start;
        frame[RequestLayout.Length] = (byte)(dataLength + RequestLayout.CountedBytesBesidesData);
        frame[RequestLayout.Command] = (byte)command;
        frame[checksumIndex] = frame.AsSpan(RequestLayout.Command..checksumIndex).SumModulo256();
        frame.AsSpan(checksumIndex + 1, RequestLayout.EndMarkerLength).Fill(Frame.End);

        return frame;
    }

    #endregion
}
