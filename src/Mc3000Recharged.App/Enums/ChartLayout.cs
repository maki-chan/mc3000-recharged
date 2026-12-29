namespace Mc3000Recharged.App.Enums;

/// <summary>How the large chart arranges its curves. The names are stored in the settings.</summary>
internal enum ChartLayout
{
    /// <summary>All curves are in the same field, with an axis for each quantity.</summary>
    Mixed,

    /// <summary>Each slot has its own field, one below the other. All of them have the same axes.</summary>
    BySlot,

    /// <summary>Each quantity has its own field, one below the other.</summary>
    ByQuantity,
}
