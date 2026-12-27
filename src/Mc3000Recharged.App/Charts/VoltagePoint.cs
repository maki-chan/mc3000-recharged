namespace Mc3000Recharged.App.Charts;

/// <summary>The voltage at one time.</summary>
internal readonly record struct VoltagePoint(DateTime TimeUtc, float Millivolts);
