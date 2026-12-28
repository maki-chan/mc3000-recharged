using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>When and why the charger has aborted the program of a slot.</summary>
internal sealed record SlotAbort(DateTimeOffset Time, SlotStatus Error);
