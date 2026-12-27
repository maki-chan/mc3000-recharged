namespace Mc3000Recharged.Core.Simulation;

/// <summary>One part of a program: charge or discharge to a voltage, then rest.</summary>
internal sealed record SimulatedStep(bool Charging, int CutoffMv, int Cycle, int RestMinutes);
