using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Extensions;
using Mc3000Recharged.Core.Protocol.Layouts;

namespace Mc3000Recharged.Core.Protocol;

/// <summary>
/// Last check before a frame leaves the process. It is an allow list: commands that are not explicitly known,
/// in particular everything related to firmware updates, can never reach the charger. Write requests are decoded
/// and must pass <see cref="SettingsValidator"/>, no matter who created them.
/// </summary>
internal static class CommandGuard
{
    #region Internal Methods

    internal static bool IsAllowed(byte command, TransportAccess access)
    {
        return (ChargerCommand)command switch
        {
            ChargerCommand.ReadLive or ChargerCommand.ReadSettings or ChargerCommand.ReadSystem => true,
            ChargerCommand.WriteSettings or ChargerCommand.StartAll or ChargerCommand.StopAll => access == TransportAccess.ReadWrite,
            _ => false,
        };
    }

    /// <summary>
    /// Checks everything that can be seen in the frame itself. The firmware version and whether the slot is
    /// running are not part of a frame, so the caller has to check them.
    /// </summary>
    /// <param name="frame">The request.</param>
    /// <param name="access">What the connection may do.</param>
    /// <param name="unit">The unit that the charger is set to. Nothing is written if it is unknown.</param>
    /// <exception cref="CommandNotAllowedException">The command is unknown or not permitted.</exception>
    /// <exception cref="ProtocolException">The frame is malformed.</exception>
    /// <exception cref="SettingsRejectedException">A write request contains a value that is not allowed.</exception>
    internal static void EnsureAllowed(ReadOnlySpan<byte> frame, TransportAccess access, TemperatureUnit unit)
    {
        if (frame.Length != Frame.Length || frame[RequestLayout.Start] != Frame.Start)
        {
            throw new ProtocolException("The request is not a valid MC3000 frame.");
        }

        if (!IsAllowed(frame[RequestLayout.Command], access))
        {
            throw new CommandNotAllowedException(frame[RequestLayout.Command]);
        }

        var command = (ChargerCommand)frame[RequestLayout.Command];
        var dataLength = PacketBuilder.DataLength(command);
        var checksumIndex = RequestLayout.Data + dataLength;
        var endMarkerIndex = checksumIndex + 1;
        var paddingIndex = endMarkerIndex + RequestLayout.EndMarkerLength;

        if (frame[RequestLayout.Length] != dataLength + RequestLayout.CountedBytesBesidesData
            || frame[RequestLayout.Reserved] != 0
            || frame[RequestLayout.Command..checksumIndex].SumModulo256() != frame[checksumIndex]
            || frame[endMarkerIndex..paddingIndex].ContainsAnyExcept(Frame.End)
            || frame[paddingIndex..].ContainsAnyExcept((byte)0))
        {
            throw new ProtocolException("The request frame has a wrong length, checksum, reserved byte or end marker.");
        }

        switch (command)
        {
            case ChargerCommand.ReadLive or ChargerCommand.ReadSettings when frame[RequestLayout.Slot] >= Frame.SlotCount:
                throw new ProtocolException($"The request contains the invalid slot {frame[RequestLayout.Slot]}.");
            case ChargerCommand.WriteSettings:
                SettingsValidator.EnsureValid(PacketParser.ParseWriteRequest(frame, unit).Settings);

                break;
        }
    }

    #endregion
}
