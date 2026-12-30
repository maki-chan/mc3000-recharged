using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Presets;

/// <summary>
/// A preset in the file. Everything is required, because a missing value would otherwise become 0, which can mean "no limit". The
/// temperature is only valid together with its unit.
/// </summary>
internal sealed record PresetEntry
{
    #region Properties

    public required string Name { get; init; }

    public required int NominalCapacityMah { get; init; }

    public required BatteryType BatteryType { get; init; }

    public required ChargeMode Mode { get; init; }

    public required int CapacityLimitMah { get; init; }

    public required int ChargeCurrentMa { get; init; }

    public required int ChargeEndVoltageMv { get; init; }

    public required int ChargeEndCurrentMa { get; init; }

    public required int DischargeCurrentMa { get; init; }

    public required int DischargeEndVoltageMv { get; init; }

    public required int DischargeEndCurrentMa { get; init; }

    public required CycleMode CycleMode { get; init; }

    public required int Cycles { get; init; }

    public required int RestAfterChargingMinutes { get; init; }

    public required int RestAfterDischargingMinutes { get; init; }

    public required int DeltaPeakMv { get; init; }

    public required int TrickleCurrentMa { get; init; }

    public required TrickleTime TrickleTime { get; init; }

    public required int RestartVoltageMv { get; init; }

    public required int CutOffTemperature { get; init; }

    public required TemperatureUnit TemperatureUnit { get; init; }

    public required int TimeLimitMinutes { get; init; }

    #endregion

    #region Internal Methods

    internal static PresetEntry Create(Preset preset)
    {
        var settings = preset.Settings;

        return new PresetEntry
        {
            Name = preset.Name,
            NominalCapacityMah = preset.NominalCapacityMah,
            BatteryType = settings.BatteryType,
            Mode = settings.Mode,
            CapacityLimitMah = settings.CapacityMah,
            ChargeCurrentMa = settings.ChargeCurrentMa,
            ChargeEndVoltageMv = settings.ChargeCutoffMv,
            ChargeEndCurrentMa = settings.ChargeEndCurrentMa,
            DischargeCurrentMa = settings.DischargeCurrentMa,
            DischargeEndVoltageMv = settings.DischargeCutoffMv,
            DischargeEndCurrentMa = settings.DischargeEndCurrentMa,
            CycleMode = settings.CycleMode,
            Cycles = settings.Cycles,
            RestAfterChargingMinutes = settings.ChargeRestMinutes,
            RestAfterDischargingMinutes = settings.DischargeRestMinutes,
            DeltaPeakMv = settings.DeltaPeakMv,
            TrickleCurrentMa = settings.TrickleCurrentMa,
            TrickleTime = settings.TrickleTime,
            RestartVoltageMv = settings.RestartVoltageMv,
            CutOffTemperature = settings.CutTemperature,
            TemperatureUnit = settings.TemperatureUnit,
            TimeLimitMinutes = settings.CutTimeMinutes,
        };
    }

    /// <summary>Nothing is checked, see <see cref="Preset.IsAllowed"/>.</summary>
    internal Preset ToPreset()
    {
        var settings = new SlotSettings
        {
            BatteryType = BatteryType,
            Mode = Mode,
            CapacityMah = CapacityLimitMah,
            ChargeCurrentMa = ChargeCurrentMa,
            ChargeCutoffMv = ChargeEndVoltageMv,
            ChargeEndCurrentMa = ChargeEndCurrentMa,
            DischargeCurrentMa = DischargeCurrentMa,
            DischargeCutoffMv = DischargeEndVoltageMv,
            DischargeEndCurrentMa = DischargeEndCurrentMa,
            CycleMode = CycleMode,
            Cycles = Cycles,
            ChargeRestMinutes = RestAfterChargingMinutes,
            DischargeRestMinutes = RestAfterDischargingMinutes,
            DeltaPeakMv = DeltaPeakMv,
            TrickleCurrentMa = TrickleCurrentMa,
            TrickleTime = TrickleTime,
            RestartVoltageMv = RestartVoltageMv,
            CutTemperature = CutOffTemperature,
            TemperatureUnit = TemperatureUnit,
            CutTimeMinutes = TimeLimitMinutes,
        };

        return new Preset(Name.Trim(), NominalCapacityMah, settings);
    }

    #endregion
}
