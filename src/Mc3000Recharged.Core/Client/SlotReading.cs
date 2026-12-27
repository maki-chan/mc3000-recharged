using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.Core.Client;

/// <summary>
/// Result of polling one slot. The timestamp is the time at which the poll ended. A missing or damaged answer
/// is reported as <see cref="Error"/>, so gaps in a recording stay visible.
/// </summary>
public sealed record SlotReading(DateTimeOffset Timestamp, int Slot, LiveData? Data, ChargerException? Error);
