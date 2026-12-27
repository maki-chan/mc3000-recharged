namespace Mc3000Recharged.Core.Protocol;

/// <summary>An inclusive range with a default value.</summary>
public readonly record struct ValueRange(int Minimum, int Default, int Maximum);
