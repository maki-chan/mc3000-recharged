namespace Mc3000Recharged.Core.Exceptions;

/// <summary>Nothing was sent, because no slot is running. The charger would open its setup menu instead of stopping anything.</summary>
public sealed class StopRejectedException() : ChargerException("Nothing was stopped, because no slot is running.");
