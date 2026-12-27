namespace Mc3000Recharged.Core.Protocol;

/// <summary>A settings response: the program plus values that cannot be written.</summary>
public sealed record SlotSettingsReport(int Slot, bool IsBusy, byte TemperatureUnit, SlotSettings Settings);
