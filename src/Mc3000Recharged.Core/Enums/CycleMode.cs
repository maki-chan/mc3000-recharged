namespace Mc3000Recharged.Core.Enums;

/// <summary>The order of the steps in one cycle, for <see cref="ChargeMode.Cycle"/>.</summary>
public enum CycleMode : byte
{
    ChargeDischarge = 0,
    ChargeDischargeCharge = 1,
    DischargeCharge = 2,
    DischargeChargeDischarge = 3,
}
