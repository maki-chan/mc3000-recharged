using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.Core.Enums;

/// <summary>Commands this library is able to send. Anything else is refused by <see cref="CommandGuard"/>.</summary>
internal enum ChargerCommand : byte
{
    StartAll = 0x05,
    WriteSettings = 0x11,
    ReadLive = 0x55,
    ReadSystem = 0x5A,
    ReadSettings = 0x5F,
    StopAll = 0xFE,
}
